using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GW_Devpirot.Player;
using GW_Devpirot.Editor;
using Object = UnityEngine.Object;

/// <summary>[기능]: Cat/Dog의 Native Idle 목 기준을 Preview에서 측정하고 승인된 필드만 프리팹에 저장합니다. [작성자]: 윤승종</summary>
public static class CalibrateCarryHandIK
{
    /// <summary>[기능]: 프리팹을 저장하지 않고 두 번의 독립 Native Idle 기준 일치와 씬 보존을 확인합니다.</summary>
    public static object Inspect() => RunCore(false);

    /// <summary>[기능]: Native Idle 교정과 씬 보존이 성공한 경우에만 Cat/Dog 교정 필드를 저장합니다.</summary>
    public static object Run() => RunCore(true);

    /// <summary>[기능]: 교정 데이터를 먼저 모두 검증한 뒤 Prefab Contents의 지정 필드만 저장합니다.</summary>
    private static object RunCore(bool save)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
        { throw new InvalidOperationException("정지·컴파일 완료 Editor에서만 교정합니다."); }
        string output = "/tmp/gw-carry-ik/calibration-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        Directory.CreateDirectory(output);
        var active = SceneManager.GetActiveScene();
        var scenes = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
            .Select(scene => new { scene, dirty = scene.isDirty, roots = scene.GetRootGameObjects().Select(go => go.GetInstanceID()).OrderBy(id => id).ToArray() }).ToArray();
        var paths = new[] { "Assets/_Game/Prefabs/Players/Player_Cat.prefab", "Assets/_Game/Prefabs/Players/Player_Dog.prefab" };
        var rotations = new Dictionary<string, Quaternion>(); var reports = new List<object>(); var saved = new List<object>();
        var errors = new List<string>(); var modifiedPaths = new List<string>();
        var sourceHashes = paths.ToDictionary(path => path, Hash);
        try
        {
            foreach (string path in paths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null || EditorUtility.IsDirty(prefab)) { throw new InvalidOperationException("프리팹 누락 또는 사용자 dirty: " + path); }
                foreach (var view in prefab.GetComponentsInChildren<PlayerAnimationView>(true))
                { if (EditorUtility.IsDirty(view)) { throw new InvalidOperationException("사용자 View dirty: " + path); } }
                var stage = PrefabStageUtility.GetCurrentPrefabStage();
                if (stage != null && stage.assetPath == path && stage.scene.isDirty)
                { throw new InvalidOperationException("사용자 Prefab Stage dirty: " + path); }
                Quaternion first = Measure(prefab), second = Measure(prefab);
                float difference = Quaternion.Angle(first, second);
                if (!float.IsFinite(first.x + first.y + first.z + first.w) || difference > .001f)
                { throw new InvalidOperationException("독립 Native Idle 교정 불일치: " + path); }
                rotations.Add(path, first);
                reports.Add(new { path, idleModelRelativeNeck = Q(first), repeated = Q(second), differenceDegrees = difference });
            }
            if (!Preserved()) { throw new InvalidOperationException("교정 중 기존 씬 변경 감지; 저장하지 않습니다."); }
            if (save)
            {
                foreach (string path in paths)
                {
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    var stage = PrefabStageUtility.GetCurrentPrefabStage();
                    if (Hash(path) != sourceHashes[path] || EditorUtility.IsDirty(asset)
                        || asset.GetComponentsInChildren<PlayerAnimationView>(true).Any(EditorUtility.IsDirty)
                        || (stage != null && stage.assetPath == path && stage.scene.isDirty))
                    { throw new InvalidOperationException("교정 이후 사용자 프리팹 변경 감지: " + path); }
                    GameObject contents = null;
                    try
                    {
                        contents = PrefabUtility.LoadPrefabContents(path);
                        var animator = contents.GetComponentInChildren<Animator>(true);
                        var view = contents.GetComponentInChildren<PlayerAnimationView>(true);
                        var neck = animator.GetBoneTransform(HumanBodyBones.Neck);
                        if (neck == null) { throw new InvalidOperationException("저장 대상 Neck 누락: " + path); }
                        var serialized = new SerializedObject(view);
                        serialized.FindProperty("m_carryCalibrationAvatar").objectReferenceValue = animator.avatar;
                        serialized.FindProperty("m_carryCalibrationController").objectReferenceValue = animator.runtimeAnimatorController;
                        serialized.FindProperty("m_carryCalibrationNeck").objectReferenceValue = neck;
                        serialized.FindProperty("m_carryIdleNeckModelRotation").quaternionValue = rotations[path];
                        serialized.ApplyModifiedPropertiesWithoutUndo();
                        PrefabUtility.SaveAsPrefabAsset(contents, path, out bool success);
                        if (!success) { throw new InvalidOperationException("교정 저장 실패: " + path); }
                        modifiedPaths.Add(path);
                    }
                    finally { if (contents != null) { PrefabUtility.UnloadPrefabContents(contents); } }
                    var stored = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    var storedAnimator = stored.GetComponentInChildren<Animator>(true);
                    var readback = new SerializedObject(stored.GetComponentInChildren<PlayerAnimationView>(true));
                    Quaternion rotation = readback.FindProperty("m_carryIdleNeckModelRotation").quaternionValue;
                    bool assigned = readback.FindProperty("m_carryCalibrationAvatar").objectReferenceValue == storedAnimator.avatar
                        && readback.FindProperty("m_carryCalibrationController").objectReferenceValue == storedAnimator.runtimeAnimatorController
                        && readback.FindProperty("m_carryCalibrationNeck").objectReferenceValue == storedAnimator.GetBoneTransform(HumanBodyBones.Neck)
                        && Quaternion.Angle(rotation, rotations[path]) <= .001f;
                    saved.Add(new { path, assigned, idleModelRelativeNeck = Q(rotation), beforeSha256 = sourceHashes[path], afterSha256 = Hash(path) });
                    if (!assigned) { throw new InvalidOperationException("저장 필드 readback 불일치: " + path); }
                }
            }
        }
        catch (Exception error) { errors.Add(error.ToString()); }
        bool scenesPreserved = Preserved();
        string reportPath = output + "/diagnostic.json";
        bool passed = errors.Count == 0 && scenesPreserved && reports.Count == paths.Length && (!save || saved.Count == paths.Length);
        File.WriteAllText(reportPath, JsonConvert.SerializeObject(new { success = passed, save, scenesPreserved, reports, saved, modifiedPaths, errors,
            assetsModified = modifiedPaths.Count > 0, provenance = "worker 작성 file-backed builder / main CLI 실행; Native 품질 회귀는 별도 검사" }, Formatting.Indented));
        return new { success = passed, reportPath, scenesPreserved, assetsModified = modifiedPaths.Count > 0 };

        bool Preserved() => SceneManager.sceneCount == scenes.Length && SceneManager.GetActiveScene().Equals(active)
            && scenes.All(item => item.scene.IsValid() && item.scene.isLoaded && item.scene.isDirty == item.dirty
                && item.scene.GetRootGameObjects().Select(go => go.GetInstanceID()).OrderBy(id => id).SequenceEqual(item.roots));
    }

    /// <summary>[기능]: 현재 이동 FK를 참조하지 않고 새 Preview clone의 명시적 Native Idle에서 목 회전을 측정합니다.</summary>
    private static Quaternion Measure(GameObject prefab)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var clone = Object.Instantiate(prefab); SceneManager.MoveGameObjectToScene(clone, scene);
            clone.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var behaviour in clone.GetComponentsInChildren<MonoBehaviour>(true)) { behaviour.enabled = false; }
            foreach (var body in clone.GetComponentsInChildren<Rigidbody>(true)) { body.isKinematic = true; }
            var animator = clone.GetComponentInChildren<Animator>(true);
            var view = clone.GetComponentInChildren<PlayerAnimationView>(true);
            if (animator == null || view == null || !animator.isHuman || animator.avatar == null || animator.runtimeAnimatorController == null)
            { throw new InvalidOperationException("Native Idle Avatar/Controller/View 누락"); }
            typeof(PlayerAnimationView).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);
            animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var relay = animator.gameObject.AddComponent<EditModeIKRelay>(); relay.Bind(view, animator);
            animator.Rebind();
            animator.SetFloat("Speed", 0f); animator.SetFloat("VelocityX", 0f); animator.SetFloat("VelocityZ", 0f);
            animator.SetFloat("MotionSpeed", 1f); animator.SetFloat("AnimSpeed", 1f); animator.SetFloat("WalkSprintBlend", 0f);
            animator.SetInteger("Posture", 0); animator.SetBool("Crouch", false);
            animator.SetBool("Grounded", true); animator.SetBool("Jump", false); animator.SetBool("FreeFall", false);
            animator.Play("Locomotion", 0, 0f); animator.Update(0f);
            if (!animator.GetCurrentAnimatorStateInfo(0).IsName("Locomotion")) { throw new InvalidOperationException("Native Locomotion 미평가"); }
            var neck = animator.GetBoneTransform(HumanBodyBones.Neck);
            if (neck == null) { throw new InvalidOperationException("Neck mapping 누락"); }
            return Quaternion.Inverse(animator.transform.rotation) * neck.rotation;
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    /// <summary>[기능]: 승인 프리팹의 동시 변경 및 저장 결과를 SHA256으로 기록합니다.</summary>
    private static string Hash(string path)
    {
        using (var algorithm = System.Security.Cryptography.SHA256.Create())
        { return BitConverter.ToString(algorithm.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant(); }
    }

    /// <summary>[기능]: Json 직렬화 시 Unity Quaternion 순환 프로퍼티를 제외합니다.</summary>
    private static float[] Q(Quaternion value) => new[] { value.x, value.y, value.z, value.w };
}

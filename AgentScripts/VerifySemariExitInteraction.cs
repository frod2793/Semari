using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Semari.Adapters.Level;
using Semari.Presentation.Level;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>[기능]: 실제 Level01/동물 자산을 저장하지 않고 상태별 Editor 미리보기 증거를 만든다. [작성자]: 윤승종</summary>
public static class VerifySemariExitInteraction
{
    private static readonly string Output = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads/Semari_영상_20261114_unity66/exit_interaction");
    /// <summary>[기능]: 잠김·열림·HUD·모델 전후를 렌더하며 원래 열린 씬을 보존한다. [작성자]: 윤승종</summary>
    public static string Capture()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) throw new InvalidOperationException("편집 준비 필요");
        Directory.CreateDirectory(Output);
        Scene original = SceneManager.GetActiveScene();
        const string path = "Assets/_Game/Scenes/Level01.unity";
        if (SceneManager.GetSceneByPath(path).isLoaded) throw new InvalidOperationException("미리보기는 닫힌 Level01만 임시로 연다");
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            var door = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<KeyDoor>(true)).Single();
            var camera = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true)).Single();
            camera.transform.position = new Vector3(1.8f, 3.4f, -3); camera.transform.LookAt(new Vector3(6.3f, 1.1f, 1)); camera.fieldOfView = 55;
            var hud = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LevelHudView>(true)).Single();
            var prompt = new SerializedObject(hud).FindProperty("m_interactionText").objectReferenceValue as TMP_Text;
            var canvas = hud.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = .5f;
            prompt.text = "E 문 열기\nSpace 점프 / 햄스터: 등으로 점프해 탑승   V 시점 전환";
            typeof(KeyDoor).GetMethod("ApplyReplicated", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(door, new object[] { false });
            Save(camera, "01_door_locked_editor_preview.png");
            typeof(KeyDoor).GetMethod("ApplyReplicated", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(door, new object[] { true });
            prompt.text = "상호작용 대상 없음\nSpace 점프 / 햄스터: 등으로 점프해 탑승   V 시점 전환";
            Save(camera, "02_door_open_editor_preview.png");
        }
        finally { EditorSceneManager.CloseScene(scene, true); if (original.IsValid()) SceneManager.SetActiveScene(original); }
        Scene sizes = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        foreach (var root in sizes.GetRootGameObjects()) { root.SetActive(false); }
        try
        {
            SceneManager.SetActiveScene(sizes);
            var camera = new GameObject("SizePreviewCamera").AddComponent<Camera>(); camera.transform.position = new Vector3(0, 1.6f, -6); camera.transform.LookAt(new Vector3(0, .5f, 0)); camera.fieldOfView = 48;
            camera.backgroundColor = new Color(.12f, .14f, .18f); camera.clearFlags = CameraClearFlags.SolidColor;
            var light = new GameObject("PreviewLight").AddComponent<Light>(); light.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(35, -25, 0); light.intensity = 2;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.position = new Vector3(0, -.05f, 0); floor.transform.localScale = new Vector3(8, .1f, 3);
            string[] names = { "Dog", "Cat", "Hamster" }; float[] oldScale = { .37389572f, .52401060f, .48544553f }; float[] oldOffset = { .00335272f, .00230250f, .00130585f };
            for (int i = 0; i < 3; i++) for (int after = 0; after < 2; after++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Animals/Semari_" + names[i] + ".prefab");
                var model = Object.Instantiate(prefab, new Vector3(-2.5f + i * 2 + after * .8f, 0, 0), Quaternion.Euler(0, 180, 0));
                var visual = model.transform.Find(names[i] + "Visual"); if (after == 0) { visual.localScale = Vector3.one * oldScale[i]; visual.localPosition = Vector3.up * oldOffset[i]; }
                var animator = visual.GetComponentInChildren<Animator>(); var clip = animator.runtimeAnimatorController.animationClips.First(c => c.name == (i == 2 ? "Idle_Hamster" : "Idle")); clip.SampleAnimation(animator.gameObject, 0);
                var label = new GameObject(names[i] + "Label").AddComponent<TextMesh>(); label.text = names[i] + (after == 0 ? "\nbefore" : "\nafter"); label.fontSize = 36; label.characterSize = .035f; label.anchor = TextAnchor.MiddleCenter; label.transform.position = model.transform.position + new Vector3(0, -.15f, -.2f);
            }
            Save(camera, "03_character_sizes_editor_preview.png");
        }
        finally { EditorSceneManager.CloseScene(sizes, true); if (original.IsValid()) SceneManager.SetActiveScene(original); }
        return "3 Editor previews saved; no real keyboard/3-peer gameplay validation";
    }
    /// <summary>[기능]: 카메라 결과를 PNG로 저장하고 임시 GPU 리소스를 해제한다. [작성자]: 윤승종</summary>
    private static void Save(Camera camera, string name)
    {
        var target = new RenderTexture(1600, 900, 24); var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        RenderTexture previous = RenderTexture.active; var oldTarget = camera.targetTexture;
        try
        {
            Canvas.ForceUpdateCanvases(); camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); image.Apply(); File.WriteAllBytes(Path.Combine(Output, name), image.EncodeToPNG());
        }
        finally { camera.targetTexture = oldTarget; RenderTexture.active = previous; Object.DestroyImmediate(image); target.Release(); Object.DestroyImmediate(target); }
    }
}

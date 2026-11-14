using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Diagnostics;
using Semari.Adapters.Level;
using Semari.Adapters.Input;
using Semari.Adapters.P2P.Link;
using Semari.Adapters.P2P.Rtc;
using Semari.Adapters.P2P.Rtc.Native;
using Semari.Adapters.P2P.Protocol;
using Semari.Composition;
using Semari.Core.Domain;
using Semari.Core.Ports;
using Semari.Core.UseCases;
using Semari.Presentation.Level;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;
using Debug = UnityEngine.Debug;

/// <summary>[기능]: 승인된 Level01 자산만 생성·검증하고 무관한 열린 씬/자산을 보존한다. [작성자]: 윤승종</summary>
public static class BuildSemariLevel01Scene
{
    /// <summary>[기능]: 기존 Level01의 출구와 HUD만 패치하며 무관한 열린 씬을 보존한다. [작성자]: 윤승종</summary>
    public static string PatchExitInteraction()
    {
        Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling, "편집 준비 필요");
        Scene original = SceneManager.GetActiveScene();
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool opened = !scene.IsValid() || !scene.isLoaded;
        if (opened) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); }
        Require(!scene.isDirty, "기존 Level01 미저장 상태 보존");
        try
        {
            SceneManager.SetActiveScene(scene);
            var door = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<KeyDoor>(true)).Single();
            Require(!scene.GetRootGameObjects().Any(root => root.name == "ExitDoorPivot"), "출구 패치 이미 적용됨");
            var pivot = new GameObject("ExitDoorPivot"); pivot.transform.position = door.transform.position + new Vector3(0, -1.2f, -1);
            var leaf = Cube("ExitDoorLeaf", door.transform.position, new Vector3(.3f, 2.4f, 2));
            Object.DestroyImmediate(leaf.GetComponent<Collider>()); leaf.transform.SetParent(pivot.transform, true);
            var latch = Cube("ExitDoorLock", door.transform.position + new Vector3(-.2f, 0, 0), new Vector3(.12f, .22f, .8f));
            Object.DestroyImmediate(latch.GetComponent<Collider>()); latch.transform.SetParent(leaf.transform, true);
            var marker = Cube("ExitStatusMarker", new Vector3(7.8f, .015f, 1), new Vector3(1.8f, .025f, 1.8f));
            Object.DestroyImmediate(marker.GetComponent<Collider>());
            door.GetComponent<MeshRenderer>().enabled = false;
            door.ConfigureAppearance(new Renderer[] { leaf.GetComponent<Renderer>(), latch.GetComponent<Renderer>(), marker.GetComponent<Renderer>() }, pivot.transform, latch.transform);
            EditorUtility.SetDirty(door);
            var hud = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<LevelHudView>(true)).Single();
            var source = new SerializedObject(hud).FindProperty("m_objectiveText").objectReferenceValue as TMP_Text;
            Require(source != null, "HUD 기준 텍스트 필요");
            TMP_Text prompt = Object.Instantiate(source, hud.transform); prompt.name = "InteractionPrompt";
            var rect = prompt.rectTransform; rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0); rect.pivot = new Vector2(.5f, 0);
            rect.anchoredPosition = new Vector2(0, 206); rect.sizeDelta = new Vector2(1500, 112);
            prompt.fontSize = 24; prompt.enableAutoSizing = false; prompt.alignment = TextAlignmentOptions.Center;
            prompt.color = Color.white; prompt.raycastTarget = false; prompt.text = "상호작용 대상 없음\nSpace 점프 / 햄스터: 등으로 점프해 탑승   V 시점 전환";
            hud.ConfigureInteractionPrompt(prompt); EditorUtility.SetDirty(hud);
            Require(EditorSceneManager.SaveScene(scene), "Level01 저장 실패");
            return "Level01 door leaf/lock/exit colors + pivot + interaction HUD patched";
        }
        finally { if (opened) { EditorSceneManager.CloseScene(scene, true); } if (original.IsValid()) { SceneManager.SetActiveScene(original); } }
    }

    /// <summary>[기능]: 컨텍스트 안내를 상단 목표 영역과 분리해 Canvas 하단에 배치한다. [작성자]: 윤승종</summary>
    public static string FixInteractionPromptPlacement()
    {
        Scene original = SceneManager.GetActiveScene();
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            var hud = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<LevelHudView>(true)).Single();
            var prompt = new SerializedObject(hud).FindProperty("m_interactionText").objectReferenceValue as TMP_Text;
            prompt.transform.SetParent(hud.transform, false);
            var rect = prompt.rectTransform; rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0); rect.pivot = new Vector2(.5f, 0);
            rect.anchoredPosition = new Vector2(0, 206); rect.sizeDelta = new Vector2(1500, 112); prompt.fontSize = 24;
            if (prompt.GetComponent<Shadow>() == null) { var shadow = prompt.gameObject.AddComponent<Shadow>(); shadow.effectColor = Color.black; shadow.effectDistance = new Vector2(2, -2); }
            EditorSceneManager.MarkSceneDirty(scene); Require(EditorSceneManager.SaveScene(scene), "HUD 저장 실패");
            return "HUD prompt positioned above shortcuts";
        }
        finally { EditorSceneManager.CloseScene(scene, true); if (original.IsValid()) SceneManager.SetActiveScene(original); }
    }

    /// <summary>[기능]: idle 자세의 세 모델 bounds와 캡슐을 읽는다. [작성자]: 윤승종</summary>
    public static string MeasureCharacterSizes() { return CharacterSizes(false); }

    /// <summary>[기능]: 사양 높이에 균일 확대하고 발바닥을 캡슐 하단에 맞춘다. [작성자]: 윤승종</summary>
    public static string ResizeCharacterVisuals() { return CharacterSizes(true); }

    /// <summary>[기능]: 메모리 프리팹의 idle mesh를 측정하여 시각 Transform만 저장한다. [작성자]: 윤승종</summary>
    private static string CharacterSizes(bool apply)
    {
        Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling, "편집 준비 필요");
        var rows = new List<object>();
        float[] heights = { 1.10f, .77f, .33f };
        for (int i = 0; i < Names.Length; i++)
        {
            string path = Root + "Prefabs/Animals/Semari_" + Names[i] + ".prefab";
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                Transform visual = root.transform.Find(Names[i] + "Visual"); Require(visual != null, "Visual 누락");
                var animator = visual.GetComponentInChildren<Animator>();
                string idleName = i == 2 ? "Idle_Hamster" : "Idle";
                var clip = animator.runtimeAnimatorController.animationClips.FirstOrDefault(c => c.name == idleName);
                Require(clip != null, "idle clip 누락 " + Names[i]); clip.SampleAnimation(animator.gameObject, 0);
                Bounds before = VisualBounds(visual); Vector3 beforeScale = visual.localScale;
                var capsule = root.GetComponent<CapsuleCollider>(); float radius = capsule.radius, height = capsule.height;
                if (apply)
                {
                    visual.localScale *= heights[i] / before.size.y;
                    Bounds scaled = VisualBounds(visual);
                    visual.localPosition += Vector3.up * (root.transform.position.y - scaled.min.y);
                    Bounds result = VisualBounds(visual);
                    Require(Mathf.Abs(result.size.y - heights[i]) < .002f && Mathf.Abs(result.min.y - root.transform.position.y) < .002f, "높이/접지 불일치");
                    Require(capsule.radius == radius && capsule.height == height, "캡슐 변경 금지");
                    // SampleAnimation이 바꾼 본 자세를 저장하지 않고 깨끗한 프리팹에 Visual 값만 반영한다.
                    GameObject saved = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        Transform savedVisual = saved.transform.Find(Names[i] + "Visual");
                        savedVisual.localScale = visual.localScale; savedVisual.localPosition = visual.localPosition;
                        PrefabUtility.SaveAsPrefabAsset(saved, path);
                    }
                    finally { PrefabUtility.UnloadPrefabContents(saved); }
                }
                Bounds after = VisualBounds(visual);
                rows.Add(new { animal = Names[i], before = new[] { before.size.x, before.size.y, before.size.z }, targetHeight = heights[i], after = new[] { after.size.x, after.size.y, after.size.z }, bottom = after.min.y-root.transform.position.y,
                    scale = visual.localScale.x, offset = visual.localPosition.y, capsuleRadius = radius, capsuleHeight = height, mount = root.GetComponent<AnimalMotor>().MountOffset.y });
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        return Newtonsoft.Json.JsonConvert.SerializeObject(rows, new Newtonsoft.Json.JsonSerializerSettings { ReferenceLoopHandling = Newtonsoft.Json.ReferenceLoopHandling.Ignore });
    }

    /// <summary>[기능]: 실제 idle 스킨 mesh 정점을 bake해 월드 bounds를 구한다. [작성자]: 윤승종</summary>
    private static Bounds VisualBounds(Transform visual)
    {
        Bounds result = default; bool first = true;
        foreach (var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mesh = new Mesh();
            try
            {
                Vector3 visualScale = visual.localScale;
                try { visual.localScale = Vector3.one; skin.BakeMesh(mesh, false); }
                finally { visual.localScale = visualScale; }
                foreach (Vector3 vertex in mesh.vertices)
                {
                    Vector3 point = skin.transform.TransformPoint(vertex);
                    if (first) { result = new Bounds(point, Vector3.zero); first = false; } else { result.Encapsulate(point); }
                }
            }
            finally { Object.DestroyImmediate(mesh); }
        }
        Require(!first && result.size.y > .001f, "시각 bounds 미측정");
        return result;
    }

    private const string Root = "Assets/_Game/";
    private const string ScenePath = Root + "Scenes/Level01.unity";
    private const string NativePath = Root + "Plugins/macOS/libdatachannel.dylib";
    private static readonly string[] Names = { "Dog", "Cat", "Hamster" };

    /// <summary>[기능]: 플랫폼 지원·열린 씬·컴파일 상태를 읽기 전용으로 보고한다. [작성자]: 윤승종</summary>
    public static string Inspect()
    {
        string scenes = string.Join(";", Enumerable.Range(0, SceneManager.sceneCount).Select(i =>
        { var s = SceneManager.GetSceneAt(i); return s.path + ":dirty=" + s.isDirty + ":roots=" + string.Join(",", s.GetRootGameObjects().Select(o => o.name)); }));
        return "WebGL=" + BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL) +
            ";Windows=" + BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64) +
            ";preloaded=" + string.Join(",", PlayerSettings.GetPreloadedAssets().Select(o => o == null ? "null" : o.name + ":" + o.GetType().FullName)) + ";settings=" + (VContainerSettings.Instance == null ? "null" : VContainerSettings.Instance.name) + ";activeTarget=" + EditorUserBuildSettings.activeBuildTarget + ";fixedDelta=" + Time.fixedDeltaTime + ";scenes=" + scenes;
    }

    private const string PluginMemoryKey = "Semari.WebGL.WindowsPluginMemory.v1";
    private static readonly string[] m_WindowsPluginPaths =
    {
        "Packages/com.hecomi.uwindowcapture/Plugins/x86_64/uWindowCapture.dll",
        "Packages/com.hecomi.uwindowcapture/Plugins/x86/uWindowCapture.dll"
    };

    private static PluginImporter[] m_PreparedPluginImporters;

    [Serializable]
    private sealed class PluginMemorySnapshot
    {
        public string Project;
        public string[] Paths;
        public string[] MetaPaths;
        public string[] MetaHashes;
        public long[] MetaSizes;
        public long[] MetaWriteTicks;
        public string OriginAssembly;
        public ulong[] InstanceIds;
        public string[] Serialized;
        public bool[] Dirty;
        public bool[] Excluded;
        public bool[] Compatible;
        public int Collisions;
    }

    /// <summary>[기능]: 정확히 두 Windows DLL만 WebGL에서 일시 제외하고 디스크 불변·실제 충돌 해소를 단언한다. [작성자]: 윤승종</summary>
    public static string PrepareWebGlWindowsPluginsInMemory()
    {
        RequireWebGlPluginIdle();
        Require(string.IsNullOrEmpty(SessionState.GetString(PluginMemoryKey, "")), "기존 임시 Importer snapshot부터 복원 필요");
        var importers = m_WindowsPluginPaths.Select(path => AssetImporter.GetAtPath(path) as PluginImporter).ToArray();
        Require(importers.All(importer => importer != null && importer.GetCompatibleWithAnyPlatform()), "정확 두 Importer의 AnyPlatform 전제 불일치");
        var snapshot = new PluginMemorySnapshot
        {
            Project = Path.GetDirectoryName(Application.dataPath),
            OriginAssembly = typeof(BuildSemariLevel01Scene).Assembly.FullName,
            InstanceIds = importers.Select(importer => importer.GetEntityId().GetRawData()).ToArray(),
            Paths = m_WindowsPluginPaths.ToArray(),
            MetaPaths = m_WindowsPluginPaths.Select(path => Path.Combine(
                UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path).resolvedPath,
                path.Substring("Packages/com.hecomi.uwindowcapture/".Length)) + ".meta").ToArray(),
            Serialized = importers.Select(EditorJsonUtility.ToJson).ToArray(),
            Dirty = importers.Select(EditorUtility.IsDirty).ToArray(),
            Excluded = importers.Select(importer => importer.GetExcludeFromAnyPlatform(BuildTarget.WebGL)).ToArray(),
            Compatible = importers.Select(importer => importer.GetCompatibleWithPlatform(BuildTarget.WebGL)).ToArray(),
            Collisions = WebGlPluginCollisionCount(WebGlPluginExtension(), WebGlPluginDefines())
        };
        snapshot.MetaHashes = snapshot.MetaPaths.Select(PluginMetaHash).ToArray();
        snapshot.MetaSizes = snapshot.MetaPaths.Select(path => new FileInfo(path).Length).ToArray();
        snapshot.MetaWriteTicks = snapshot.MetaPaths.Select(path => File.GetLastWriteTimeUtc(path).Ticks).ToArray();
        Require(snapshot.Collisions > 0, "원래 충돌 미재현: 임시 제외를 복구 근거로 사용 금지");
        Require(snapshot.Dirty.All(dirty => !dirty), "기존 dirty Importer 보존: 설정 변경 중단");
        m_PreparedPluginImporters = importers;
        SessionState.SetString(PluginMemoryKey, JsonUtility.ToJson(snapshot));
        try
        {
            foreach (var importer in importers)
            {
                importer.SetExcludeFromAnyPlatform(BuildTarget.WebGL, true);
                EditorUtility.ClearDirty(importer);
                Require(!EditorUtility.IsDirty(importer), "자기 임시 Importer dirty 해제 실패");
            }
            return VerifyWebGlWindowsPluginsInMemory();
        }
        catch (Exception failure)
        {
            try { RestoreWebGlWindowsPluginsInMemory(); }
            catch (Exception restoreFailure) { throw new AggregateException("임시 Importer 준비 실패 및 복원 실패: SessionState 보존, 추가 빌드 금지", failure, restoreFailure); }
            throw;
        }
    }

    /// <summary>[기능]: 임시 제외의 실제 Importer 목록·충돌·dirty·원본 메타 해시를 다시 읽어 빌드 전후 증거로 반환한다. [작성자]: 윤승종</summary>
    public static string VerifyWebGlWindowsPluginsInMemory()
    {
        RequireWebGlPluginIdle();
        var snapshot = ReadPluginMemorySnapshot();
        VerifyPluginMetaUnchanged(snapshot);
        var importers = snapshot.Paths.Select(path => AssetImporter.GetAtPath(path) as PluginImporter).ToArray();
        var origin = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(assembly => assembly.FullName == snapshot.OriginAssembly);
        Require(origin != null, "준비 어셈블리 유실: domain reload로 후보 무효, Restore는 별도 허용");
        var field = origin.GetType(typeof(BuildSemariLevel01Scene).FullName, true).GetField("m_PreparedPluginImporters",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        var held = field == null ? null : field.GetValue(null) as PluginImporter[];
        Require(held != null && held.Length == snapshot.InstanceIds.Length && Enumerable.Range(0, held.Length).All(i =>
            held[i] != null && held[i].GetEntityId().GetRawData() == snapshot.InstanceIds[i] && importers[i] != null &&
            importers[i].GetEntityId().GetRawData() == snapshot.InstanceIds[i]), "준비 Importer 강한 참조/native instance 유실: 후보 무효");
        Require(importers.All(importer => importer.GetCompatibleWithAnyPlatform() &&
            importer.GetExcludeFromAnyPlatform(BuildTarget.WebGL) && !EditorUtility.IsDirty(importer)), "임시 WebGL 제외 또는 clean 상태 유실");
        var all = PluginImporter.GetAllImporters();
        Require(snapshot.InstanceIds.All(id => all.Any(importer => importer.GetEntityId().GetRawData() == id)), "전체 Importer 목록에서 원 native instance 유실");
        var active = PluginImporter.GetImporters(BuildTarget.WebGL);
        Require(!active.Any(importer => snapshot.Paths.Contains(importer.assetPath)), "실 WebGL Importer 목록에 Windows DLL 잔존");
        int collisions = WebGlPluginCollisionCount(WebGlPluginExtension(), WebGlPluginDefines());
        Require(collisions == 0, "실 WebGL 목적지 충돌 잔존");
        var extension = WebGlPluginExtension();
        var check = extension.GetType().GetMethod("CheckFileCollisions", System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.Public, null, new[] { typeof(string), typeof(string[]) }, null);
        Require(check != null && !(bool)check.Invoke(extension, new object[] { "WebGL", WebGlPluginDefines() }), "실 CheckFileCollisions 실패");
        return "memoryOnly=true;paths=" + string.Join(",", snapshot.Paths) +
            ";originAssembly=" + snapshot.OriginAssembly + ";instanceIds=" + string.Join(",", snapshot.InstanceIds) +
            ";originAssemblyAndNativeInstancesPreserved=true" +
            ";metaPaths=" + string.Join(",", snapshot.MetaPaths) + ";metaHashes=" + string.Join(",", snapshot.MetaHashes) +
            ";metaSizes=" + string.Join(",", snapshot.MetaSizes) + ";metaWriteTicks=" + string.Join(",", snapshot.MetaWriteTicks) +
            ";excludedBefore=" + string.Join(",", snapshot.Excluded) + ";excludedTemporary=True,True" +
            ";dirtyBefore=" + string.Join(",", snapshot.Dirty) + ";dirtyTemporary=" + string.Join(",", importers.Select(EditorUtility.IsDirty)) +
            ";collisionBefore=" + snapshot.Collisions + ";collisionAfter=" + collisions + ";exactWindowsImportersRemaining=0;actualCheckFileCollisions=false;metaUnchanged=true";
    }

    /// <summary>[기능]: SessionState의 원래 공식 Importer 값을 복원하고 전체 직렬화·dirty·meta 불변을 확인한다. [작성자]: 윤승종</summary>
    public static string RestoreWebGlWindowsPluginsInMemory()
    {
        RequireWebGlPluginIdle();
        var snapshot = ReadPluginMemorySnapshot();
        var importers = snapshot.Paths.Select(path => AssetImporter.GetAtPath(path) as PluginImporter).ToArray();
        Require(importers.All(importer => importer != null), "복원할 Importer 누락: SessionState 보존");
        ulong[] restoreInstanceIds = importers.Select(importer => importer.GetEntityId().GetRawData()).ToArray();
        string[] currentSerialized = importers.Select(EditorJsonUtility.ToJson).ToArray();
        for (int i = 0; i < importers.Length; i++)
        {
            // 실제 두 원본의 Any.settings와 자기 Exclude WebGL 추가만 허용하고 다른 변경은 덮지 않는다.
            string prefix = "\"first\":\"Any\",\"second\":{\"enabled\":true,\"settings\":[";
            string settings = i == 0 ? "" : "{\"first\":\"Exclude Editor\",\"second\":\"1\"}";
            string originalAny = prefix + settings + "]";
            string original = snapshot.Serialized[i];
            int anyIndex = original.IndexOf(originalAny, StringComparison.Ordinal);
            Require(anyIndex >= 0 && anyIndex == original.LastIndexOf(originalAny, StringComparison.Ordinal), "복원 snapshot의 실제 Any.settings 전제 불일치");
            string ownEntry = prefix + settings + (settings.Length == 0 ? "" : ",") + "{\"first\":\"Exclude WebGL\",\"second\":\"";
            string excludedFalse = original.Replace(originalAny, ownEntry + "0\"}]");
            string excludedTrue = original.Replace(originalAny, ownEntry + "1\"}]");
            Require(currentSerialized[i] == original || currentSerialized[i] == excludedFalse || currentSerialized[i] == excludedTrue,
                "자기 Exclude WebGL 외 직렬화 변경 감지: 덮어쓰기 금지, snapshot·현재 상태 보존");
        }
        for (int i = 0; i < importers.Length; i++)
        {
            // false setter는 없던 Exclude WebGL 항목을 남기므로 원래 전체 JSON으로 자기 변경을 복원한다.
            try
            {
                importers[i].SetExcludeFromAnyPlatform(BuildTarget.WebGL, snapshot.Excluded[i]);
                EditorJsonUtility.FromJsonOverwrite(snapshot.Serialized[i], importers[i]);
            }
            finally { if (!snapshot.Dirty[i]) { EditorUtility.ClearDirty(importers[i]); } }
        }
        Require(importers.Select(importer => importer.GetEntityId().GetRawData()).SequenceEqual(restoreInstanceIds), "JSON 복원 중 native Importer 교체 감지");
        Require(importers.Select(EditorJsonUtility.ToJson).SequenceEqual(snapshot.Serialized), "Importer 전체 직렬화 복원 불일치: 저장 금지, SessionState 보존");
        VerifyPluginMetaUnchanged(snapshot);
        for (int i = 0; i < importers.Length; i++)
        {
            Require(importers[i].GetCompatibleWithAnyPlatform() && importers[i].GetExcludeFromAnyPlatform(BuildTarget.WebGL) == snapshot.Excluded[i] &&
                importers[i].GetCompatibleWithPlatform(BuildTarget.WebGL) == snapshot.Compatible[i], "원래 공식 Importer 판정 복원 실패");
        }
        Require(importers.Select(EditorUtility.IsDirty).SequenceEqual(snapshot.Dirty), "원래 Importer dirty 복원 실패");
        int collisions = WebGlPluginCollisionCount(WebGlPluginExtension(), WebGlPluginDefines());
        Require(collisions == snapshot.Collisions, "원래 충돌 판정 복원 실패");
        var origin = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(assembly => assembly.FullName == snapshot.OriginAssembly);
        if (origin != null)
        {
            var field = origin.GetType(typeof(BuildSemariLevel01Scene).FullName, true).GetField("m_PreparedPluginImporters",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            if (field != null) { field.SetValue(null, null); }
        }
        SessionState.EraseString(PluginMemoryKey);
        return "restored=true;serializedExact=true;dirtyRestored=true;metaUnchanged=true;metaSizeAndMtimeUnchanged=true;collisionRestored=" + collisions +
            ";originalInstanceIds=" + string.Join(",", snapshot.InstanceIds) + ";restoreInstanceIds=" + string.Join(",", restoreInstanceIds) + ";restoreNativeInstancesPreserved=true";
    }

    /// <summary>[기능]: 새 임시 어셈블리에서도 같은 프로젝트·정확 두 경로의 원본 snapshot만 복원하도록 확인한다. [작성자]: 윤승종</summary>
    private static PluginMemorySnapshot ReadPluginMemorySnapshot()
    {
        string json = SessionState.GetString(PluginMemoryKey, "");
        Require(!string.IsNullOrEmpty(json), "복원할 임시 Importer snapshot 없음");
        var snapshot = JsonUtility.FromJson<PluginMemorySnapshot>(json);
        Require(snapshot != null && snapshot.Project == Path.GetDirectoryName(Application.dataPath) &&
            snapshot.Paths.SequenceEqual(m_WindowsPluginPaths), "Importer snapshot 프로젝트·경로 불일치");
        return snapshot;
    }

    /// <summary>[기능]: 저장·타깃전환·Play·빌드와 겹치지 않는 WebGL 관측 경계를 확인한다. [작성자]: 윤승종</summary>
    private static void RequireWebGlPluginIdle()
    {
        Require(EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL && !EditorApplication.isPlayingOrWillChangePlaymode &&
            !EditorApplication.isCompiling && !BuildPipeline.isBuildingPlayer, "WebGL stopped·compile/build idle 필요");
    }

    /// <summary>[기능]: 실제 저장된 패키지 메타의 바이트 SHA256을 읽고 파일에 쓰지 않는다. [작성자]: 윤승종</summary>
    private static string PluginMetaHash(string path)
    {
        using (var sha = System.Security.Cryptography.SHA256.Create())
        {
            return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
        }
    }

    /// <summary>[기능]: 설치된 PluginsHelper의 WebGL 확장 조회와 기본 충돌 검사기 생성 경로를 그대로 따른다. [작성자]: 윤승종</summary>
    private static object WebGlPluginExtension()
    {
        var assembly = typeof(PluginImporter).Assembly;
        var type = assembly.GetType("UnityEditor.Modules.ModuleManager", true);
        var method = type.GetMethod("GetPluginImporterExtension", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Public, null, new[] { typeof(BuildTarget) }, null);
        Require(method != null, "WebGL 플러그인 확장 API 누락");
        object extension = method.Invoke(null, new object[] { BuildTarget.WebGL });
        // UnityEditorInternal.PluginsHelper.CheckFileCollisions의 비 Standalone null 폴백과 같다.
        if (extension == null)
        {
            var fallback = assembly.GetType("UnityEditor.Modules.DefaultPluginImporterExtension", true);
            extension = Activator.CreateInstance(fallback, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic, null, new object[] { null }, null);
        }
        Require(extension != null, "WebGL 기본 충돌 검사기 생성 실패");
        return extension;
    }

    /// <summary>[기능]: 준비 전·빌드 직전·복원 후 같은 메타의 바이트·크기·수정 시각 불변을 확인한다. [작성자]: 윤승종</summary>
    private static void VerifyPluginMetaUnchanged(PluginMemorySnapshot snapshot)
    {
        Require(snapshot.MetaPaths.Select(PluginMetaHash).SequenceEqual(snapshot.MetaHashes) &&
            snapshot.MetaPaths.Select(path => new FileInfo(path).Length).SequenceEqual(snapshot.MetaSizes) &&
            snapshot.MetaPaths.Select(path => File.GetLastWriteTimeUtc(path).Ticks).SequenceEqual(snapshot.MetaWriteTicks),
            "원본 meta SHA·size·mtime 변경 감지: 추가 빌드 금지, 원문 보존 후 보고");
    }

    /// <summary>[기능]: 실제 WebGL Composition 어셈블리의 define 목록을 충돌 검사에 전달한다. [작성자]: 윤승종</summary>
    private static string[] WebGlPluginDefines()
    {
        string[] defines = UnityEditor.Compilation.CompilationPipeline.GetDefinesFromAssemblyName("Semari.Composition");
        Require(defines != null && defines.Contains("UNITY_WEBGL"), "실 WebGL assembly define 확인 불가");
        return defines;
    }

    /// <summary>[기능]: 설치된 Unity의 실제 호환 플러그인 그룹과 충돌 판정식으로 충돌 목적지 수를 읽는다. [작성자]: 윤승종</summary>
    private static int WebGlPluginCollisionCount(object extension, string[] defines)
    {
        var type = typeof(PluginImporter).Assembly.GetType("UnityEditor.Modules.DefaultPluginImporterExtension", true);
        var method = type.GetMethod("GetCompatiblePlugins", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Require(method != null && type.IsInstanceOfType(extension), "현재 Unity 호환 플러그인 조회 API 불일치");
        var groups = method.Invoke(extension, new object[] { "WebGL", defines }) as Dictionary<string, List<PluginImporter>>;
        Require(groups != null, "현재 Unity 호환 플러그인 그룹 타입 불일치");
        return groups.Values.Count(plugins => plugins.Count > 1 && plugins.Count(importer => !importer.GetIsOverridable()) != 1);
    }

    /// <summary>[기능]: 정식 PluginImporter로 macOS Editor/Standalone만 활성화한다. [작성자]: 윤승종</summary>
    public static string ConfigureNativePlugin()
    {
        var importer = AssetImporter.GetAtPath(NativePath) as PluginImporter;
        Require(importer != null, "Native PluginImporter 누락");
        importer.SetCompatibleWithAnyPlatform(false);
        foreach (BuildTarget target in Enum.GetValues(typeof(BuildTarget)))
        {
            if ((int)target > 0 && target != BuildTarget.StandaloneOSX)
            { try { importer.SetCompatibleWithPlatform(target, false); } catch (ArgumentException) { } }
        }
        importer.SetCompatibleWithEditor(true);
        importer.SetEditorData("OS", "OSX"); importer.SetEditorData("CPU", "AnyCPU");
        importer.SetCompatibleWithPlatform(BuildTarget.StandaloneOSX, true);
        importer.SetPlatformData(BuildTarget.StandaloneOSX, "CPU", "AnyCPU");
        importer.SaveAndReimport();
        return "Editor=" + importer.GetCompatibleWithEditor() + ";OS=" + importer.GetEditorData("OS") +
            ";CPU=" + importer.GetEditorData("CPU") + ";OSX=" + importer.GetCompatibleWithPlatform(BuildTarget.StandaloneOSX) +
            ";Windows=" + importer.GetCompatibleWithPlatform(BuildTarget.StandaloneWindows64) + ";Any=" + importer.GetCompatibleWithAnyPlatform();
    }

    #region 사양서 v0.1 단계 1 수치 (Phase 1 Spec Values)
    // 순서: 강아지 / 고양이 / 햄스터. 근거: Semari-인게임-사양서.pdf v0.1 2~4쪽.
    private static readonly float[] Phase1Speed = { 3.6f, 4.4f, 5.4f };
    private static readonly float[] Phase1Accel = { 15f, 19f, 25f };
    private static readonly float[] Phase1Decel = { 20f, 24f, 30f };
    private static readonly float[] Phase1Air = { 6f, 8f, 10f };
    private static readonly float[] Phase1Step = { .20f, .23f, .12f };
    private static readonly float[] Phase1Jump = { .52f, 1.35f, .65f };
    private static readonly float[] Phase1Radius = { .40f, .245f, .115f };
    private static readonly float[] Phase1Height = { 1.05f, .735f, .315f };
    private static readonly Vector3[] Phase1Mount = { new Vector3(0, 1.05f, 0), new Vector3(0, .735f, -.05f), new Vector3(0, .315f, 0) };
    private const float Phase1Gravity = AnimalMotion.Gravity;
    private const float Phase1BoxTop = .85f;
    private const float Phase1LedgeTop = 1.65f;
    private static readonly Vector3 Phase1KeyPosition = new Vector3(0, 1.8f, 12.7f);
    // 햄스터 통로: 폭 0.40(x ±0.20) × 높이 0.50(1.65~2.15), 바깥 외곽은 기존 x ±3.0·z 10.2~14.0 유지.
    private static readonly (string Name, Vector3 Position, Vector3 Size)[] Phase1Ledge =
    {
        ("HighLedge", new Vector3(0, .825f, 11), new Vector3(6, 1.65f, 6)),
        ("TunnelLeft", new Vector3(-1.6f, 2.65f, 12.1f), new Vector3(2.8f, 2, 3.8f)),
        ("TunnelRight", new Vector3(1.6f, 2.65f, 12.1f), new Vector3(2.8f, 2, 3.8f)),
        ("TunnelRoof", new Vector3(0, 2.9f, 12.1f), new Vector3(.4f, 1.5f, 3.8f)),
        ("TunnelEnd", new Vector3(0, 1.9f, 13.6f), new Vector3(.4f, .5f, .8f)),
    };
    #endregion

    /// <summary>[기능]: 사양서 v0.1 단계 1 — 기존 동물 프로필 3개 수치, 프리팹 충돌 캡슐, 전역 중력 18을 Editor 직렬화로 갱신한다. [작성자]: 윤승종</summary>
    public static string ApplyPhase1Numbers()
    {
        Require(!EditorApplication.isPlaying, "PlayMode 아님 필요");
        var result = new List<string>();
        for (int i = 0; i < 3; i++)
        {
            var p = AssetDatabase.LoadAssetAtPath<AnimalProfile>(Root + "Data/Animals/" + Names[i] + "Profile.asset");
            Require(p != null && p.Animal == (Animal)(i + 1), "기존 동물 프로필 " + Names[i]);
            p.Configure(p.Animal, Phase1Speed[i], Phase1Accel[i], Phase1Decel[i], Phase1Air[i], Phase1Step[i], Phase1Jump[i], p.Mass, Phase1Radius[i], Phase1Height[i], Phase1Mount[i]);
            Require(p.IsValid, "동물 프로필 유효성 " + Names[i]); EditorUtility.SetDirty(p);
            result.Add(Names[i] + ":v=" + p.MoveSpeed + ",h=" + p.JumpHeight + ",d=" + (p.CapsuleRadius * 2) + ",H=" + p.CapsuleHeight);
            string prefabPath = Root + "Prefabs/Animals/Semari_" + Names[i] + ".prefab";
            var prefab = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                // 표시 모델 스케일은 단계 1 범위 밖이다. 런타임 Initialize가 프로필로 덮어쓰는 충돌 캡슐만 맞춘다.
                var capsule = prefab.GetComponent<CapsuleCollider>(); Require(capsule != null, "프리팹 캡슐 " + Names[i]);
                capsule.radius = Phase1Radius[i]; capsule.height = Phase1Height[i]; capsule.center = Vector3.up * (Phase1Height[i] * .5f);
                PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }
        var dynamics = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset")[0]);
        var gravity = dynamics.FindProperty("m_Gravity"); Require(gravity != null, "DynamicsManager m_Gravity");
        gravity.vector3Value = new Vector3(0, -Phase1Gravity, 0); dynamics.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        Require(Mathf.Approximately(Physics.gravity.y, -Phase1Gravity), "전역 중력 반영");
        return "phase1 numbers: " + string.Join(";", result) + ";gravity=" + Physics.gravity.y;
    }

    private const string DeviceTestScenePath = Root + "Scenes/DeviceTest_Phase5.unity";

    /// <summary>[기능]: 사양서 v0.1 단계 5 — 일반 발판·무거운 발판·유리 바닥 각 1개의 장치 시험 블록아웃 씬을 새로 만든다. 04·05번 레벨 설계서 수령 전 시험용(적용 기본값 Q12). [작성자]: 윤승종</summary>
    public static string BuildDeviceTestScene()
    {
        Require(!EditorApplication.isPlaying, "PlayMode 아님 필요");
        Require(!File.Exists(DeviceTestScenePath), "기존 장치 시험 씬 덮어쓰기 금지");
        for (int i = 0; i < SceneManager.sceneCount; i++) { Require(!SceneManager.GetSceneAt(i).isDirty, "저장되지 않은 열린 씬 보존"); }
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            Cube("Floor", new Vector3(0, -.25f, 0), new Vector3(20, .5f, 12));
            var normal = DevicePlate("NormalPlate", new Vector3(-6, 0, 0), PressureRules.NormalPlateThreshold);
            var heavy = DevicePlate("HeavyPlate", new Vector3(0, 0, 0), PressureRules.HeavyPlateThreshold);
            Cube("GlassPitFloor", new Vector3(6, -3.25f, 0), new Vector3(3, .5f, 3));
            var glassGo = Cube("GlassFloor", new Vector3(6, -.05f, 0), new Vector3(2.5f, .1f, 2.5f));
            var glassSensor = DeviceSensor("GlassFloorSensor", glassGo.transform.position, new Vector3(1.25f, .6f, 1.25f));
            var glass = glassGo.AddComponent<GlassFloor>(); glass.Configure(glassSensor, new Collider[] { glassGo.GetComponent<Collider>() }, glassGo.GetComponent<MeshRenderer>().gameObject);
            new GameObject("Directional Light").AddComponent<Light>().type = LightType.Directional;
            Require(normal.IsConfigured && heavy.IsConfigured && glass.IsConfigured, "장치 3종 설정");
            Require(EditorSceneManager.SaveScene(scene, DeviceTestScenePath), "장치 시험 씬 저장");
            return "device test scene: normalPlate=2.5 heavyPlate=5.5 glass=5.5/0.15s path=" + DeviceTestScenePath;
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    /// <summary>[기능]: 발판 상판·센서와 발판이 작동하면 열리는 차단 게이트 한 쌍을 만든다. [작성자]: 윤승종</summary>
    private static PressurePlate DevicePlate(string name, Vector3 position, float threshold)
    {
        var top = Cube(name, position + Vector3.up * .025f, new Vector3(1.5f, .05f, 1.5f));
        var sensor = DeviceSensor(name + "Sensor", position, new Vector3(.75f, .6f, .75f));
        var gate = Cube(name + "Gate", position + new Vector3(0, 1, 3), new Vector3(2, 2, .3f));
        var plate = top.AddComponent<PressurePlate>(); plate.Configure(sensor, threshold, new Collider[] { gate.GetComponent<Collider>() }, gate);
        return plate;
    }

    /// <summary>[기능]: 사양서 v0.1 단계 6 — 기존 장치 시험 씬에 트램폴린·시소(핀 발판 포함)·선풍기를 한 번만 추가하고 그 씬만 저장한다. [작성자]: 윤승종</summary>
    public static string AddPhase6DevicesToTestScene()
    {
        Require(!EditorApplication.isPlaying, "PlayMode 아님 필요");
        Require(File.Exists(DeviceTestScenePath), "단계 5 장치 시험 씬 필요");
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene open = SceneManager.GetSceneAt(i);
            Require(!open.isDirty && !(open.path == DeviceTestScenePath && open.isLoaded), "열린 씬 보존");
        }
        Scene scene = EditorSceneManager.OpenScene(DeviceTestScenePath, OpenSceneMode.Additive);
        try
        {
            Require(!scene.GetRootGameObjects().Any(r => r.GetComponentInChildren<Trampoline>(true) != null), "단계 6 장치 중복 추가 금지");
            SceneManager.SetActiveScene(scene);
            Cube("TrampolinePad", new Vector3(-7, .05f, -4), new Vector3(2, .1f, 2));
            var trampolineGo = new GameObject("Trampoline"); trampolineGo.transform.position = new Vector3(-7, 0, -4);
            var trampoline = trampolineGo.AddComponent<Trampoline>(); trampoline.Configure(new Vector3(0, .4f, 0), new Vector3(1, .35f, 1));
            var pin = DevicePlate("SeesawPin", new Vector3(3.5f, 0, -4), PressureRules.NormalPlateThreshold);
            Cube("SeesawBeam", new Vector3(0, .25f, -4), new Vector3(4, .15f, .6f));
            var oppositeSensor = DeviceSensor("SeesawOppositeSensor", new Vector3(1.6f, 0, -4), new Vector3(.5f, .6f, .5f));
            var seesawGo = new GameObject("Seesaw"); seesawGo.transform.position = new Vector3(0, 0, -4);
            var seesaw = seesawGo.AddComponent<Seesaw>(); seesaw.Configure(pin, oppositeSensor, new Vector3(-1.6f, .55f, 0), new Vector3(.35f, .35f, .35f));
            var fanVisual = Cube("FanVisual", new Vector3(4.2f, .5f, -5), new Vector3(.3f, 1, 1));
            var windGo = new GameObject("WindTunnel"); windGo.transform.SetPositionAndRotation(new Vector3(4.5f, .3f, -5), Quaternion.Euler(0, 90, 0));
            var wind = windGo.AddComponent<WindTunnel>(); wind.Configure(new Vector3(0, .5f, 2), new Vector3(1, .5f, 2));
            Require(trampoline.IsConfigured && seesaw.IsConfigured && wind.IsConfigured && fanVisual != null, "단계 6 장치 3종 설정");
            EditorSceneManager.MarkSceneDirty(scene);
            Require(EditorSceneManager.SaveScene(scene, DeviceTestScenePath), "장치 시험 씬 저장");
            return "device test scene phase6: trampoline=0.30s seesaw=pin+seat+5.5MU→2.30m wind=6.20/0.80";
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    /// <summary>[기능]: 사양서 v0.1 단계 7 — 기존 장치 시험 씬에 관찰대·표식 2개(10 m 판독 가능 / 14 m 불가)·안내판을 한 번만 추가하고 그 씬만 저장한다. 윤곽은 기본 머티리얼 렌더러의 enabled 토글만 쓴다. [작성자]: 윤승종</summary>
    public static string AddPhase7DevicesToTestScene()
    {
        Require(!EditorApplication.isPlaying, "PlayMode 아님 필요");
        Require(File.Exists(DeviceTestScenePath), "장치 시험 씬 필요");
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene open = SceneManager.GetSceneAt(i);
            Require(!open.isDirty && !(open.path == DeviceTestScenePath && open.isLoaded), "열린 씬 보존");
        }
        Scene scene = EditorSceneManager.OpenScene(DeviceTestScenePath, OpenSceneMode.Additive);
        try
        {
            Require(!scene.GetRootGameObjects().Any(r => r.GetComponentInChildren<NightLookout>(true) != null), "단계 7 장치 중복 추가 금지");
            SceneManager.SetActiveScene(scene);
            Cube("LookoutPlatform", new Vector3(-8, .5f, 4.5f), new Vector3(2, 1, 2));
            var lookoutGo = new GameObject("NightLookout"); lookoutGo.transform.position = new Vector3(-8, 0, 4.5f);
            var lookout = lookoutGo.AddComponent<NightLookout>(); lookout.Configure(new Vector3(0, 1.4f, 0), new Vector3(1, .4f, 1));
            NightMark Mark(string name, Vector3 position)
            {
                var root = new GameObject(name); root.transform.position = position;
                var outline = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(outline.GetComponent<Collider>());
                outline.name = name + "Outline"; outline.transform.SetParent(root.transform, false); outline.transform.localScale = new Vector3(.6f, .6f, .05f);
                var renderer = outline.GetComponent<MeshRenderer>(); renderer.enabled = false;
                var mark = root.AddComponent<NightMark>(); mark.Configure(lookout, renderer); return mark;
            }
            var near = Mark("NightMarkNear", new Vector3(2, 1, 4.5f));
            var far = Mark("NightMarkFar", new Vector3(6, 1, 4.5f));
            var board = Cube("SignBoard", new Vector3(-4, 1, 5.5f), new Vector3(1.2f, 1.2f, .1f));
            var shapes = new GameObject[NightVisionRules.SignShapeCount];
            PrimitiveType[] kinds = { PrimitiveType.Sphere, PrimitiveType.Cylinder, PrimitiveType.Cube };
            for (int i = 0; i < shapes.Length; i++)
            {
                shapes[i] = GameObject.CreatePrimitive(kinds[i]); Object.DestroyImmediate(shapes[i].GetComponent<Collider>());
                shapes[i].name = "SignShape" + (i + 1); shapes[i].transform.position = new Vector3(-4, 1, 5.4f); shapes[i].transform.localScale = Vector3.one * .5f; shapes[i].SetActive(false);
            }
            var signPoint = new GameObject("SignInteraction"); signPoint.transform.position = new Vector3(-4, .4f, 4.8f);
            var sign = board.AddComponent<SignBoard>(); sign.Configure(shapes, signPoint.transform);
            Require(near.IsConfigured && far.IsConfigured && sign.IsConfigured, "단계 7 장치 설정");
            EditorSceneManager.MarkSceneDirty(scene);
            Require(EditorSceneManager.SaveScene(scene, DeviceTestScenePath), "장치 시험 씬 저장");
            return "device test scene phase7: lookout + marks(10m readable, 14m not) + signBoard(3 shapes)";
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    /// <summary>[기능]: 스케일 없는 오브젝트에 상판 위 측정 영역(높이 1.2 m) 센서를 만든다. OverlapBox 반경은 Transform 스케일을 받지 않는다. [작성자]: 윤승종</summary>
    private static LoadSensor DeviceSensor(string name, Vector3 position, Vector3 halfExtents)
    {
        var go = new GameObject(name); go.transform.position = position;
        var sensor = go.AddComponent<LoadSensor>(); sensor.Configure(new Vector3(0, halfExtents.y, 0), halfExtents);
        return sensor;
    }

    /// <summary>[기능]: 장치 시험 씬에서 실제 프리팹을 올려 발판 임계값·유리 파손을 기본 물리로 확인한다. 요청 시에만 실행하는 검증 진입점이다. [작성자]: 윤승종</summary>
    public static string DeviceSmoke()
    {
        Require(!EditorApplication.isPlaying && SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == DeviceTestScenePath && !SceneManager.GetActiveScene().isDirty, "저장된 장치 시험 씬 단독 필요");
        var scene = SceneManager.GetActiveScene();
        var plates = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PressurePlate>(true)).OrderBy(p => p.transform.position.x).ToArray();
        var glass = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GlassFloor>(true)).Single();
        var original = Physics.simulationMode; var created = new List<GameObject>();
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            foreach (var p in plates) { Internal(p, "SetAuthority", true); }
            Internal(glass, "SetAuthority", true);
            var motors = new AnimalMotor[3];
            for (int i = 0; i < 3; i++)
            {
                var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Animals/Semari_" + Names[i] + ".prefab")); created.Add(go);
                var m = go.GetComponent<AnimalMotor>(); motors[i] = m; Require(m.Entity.Initialize((ushort)(100 + i), true) && m.Initialize(i + 1, i, (Animal)(i + 1)), "실제 prefab 초기화"); Internal(m, "SetPlaying", true); m.Entity.SetSimulation(true);
                m.Entity.Body.position = new Vector3(-9 + i * 1.5f, .05f, -4);
            }
            void Settle() { Physics.SyncTransforms(); for (int s = 0; s < 15; s++) { for (int i = 0; i < 3; i++) { motors[i].Apply(ProcessedInputStep.Zero); } Physics.Simulate(.02f); foreach (var p in plates) { Internal(p, "HostTick"); } } }
            motors[1].Entity.Body.position = plates[0].transform.position + Vector3.up * .1f; Settle();
            bool catNormal = plates[0].IsActive;
            motors[1].Entity.Body.position = plates[1].transform.position + Vector3.up * .1f; Settle();
            bool catHeavy = plates[1].IsActive;
            motors[0].Entity.Body.position = plates[1].transform.position + new Vector3(.3f, .1f, 0); motors[1].Entity.Body.position = new Vector3(-9, .05f, 4); Settle();
            bool dogHeavy = plates[1].IsActive;
            Require(catNormal && !catHeavy && dogHeavy, "발판 임계값 normal(cat)=" + catNormal + " heavy(cat)=" + catHeavy + " heavy(dog)=" + dogHeavy);
            motors[0].Entity.Body.position = glass.transform.position + Vector3.up * .1f; Physics.SyncTransforms();
            for (int s = 0; s < 30 && !glass.IsBroken; s++) { for (int i = 0; i < 3; i++) { motors[i].Apply(ProcessedInputStep.Zero); } Physics.Simulate(.02f); Internal(glass, "HostTick", .02f); }
            Require(glass.IsBroken, "강아지 6.0 MU 유리 파손");
            return "device smoke: normal(cat)=1 heavy(cat)=0 heavy(dog)=1 glass(dog)=broken";
        }
        finally { foreach (var go in created) { if (go != null) { Object.DestroyImmediate(go); } } Physics.simulationMode = original; }
    }

    /// <summary>[기능]: 사양서 v0.1 단계 4 — 기존 Level01 열쇠에 kinematic Rigidbody + NetEntity(id 2)를 달고 LevelNetSync 씬 엔티티 배열에 추가한다. [작성자]: 윤승종</summary>
    public static string PatchLevel01Phase4KeyEntity()
    {
        Require(!EditorApplication.isPlaying, "PlayMode 아님 필요");
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene open = SceneManager.GetSceneAt(i);
            Require(!open.isDirty && !(open.path == ScenePath && open.isLoaded), "열린 씬 보존");
        }
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            var key = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<KeyItem>(true)).Single();
            var sync = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<LevelNetSync>(true)).Single();
            var body = key.GetComponent<Rigidbody>(); if (body == null) { body = key.gameObject.AddComponent<Rigidbody>(); }
            body.isKinematic = true;
            var entity = key.GetComponent<NetEntity>(); if (entity == null) { entity = key.gameObject.AddComponent<NetEntity>(); }
            entity.Configure(2, body);
            var fields = new SerializedObject(sync); var list = fields.FindProperty("m_sceneEntities");
            bool listed = false;
            for (int i = 0; i < list.arraySize; i++) { if (list.GetArrayElementAtIndex(i).objectReferenceValue == entity) { listed = true; } }
            if (!listed) { list.arraySize++; list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = entity; fields.ApplyModifiedPropertiesWithoutUndo(); }
            Require(list.arraySize == 2, "씬 엔티티 2개(상자·열쇠)");
            EditorSceneManager.MarkSceneDirty(scene);
            Require(EditorSceneManager.SaveScene(scene, ScenePath), "Level01 저장");
            return "Level01 phase4: keyEntity id=2 kinematic sceneEntities=" + list.arraySize;
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    /// <summary>[기능]: 사양서 v0.1 단계 2 — 운반 동물(강아지·고양이) 프리팹에 RiderMount가 없으면 추가하고 운반자를 연결한다. [작성자]: 윤승종</summary>
    public static string ApplyPhase2CarrierMounts()
    {
        Require(!EditorApplication.isPlaying, "PlayMode 아님 필요");
        var result = new List<string>();
        for (int i = 0; i < 2; i++)
        {
            string prefabPath = Root + "Prefabs/Animals/Semari_" + Names[i] + ".prefab";
            var prefab = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var motor = prefab.GetComponent<AnimalMotor>(); Require(motor != null && motor.Animal == (Animal)(i + 1), "운반 동물 프리팹 " + Names[i]);
                var mount = prefab.GetComponent<RiderMount>(); bool added = mount == null;
                if (added) { mount = prefab.AddComponent<RiderMount>(); }
                mount.Configure(motor); Require(mount.IsConfigured, "RiderMount 연결 " + Names[i]);
                PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
                result.Add(Names[i] + (added ? ":added" : ":kept"));
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }
        return "phase2 mounts: " + string.Join(";", result);
    }

    /// <summary>[기능]: 사양서 v0.1 단계 1 — 기존 Level01의 상자(+0.85)·턱(+1.65)·햄스터 통로(0.40×0.50)·열쇠 위치만 고치고 해당 씬만 저장한다. [작성자]: 윤승종</summary>
    public static string PatchLevel01Phase1Geometry()
    {
        Require(!EditorApplication.isPlaying, "PlayMode 아님 필요");
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene open = SceneManager.GetSceneAt(i);
            Require(!open.isDirty && !(open.path == ScenePath && open.isLoaded), "열린 씬 보존");
        }
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            var all = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToList();
            Transform Find(string name) { var found = all.Where(t => t.name == name).ToList(); Require(found.Count == 1, "Level01 고유 오브젝트 " + name); return found[0]; }
            foreach (var shape in Phase1Ledge) { var t = Find(shape.Name); t.position = shape.Position; t.localScale = shape.Size; }
            var box = Find("LargeBox"); box.position = new Vector3(box.position.x, Phase1BoxTop * .5f, box.position.z); box.localScale = new Vector3(box.localScale.x, Phase1BoxTop, box.localScale.z);
            Find("Key").position = Phase1KeyPosition;
            Require(EditorSceneManager.SaveScene(scene, ScenePath), "Level01 저장");
            return "Level01 phase1: box=" + Phase1BoxTop + " ledge=" + Phase1LedgeTop + " passage=0.40x0.50 key=" + Phase1KeyPosition;
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    /// <summary>[기능]: 신규 프로필 3·프리팹 3·씬 1만 생성하고 BuildSettings 끝에 추가한다. [작성자]: 윤승종</summary>
    public static string Run(bool resumeGenerated = false)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++) { Require(!SceneManager.GetSceneAt(i).isDirty, "저장되지 않은 열린 씬 보존"); }
        Require(!File.Exists(ScenePath), "기존 Level01 덮어쓰기 금지");
        foreach (string name in Names)
        {
            Require(resumeGenerated || !File.Exists(Root + "Data/Animals/" + name + "Profile.asset"), "기존 동물 프로필 보존");
            Require(resumeGenerated || !File.Exists(Root + "Prefabs/Animals/Semari_" + name + ".prefab"), "기존 동물 프리팹 보존");
        }
        Folder(Root.TrimEnd('/')); Folder(Root + "Data"); Folder(Root + "Data/Animals"); Folder(Root + "Prefabs/Animals");
        var profiles = new AnimalProfile[3]; var prefabs = new AnimalMotor[3];
        float[] speed = Phase1Speed, mass = { 3f, 1.5f, .5f }, radius = Phase1Radius, height = Phase1Height;
        for (int i = 0; i < 3; i++)
        {
            if (resumeGenerated)
            {
                profiles[i] = AssetDatabase.LoadAssetAtPath<AnimalProfile>(Root + "Data/Animals/" + Names[i] + "Profile.asset");
                prefabs[i] = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Animals/Semari_" + Names[i] + ".prefab").GetComponent<AnimalMotor>();
                Require(profiles[i] != null && profiles[i].IsValid && prefabs[i].Animal == (Animal)(i + 1), "이번 작업의 부분 생성 자산 검증"); continue;
            }
            var p = ScriptableObject.CreateInstance<AnimalProfile>();
            p.Configure((Animal)(i + 1), speed[i], Phase1Accel[i], Phase1Decel[i], Phase1Air[i], Phase1Step[i], Phase1Jump[i], mass[i], radius[i], height[i], Phase1Mount[i]);
            Require(p.IsValid, "동물 프로필 유효성");
            AssetDatabase.CreateAsset(p, Root + "Data/Animals/" + Names[i] + "Profile.asset"); profiles[i] = p;
            var go = new GameObject("Semari_" + Names[i]);
            try
            {
                var body = go.AddComponent<Rigidbody>(); body.mass = mass[i]; body.linearDamping = 0; body.constraints = RigidbodyConstraints.FreezeRotation;
                var capsule = go.AddComponent<CapsuleCollider>(); capsule.radius = radius[i]; capsule.height = height[i]; capsule.center = Vector3.up * height[i] * .5f;
                var entity = go.AddComponent<NetEntity>(); entity.Configure(0, body);
                var visual = GameObject.CreatePrimitive(PrimitiveType.Capsule); Object.DestroyImmediate(visual.GetComponent<Collider>());
                visual.name = Names[i] + "Visual"; visual.transform.SetParent(go.transform, false); visual.transform.localPosition = Vector3.up * height[i] * .5f; visual.transform.localScale = new Vector3(2 * radius[i], height[i] * .5f, 2 * radius[i]);
                GameObject pouch = null;
                if (i == 2) { pouch = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(pouch.GetComponent<Collider>()); pouch.name = "KeyPouch"; pouch.transform.SetParent(go.transform, false); pouch.transform.localPosition = new Vector3(.13f, .17f, .08f); pouch.transform.localScale = Vector3.one * .12f; pouch.SetActive(false); }
                var motor = go.AddComponent<AnimalMotor>(); motor.Configure(p, entity, capsule, pouch);
                if (i != 2) { go.AddComponent<RiderMount>().Configure(motor); }
                prefabs[i] = PrefabUtility.SaveAsPrefabAsset(go, Root + "Prefabs/Animals/Semari_" + Names[i] + ".prefab").GetComponent<AnimalMotor>();
            }
            finally { Object.DestroyImmediate(go); }
        }
        Scene original = SceneManager.GetActiveScene();
        bool emptyEditor = SceneManager.sceneCount == 1 && string.IsNullOrEmpty(original.path) &&
            (original.rootCount == 0 || (original.rootCount == 2 && original.GetRootGameObjects().All(o =>
                (o.name == "Main Camera" && o.GetComponent<Camera>() != null) || (o.name == "Directional Light" && o.GetComponent<Light>() != null))));
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, emptyEditor ? NewSceneMode.Single : NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(scene);
            Cube("StartFloor", new Vector3(0, -.25f, 5), new Vector3(12, .5f, 18));
            Cube("LeftRim", new Vector3(-6.15f, .25f, 5), new Vector3(.3f, .5f, 18));
            Cube("BackRim", new Vector3(0, .25f, -4.15f), new Vector3(12, .5f, .3f));
            Cube("FrontRim", new Vector3(0, .25f, 14.15f), new Vector3(12, .5f, .3f));
            Cube("RightRimBack", new Vector3(6.15f, .25f, -2), new Vector3(.3f, .5f, 4));
            Cube("RightRimFront", new Vector3(6.15f, .25f, 8), new Vector3(.3f, .5f, 12));
            foreach (var shape in Phase1Ledge) { Cube(shape.Name, shape.Position, shape.Size); }
            var marker = Cube("BoxTarget", new Vector3(0, .005f, 7.25f), new Vector3(1.6f, .01f, 1.6f)); Object.DestroyImmediate(marker.GetComponent<Collider>());
            var box = Cube("LargeBox", new Vector3(-3, Phase1BoxTop * .5f, 2), new Vector3(1.4f, Phase1BoxTop, 1.4f));
            var boxBody = box.AddComponent<Rigidbody>(); boxBody.constraints = RigidbodyConstraints.FreezeRotation;
            var boxEntity = box.AddComponent<NetEntity>(); boxEntity.Configure(1, boxBody); box.AddComponent<PushableBox>().Configure(BoxSize.Large, boxEntity);
            var keyGo = new GameObject("Key"); keyGo.transform.position = Phase1KeyPosition;
            var keyVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(keyVisual.GetComponent<Collider>()); keyVisual.transform.SetParent(keyGo.transform, false); keyVisual.transform.localScale = Vector3.one * .1f;
            var key = keyGo.AddComponent<KeyItem>(); key.Configure(keyVisual, keyGo.transform);
            var keyBody = keyGo.AddComponent<Rigidbody>(); keyBody.isKinematic = true; var keyEntity = keyGo.AddComponent<NetEntity>(); keyEntity.Configure(2, keyBody);
            var doorGo = Cube("DoorBlocker", new Vector3(6.15f, 1.2f, 1), new Vector3(.3f, 2.4f, 2));
            var doorPoint = new GameObject("DoorInteraction"); doorPoint.transform.position = new Vector3(5.4f, .4f, 1);
            var door = doorGo.AddComponent<KeyDoor>(); door.Configure(new Collider[] { doorGo.GetComponent<BoxCollider>() }, doorGo.GetComponent<MeshRenderer>().gameObject, doorPoint.transform);
            Cube("DoorWallBack", new Vector3(6.15f, 2, -.5f), new Vector3(.3f, 4, 1)); Cube("DoorWallFront", new Vector3(6.15f, 2, 2.5f), new Vector3(.3f, 4, 1)); Cube("DoorLintel", new Vector3(6.15f, 3.2f, 1), new Vector3(.3f, 1.6f, 2));
            Cube("ExitFloor", new Vector3(8, -.25f, 1), new Vector3(4, .5f, 4)); Cube("ExitBack", new Vector3(8, 2, -1.15f), new Vector3(4, 4, .3f)); Cube("ExitFront", new Vector3(8, 2, 3.15f), new Vector3(4, 4, .3f)); Cube("ExitEnd", new Vector3(10.15f, 2, 1), new Vector3(.3f, 4, 4.6f)); Cube("ExitRoof", new Vector3(8, 4.15f, 1), new Vector3(4, .3f, 4.6f));
            var exitGo = new GameObject("ExitZone"); exitGo.transform.position = new Vector3(8.15f, 1.1f, 1); var exitBox = exitGo.AddComponent<BoxCollider>(); exitBox.size = new Vector3(3.4f, 2.2f, 3.6f); exitBox.isTrigger = true; var exit = exitGo.AddComponent<ExitZone>(); exit.Configure(exitBox);
            var respawnGo = new GameObject("RespawnVolume"); respawnGo.transform.position = new Vector3(2, -6, 5); var respawnBox = respawnGo.AddComponent<BoxCollider>(); respawnBox.size = new Vector3(40, 4, 40); respawnBox.isTrigger = true; var respawn = respawnGo.AddComponent<RespawnVolume>(); respawn.Configure(respawnBox);
            var spawns = new Transform[3]; for (int i = 0; i < 3; i++) { spawns[i] = new GameObject("Spawn" + i).transform; spawns[i].position = new Vector3((i - 1) * 1.5f, .05f, -2); }
            var cameraGo = new GameObject("Main Camera"); cameraGo.tag = "MainCamera"; cameraGo.AddComponent<Camera>(); var follow = cameraGo.AddComponent<LocalFollowCamera>(); cameraGo.transform.position = new Vector3(0, 7, -8); cameraGo.transform.rotation = Quaternion.Euler(30, 0, 0);
            var input = new GameObject("SemariInputCollector").AddComponent<SemariInputCollector>();
            var sync = new GameObject("LevelNetSync").AddComponent<LevelNetSync>(); sync.Configure(prefabs, spawns, new[] { boxEntity, keyEntity }, key, door, exit, respawn, follow, input);
            new GameObject("SemariLevelLifetimeScope").AddComponent<SemariLevelLifetimeScope>();
            var light = new GameObject("Directional Light").AddComponent<Light>(); light.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(50, -30, 0);
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)); Hud();
            Require(EditorSceneManager.SaveScene(scene, ScenePath), "Level01 씬 저장 실패");
        }
        finally { if (!emptyEditor) { EditorSceneManager.CloseScene(scene, true); if (original.IsValid()) { SceneManager.SetActiveScene(original); } } }
        var old = EditorBuildSettings.scenes;
        Require(old.Length == 5, "기존 BuildSettings 5개 전제 불일치");
        Require(!old.Any(s => s.path == ScenePath), "중복 Level01");
        EditorBuildSettings.scenes = old.Concat(new[] { new EditorBuildSettingsScene(ScenePath, true) }).ToArray();
        return "ok: profiles=3 prefabs=3 scene=1 HUD=9/2/3 buildScenes=6";
    }

    /// <summary>[기능]: 필요한 신규 폴더만 정식 생성한다. [작성자]: 윤승종</summary>
    private static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) { return; }
        string parent = Path.GetDirectoryName(path).Replace('\\', '/'); Folder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
    /// <summary>[기능]: 정적 충돌 형상을 만든다. [작성자]: 윤승종</summary>
    private static GameObject Cube(string name, Vector3 position, Vector3 size)
    { var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.position = position; go.transform.localScale = size; return go; }
    /// <summary>[기능]: HUD의 글리프가 있는 한글과 runtime 버튼을 연결한다. [작성자]: 윤승종</summary>
    private static void Hud()
    {
        var canvas = new GameObject("LevelHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)); canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay; canvas.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; canvas.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1920, 1080);
        var text = new TMP_Text[9]; string[] names = { "Objective", "MyAnimal", "KeyStatus", "DoorStatus", "ExitCount", "RetryCount", "Status", "ConnectionOverlay", "AbortedReason" };
        for (int i = 0; i < 9; i++) { text[i] = Text(canvas.transform, names[i], new Vector2(20, -20 - i * 48), names[i]); }
        var cleared = new GameObject("ClearedPanel", typeof(RectTransform)); cleared.transform.SetParent(canvas.transform, false); Text(cleared.transform, "Cleared", new Vector2(700, -250), "모두 출구에 도착했습니다"); cleared.SetActive(false);
        var aborted = new GameObject("AbortedPanel", typeof(RectTransform)); aborted.transform.SetParent(canvas.transform, false); Text(aborted.transform, "Aborted", new Vector2(700, -320), "진행이 중단되었습니다"); aborted.SetActive(false);
        var restart = Button(canvas.transform, "Restart", new Vector2(20, -560), "다시하기"); var back = Button(canvas.transform, "ReturnToRoom", new Vector2(300, -560), "방으로 복귀"); var leave = Button(canvas.transform, "Leave", new Vector2(580, -560), "나가기");
        canvas.AddComponent<LevelHudView>().Initialize(text[0], text[1], text[2], text[3], text[4], text[5], text[6], text[7], text[8], cleared, aborted, restart, back, leave);
    }
    /// <summary>[기능]: 기존 기본 폰트를 참조하는 텍스트만 생성한다. [작성자]: 윤승종</summary>
    private static TMP_Text Text(Transform parent, string name, Vector2 position, string value)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false); var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = position; rect.sizeDelta = new Vector2(950, 44); var text = go.GetComponent<TextMeshProUGUI>(); text.font = TMP_Settings.defaultFontAsset; text.fontSize = 28; text.text = value; return text;
    }
    /// <summary>[기능]: persistent listener 없는 버튼을 만든다. [작성자]: 윤승종</summary>
    private static Button Button(Transform parent, string name, Vector2 position, string value)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(parent, false); var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = position; rect.sizeDelta = new Vector2(260, 60); var label = Text(go.transform, "Label", Vector2.zero, value); StyleButton(go.GetComponent<Button>(), label); return go.GetComponent<Button>();
    }
    /// <summary>[기능]: 지원된 WebGL 대상의 스크립트만 컴파일한다. Player Build/플랫폼 설정 변경은 하지 않는다. [작성자]: 윤승종</summary>
    public static string CompileWebGlScripts()
    {
        Require(BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL), "WebGL 모듈 지원 없음");
        string output = "/tmp/semari-n6-task_0f8865bde303/webgl-script-assemblies"; Directory.CreateDirectory(output);
        var settings = new UnityEditor.Build.Player.ScriptCompilationSettings { target = BuildTarget.WebGL, group = BuildTargetGroup.WebGL, options = UnityEditor.Build.Player.ScriptCompilationOptions.None };
        var result = UnityEditor.Build.Player.PlayerBuildInterface.CompilePlayerScripts(settings, output);
        Require(result.assemblies != null && result.assemblies.Count > 0, "WebGL 스크립트 컴파일 결과 없음");
        return "WebGL script assemblies=" + result.assemblies.Count + ";activeTarget=" + EditorUserBuildSettings.activeBuildTarget;
    }

    /// <summary>[기능]: 실제 Unity Native 드라이버의 두 피어·양 채널 왕복·selected pair·콜백 해제를 검증한다. [작성자]: 윤승종</summary>
    public static async Task<string> NativeSmoke()
    {
        using var driver = new NativeRtcDriver();
        var config = new RtcPeerConfig(Array.Empty<RtcIceServer>());
        int[] ids = { driver.CreatePeer(in config), driver.CreatePeer(in config) }; Require(ids[0] > 0 && ids[1] > 0, "Unity native peer 생성");
        var opened = new int[2]; var received = new int[2]; var connected = new bool[2]; var remote = new bool[2];
        var pending = new[] { new List<RtcEvent>(), new List<RtcEvent>() }; var buffer = new byte[16384]; bool sent = false;
        driver.CreateOffer(ids[0]); var clock = Stopwatch.StartNew();
        while (clock.Elapsed.TotalSeconds < 20)
        {
            while (driver.TryPollEvent(out RtcEvent ev, buffer))
            {
                int from = ev.Peer == ids[0] ? 0 : 1, to = 1 - from;
                switch (ev.Kind)
                {
                    case RtcEventKind.LocalOffer:
                    case RtcEventKind.LocalAnswer:
                        driver.SetRemoteDescription(ids[to], ev.Kind == RtcEventKind.LocalOffer ? RtcSdpKind.Offer : RtcSdpKind.Answer, ev.Sdp); remote[to] = true;
                        foreach (var candidate in pending[to]) { driver.AddRemoteCandidate(ids[to], candidate.Candidate, candidate.Mid); } pending[to].Clear();
                        if (ev.Kind == RtcEventKind.LocalOffer) { driver.CreateAnswer(ids[to]); } break;
                    case RtcEventKind.LocalCandidate:
                        if (remote[to]) { driver.AddRemoteCandidate(ids[to], ev.Candidate, ev.Mid); } else { pending[to].Add(ev); } break;
                    case RtcEventKind.ChannelOpen: opened[from] |= 1 << ev.Channel; break;
                    case RtcEventKind.PeerState: Require(ev.PeerState != RtcPeerState.Failed, "실제 peer Failed"); if (ev.PeerState == RtcPeerState.Connected) { connected[from] = true; } break;
                    case RtcEventKind.Message:
                        Require(buffer.AsSpan(0, ev.PayloadLength).SequenceEqual(new byte[] { 0, ev.Channel, (byte)to, 255, 42 }), "실제 바이너리 왕복 불일치"); received[from] |= 1 << ev.Channel; break;
                }
            }
            if (!sent && opened[0] == 3 && opened[1] == 3)
            {
                sent = true; for (int i = 0; i < 2; i++) { for (byte ch = 0; ch < 2; ch++) { Require(driver.Send(ids[i], ch, new byte[] { 0, ch, (byte)i, 255, 42 }), "실제 채널 송신"); } }
            }
            if (received[0] == 3 && received[1] == 3 && connected[0] && connected[1]) { break; }
            await Task.Delay(2);
        }
        Require(received[0] == 3 && received[1] == 3 && connected[0] && connected[1], "Unity 2peer 20초 왕복 제한");
        for (int i = 0; i < 2; i++) { Require(driver.TryGetSelectedPairIsRelay(ids[i], out bool relay) && !relay, "Unity selected pair direct"); driver.ClosePeer(ids[i]); }
        Require(driver.ActivePeerCount == 0, "Unity peer 제거"); driver.TryPollEvent(out _, buffer);
        Require(driver.PendingRetiredHandleCount == 0, "Unity quiescent GCHandle 해제"); driver.Dispose(); Require(driver.EventQueue.IsClosed, "Unity Dispose queue 닫힘");
        return "Unity actual Native 2peer Connected=2 channels=3/3 receive=3/3 direct=2 handles=0 Dispose=1 ms=" + clock.ElapsedMilliseconds;
    }

    /// <summary>[기능]: 내부 테스트 초기화 경계를 reflection으로 호출하며 물리 판정 자체는 제품 API로 실행한다. [작성자]: 윤승종</summary>
    private static void Internal(object target, string method, params object[] args)
    { target.GetType().GetMethod(method, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(target, args); }

    /// <summary>[기능]: 저장된 대상 씬만 열린 기본 PhysicsScene에서 실제 프리팹·물리·상호작용을 검증한다. [작성자]: 윤승종</summary>
    public static string PhysicsSmoke()
    {
        Require(!EditorApplication.isPlaying && SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == ScenePath && !SceneManager.GetActiveScene().isDirty, "저장된 대상 씬 단독 상태 필요");
        return PhysicsSmokeCore();
    }

    /// <summary>[기능]: 현재 테스트 씬에서 기존 실물리 판정과 생성물 정리만 수행한다. [작성자]: 윤승종</summary>
    private static string PhysicsSmokeCore()
    {
        Require(Physics.defaultPhysicsScene.IsValid(), "기본 PhysicsScene 필요");
        var originalMode = Physics.simulationMode; var created = new List<GameObject>(); var results = new List<string>(); Vector3 origin = new Vector3(10000, 0, 10000);
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            var floor = Cube("SmokeFloor", origin + Vector3.down * .25f, new Vector3(100, .5f, 100)); created.Add(floor);
            var motors = new AnimalMotor[3];
            for (int i = 0; i < 3; i++)
            {
                var go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Animals/Semari_" + Names[i] + ".prefab")); created.Add(go); go.transform.position = origin + Vector3.right * (i * 4);
                var m = go.GetComponent<AnimalMotor>(); motors[i] = m; Require(m.Entity.Initialize((ushort)(100 + i), true) && m.Initialize(i + 1, i, (Animal)(i + 1)), "실제 prefab 초기화"); Internal(m, "SetPlaying", true); m.Entity.SetSimulation(true);
            }
            Physics.SyncTransforms(); for (int step = 0; step < 20; step++) { Physics.Simulate(.02f); }
            float[] heights = new float[3];
            for (int i = 0; i < 3; i++)
            {
                var m = motors[i]; float start = m.Entity.Body.position.y; m.Apply(new ProcessedInputStep(1, 0, 0, 0, 0, true, false, false));
                for (int step = 0; step < 65; step++) { Physics.Simulate(.02f); heights[i] = Mathf.Max(heights[i], m.Entity.Body.position.y - start); }
            }
            Require(heights[0] < Phase1BoxTop && heights[1] > Phase1BoxTop && heights[1] < Phase1LedgeTop && heights[2] < Phase1BoxTop, "점프 역할 검산"); results.Add("jump=" + string.Join("/", heights.Select(h => h.ToString("F3"))));
            var cat = motors[1]; var ham = motors[2]; ham.Entity.Body.position = cat.Entity.Body.position + Vector3.right * .6f; Physics.SyncTransforms(); var mount = cat.GetComponent<RiderMount>(); Require(mount.TryBoard(ham), "Cat Hamster 실제 탑승"); mount.Follow(); Require(!ham.GetComponent<CapsuleCollider>().enabled && ham.Entity.Body.isKinematic, "탑승 물리 정지"); Require(mount.TryDismount(ham), "기본 Physics.Raycast/Overlap 안전 하차"); results.Add("board/dismount=1");
            var boxGo = Cube("SmokeBox", origin + new Vector3(0, Phase1BoxTop * .5f, 1), new Vector3(1.4f, Phase1BoxTop, 1.4f)); created.Add(boxGo); var boxBody = boxGo.AddComponent<Rigidbody>(); var entity = boxGo.AddComponent<NetEntity>(); entity.Configure(1, boxBody); entity.Initialize(1, true); entity.SetSimulation(true); var box = boxGo.AddComponent<PushableBox>(); box.Configure(BoxSize.Large, entity); box.BeginStep();
            var dog = motors[0]; dog.Entity.Body.position = origin + new Vector3(0, .03f, -.08f); cat.Entity.Body.position = origin + new Vector3(0, .03f, -.08f); Physics.SyncTransforms(); Vector3 contact = boxGo.GetComponent<Collider>().ClosestPoint(origin + Vector3.up * .4f);
            Require(!box.TryPush(cat, Vector3.forward, 3.5f, contact), "Cat 대형 상자 거절"); cat.Entity.Body.position = origin + Vector3.right * 8; Physics.SyncTransforms(); Require(box.TryPush(dog, Vector3.forward, 3.5f, contact), "Dog 대형 상자 허용"); float boxZ = boxBody.position.z; Physics.Simulate(.02f); Require(boxBody.position.z > boxZ, "실물리 상자 이동"); results.Add("largeBox=DogOnly moved");
            var keyGo = new GameObject("SmokeKey"); created.Add(keyGo); keyGo.transform.position = ham.Entity.Body.position; var visual = new GameObject("Visual"); visual.transform.SetParent(keyGo.transform); var key = keyGo.AddComponent<KeyItem>(); key.Configure(visual, keyGo.transform); Internal(key, "SetAuthority", true); Require(key.TryPickUp(ham) && key.HolderActor == 3, "실제 열쇠 획득");
            var doorGo = Cube("SmokeDoor", ham.Entity.Body.position + Vector3.forward * .5f, Vector3.one); created.Add(doorGo); var door = doorGo.AddComponent<KeyDoor>(); door.Configure(new Collider[] { doorGo.GetComponent<Collider>() }, doorGo, doorGo.transform); Internal(door, "SetAuthority", true); var state = new LevelSnapshot(LevelPhase.Playing, false, 3, 0, 0, AbortReason.None); Require(door.TryOpen(ham, key, in state) && key.HolderActor == -1, "실제 문 열기·소모"); results.Add("key/door=1");
            var exitGo = new GameObject("SmokeExit"); created.Add(exitGo); exitGo.transform.position = origin + new Vector3(20, 1, 0); var volume = exitGo.AddComponent<BoxCollider>(); volume.size = new Vector3(4, 3, 4); volume.isTrigger = true; var exit = exitGo.AddComponent<ExitZone>(); exit.Configure(volume);
            for (int i = 0; i < 3; i++) { motors[i].Entity.Body.position = origin + new Vector3(19 + i * .7f, .1f, 0); } Physics.SyncTransforms(); Require(exit.Collect(motors) == 7, "실제 출구 3인 mask"); results.Add("exitMask=7");
            var respawnGo = new GameObject("SmokeRespawn"); created.Add(respawnGo);
            respawnGo.transform.position = origin + new Vector3(40, -5, 0);
            var respawnCollider = respawnGo.AddComponent<BoxCollider>(); respawnCollider.size = new Vector3(10, 2, 10); respawnCollider.isTrigger = true;
            var respawn = respawnGo.AddComponent<RespawnVolume>(); respawn.Configure(respawnCollider);
            // Initialize가 Rigidbody 위치를 스폰으로 캡처하므로 이 독립 fixture의 스폰을 먼저 명시한다.
            dog.Entity.Body.position = origin; Physics.SyncTransforms();
            Require(dog.Initialize(1, 0, Animal.Dog), "리스폰 fixture 스폰 초기화");
            dog.Entity.Body.position = respawnGo.transform.position; Physics.SyncTransforms();
            respawn.Process(motors, new[] { cat.GetComponent<RiderMount>() });
            Require(Vector3.Distance(dog.Entity.Body.position, origin) < 0.5f, "실제 낙하 리스폰 actual=" + dog.Entity.Body.position + ";expected=" + origin); results.Add("respawn=1");
            return "defaultPhysicsScene product APIs: " + string.Join(";", results);
        }
        finally
        {
            for (int i = created.Count - 1; i >= 0; i--) { if (created[i] != null) { Object.DestroyImmediate(created[i]); } }
            Physics.simulationMode = originalMode;
        }
    }

    /// <summary>[기능]: 실제 Root/Scoped DI와 저장된 필수 참조·폰트·build append를 검사한다. [작성자]: 윤승종</summary>
    public static string VerifyScene()
    {
        Require(EditorApplication.isPlaying && SceneManager.GetActiveScene().path == ScenePath, "실제 Level01 PlayMode 필요");
        var scene = SceneManager.GetActiveScene();
        var scope = Object.FindFirstObjectByType<SemariLevelLifetimeScope>(); Require(scope != null, "Level scope 누락");
        Require(VContainerSettings.Instance != null && VContainerSettings.Instance.RootLifetimeScope is SemariRootLifetimeScope, "실제 런타임 preloaded Semari Root");
        Require(scope.Container != null && scope.Parent != null, "실제 자동 초기화된 DI Scope");
        var resolver = scope.Container;
        var hub = resolver.Resolve<P2PLinkHub>(); Require(ReferenceEquals(hub, resolver.Resolve<IGameChannel>()), "동일 Root Hub");
        Require(resolver.Resolve<ISessionPort>() is Semari.Adapters.Network.Photon.PhotonP2PSessionAdapter && ReferenceEquals(resolver.Resolve<ISessionPort>(), resolver.Resolve<ILobbyPort>()) && ReferenceEquals(resolver.Resolve<ISessionPort>(), resolver.Resolve<ILevelFlowPort>()), "동일 P2P Adapter 3Port");
        var bridge = resolver.Resolve<LevelStateBridge>(); Require(ReferenceEquals(bridge, resolver.Resolve<ILevelStatePort>()), "동일 Scoped Bridge");
        resolver.Resolve<LevelSessionUseCase>(); resolver.Resolve<LevelHudViewModel>();
        var sync = resolver.Resolve<LevelNetSync>(); resolver.Resolve<SemariInputCollector>(); var view = resolver.Resolve<LevelHudView>();
        var fields = new SerializedObject(sync); Require(fields.FindProperty("m_animalPrefabs").arraySize == 3 && fields.FindProperty("m_spawnPoints").arraySize == 3 && fields.FindProperty("m_sceneEntities").arraySize == 2, "동물/스폰/엔티티 참조 수");
        foreach (string field in new[] { "m_key", "m_door", "m_exit", "m_respawn", "m_camera", "m_input" }) { Require(fields.FindProperty(field).objectReferenceValue != null, "필수 참조 " + field); }
        var ui = new SerializedObject(view); foreach (var field in typeof(LevelHudView).GetFields(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
        {
            if (!Attribute.IsDefined(field, typeof(SerializeField))) { continue; }
            var property = ui.FindProperty(field.Name);
            Require(property != null, "HUD 직렬화 필드 " + field.Name);
            if (property.isArray)
            {
                Require(property.arraySize > 0, "HUD 배열 참조 " + field.Name);
                for (int i = 0; i < property.arraySize; i++) { Require(property.GetArrayElementAtIndex(i).objectReferenceValue != null, "HUD 배열 원소 " + field.Name + "[" + i + "]"); }
            }
            else { Require(property.objectReferenceValue != null, "HUD 필수 참조 " + field.Name); }
        }
        Require(TMP_Settings.defaultFontAsset.HasCharacters("상자 → 고양이 → 햄스터 → 열쇠 → 출구"), "한글 목표 힌트 글리프");
        Require(Object.FindFirstObjectByType<ExitZone>().GetComponent<BoxCollider>().isTrigger && Object.FindFirstObjectByType<RespawnVolume>().GetComponent<BoxCollider>().isTrigger, "trigger 설정");
        Require(Array.Exists(EditorBuildSettings.scenes, entry => entry.enabled && entry.path == ScenePath), "활성 BuildSettings Level01 경로");
        scope.DisposeCore(); Require(bridge.IsDisposed, "Scoped Bridge Dispose");
        // Scoped Dispose는 모든 관측 이후의 후처리이며 Root는 PlayMode 종료가 정리한다.
        return "DI Root sameHub/3Ports=1 Scoped6=1 refs=3/3/1+6 HUD=arraysChecked triggers=2 glyphs=1 disposedBridge=1 rootPreserved=1 enabledLevelPath=1";
    }

    /// <summary>[기능]: 대상 씬만 열린 깨끗한 전용 Editor에서 승인된 PlayMode 검증을 시작한다. [작성자]: 윤승종</summary>
    public static string BeginPlay()
    { Require(SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == ScenePath && !SceneManager.GetActiveScene().isDirty, "대상 씬 단독/clean 필요"); EditorApplication.EnterPlaymode(); return "PlayMode 시작 요청"; }
    /// <summary>[기능]: 이 작업이 시작한 PlayMode 검증을 종료한다. [작성자]: 윤승종</summary>
    public static string StopPlay() { EditorApplication.ExitPlaymode(); return "PlayMode 종료 요청"; }
    /// <summary>[기능]: 실접속 없이 Core 상태만 준비해 실제 PlayMode DI를 관측한다. 네트워크 성공 증거가 아니다. [작성자]: 윤승종</summary>
    public static async Task<string> PrepareLevelDi()
    {
        Require(EditorApplication.isPlaying, "PlayMode 필요");
        var root = Object.FindFirstObjectByType<SemariRootLifetimeScope>(); Require(root != null && root.Container != null, "실제 런타임 Root");
        var coordinator = root.Container.Resolve<SessionCoordinator>(); Require(coordinator.TryBeginConnect(), "오프라인 테스트 Core 초기화"); coordinator.CompleteConnect(true); coordinator.EnterLevel();
        var operation = SceneManager.LoadSceneAsync("Level01");
        while (!operation.isDone) { await Task.Delay(10); }
        return VerifyScene();
    }
    /// <summary>[기능]: 버튼 대비와 내부 라벨 범위를 명시한다. [작성자]: 윤승종</summary>
    private static void StyleButton(Button button, TMP_Text label)
    {
        button.GetComponent<Image>().color = new Color(.12f, .19f, .24f, 1);
        label.color = Color.white; label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
        var rect = label.rectTransform; rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(240, 44);
    }
    /// <summary>[기능]: 이 작업이 생성한 Level01의 버튼 3개만 보정하고 해당 씬만 저장한다. [작성자]: 윤승종</summary>
    public static string FixHudButtons()
    {
        Require(!EditorApplication.isPlaying && SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == ScenePath && !SceneManager.GetActiveScene().isDirty, "자기 Level01 단독 clean 필요");
        var buttons = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None); Require(buttons.Length == 3, "버튼3개");
        foreach (var button in buttons) { var label = button.GetComponentInChildren<TMP_Text>(); StyleButton(button, label); Require(label.rectTransform.sizeDelta.x == 240 && !label.raycastTarget && button.onClick.GetPersistentEventCount() == 0, "대비/라벨/리스너 확인"); }
        Require(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath), "자기 Level01 저장"); return "buttons=3 darkBackground/whiteText centered240x44 raycast0 persistent0";
    }
    /// <summary>[기능]: 공유 Composition/어셈블리 영향의 Semari EditMode만 실행하고 원본 NUnit XML을 보존한다. [작성자]: 윤승종</summary>
    public static string RunRelatedTests(string onlyTest = null)
    {
        Require(!EditorApplication.isPlaying && !EditorApplication.isCompiling, "정지/컴파일 완료 필요");
        var api = ScriptableObject.CreateInstance<UnityEditor.TestTools.TestRunner.Api.TestRunnerApi>();
        api.RegisterCallbacks(new TestReceipt(api));
        return api.Execute(new UnityEditor.TestTools.TestRunner.Api.ExecutionSettings(new UnityEditor.TestTools.TestRunner.Api.Filter
        { testMode = UnityEditor.TestTools.TestRunner.Api.TestMode.EditMode, assemblyNames = new[] { "Semari.Tests.EditMode" }, testNames = onlyTest == null ? null : new[] { onlyTest } }));
    }
    /// <summary>[기능]: TestRunner의 실제 원본 결과만 XML에 기록하고 콜백을 해제한다. [작성자]: 윤승종</summary>
    private sealed class TestReceipt : UnityEditor.TestTools.TestRunner.Api.ICallbacks
    {
        private readonly UnityEditor.TestTools.TestRunner.Api.TestRunnerApi m_api;
        /// <summary>[기능]: 실행 중 TestRunner 수명을 보유한다. [작성자]: 윤승종</summary>
        public TestReceipt(UnityEditor.TestTools.TestRunner.Api.TestRunnerApi api) { m_api = api; }
        /// <summary>[기능]: 시작 결과를 변경하지 않는다. [작성자]: 윤승종</summary>
        public void RunStarted(UnityEditor.TestTools.TestRunner.Api.ITestAdaptor test) { }
        /// <summary>[기능]: 개별 시작 결과를 변경하지 않는다. [작성자]: 윤승종</summary>
        public void TestStarted(UnityEditor.TestTools.TestRunner.Api.ITestAdaptor test) { }
        /// <summary>[기능]: 개별 실제 결과를 변경하지 않는다. [작성자]: 윤승종</summary>
        public void TestFinished(UnityEditor.TestTools.TestRunner.Api.ITestResultAdaptor result) { }
        /// <summary>[기능]: 실제 NUnit 결과를 저장하고 해당 TestRunner만 정리한다. [작성자]: 윤승종</summary>
        public void RunFinished(UnityEditor.TestTools.TestRunner.Api.ITestResultAdaptor result)
        {
            UnityEditor.TestTools.TestRunner.Api.TestRunnerApi.SaveResultToFile(result, "/tmp/semari-n6-task_0f8865bde303/related-final.xml");
            m_api.UnregisterCallbacks(this); Object.DestroyImmediate(m_api);
        }
    }
    /// <summary>[기능]: 실제 저장된 첫 퍼즐 형상의 상자→턱 탑승 점프·통로 역할 차단을 기본 물리로 검증한다. 전체 실접속 플레이테스트는 아니다. [작성자]: 윤승종</summary>
    public static string PuzzleGeometrySmoke()
    {
        Require(!EditorApplication.isPlaying && SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == ScenePath && !SceneManager.GetActiveScene().isDirty, "저장된 자기 씬 단독 필요");
        return PuzzleGeometrySmokeCore(SceneManager.GetActiveScene());
    }

    /// <summary>[기능]: 지정된 테스트 Level 씬 안에서 기존 퍼즐 판정만 수행한다. [작성자]: 윤승종</summary>
    private static string PuzzleGeometrySmokeCore(Scene level)
    {
        Require(level.IsValid() && level.isLoaded && level.path == ScenePath, "테스트 Level 씬 필요");
        var original = Physics.simulationMode; var objects = new List<GameObject>();
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            var catGo = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Animals/Semari_Cat.prefab")); objects.Add(catGo);
            var hamGo = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Animals/Semari_Hamster.prefab")); objects.Add(hamGo);
            var cat = catGo.GetComponent<AnimalMotor>(); var ham = hamGo.GetComponent<AnimalMotor>();
            catGo.transform.position = new Vector3(0, Phase1BoxTop + .03f, 7.6f); hamGo.transform.position = new Vector3(.5f, Phase1BoxTop + .03f, 7.6f);
            Require(cat.Entity.Initialize(101, true) && cat.Initialize(2, 1, Animal.Cat) && ham.Entity.Initialize(102, true) && ham.Initialize(3, 2, Animal.Hamster), "실제 프리팹 초기화");
            Internal(cat, "SetPlaying", true); Internal(ham, "SetPlaying", true); cat.Entity.SetSimulation(true); ham.Entity.SetSimulation(true);
            var box = level.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<NetEntity>(true)).Single(entity => entity.name == "LargeBox"); box.Initialize(1, true); box.Body.position = new Vector3(0, Phase1BoxTop * .5f, 7.25f);
            Physics.SyncTransforms(); for (int i = 0; i < 10; i++) { Physics.Simulate(.02f); }
            var mount = cat.GetComponent<RiderMount>(); Require(mount.TryBoard(ham), "상자 위 실제 탑승");
            float peak = cat.Entity.Body.position.y;
            for (int i = 0; i < 100; i++)
            {
                float move = (i > 0 && cat.Entity.Body.position.y > Phase1LedgeTop + .03f && cat.Entity.Body.position.z < 8.8f) ? 1 : 0;
                cat.Apply(new ProcessedInputStep((uint)(i + 1), 0, move, 0, 0, i == 0, false, false)); Physics.Simulate(.02f); mount.Follow(); peak = Mathf.Max(peak, cat.Entity.Body.position.y);
            }
            Require(cat.Entity.Body.position.y > Phase1LedgeTop - .05f && cat.Entity.Body.position.z > 8.5f, "실제 상자→턱 탑승 점프 실패 peak=" + peak + " position=" + cat.Entity.Body.position);
            Require(mount.TryDismount(ham) && ham.Entity.Body.position.y > Phase1LedgeTop - .05f, "턱 위 안전 하차");
            cat.Entity.Body.position = new Vector3(0, Phase1LedgeTop + .03f, 9.8f); ham.Entity.Body.position = new Vector3(0, Phase1LedgeTop + .03f, 10.4f); Physics.SyncTransforms();
            for (int i = 0; i < 45; i++)
            { cat.Apply(new ProcessedInputStep((uint)(200+i), 0, 1, 0, 0, false, false, false)); ham.Apply(new ProcessedInputStep((uint)(200+i), 0, 1, 0, 0, false, false, false)); Physics.Simulate(.02f); }
            Require(cat.Entity.Body.position.z < 10.2f && ham.Entity.Body.position.z > 12.1f, "실제 좁은 통로 역할 차단");
            var key = level.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<KeyItem>(true)).Single(); Internal(key, "SetAuthority", true); Require(!key.TryPickUp(cat) && key.TryPickUp(ham), "깊은 열쇠의 외부 Cat 차단/Hamster 도달");
            return "actual Level01 geometry: mounted Cat box" + Phase1BoxTop.ToString("F2") + "→ledge" + Phase1LedgeTop.ToString("F2") + " peak=" + peak.ToString("F3") + ";dismountOnLedge=1;catZ=" + cat.Entity.Body.position.z.ToString("F3") + ";hamZ=" + ham.Entity.Body.position.z.ToString("F3") + ";deepKey=Hamster";
        }
        finally { foreach (var go in objects) { if (go != null) { Object.DestroyImmediate(go); } } Physics.simulationMode = original; }
    }
    /// <summary>[기능]: 로비 원본을 preview로만 읽어 2줄 슬롯 텍스트의 실제 폰트 높이를 검사한다. 저장하지 않는다. [작성자]: 윤승종</summary>
    public static string InspectLobbyLayout()
    {
        var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Lobby.unity");
        try
        {
            var view = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Semari.Presentation.Lobby.LobbyView>(true)).Single();
            var slots = new SerializedObject(view).FindProperty("m_slotTexts"); Require(slots != null && slots.arraySize == 3, "로비 슬롯 3");
            var result = new List<string>();
            for (int i = 0; i < 3; i++)
            {
                var text = (TMP_Text)slots.GetArrayElementAtIndex(i).objectReferenceValue;
                Vector2 preferred = text.GetPreferredValues("강아지 · 준비 완료\n연결됨 (직접)");
                result.Add(i + ":font=" + text.fontSize + ":rect=" + text.rectTransform.rect.size + ":twoLine=" + preferred + ":overflow=" + text.overflowMode);
            }
            return string.Join(";", result);
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }
    /// <summary>[기능]: 이번에 컴파일한 검사 Core의 어셈블리를 후속 보존 래퍼에 명시한다. [작성자]: 윤승종</summary>
    public static string RegisterSmokeCores()
    {
        SessionState.SetString("SemariWebLocalSmoke20261109.CoreAssembly", typeof(BuildSemariLevel01Scene).Assembly.FullName);
        return "보존 검사 Core 등록: " + typeof(BuildSemariLevel01Scene).Assembly.FullName;
    }

    /// <summary>[기능]: 실패를 성공으로 숨기지 않는다. [작성자]: 윤승종</summary>
    private static void Require(bool condition, string reason) { if (!condition) { throw new InvalidOperationException("[BuildSemariLevel01Scene] " + reason); } }
    /// <summary>[기능]: 레벨 HUD 패치 대상을 저장 없이 확인한다. [작성자]: 윤승종</summary>
    public static string PatchLevelUi261105DryRun()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene open = SceneManager.GetSceneAt(i);
                if (open.isDirty || (open.path == ScenePath && open.isLoaded))
                {
                    throw new InvalidOperationException("열린 씬이 있어 점검을 중단합니다.");
                }
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    LevelHudView view = root.GetComponentInChildren<LevelHudView>(true);
                    if (view == null)
                    {
                        continue;
                    }

                    var fields = new SerializedObject(view);
                    TMP_Text objective = fields.FindProperty("m_objectiveText").objectReferenceValue as TMP_Text;
                    if (objective == null || objective.font == null)
                    {
                        throw new InvalidOperationException("HUD 폰트가 없습니다.");
                    }

                    return "레벨 대상 및 폰트 확인; 저장 없음";
                }

                throw new InvalidOperationException("HUD가 없습니다.");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

    /// <summary>[기능]: 기존 레벨 HUD의 임시 시점 및 이모지 UI만 연결한다. [작성자]: 윤승종</summary>
    public static string PatchLevelUi261105()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene open = SceneManager.GetSceneAt(i);
                if (open.isDirty || (open.path == ScenePath && open.isLoaded))
                {
                    throw new InvalidOperationException("열린 씬을 보존하기 위해 레벨 HUD 패치를 중단합니다.");
                }
            }

            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                LevelHudView view = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    LevelHudView[] views = root.GetComponentsInChildren<LevelHudView>(true);
                    if (views.Length == 0)
                    {
                        continue;
                    }

                    if (view != null || views.Length != 1)
                    {
                        throw new InvalidOperationException("HUD 뷰가 여러 개입니다.");
                    }

                    view = views[0];
                }

                if (view == null)
                {
                    throw new InvalidOperationException("HUD 뷰가 없습니다.");
                }

                var fields = new SerializedObject(view);
                TMP_Text animal = fields.FindProperty("m_myAnimalText").objectReferenceValue as TMP_Text;
                TMP_Text objective = fields.FindProperty("m_objectiveText").objectReferenceValue as TMP_Text;
                if (animal == null || objective == null || objective.font == null)
                {
                    throw new InvalidOperationException("기존 HUD 또는 폰트 참조가 없습니다.");
                }

                Transform canvas = view.transform;
                animal.transform.SetParent(canvas, false);
                Transform old = canvas.Find("LevelUi261105");
                if (old != null)
                {
                    Object.DestroyImmediate(old.gameObject);
                }

                GameObject group = new GameObject("LevelUi261105", typeof(RectTransform));
                group.transform.SetParent(canvas, false);
                RectTransform groupRect = group.GetComponent<RectTransform>();
                groupRect.anchorMin = Vector2.zero;
                groupRect.anchorMax = Vector2.one;
                groupRect.offsetMin = groupRect.offsetMax = Vector2.zero;
                GameObject portrait = new GameObject("내 동물 초상", typeof(RectTransform), typeof(Image));
                portrait.transform.SetParent(group.transform, false);
                var portraitRect = portrait.GetComponent<RectTransform>();
                portraitRect.anchorMin = portraitRect.anchorMax = portraitRect.pivot = new Vector2(0, 0);
                portraitRect.anchoredPosition = new Vector2(30, 30);
                portraitRect.sizeDelta = new Vector2(300, 120);
                portrait.GetComponent<Image>().color = new Color(.2f, .3f, .4f, .95f);
                portrait.GetComponent<Image>().raycastTarget = false;
                animal.transform.SetParent(portrait.transform, false);
                animal.rectTransform.anchorMin = Vector2.zero;
                animal.rectTransform.anchorMax = Vector2.one;
                animal.rectTransform.offsetMin = animal.rectTransform.offsetMax = Vector2.zero;
                animal.alignment = TextAlignmentOptions.Center;
                objective.rectTransform.anchorMin = objective.rectTransform.anchorMax = objective.rectTransform.pivot = new Vector2(.5f, 1);
                objective.rectTransform.anchoredPosition = new Vector2(0, -25);
                objective.rectTransform.sizeDelta = new Vector2(1000, 100);
                objective.alignment = TextAlignmentOptions.Center;
                Button first = UiButton261105(group.transform, "1인칭", new Vector2(1420, -30), objective.font);
                Button third = UiButton261105(group.transform, "3인칭", new Vector2(1650, -30), objective.font);
                string[] names =
                {
                    "따봉",
                    "엑스",
                    "위쪽",
                    "물음표"
                };
                Button[] emojis = new Button[4];
                for (int i = 0; i < 4; i++)
                {
                    emojis[i] = UiButton261105(group.transform, names[i], new Vector2(500 + i * 220, -920), objective.font);
                }

                TMP_Text emojiText = Text(group.transform, "이모지 알림", new Vector2(580, -820), "");
                emojiText.font = objective.font;
                emojiText.raycastTarget = false;
                SetHudRef261105(fields, "m_firstPersonPortrait", portrait);
                SetHudRef261105(fields, "m_emojiText", emojiText);
                SerializedProperty array = fields.FindProperty("m_emojiButtons");
                if (array == null)
                {
                    throw new InvalidOperationException("이모지 배열이 없습니다.");
                }

                array.arraySize = emojis.Length;
                for (int i = 0; i < emojis.Length; i++)
                {
                    array.GetArrayElementAtIndex(i).objectReferenceValue = emojis[i];
                }

                SetHudRef261105(fields, "m_firstPersonButton", first);
                SetHudRef261105(fields, "m_thirdPersonButton", third);
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (!EditorSceneManager.SaveScene(scene))
                {
                    throw new InvalidOperationException("레벨 씬 저장 실패");
                }

                return "레벨 HUD 저장 완료";
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    /// <summary>[기능]: 로컬 HUD 상태를 처리한다. [작성자]: 윤승종</summary>
        private static void SetHudRef261105(SerializedObject fields, string name, Object value)
        {
            SerializedProperty property = fields.FindProperty(name);
            if (property == null)
            {
                throw new InvalidOperationException("HUD 필드 누락: " + name);
            }

            property.objectReferenceValue = value;
        }
    /// <summary>[기능]: 로컬 HUD 상태를 처리한다. [작성자]: 윤승종</summary>
        private static Button UiButton261105(Transform parent, string title, Vector2 position, TMP_FontAsset font)
        {
            Button button = Button(parent, "UI_" + title, position, title);
            TMP_Text label = button.GetComponentInChildren<TMP_Text>();
            label.font = font;
            label.raycastTarget = false;
            button.GetComponent<Image>().color = new Color(.8f, .85f, .9f, 1);
            return button;
        }

}

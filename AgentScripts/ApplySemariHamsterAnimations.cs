using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>[기능]: 햄스터 전용 모션을 승인된 경로에 가져오고 보존 계약을 검사한다. [작성자]: 윤승종</summary>
public static class ApplySemariHamsterAnimations
{
    #region 경로와 계약
    private const string m_root = "/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot";
    private const string m_original = "/Users/woodenshield/Downloads/팀플/hamster_animation/";
    private const string m_source = "Assets/Asset/Game/DesignSource/Character/";
    private const string m_folder = m_source + "Anim/Hamster";
    private const string m_base = "Assets/_Game/Art/Characters/Controllers/Semari_Animal.controller";
    private const string m_override = "Assets/_Game/Art/Characters/Controllers/Semari_Hamster.overrideController";
    private const string m_prefab = "Assets/_Game/Prefabs/Animals/Semari_Hamster.prefab";
    private const string m_output = "Temp/semari-hamster-20261113/";
    private static readonly string[] m_actions = { "Idle", "Walking", "Running", "Jumping", "Running Jump", "Crawling", "Punching", "Kick", "Throw" };
    private static readonly string[] m_hashes = {
        "a569eaf71b734ef00231a64a36928ab5192b230dcc502390fd5b754f002897d8", "16f553ca17b74ab62335632d7aa1feab4725709ae68a686b8100fa29c2d1e362",
        "d19d2efa43228039007a69576440362e60a3e45d15e3704f7404afa71bb76c17", "add4c10a197d35ef9344b332045a7108cb8ef768b08d9c2245443d9a3554bdac",
        "316d30b2b186b2d1617ded64ebac8606f729b9942fec647a9663ef9024584ef1", "b70bb80dac860ef1652f00c6fd1f7f8e32d7029e64e498dfaa790324a16fceeb",
        "26635004944ab86eb02e9ce787c183180222a7ebe22c2aee6707be78989ceb2d", "614ed5bc93a59b463e12245a16a3b2a927650a4bc84bd376a3809eb3b1ef0605",
        "8a3baa045f920899e82635123f43c5aaa2de4f073d0c85b388102972817508f6" };
    #endregion

    #region 적용과 검증
    /// <summary>[기능]: 원본과 보호 파일의 최초 기준만 기록한다. [작성자]: 윤승종</summary>
    public static string Inspect()
    {
        CheckEditor();
        CheckOriginals();
        Directory.CreateDirectory(m_output);
        if (!File.Exists(m_output + "baseline.json"))
        {
            Require(!File.Exists(m_override) && !Directory.Exists(m_folder), "기존 산출물이 있어 최초 기준을 만들 수 없습니다.");
            var paths = new[] { m_base, "Assets/_Game/Prefabs/Animals/Semari_Dog.prefab", "Assets/_Game/Prefabs/Animals/Semari_Cat.prefab", m_source + "Anim/Walking.anim", m_source + "Anim/Walking.controller", "Assets/_Game/Scenes/Level01.unity", m_prefab };
            var hashes = new JObject();
            foreach (string path in paths)
            {
                hashes[path] = Hash(path);
                hashes[path + ".meta"] = Hash(path + ".meta");
            }
            File.WriteAllText(m_output + "baseline.json", hashes.ToString());
            File.Copy(m_prefab, m_output + "hamster-before.prefab");
        }
        CheckPreserved(false);
        return JsonConvert.SerializeObject(new { success = true, originalFiles = 9, baseline = m_output + "baseline.json", mutations = "none except Temp evidence" });
    }

    /// <summary>[기능]: 해시가 같은 원본만 복사하고 import·Override·Animator를 연결한다. [작성자]: 윤승종</summary>
    public static string Apply()
    {
        CheckEditor();
        CheckOriginals();
        Require(File.Exists(m_output + "baseline.json"), "먼저 Inspect를 실행하십시오.");
        if (File.Exists(m_output + "completed.json")) return Validate();
        CheckPreserved(false);
        if (!AssetDatabase.IsValidFolder(m_folder)) AssetDatabase.CreateFolder(m_source + "Anim", "Hamster");
        Avatar avatar = ModelAvatar();
        for (int i = 0; i < m_actions.Length; i++)
        {
            string path = ClipPath(i);
            if (!File.Exists(path)) File.Copy(m_original + Path.GetFileName(path), path);
            Require(Hash(path) == m_hashes[i], "기존 파일/원본 해시 불일치: " + path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = avatar;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = true;
            // 기존 Cat import와 같이 실제 리타게팅된 mixamo.com take만 사용한다.
            ModelImporterClipAnimation[] clips = { importer.defaultClipAnimations.Single(c => c.takeName == "mixamo.com") };
            clips[0].name = ClipName(i);
            clips[0].loopTime = IsLoop(i);
            clips[0].lockRootRotation = true;
            clips[0].lockRootPositionXZ = IsRootXZBaked(i);
            clips[0].keepOriginalPositionY = true;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
        Require(!File.Exists(m_override), "미완료 실행의 Override가 있습니다. 덮어쓰지 않습니다.");
        var controller = new AnimatorOverrideController(AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(m_base));
        controller.name = "Semari_Hamster";
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        controller.GetOverrides(pairs);
        for (int i = 0; i < pairs.Count; i++) pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, ExpectedOverride(pairs[i].Key));
        controller.ApplyOverrides(pairs);
        AssetDatabase.CreateAsset(controller, m_override);
        GameObject root = PrefabUtility.LoadPrefabContents(m_prefab);
        try
        {
            Animator animator = root.transform.Find("HamsterVisual/Model").GetComponent<Animator>();
            Require(animator.runtimeAnimatorController == controller.runtimeAnimatorController && animator.avatar == avatar && !animator.applyRootMotion, "기존 Animator 계약 불일치");
            animator.runtimeAnimatorController = controller;
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
            PrefabUtility.SaveAsPrefabAsset(root, m_prefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        AssetDatabase.SaveAssets();
        string result = Validate();
        File.WriteAllText(m_output + "completed.json", result);
        return result;
    }

    /// <summary>[기능]: 기존 FBX의 XZ Bake 설정만 갱신하며 프리팹과 Controller는 보존한다. [작성자]: 윤승종</summary>
    public static string UpdateRootXZBake()
    {
        CheckEditor();
        CheckOriginals();
        CheckPreserved(true);
        for (int i = 0; i < m_actions.Length; i++)
        {
            string path = ClipPath(i);
            Require(Hash(path) == m_hashes[i], "FBX 원본 해시 불일치: " + path);
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            var clips = importer.clipAnimations;
            Require(clips.Length == 1 && clips[0].name == ClipName(i), "기존 클립 계약 불일치: " + path);
            if (clips[0].lockRootPositionXZ == IsRootXZBaked(i)) continue;
            clips[0].lockRootPositionXZ = IsRootXZBaked(i);
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }
        return Validate();
    }

    /// <summary>[기능]: 프리팹 Model Animator의 각 클립을 9점 샘플링해 Hips 수평 이동량을 반환한다. [작성자]: 윤승종</summary>
    public static string MeasureRootXZ()
    {
        CheckEditor();
        var measurements = new List<object>();
        for (int i = 0; i < m_actions.Length; i++)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(m_prefab);
            PlayableGraph graph = PlayableGraph.Create("HamsterRootXZ");
            try
            {
                Animator animator = root.transform.Find("HamsterVisual/Model").GetComponent<Animator>();
                Require(!animator.applyRootMotion, "프리팹 Root Motion 계약 불일치");
                AnimationClip clip = LoadClip(i);
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var playable = AnimationClipPlayable.Create(graph, clip);
                AnimationPlayableOutput.Create(graph, "Hamster", animator).SetSourcePlayable(playable);
                graph.Play();
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                var samples = new List<Vector3>();
                for (int sample = 0; sample < 9; sample++)
                {
                    playable.SetTime(clip.length * sample / 8.0);
                    graph.Evaluate(0f);
                    samples.Add(hips.position);
                }
                Vector3 start = samples[0];
                float maximum = samples.Max(position => new Vector2(position.x - start.x, position.z - start.z).magnitude);
                measurements.Add(new { motion = m_actions[i], length = clip.length, maximumHorizontalMetres = maximum,
                    lockRootPositionXZ = ((ModelImporter)AssetImporter.GetAtPath(ClipPath(i))).clipAnimations[0].lockRootPositionXZ });
            }
            finally
            {
                graph.Destroy();
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        return JsonConvert.SerializeObject(measurements, Formatting.Indented);
    }

    /// <summary>[기능]: 원본·import·정확한 override 세 쌍·프리팹 단일 필드·보호 바이트를 검사한다. [작성자]: 윤승종</summary>
    public static string Validate()
    {
        CheckEditor();
        CheckOriginals();
        CheckPreserved(true);
        Avatar avatar = ModelAvatar();
        var clips = new List<object>();
        for (int i = 0; i < m_actions.Length; i++)
        {
            string path = ClipPath(i);
            Require(Hash(path) == m_hashes[i], "복사 해시 불일치: " + path);
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            Require(importer != null && importer.animationType == ModelImporterAnimationType.Human && importer.avatarSetup == ModelImporterAvatarSetup.CopyFromOther && importer.sourceAvatar == avatar, "Avatar import 계약 불일치: " + path);
            Require(importer.materialImportMode == ModelImporterMaterialImportMode.None && !importer.importCameras && !importer.importLights && importer.importAnimation, "애니메이션 전용 import 불일치: " + path);
            var definitions = importer.clipAnimations;
            Require(definitions.Length == 1 && definitions[0].name == ClipName(i) && definitions[0].loopTime == IsLoop(i) && definitions[0].lockRootRotation && definitions[0].lockRootPositionXZ == IsRootXZBaked(i) && definitions[0].keepOriginalPositionY, "클립 설정 불일치: " + path);
            AnimationClip clip = LoadClip(i);
            Require(clip.humanMotion && clip.length > 0f && clip.isLooping == IsLoop(i), "실제 클립 불일치: " + path);
            clips.Add(new { path, sha256 = Hash(path), name = clip.name, length = clip.length, loop = clip.isLooping });
        }
        Require(Directory.GetFiles(m_folder, "*.fbx").Length == 9, "FBX 수 불일치");
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(m_override);
        Require(controller != null && controller.runtimeAnimatorController == AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(m_base), "공용 base 불일치");
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        controller.GetOverrides(pairs);
        int count = 0;
        foreach (var pair in pairs)
        {
            Require(pair.Value == ExpectedOverride(pair.Key), "override 불일치: " + pair.Key.name);
            if (pair.Value != null) count++;
        }
        Require(pairs.Count == 5 && count == 3, "고유 슬롯 5개/override 3개 계약 불일치");
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(m_prefab);
        Animator animator = prefab.transform.Find("HamsterVisual/Model").GetComponent<Animator>();
        Require(animator.runtimeAnimatorController == controller && animator.avatar == avatar && !animator.applyRootMotion, "최종 Animator 계약 불일치");
        Require(Vector3.Distance(prefab.transform.Find("HamsterVisual").localScale, Vector3.one * 0.48544553f) < 0.000001f, "시각 스케일 불일치");
        var report = new { success = true, clips, overrideCount = count, uniqueBaseClips = pairs.Count, prefabOnlyControllerChanged = true, protectedBytesUnchanged = true, sourceAvatar = AssetDatabase.AssetPathToGUID(m_source + "Mesh/Cha_Hamster.fbx"), legacyPatchValidate = "expected_failure_for_hamster_controller_equality", tests = "not_run", play = "not_run", build = "not_run", lint = "not_run" };
        string json = JsonConvert.SerializeObject(report, Formatting.Indented);
        File.WriteAllText(m_output + "validate.json", json);
        return json;
    }

    /// <summary>[기능]: 승인된 세 원본 클립만 햄스터 클립으로 치환한다. [작성자]: 윤승종</summary>
    private static AnimationClip ExpectedOverride(AnimationClip original)
    {
        string path = AssetDatabase.GetAssetPath(original);
        if (path == "Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/Idle.anim") return LoadClip(0);
        if (path == m_source + "Anim/Walking.anim") return LoadClip(1);
        if (path == "Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/JumpStart.anim") return LoadClip(3);
        return null;
    }

    /// <summary>[기능]: 미리보기 클립을 제외한 정확한 이름의 subasset 하나를 읽는다. [작성자]: 윤승종</summary>
    private static AnimationClip LoadClip(int i) { return AssetDatabase.LoadAllAssetsAtPath(ClipPath(i)).OfType<AnimationClip>().Single(c => c.name == ClipName(i)); }
    /// <summary>[기능]: FBX 목적지 경로를 반환한다. [작성자]: 윤승종</summary>
    private static string ClipPath(int i) { return m_folder + "/Cha_Hamster@" + m_actions[i] + ".fbx"; }
    /// <summary>[기능]: 공백 없는 승인된 클립 이름을 반환한다. [작성자]: 윤승종</summary>
    private static string ClipName(int i) { return m_actions[i].Replace(" ", "") + "_Hamster"; }
    /// <summary>[기능]: 반복 동작 네 종류를 구분한다. [작성자]: 윤승종</summary>
    private static bool IsLoop(int i) { return i == 0 || i == 1 || i == 2 || i == 5; }
    /// <summary>[기능]: 9점 측정 전후 이동량 비교에 따라 대기·제자리 점프·킥은 자세에 굽는다. [작성자]: 윤승종</summary>
    private static bool IsRootXZBaked(int i) { return i == 0 || i == 3 || i == 7; }
    /// <summary>[기능]: 정본 모델의 유효한 Humanoid Avatar를 반환한다. [작성자]: 윤승종</summary>
    private static Avatar ModelAvatar()
    {
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(m_source + "Mesh/Cha_Hamster.fbx").OfType<Avatar>().Single();
        Require(avatar.isValid && avatar.isHuman && AssetDatabase.AssetPathToGUID(m_source + "Mesh/Cha_Hamster.fbx") == "83f9a3652cc2d2b49b0fce09288cc6fb", "정본 Avatar 불일치");
        return avatar;
    }
    /// <summary>[기능]: 대상 물리 경로와 Editor 준비 상태를 검사한다. [작성자]: 윤승종</summary>
    private static void CheckEditor()
    {
        Require(Path.GetFullPath(Application.dataPath + "/..").TrimEnd('/') == m_root && Application.unityVersion == "6000.3.26f1", "Editor identity 불일치");
        Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating, "Editor 준비 상태 불일치");
    }
    /// <summary>[기능]: Downloads 원본의 고정 SHA-256을 검사한다. [작성자]: 윤승종</summary>
    private static void CheckOriginals()
    {
        Require(Directory.GetFiles(m_original, "Cha_Hamster@*.fbx").Length == 9, "원본 수 불일치");
        for (int i = 0; i < m_actions.Length; i++) Require(Hash(m_original + Path.GetFileName(ClipPath(i))) == m_hashes[i], "Downloads 원본 불일치: " + m_actions[i]);
    }
    /// <summary>[기능]: 보호 바이트와 Controller 참조 외 프리팹 전체 바이트를 기준과 비교한다. [작성자]: 윤승종</summary>
    private static void CheckPreserved(bool isApplied)
    {
        var hashes = JObject.Parse(File.ReadAllText(m_output + "baseline.json"));
        foreach (var pair in hashes)
        {
            if (isApplied && pair.Key == m_prefab) continue;
            Require(Hash(pair.Key) == (string)pair.Value, "보호 파일 변경: " + pair.Key);
        }
        if (!isApplied) return;
        string before = File.ReadAllText(m_output + "hamster-before.prefab");
        string oldReference = "{fileID: 9100000, guid: 21c94cf03176e4c41b8c9d824d85ec8f, type: 2}";
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(m_override);
        string guid;
        long localId;
        Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(controller, out guid, out localId), "Override 식별 실패");
        Require(before.Split(new[] { oldReference }, StringSplitOptions.None).Length == 2, "기존 Controller 참조 수 불일치");
        string expected = before.Replace(oldReference, "{fileID: " + localId + ", guid: " + guid + ", type: 2}");
        Require(File.ReadAllText(m_prefab) == expected, "m_Controller 이외 프리팹 바이트 변경");
    }
    /// <summary>[기능]: 파일 SHA-256을 소문자 hex로 반환한다. [작성자]: 윤승종</summary>
    private static string Hash(string path) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant(); }
    /// <summary>[기능]: 계약 위반 시 변경을 계속하지 않는다. [작성자]: 윤승종</summary>
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException("[ApplySemariHamsterAnimations] " + message); }
    #endregion
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Semari.Adapters.Level;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>[기능]: 승인된 세 캐릭터의 리소스 정리와 표현 자산만 패치하고 보존 계약을 기록한다. [작성자]: 윤승종</summary>
public static class PatchSemariCharacterResources
{
    private const string m_root = "Assets/_Game/";
    private const string m_source = "Assets/Asset/Game/DesignSource/Character/";
    private const string m_output = "Temp/semari-character-resources-20261108/";
    private const string m_controller = m_root + "Art/Characters/Controllers/Semari_Animal.controller";
    private const string m_owner = "Semari.CharacterResources.20261108.v1";
    private static readonly string[] m_names = { "Dog", "Cat", "Hamster" };
    private static readonly string[] m_modelGuids = { "ce35a33ef505504418381b78144a1131", "0513782f90a7bc846ac954babe76c055", "83f9a3652cc2d2b49b0fce09288cc6fb" };
    private static readonly string[] m_duplicateGuids = { "a3de5f4406dcbd64e8760ffd54524c47", "8fbd4fb5ac997ef409812768480f0b75", "5a34b5a667a7e484eb11271b52d5d951" };
    private static readonly float[] m_scales = { 0.5238312f, 0.6856602f, 0.5357945f };
    private static readonly float[] m_offsets = { -0.0157705359f, -0.0104133766f, 0.0003565119f };

    /// <summary>[기능]: 원본 해시·참조·기존 루트 계약을 읽고 최초 기준을 Temp에만 저장한다. [작성자]: 윤승종</summary>
    public static string Inspect()
    {
        CheckEditor();
        CheckOriginals();
        CheckModelSources();
        JObject roots = CaptureRoots();
        string baselinePath = m_output + "prefab-baseline.json";
        if (!File.Exists(baselinePath))
        {
            WriteJson(baselinePath, roots);
            WriteJson(m_output + "prefab-input-hashes.json", PrefabHashes());
        }
        else
        {
            Require(JToken.DeepEquals(JObject.Parse(File.ReadAllText(baselinePath)), roots), "기존 루트 계약이 최초 기준과 다릅니다.");
        }

        var report = new { originalFiles = 38, rootsPreserved = true, duplicateConsumers = DuplicateConsumers(), controllerExists = File.Exists(m_controller), openScenes = OpenScenes() };
        WriteJson(m_output + "inspect.json", report);
        return JsonConvert.SerializeObject(report);
    }

    /// <summary>[기능]: 미연결 사본 세 개 이동·공용 Controller 생성·기존 프리팹 세 개만 패치한다. [작성자]: 윤승종</summary>
    public static string Apply()
    {
        CheckEditor();
        Require(File.Exists(m_output + "prefab-baseline.json"), "Inspect 기준 기록이 필요합니다.");
        CheckOriginals();
        CheckModelSources();
        CheckPrefabInputs();
        Require(JToken.DeepEquals(JObject.Parse(File.ReadAllText(m_output + "prefab-baseline.json")), CaptureRoots()), "루트 계약 변경을 발견했습니다.");
        string[] consumers = DuplicateConsumers();
        Require(consumers.Length == 0, "미연결 사본의 새 참조를 발견했습니다: " + string.Join(", ", consumers));

        for (int i = 0; i < m_names.Length; i++)
        {
            string from = "Assets/_Game/Cha_" + m_names[i] + ".fbx";
            string to = DuplicatePath(m_names[i]);
            if (!File.Exists(from))
            {
                Require(AssetDatabase.AssetPathToGUID(to) == m_duplicateGuids[i], "이동된 사본 GUID 불일치: " + to);
                continue;
            }

            Require(!File.Exists(to) && !File.Exists(to + ".meta"), "사본 이동 목적지가 이미 존재합니다: " + to);
            EnsureFolder(m_source + "Mesh/UnassignedImports");
            Require(AssetDatabase.AssetPathToGUID(from) == m_duplicateGuids[i], "이동 전 GUID 불일치: " + from);
            string error = AssetDatabase.MoveAsset(from, to);
            Require(string.IsNullOrEmpty(error), "MoveAsset 실패: " + error);
            CheckOriginals();
        }

        AnimatorController controller = EnsureController();
        JObject completed = File.Exists(m_output + "prefab-applied-hashes.json") ? JObject.Parse(File.ReadAllText(m_output + "prefab-applied-hashes.json")) : new JObject();
        for (int i = 0; i < m_names.Length; i++)
        {
            string path = PrefabPath(m_names[i]);
            if (completed[path] != null)
            {
                Require((string)completed[path] == Hash(path), "적용 뒤 사용자 프리팹 변경을 발견했습니다: " + path);
                continue;
            }

            PatchPrefab(i, controller);
            completed[path] = Hash(path);
            WriteJson(m_output + "prefab-applied-hashes.json", completed);
            CheckOriginals();
        }

        return Validate();
    }

    /// <summary>[기능]: 원본·GUID·루트·Controller·모델 참조를 자산 읽기만으로 대조한다. [작성자]: 윤승종</summary>
    public static string Validate()
    {
        CheckEditor();
        CheckOriginals();
        CheckModelSources();
        CheckPrefabInputs();
        Require(JToken.DeepEquals(JObject.Parse(File.ReadAllText(m_output + "prefab-baseline.json")), CaptureRoots()), "루트·물리·프로필·마운트 계약이 변경되었습니다.");
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(m_controller);
        object graph = ValidateController(controller);
        var prefabs = new List<object>();
        for (int i = 0; i < m_names.Length; i++)
        {
            string name = m_names[i];
            string path = PrefabPath(name);
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Transform visual = root.transform.Find(name + "Visual");
            Require(visual != null && visual.childCount == 1, "시각 자식/중복 모델 오류: " + name);
            Require(visual.GetComponent<MeshRenderer>() == null && visual.GetComponent<MeshFilter>() == null, "기본 도형 시각이 남았습니다: " + name);
            Transform model = visual.Find("Model");
            Require(model != null && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(model.gameObject) == ModelPath(name), "nested FBX 연결 오류: " + name);
            Require(Vector3.Distance(visual.localScale, Vector3.one * m_scales[i]) < 0.000001f && Vector3.Distance(visual.localPosition, Vector3.up * m_offsets[i]) < 0.000001f && Quaternion.Angle(visual.localRotation, Quaternion.identity) < 0.001f, "시각 크기·접지·방향 오류: " + name);
            Require(model.localPosition == Vector3.zero && model.localScale == Vector3.one && Quaternion.Angle(model.localRotation, Quaternion.identity) < 0.001f, "Model 로컬 보정 중복: " + name);
            Animator[] animators = root.GetComponentsInChildren<Animator>(true);
            Require(animators.Length == 1 && animators[0].gameObject == model.gameObject, "Animator 수/위치 오류: " + name);
            Animator animator = animators[0];
            Require(animator.avatar == ModelAvatar(name) && animator.avatar.isValid && animator.avatar.isHuman && animator.runtimeAnimatorController == controller && !animator.applyRootMotion && animator.updateMode == AnimatorUpdateMode.Normal && animator.cullingMode == AnimatorCullingMode.AlwaysAnimate, "Animator 설정 오류: " + name);
            Require(root.GetComponentsInChildren<Rigidbody>(true).Length == 1 && root.GetComponentsInChildren<Collider>(true).Length == 1, "모델의 추가 물리 컴포넌트 발견: " + name);
            SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Require(skins.Length == 1 && skins[0].sharedMaterials.Length == 1 && skins[0].sharedMaterial == AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(name)), "재질/스킨 슬롯 오류: " + name);
            AnimalAnimationPresenter[] presenters = root.GetComponentsInChildren<AnimalAnimationPresenter>(true);
            Require(presenters.Length == 1 && presenters[0].gameObject == root, "Presenter 중복/위치 오류: " + name);
            var fields = new SerializedObject(presenters[0]);
            Require(fields.FindProperty("m_motor").objectReferenceValue == root.GetComponent<AnimalMotor>() && fields.FindProperty("m_animator").objectReferenceValue == animator && fields.FindProperty("m_capsule").objectReferenceValue == root.GetComponent<CapsuleCollider>() && fields.FindProperty("m_profile").objectReferenceValue == Profile(name), "Presenter 필수 참조 누락: " + name);
            prefabs.Add(new { name, path, guid = AssetDatabase.AssetPathToGUID(path), modelGuid = AssetDatabase.AssetPathToGUID(ModelPath(name)), animator = ObjectKey(animator), avatar = ObjectKey(animator.avatar), material = MaterialPath(name), presenterCount = presenters.Length, modelCount = visual.childCount, rootMotion = animator.applyRootMotion });
        }

        string[] consumers = DuplicateConsumers();
        Require(consumers.Length == 0, "미연결 사본에 소비자가 생겼습니다.");
        var report = new { success = true, originalHashesUnchanged = 38, duplicateGuidsPreserved = m_duplicateGuids, rootContractsPreserved = true, graph, prefabs, duplicateConsumers = consumers, openScenes = OpenScenes(), playModeTests = "not_run", network = "not_run", build = "not_run" };
        WriteJson(m_output + "validate.json", report);
        return JsonConvert.SerializeObject(report);
    }

    /// <summary>[기능]: 지정 경로와 준비된 편집 모드를 확인하고 열린 씬의 미저장 상태를 보호한다. [작성자]: 윤승종</summary>
    private static void CheckEditor()
    {
        string physical = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).TrimEnd(Path.DirectorySeparatorChar).Replace('\\', '/');
        Require(physical == "E:/Unity_workSpace/Projects/GW_Devpirot" && Application.unityVersion == "6000.3.26f1", "Editor 물리 경로/버전 불일치");
        Require(!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !EditorApplication.isUpdating, "Editor가 준비된 편집 상태가 아닙니다.");
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Require(!SceneManager.GetSceneAt(i).isDirty, "미저장 씬을 보존하기 위해 적용을 중단합니다.");
        }
    }

    /// <summary>[기능]: 경로 이동만 허용하여 처음 기록한 원본 38개 파일의 바이트를 대조한다. [작성자]: 윤승종</summary>
    private static void CheckOriginals()
    {
        JArray rows = JArray.Parse(File.ReadAllText(m_output + "original-inventory.json"));
        Require(rows.Count == 38, "원본 inventory 수 불일치");
        foreach (JToken row in rows)
        {
            string original = (string)row["path"];
            string current = original;
            if (original.StartsWith("Assets/_Game/Cha_", StringComparison.Ordinal) && !File.Exists(original))
            {
                current = m_source + "Mesh/UnassignedImports/" + Path.GetFileName(original);
            }

            Require(File.Exists(current) && Hash(current) == (string)row["sha256"], "원본 바이트 변경 또는 누락: " + original);
            if (!current.EndsWith(".meta", StringComparison.Ordinal))
            {
                Require(AssetDatabase.AssetPathToGUID(current) == (string)row["guid"], "원본 GUID 변경: " + current);
            }
        }
    }

    /// <summary>[기능]: 사용자 정본의 기존 Humanoid·Avatar·전용 재질과 다섯 클립 자격을 확인한다. [작성자]: 윤승종</summary>
    private static void CheckModelSources()
    {
        for (int i = 0; i < m_names.Length; i++)
        {
            string name = m_names[i];
            var importer = AssetImporter.GetAtPath(ModelPath(name)) as ModelImporter;
            Require(importer != null && importer.animationType == ModelImporterAnimationType.Human && importer.avatarSetup == ModelImporterAvatarSetup.CreateFromThisModel && AssetDatabase.AssetPathToGUID(ModelPath(name)) == m_modelGuids[i], "정본 모델 importer/GUID 불일치: " + name);
            Avatar avatar = ModelAvatar(name);
            Require(avatar != null && avatar.isValid && avatar.isHuman && Profile(name) != null && Profile(name).IsValid, "정본 Avatar/프로필 불일치: " + name);
            Require(AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(name)) != null, "재질 없음: " + name);
        }

        foreach (string state in new[] { "Idle", "Walk", "JumpStart", "Falling", "Land" })
        {
            AnimationClip clip = Clip(state);
            Require(clip != null && clip.humanMotion && !clip.legacy && AnimationUtility.GetObjectReferenceCurveBindings(clip).Length == 0 && AnimationUtility.GetAnimationEvents(clip).Length == 0, "재사용 클립 자격 불일치: " + state);
        }
    }

    /// <summary>[기능]: 원본 또는 이번 적용 영수증과 달라진 프리팹을 덮어쓰지 않는다. [작성자]: 윤승종</summary>
    private static void CheckPrefabInputs()
    {
        JObject original = JObject.Parse(File.ReadAllText(m_output + "prefab-input-hashes.json"));
        JObject applied = File.Exists(m_output + "prefab-applied-hashes.json") ? JObject.Parse(File.ReadAllText(m_output + "prefab-applied-hashes.json")) : new JObject();
        foreach (string name in m_names)
        {
            string path = PrefabPath(name);
            Require(Hash(path) == (string)(applied[path] ?? original[path]), "사용자가 변경한 프리팹을 보존합니다: " + path);
            Require(Hash(path + ".meta") == (string)original[path + ".meta"], "기존 프리팹 meta 변경 발견: " + path);
        }
    }

    /// <summary>[기능]: 미연결 Generic 사본의 모든 Assets 직접 의존 소비자를 읽는다. [작성자]: 윤승종</summary>
    private static string[] DuplicateConsumers()
    {
        string[] targets = m_duplicateGuids.Select(AssetDatabase.GUIDToAssetPath).ToArray();
        var consumers = new List<string>();
        foreach (string path in AssetDatabase.GetAllAssetPaths())
        {
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) || AssetDatabase.IsValidFolder(path) || targets.Contains(path))
            {
                continue;
            }

            if (AssetDatabase.GetDependencies(path, false).Any(targets.Contains))
            {
                consumers.Add(path);
            }
        }

        return consumers.ToArray();
    }

    /// <summary>[기능]: 처음에만 공용 Controller를 생성하고 이후 소유 표시·기존 그래프를 확인해 재사용한다. [작성자]: 윤승종</summary>
    private static AnimatorController EnsureController()
    {
        AnimatorController existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(m_controller);
        if (existing != null)
        {
            ValidateController(existing);
            return existing;
        }

        Require(!File.Exists(m_controller) && !File.Exists(m_controller + ".meta"), "소유권을 알 수 없는 Controller 목적지 충돌");
        EnsureFolder(m_root + "Art/Characters/Controllers");
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(m_controller);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
        controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
        controller.AddParameter("IsRiding", AnimatorControllerParameterType.Bool);
        AnimatorControllerParameter[] parameters = controller.parameters;
        parameters[2].defaultBool = true;
        controller.parameters = parameters;
        AnimatorControllerLayer[] layers = controller.layers;
        layers[0].defaultWeight = 1;
        controller.layers = layers;
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        var states = new Dictionary<string, AnimatorState>();
        string[] names = { "Idle", "Walk", "JumpStart", "Falling", "Land", "RidingIdle" };
        for (int i = 0; i < names.Length; i++)
        {
            AnimatorState state = machine.AddState(names[i], new Vector3(250 + i % 3 * 240, 60 + i / 3 * 130, 0));
            state.motion = Clip(names[i]);
            state.writeDefaultValues = true;
            states.Add(names[i], state);
        }

        machine.defaultState = states["Idle"];
        AnimatorStateTransition ride = machine.AddAnyStateTransition(states["RidingIdle"]);
        ConfigureTransition(ride);
        ride.AddCondition(AnimatorConditionMode.If, 0, "IsRiding");
        foreach (string name in names)
        {
            if (name != "JumpStart")
            {
                AnimatorStateTransition up = Transition(states[name], states["JumpStart"], false);
                up.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
                up.AddCondition(AnimatorConditionMode.Greater, 0.1f, "VerticalSpeed");
            }

            if (name != "Falling")
            {
                AnimatorStateTransition down = Transition(states[name], states["Falling"], false);
                down.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");
                // Less 조건으로 0.1 이하를 표현하기 위해 바로 다음 float 값을 상한으로 사용한다.
                down.AddCondition(AnimatorConditionMode.Less, 0.10000001f, "VerticalSpeed");
            }
        }

        foreach (string name in new[] { "JumpStart", "Falling" })
        {
            Transition(states[name], states["Land"], false).AddCondition(AnimatorConditionMode.If, 0, "Grounded");
        }

        AnimatorStateTransition walk = Transition(states["Idle"], states["Walk"], false);
        walk.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
        walk.AddCondition(AnimatorConditionMode.Greater, 0.05f, "Speed");
        AnimatorStateTransition idle = Transition(states["Walk"], states["Idle"], false);
        idle.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
        idle.AddCondition(AnimatorConditionMode.Less, 0.03f, "Speed");
        AnimatorStateTransition landWalk = Transition(states["Land"], states["Walk"], true);
        landWalk.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
        landWalk.AddCondition(AnimatorConditionMode.Greater, 0.05f, "Speed");
        AnimatorStateTransition landIdle = Transition(states["Land"], states["Idle"], true);
        landIdle.AddCondition(AnimatorConditionMode.If, 0, "Grounded");
        landIdle.AddCondition(AnimatorConditionMode.Less, 0.050000004f, "Speed");
        Transition(states["RidingIdle"], states["Idle"], false).AddCondition(AnimatorConditionMode.If, 0, "Grounded");
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssetIfDirty(controller);
        AssetImporter owner = AssetImporter.GetAtPath(m_controller);
        owner.userData = m_owner;
        owner.SaveAndReimport();
        controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(m_controller);
        ValidateController(controller);
        return controller;
    }

    /// <summary>[기능]: 공중·이동·착지 전이에 공통 탑승 우선 조건을 연결한다. [작성자]: 윤승종</summary>
    private static AnimatorStateTransition Transition(AnimatorState from, AnimatorState to, bool exitTime)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        ConfigureTransition(transition);
        transition.hasExitTime = exitTime;
        transition.exitTime = 1;
        transition.AddCondition(AnimatorConditionMode.IfNot, 0, "IsRiding");
        return transition;
    }

    /// <summary>[기능]: 전이 시간과 자기 재진입 방지를 고정한다. [작성자]: 윤승종</summary>
    private static void ConfigureTransition(AnimatorStateTransition transition)
    {
        transition.duration = 0.08f;
        transition.hasFixedDuration = true;
        transition.hasExitTime = false;
        transition.canTransitionToSelf = false;
        transition.interruptionSource = TransitionInterruptionSource.SourceThenDestination;
        transition.orderedInterruption = false;
    }

    /// <summary>[기능]: 소유권·상태·파라미터·원본 클립 및 전이 설정을 독립적으로 읽어 보고한다. [작성자]: 윤승종</summary>
    private static object ValidateController(AnimatorController controller)
    {
        Require(controller != null && AssetImporter.GetAtPath(m_controller).userData == m_owner, "Controller 소유권 불일치");
        Require(controller.layers.Length == 1 && controller.layers[0].defaultWeight == 1 && controller.layers[0].avatarMask == null, "Controller Layer 계약 불일치");
        var expected = new Dictionary<string, AnimatorControllerParameterType> { { "Speed", AnimatorControllerParameterType.Float }, { "VerticalSpeed", AnimatorControllerParameterType.Float }, { "Grounded", AnimatorControllerParameterType.Bool }, { "IsRiding", AnimatorControllerParameterType.Bool } };
        Require(controller.parameters.Length == 4 && controller.parameters.All(p => expected.ContainsKey(p.name) && expected[p.name] == p.type), "Controller 파라미터 계약 불일치");
        Require(controller.parameters.Single(p => p.name == "Grounded").defaultBool && !controller.parameters.Single(p => p.name == "IsRiding").defaultBool && controller.parameters.Where(p => p.type == AnimatorControllerParameterType.Float).All(p => p.defaultFloat == 0), "Controller 기본 파라미터 불일치");
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        Require(machine.stateMachines.Length == 0 && machine.states.Length == 6 && machine.defaultState.name == "Idle", "Controller 상태 수/기본 상태 오류");
        string[] names = machine.states.Select(s => s.state.name).OrderBy(n => n).ToArray();
        Require(names.SequenceEqual(new[] { "Falling", "Idle", "JumpStart", "Land", "RidingIdle", "Walk" }), "Controller 상태 이름 오류");
        Require(machine.anyStateTransitions.Length == 1 && machine.anyStateTransitions[0].destinationState.name == "RidingIdle", "탑승 우선 전이 오류");
        var edges = new List<object>();
        foreach (ChildAnimatorState child in machine.states)
        {
            AnimatorState state = child.state;
            Require(state.motion == Clip(state.name) && state.writeDefaultValues, "Controller Motion/WriteDefaults 오류: " + state.name);
            foreach (AnimatorStateTransition transition in state.transitions)
            {
                Require(transition.destinationState != null && !transition.canTransitionToSelf && transition.hasFixedDuration && Mathf.Abs(transition.duration - 0.08f) < 0.000001f, "전이 설정 오류: " + state.name);
                Require(transition.conditions.Any(c => c.parameter == "IsRiding" && c.mode == AnimatorConditionMode.IfNot), "탑승 중 일반 전이를 허용했습니다.");
                Require(transition.hasExitTime == (state.name == "Land" && (transition.destinationState.name == "Idle" || transition.destinationState.name == "Walk")), "착지 exit time 오류");
                edges.Add(new { from = state.name, to = transition.destinationState.name, transition.hasExitTime, conditions = transition.conditions.Select(c => new { c.parameter, mode = c.mode.ToString(), c.threshold }).ToArray() });
            }
        }

        Require(edges.Count == 17, "일반 전이 수 오류");
        return new { path = m_controller, guid = AssetDatabase.AssetPathToGUID(m_controller), owner = m_owner, stateCount = 6, parameterCount = 4, motionCount = 5, anyState = "IsRiding -> RidingIdle", edges };
    }

    /// <summary>[기능]: 기존 시각 자식만 수정하고 원래 물리·게임 루트는 유지한다. [작성자]: 윤승종</summary>
    private static void PatchPrefab(int index, AnimatorController controller)
    {
        string name = m_names[index];
        string path = PrefabPath(name);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Transform visual = root.transform.Find(name + "Visual");
            Require(visual != null && visual.childCount == 0 && root.GetComponent<AnimalAnimationPresenter>() == null, "기존 시각 계층이 기준과 다릅니다: " + name);
            MeshRenderer renderer = visual.GetComponent<MeshRenderer>();
            MeshFilter filter = visual.GetComponent<MeshFilter>();
            Require(renderer != null && filter != null, "기본 도형 시각이 아닙니다: " + name);
            Object.DestroyImmediate(renderer);
            Object.DestroyImmediate(filter);
            visual.localPosition = Vector3.up * m_offsets[index];
            visual.localRotation = Quaternion.identity;
            visual.localScale = Vector3.one * m_scales[index];
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(name)), visual);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;
            Animator animator = model.GetComponent<Animator>();
            Require(animator != null, "정본 모델의 Animator 없음: " + name);
            animator.avatar = ModelAvatar(name);
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Require(skins.Length == 1, "정본 스킨 수 변경: " + name);
            skins[0].sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath(name));
            var presenter = root.AddComponent<AnimalAnimationPresenter>();
            presenter.Configure(root.GetComponent<AnimalMotor>(), animator, Profile(name), root.GetComponent<CapsuleCollider>());
            PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
            Require(success, "프리팹 저장 실패: " + path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        Require(JToken.DeepEquals(JObject.Parse(File.ReadAllText(m_output + "prefab-baseline.json"))[path], CaptureRoot(path)), "패치가 기존 루트 계약을 변경했습니다: " + name);
    }

    /// <summary>[기능]: 기존 루트와 볼주머니의 fileID·직렬화 값으로 보존 계약을 만든다. [작성자]: 윤승종</summary>
    private static JObject CaptureRoot(string path)
    {
        GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Require(root != null, "기존 프리팹 없음: " + path);
        var result = new JObject { ["root"] = ObjectKey(root), ["gameObject"] = SerializedValues(root, true), ["components"] = new JObject() };
        var components = (JObject)result["components"];
        foreach (Component component in root.GetComponents<Component>())
        {
            Require(component != null, "기존 루트 스크립트 누락: " + path);
            if (component is AnimalAnimationPresenter)
            {
                continue;
            }

            components[ObjectKey(component)] = SerializedValues(component, false);
        }

        Transform pouch = root.transform.Find("KeyPouch");
        if (pouch != null)
        {
            var fields = new JObject { ["gameObject"] = SerializedValues(pouch.gameObject, false) };
            foreach (Component component in pouch.GetComponents<Component>())
            {
                fields[ObjectKey(component)] = SerializedValues(component, false);
            }

            result["pouch"] = fields;
        }

        return result;
    }

    /// <summary>[기능]: 세 기존 루트 계약을 경로 키로 수집한다. [작성자]: 윤승종</summary>
    private static JObject CaptureRoots()
    {
        var result = new JObject();
        foreach (string name in m_names)
        {
            string path = PrefabPath(name);
            result[path] = CaptureRoot(path);
        }

        return result;
    }

    /// <summary>[기능]: 인스턴스ID 대신 영구 GUID/fileID를 써서 직렬화 필드를 비교한다. [작성자]: 윤승종</summary>
    private static JObject SerializedValues(Object target, bool skipComponents)
    {
        var result = new JObject();
        var serialized = new SerializedObject(target);
        SerializedProperty property = serialized.GetIterator();
        while (property.Next(true))
        {
            if (skipComponents && (property.propertyPath == "m_Component" || property.propertyPath.StartsWith("m_Component.", StringComparison.Ordinal)))
            {
                continue;
            }

            string value;
            switch (property.propertyType)
            {
                case SerializedPropertyType.ObjectReference: value = ObjectKey(property.objectReferenceValue); break;
                case SerializedPropertyType.Integer: value = property.longValue.ToString(CultureInfo.InvariantCulture); break;
                case SerializedPropertyType.Enum:
                case SerializedPropertyType.ArraySize:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.Character: value = property.intValue.ToString(CultureInfo.InvariantCulture); break;
                case SerializedPropertyType.Boolean: value = property.boolValue.ToString(); break;
                case SerializedPropertyType.Float: value = property.doubleValue.ToString("R", CultureInfo.InvariantCulture); break;
                case SerializedPropertyType.String: value = property.stringValue; break;
                case SerializedPropertyType.Vector2: value = property.vector2Value.ToString("R"); break;
                case SerializedPropertyType.Vector3: value = property.vector3Value.ToString("R"); break;
                case SerializedPropertyType.Vector4: value = property.vector4Value.ToString("R"); break;
                case SerializedPropertyType.Quaternion: value = property.quaternionValue.ToString("R"); break;
                case SerializedPropertyType.Color: value = property.colorValue.ToString("R"); break;
                case SerializedPropertyType.Bounds: value = property.boundsValue.ToString("R"); break;
                case SerializedPropertyType.Rect: value = property.rectValue.ToString("R"); break;
                default: value = property.propertyType.ToString(); break;
            }

            result[property.propertyPath] = value;
        }

        return result;
    }

    /// <summary>[기능]: 기존 prefab/meta 파일 해시를 수집한다. [작성자]: 윤승종</summary>
    private static JObject PrefabHashes()
    {
        var result = new JObject();
        foreach (string name in m_names)
        {
            string path = PrefabPath(name);
            result[path] = Hash(path);
            result[path + ".meta"] = Hash(path + ".meta");
        }

        return result;
    }

    /// <summary>[기능]: 대상 Unity 객체의 영구 식별자를 반환한다. [작성자]: 윤승종</summary>
    private static string ObjectKey(Object target)
    {
        if (target == null)
        {
            return "null";
        }

        Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target, out string guid, out long fileId), "영구 객체 식별자 조회 실패: " + target.name);
        return guid + ":" + fileId.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>[기능]: 파일 바이트의 SHA-256를 계산한다. [작성자]: 윤승종</summary>
    private static string Hash(string path)
    {
        using (var sha = SHA256.Create())
        using (var input = File.OpenRead(path))
        {
            return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }
    }

    /// <summary>[기능]: 승인된 자산 부모 폴더만 Unity GUID를 부여하며 생성한다. [작성자]: 윤승종</summary>
    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        Require(!string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, Path.GetFileName(path))), "폴더 생성 실패: " + path);
    }

    /// <summary>[기능]: 열린 사용자 씬의 경로와 dirty를 읽는다. [작성자]: 윤승종</summary>
    private static object[] OpenScenes()
    {
        var scenes = new List<object>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            scenes.Add(new { scene.path, scene.isDirty, scene.isLoaded });
        }

        return scenes.ToArray();
    }

    /// <summary>[기능]: 기존 모델에서 자기 Humanoid Avatar를 읽는다. [작성자]: 윤승종</summary>
    private static Avatar ModelAvatar(string name) => AssetDatabase.LoadAllAssetsAtPath(ModelPath(name)).OfType<Avatar>().SingleOrDefault();

    /// <summary>[기능]: 기존 동물 프로필을 읽는다. [작성자]: 윤승종</summary>
    private static AnimalProfile Profile(string name) => AssetDatabase.LoadAssetAtPath<AnimalProfile>(m_root + "Data/Animals/" + name + "Profile.asset");

    /// <summary>[기능]: 기존 플레이어블 프리팹 경로를 반환한다. [작성자]: 윤승종</summary>
    private static string PrefabPath(string name) => m_root + "Prefabs/Animals/Semari_" + name + ".prefab";

    /// <summary>[기능]: 사용자 정본 모델 경로를 반환한다. [작성자]: 윤승종</summary>
    private static string ModelPath(string name) => m_source + "Mesh/Cha_" + name + ".fbx";

    /// <summary>[기능]: 기존 전용 재질 경로를 반환한다. [작성자]: 윤승종</summary>
    private static string MaterialPath(string name) => m_source + "Material/Cha_" + name + "_M.mat";

    /// <summary>[기능]: 미연결 사본의 승인된 이동 목적지를 반환한다. [작성자]: 윤승종</summary>
    private static string DuplicatePath(string name) => m_source + "Mesh/UnassignedImports/Cha_" + name + ".fbx";

    /// <summary>[기능]: 상태별 원본 클립을 복제 없이 직접 읽는다. [작성자]: 윤승종</summary>
    private static AnimationClip Clip(string state)
    {
        string path = state == "Walk" ? m_source + "Anim/Walking.anim" : "Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/" + (state == "RidingIdle" ? "Idle" : state) + ".anim";
        return AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
    }

    /// <summary>[기능]: 조사·검증 영수증을 승인된 Temp 폴더에만 기록한다. [작성자]: 윤승종</summary>
    private static void WriteJson(string path, object value)
    {
        Directory.CreateDirectory(m_output);
        File.WriteAllText(path, JsonConvert.SerializeObject(value, Formatting.Indented));
    }

    /// <summary>[기능]: 계약 실패 시 자산을 추측 덮어쓰지 않고 작업을 중단한다. [작성자]: 윤승종</summary>
    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException("[PatchSemariCharacterResources] " + message);
        }
    }
}

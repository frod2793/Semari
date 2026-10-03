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

/// <summary>[기능]: 독립 물리 Preview 씬의 Native 발 IK와 실제 스킨 접지·swing·해제를 비저장 검증합니다.</summary>
public static class VerifyTerrainFootIK
{
    /// <summary>[기능]: 씬 활성화와 물리 API를 독립 호출하여 EditMode/CLI setup 실패 원인만 기록합니다.</summary>
    public static async System.Threading.Tasks.Task<object> InspectSetup()
    {
        if (EditorApplication.isPlaying) { throw new InvalidOperationException("EditMode setup 진단만 허용합니다."); }
        string output = "/tmp/gw-foot-ik/setup-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        Directory.CreateDirectory(output);
        var originalActive = SceneManager.GetActiveScene();
        var originalScenes = Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i))
            .Select(scene => new { scene, dirty = scene.isDirty, roots = scene.GetRootGameObjects().Select(go => go.GetInstanceID()).OrderBy(id => id).ToArray() }).ToArray();
        var observations = new List<object>();
        var editorSetter = typeof(EditorSceneManager).GetMethod("SetActiveScene", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy,
            null, new[] { typeof(Scene) }, null);
        observations.Add(new { stage = "entry", context = Context(), scene = SceneInfo(originalActive),
            editorSetActiveSceneAvailable = editorSetter != null, editorSetActiveSceneDeclaringType = editorSetter?.DeclaringType?.FullName });
        foreach (bool preview in new[] { false, true })
        {
            Scene scene = default;
            try
            {
                scene = preview ? EditorSceneManager.NewPreviewScene() : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                observations.Add(new { stage = "created", preview, context = Context(), scene = SceneInfo(scene) });
                observations.Add(new { stage = "setActiveRuntime", preview,
                    result = Read(() => SceneManager.SetActiveScene(scene)), scene = SceneInfo(scene) });
                observations.Add(new { stage = "setActiveEditor", preview,
                    result = Read(() => editorSetter == null ? (object)"API unavailable" : editorSetter.Invoke(null, new object[] { scene })), scene = SceneInfo(scene) });
                // 물리 동기화도 별도 호출하여 단락 평가가 어느 조건의 결과도 숨기지 않도록 합니다.
                observations.Add(new { stage = "syncTransforms", preview,
                    result = Read(() => { Physics.SyncTransforms(); return true; }), scene = SceneInfo(scene) });
                var tick = new System.Threading.Tasks.TaskCompletionSource<bool>();
                EditorApplication.CallbackFunction callback = () => tick.TrySetResult(true);
                EditorApplication.delayCall += callback;
                bool editorTick;
                try { editorTick = await System.Threading.Tasks.Task.WhenAny(tick.Task, System.Threading.Tasks.Task.Delay(3000)) == tick.Task; }
                finally { EditorApplication.delayCall -= callback; }
                observations.Add(new { stage = "afterEditorTick", preview, editorTick, waitOutcome = editorTick ? "callback" : "timeout", timeoutMs = 3000, context = Context(), scene = SceneInfo(scene) });
                observations.Add(new { stage = "setActiveAfterTick", preview,
                    result = Read(() => SceneManager.SetActiveScene(scene)), scene = SceneInfo(scene) });
            }
            catch (Exception error) { observations.Add(new { stage = "setupException", preview, error = error.ToString() }); }
            finally
            {
                observations.Add(new { stage = "restoreActive", preview,
                    result = Read(() => originalActive.IsValid() && originalActive.isLoaded && SceneManager.SetActiveScene(originalActive)) });
                if (scene.IsValid())
                {
                    observations.Add(new { stage = "closeOwnedScene", preview, result = Read(() => {
                        if (preview) { EditorSceneManager.ClosePreviewScene(scene); return true; }
                        return EditorSceneManager.CloseScene(scene, true);
                    }) });
                }
            }
        }
        bool scenesPreserved = SceneManager.sceneCount == originalScenes.Length && SceneManager.GetActiveScene().Equals(originalActive)
            && originalScenes.All(item => item.scene.IsValid() && item.scene.isLoaded && item.scene.isDirty == item.dirty
                && item.scene.GetRootGameObjects().Select(go => go.GetInstanceID()).OrderBy(id => id).SequenceEqual(item.roots));
        string reportPath = output + "/diagnostic.json";
        File.WriteAllText(reportPath, JsonConvert.SerializeObject(new { assetsModified = false, scenesPreserved, observations,
            note = "콜라이더/캐릭터/IK를 만들거나 실행하지 않은 setup API 진단. 원래 씬 저장·재열기·PlayMode 진입 없음." }, Formatting.Indented));
        return new { reportPath, assetsModified = false, scenesPreserved };

        object Read(Func<object> call)
        {
            try { return new { ok = true, value = call() }; }
            catch (Exception error) { return new { ok = false, error = error.ToString() }; }
        }
        object Context() => new {
            EditorApplication.isPlaying, EditorApplication.isPlayingOrWillChangePlaymode, EditorApplication.isCompiling, EditorApplication.isUpdating,
            Application.isBatchMode, threadId = System.Threading.Thread.CurrentThread.ManagedThreadId,
            synchronizationContext = System.Threading.SynchronizationContext.Current?.GetType().FullName,
            sceneCount = SceneManager.sceneCount, activeHandle = SceneManager.GetActiveScene().handle.ToString(),
            prefabStage = Read(() => {
                var stage = PrefabStageUtility.GetCurrentPrefabStage();
                return stage == null ? null : (object)new { stage.assetPath, scene = SceneInfo(stage.scene) };
            }),
            defaultPhysics = Read(() => { var physics = Physics.defaultPhysicsScene; return new { text = physics.ToString(), hash = physics.GetHashCode(), valid = physics.IsValid() }; })
        };
        object SceneInfo(Scene scene) => new {
            handle = scene.handle.ToString(), activeEqualsScene = SceneManager.GetActiveScene().Equals(scene), valid = scene.IsValid(),
            loaded = Read(() => scene.isLoaded), name = Read(() => scene.name), dirty = Read(() => scene.isDirty),
            preview = Read(() => EditorSceneManager.IsPreviewScene(scene)), activeHandle = SceneManager.GetActiveScene().handle.ToString(),
            physics = Read(() => { var physics = scene.GetPhysicsScene(); return new {
                text = physics.ToString(), hash = physics.GetHashCode(), valid = physics.IsValid(), isDefault = physics.Equals(Physics.defaultPhysicsScene) }; })
        };
    }

    public static object Run() => RunCore(false, false);
    public static object InspectTerrainVisuals() => RunCore(true, false, false, true);
    public static object InspectTerrainResiduals() => RunCore(true, false, true);
    public static object InspectCalibratedCandidates() => RunCore(true, false);
    public static object SaveCalibratedCandidates() => RunCore(true, true);

    private static object RunCore(bool calibrate, bool save, bool residuals = false, bool visuals = false)
    {
        if (EditorApplication.isPlaying) { throw new InvalidOperationException("편집 모드에서 실행하세요."); }
        string output = "/tmp/gw-foot-ik/" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        Directory.CreateDirectory(output);
        var calibrations = new List<object>();
        var measured = new Dictionary<string, (Avatar avatar, Quaternion[] rotations)>();
        var reports = new List<object>(); var failures = new List<string>(); var observationFailures = new List<string>();
        var originalScenes = Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i))
            .Select(scene => new { scene, dirty = scene.isDirty, roots = scene.GetRootGameObjects().Select(go => go.GetInstanceID()).OrderBy(id => id).ToArray() }).ToArray();
        var originalActive = SceneManager.GetActiveScene();
        foreach (string character in new[] { "Cat", "Dog" })
        {
            try { reports.Add(Measure(character, failures, calibrate, calibrations, measured, residuals, visuals, output)); }
            catch (Exception error) { observationFailures.Add(character + ": setup/관측 오류: " + error); }
        }
        bool scenesPreserved = SceneManager.sceneCount == originalScenes.Length && SceneManager.GetActiveScene().Equals(originalActive)
            && originalScenes.All(item => item.scene.IsValid() && item.scene.isLoaded && item.scene.isDirty == item.dirty
                && item.scene.GetRootGameObjects().Select(go => go.GetInstanceID()).OrderBy(id => id).SequenceEqual(item.roots));
        if (!scenesPreserved) { observationFailures.Add("기존 씬/활성 씬/dirty/루트 목록 보존 검사 실패"); }
        string reportPath = output + "/diagnostic.json";
        File.WriteAllText(reportPath, JsonConvert.SerializeObject(new { assetsModified = false, scenesPreserved, calibrations, reports, failures, observationFailures,
            note = "EditMode Preview 씬/독립 PhysicsScene/활성 씬 변경 없음/Native 콜백/실제 BakeMesh. 네트워크 및 실제 게임 프레임 검증은 별도입니다. 평지 기존 Native68은 별도 재발 검사합니다. raycastMilliseconds는 PhysicsScene.Raycast 호출 시간만 포함하며 필터/스킨/solver 전체 비용이 아닙니다." }, Formatting.Indented));
        if (failures.Count > 0 || observationFailures.Count > 0)
        { throw new InvalidOperationException("발 IK 검증: 관측 오류=" + observationFailures.Count + ", 계약 실패=" + failures.Count + ": " + reportPath + "\n" + string.Join("\n", observationFailures.Concat(failures))); }
        if (save)
        {
            foreach (var item in measured)
            {
                string path = "Assets/_Game/Prefabs/Players/Player_" + item.Key + ".prefab";
                var prefab = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var view = prefab.GetComponentInChildren<PlayerAnimationView>(true);
                    var animator = prefab.GetComponentInChildren<Animator>(true);
                    if (animator.avatar != item.Value.avatar) { throw new InvalidOperationException("저장 전 Avatar 변경: " + path); }
                    SetCalibration(view, animator, item.Value.rotations);
                    PrefabUtility.SaveAsPrefabAsset(prefab, path, out bool success);
                    if (!success) { throw new InvalidOperationException("calibration 저장 실패: " + path); }
                }
                finally { PrefabUtility.UnloadPrefabContents(prefab); }
            }
            File.WriteAllText(output + "/saved.json", JsonConvert.SerializeObject(new { assetsModified = true,
                fields = new[] { "m_footCalibrationAvatar", "m_leftFootCalibrationBone", "m_rightFootCalibrationBone", "m_leftFootGoalToBone", "m_rightFootGoalToBone" }, characters = measured.Keys.ToArray() }, Formatting.Indented));
        }
        return new { reportPath, assetsModified = save, failureCount = failures.Count };
    }

    private static void SetCalibration(PlayerAnimationView view, Animator animator, Quaternion[] rotations)
    {
        var serialized = new SerializedObject(view);
        serialized.FindProperty("m_footCalibrationAvatar").objectReferenceValue = animator.avatar;
        serialized.FindProperty("m_leftFootCalibrationBone").objectReferenceValue = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
        serialized.FindProperty("m_rightFootCalibrationBone").objectReferenceValue = animator.GetBoneTransform(HumanBodyBones.RightFoot);
        serialized.FindProperty("m_leftFootGoalToBone").quaternionValue = rotations[0];
        serialized.FindProperty("m_rightFootGoalToBone").quaternionValue = rotations[1];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static object Measure(string character, List<string> failures, bool calibrate, List<object> calibrations,
        Dictionary<string, (Avatar avatar, Quaternion[] rotations)> measured, bool residuals, bool visuals, string output)
    {
        // 실제 InspectSetup에서 확인한 EditMode 독립 물리 씬. Preview는 활성화하지 않습니다.
        Vector3 arenaOrigin = Vector3.zero;
        var originalActive = SceneManager.GetActiveScene();
        var scene = EditorSceneManager.NewPreviewScene();
        var meshes = new List<Mesh>(); var materials = new List<Material>();
        try
        {
            if (!scene.IsValid() || !scene.isLoaded || !EditorSceneManager.IsPreviewScene(scene))
            { throw new InvalidOperationException("검증 Preview 씬 초기화 실패"); }
            var physicsScene = scene.GetPhysicsScene();
            if (!physicsScene.IsValid() || physicsScene.Equals(Physics.defaultPhysicsScene))
            { throw new InvalidOperationException("검증 Preview 독립 물리 씬 초기화 실패: " + physicsScene); }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Players/Player_" + character + ".prefab");
            var model = Object.Instantiate(prefab); SceneManager.MoveGameObjectToScene(model, scene);
            model.transform.SetPositionAndRotation(arenaOrigin, Quaternion.identity);
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) { behaviour.enabled = false; }
            foreach (var body in model.GetComponentsInChildren<Rigidbody>(true)) { body.isKinematic = true; }
            var view = model.GetComponentInChildren<PlayerAnimationView>(true);
            var animator = model.GetComponentInChildren<Animator>(true);
            var bridge = model.GetComponentInChildren<NetworkCharacterBridge>(true);
            Invoke(view, "Awake"); animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var relay = animator.gameObject.AddComponent<EditModeIKRelay>(); relay.Bind(view, animator);
            animator.Rebind();
            var floor = Box("Ground", new Vector3(0f, -.05f, 0f), new Vector3(3f, .1f, 10f));
            var step = Box("Step", new Vector3(-.18f, .03f, 0f), new Vector3(.36f, .06f, 1f));
            var trigger = Box("IgnoredTrigger", new Vector3(0f, .04f, 0f), new Vector3(1f, .04f, 1f)); trigger.isTrigger = true;
            var self = Box("IgnoredSelf", new Vector3(0f, .04f, 0f), new Vector3(1f, .04f, 1f)); self.transform.SetParent(model.transform, true);
            step.enabled = false; trigger.enabled = false; self.enabled = false;
            Physics.SyncTransforms();
            if (calibrate)
            {
                var rotations = CalibrateRotation(animator, relay, character, calibrations,
                    (posture, phase) => Evaluate(posture, phase, 1f, true, false, false, false), residuals);
                SetCalibration(view, animator, rotations);
                measured.Add(character, (animator.avatar, rotations));
            }
            Evaluate(0, 0f, 0f, true, false, false, true);
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.gameObject.activeInHierarchy).ToArray();
            foreach (var skin in skins) { meshes.Add(new Mesh()); }
            var feet = new[] { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };
            var vertices = new List<(int skin, int vertex, int side, float y)>();
            for (int skin = 0; skin < skins.Length; skin++)
            {
                skins[skin].BakeMesh(meshes[skin]); var baked = meshes[skin].vertices;
                var counts = skins[skin].sharedMesh.GetBonesPerVertex(); var weights = skins[skin].sharedMesh.GetAllBoneWeights();
                int offset = 0;
                for (int vertex = 0; vertex < baked.Length; vertex++)
                {
                    for (int side = 0; side < 2; side++)
                    {
                        float weight = 0f;
                        for (int influence = 0; influence < counts[vertex]; influence++)
                        {
                            var item = weights[offset + influence]; var bone = skins[skin].bones[item.boneIndex];
                            if (bone != null && bone.IsChildOf(feet[side])) { weight += item.weight; }
                        }
                        if (weight >= .5f) { vertices.Add((skin, vertex, side, skins[skin].transform.TransformPoint(baked[vertex]).y)); }
                    }
                    offset += counts[vertex];
                }
            }
            var bands = Enumerable.Range(0, 2).Select(side => {
                var values = vertices.Where(v => v.side == side).Select(v => v.y).ToArray();
                return values.Min() + (values.Max() - values.Min()) * .15f;
            }).ToArray();
            Camera camera = null;
            if (visuals)
            {
                var cameraObject = new GameObject("Terrain evidence camera", typeof(Camera)); SceneManager.MoveGameObjectToScene(cameraObject, scene);
                camera = cameraObject.GetComponent<Camera>(); camera.enabled = false; camera.scene = scene;
                camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
                camera.orthographic = true; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.18f, .2f, .23f);
                var lightObject = new GameObject("Terrain evidence light", typeof(Light)); SceneManager.MoveGameObjectToScene(lightObject, scene);
                var light = lightObject.GetComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.4f;
                light.transform.rotation = Quaternion.Euler(45, -30, 0);
            }
            var cases = new List<object>();
            foreach (string name in visuals ? new[] { "slope", "step", "edgeFront", "edgeBack" } : residuals ? new[] { "slope", "step", "edgeBack" } : new[] { "flat", "slope", "step", "edgeFront", "edgeBack", "meshReplacement", "noGround", "self", "trigger", "airborne", "jump", "freeFall", "disable", "excludedCharacter" })
            foreach (int posture in new[] { 0, 1 })
            foreach (float phase in new[] { 0f, .25f, .5f, .75f })
            {
                floor.enabled = name != "noGround" && name != "self" && name != "trigger";
                floor.transform.SetPositionAndRotation(arenaOrigin + new Vector3(0f, -.05f, 0f), Quaternion.identity);
                step.transform.position = arenaOrigin + new Vector3(-.18f, .03f, 0f); step.transform.localScale = new Vector3(.36f, .06f, 1f);
                if (name == "edgeFront" || name == "edgeBack")
                { step.transform.position = arenaOrigin + new Vector3(-.18f, .03f, name == "edgeFront" ? .15f : -.15f); step.transform.localScale = new Vector3(.36f, .06f, .3f); }
                step.enabled = name == "step" || name == "edgeFront" || name == "edgeBack" || name == "meshReplacement" || name == "airborne" || name == "jump" || name == "freeFall" || name == "disable" || name == "excludedCharacter";
                trigger.enabled = name == "trigger"; self.enabled = name == "self";
                Vector3 normal = Vector3.up, point = Vector3.zero;
                if (name == "slope")
                {
                    var rotation = Quaternion.Euler(0f, 0f, 10f); normal = rotation * Vector3.up; point = Vector3.up * .04f;
                    floor.transform.SetPositionAndRotation(arenaOrigin + point - normal * .05f, rotation);
                }
                if (visuals) { step.GetComponent<Renderer>().enabled = step.enabled; }
                Physics.SyncTransforms();
                var serializedBridge = new SerializedObject(bridge);
                serializedBridge.FindProperty("m_characterId").intValue = name == "excludedCharacter" ? 0 : character == "Cat" ? 1 : 2;
                serializedBridge.ApplyModifiedPropertiesWithoutUndo();
                bool grounded = name != "airborne", jump = name == "jump", fall = name == "freeFall";
                // 같은 위상의 무보정 스킨과 비교하여 원래 포즈의 발 들기를 검사합니다.
                Evaluate(posture, phase, 1f, grounded, jump, fall, false);
                var before = Sample(false);
                bool edge = name == "edgeFront" || name == "edgeBack";
                var fkVertices = residuals || edge ? SkinVertices() : null;
                object edgeGeometry = null;
                if (edge)
                {
                    var probePoints = ((Vector3[][])typeof(PlayerAnimationView).GetField("m_footProbePoints", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view))[0]
                        .Select(feet[0].TransformPoint).ToArray();
                    int originalHits = CountStepHits();
                    var soleZ = Enumerable.Range(0, vertices.Count).Where(i => vertices[i].side == 0 && vertices[i].y <= bands[0]).Select(i => fkVertices[i].z).ToArray();
                    float boundary = (soleZ.Min() + soleZ.Max()) * .5f;
                    step.transform.position = new Vector3(feet[0].position.x, arenaOrigin.y + .03f, boundary + (name == "edgeFront" ? .15f : -.15f));
                    Physics.SyncTransforms();
                    int alignedHits = CountStepHits();
                    edgeGeometry = new { originalHits, alignedHits, soleZMin = soleZ.Min(), soleZMax = soleZ.Max(), boundary,
                        stepCenter = V(step.transform.position), stepSize = V(step.bounds.size), probes = probePoints.Select(V).ToArray() };
                    if (alignedHits == 0) { throw new InvalidOperationException("발 경계 fixture에 probe가 닿지 않음: " + character + "/" + name + "/" + posture + "/" + phase); }
                    int CountStepHits() => probePoints.Count(p => step.Raycast(new Ray(p + Vector3.up, Vector3.down), out var hit, 2f));
                }
                var fkBones = residuals ? FootBones() : null;
                var traces = new PlayerAnimationView.TerrainFootObservation?[2];
                object[] callbackSkin = new object[2], callbackBones = new object[2];
                var callbackCache = new float[2];
                if (residuals) { view.TerrainFootDiagnostics = (side, trace) => {
                    traces[side] = trace; callbackBones[side] = FootBones();
                    var points = ((Vector3[][])typeof(PlayerAnimationView).GetField("m_footSkinPoints", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view))[side];
                    callbackCache[side] = points.Min(p => Vector3.Dot(feet[side].TransformPoint(p) - trace.GroundPoint, trace.GroundNormal));
                    callbackSkin[side] = PlaneSkin(SkinVertices(), side, trace.GroundPoint, trace.GroundNormal);
                }; }
                if (name == "meshReplacement")
                {
                    var replacement = Object.Instantiate(skins[0].sharedMesh); meshes.Add(replacement);
                    skins[0].sharedMesh = replacement;
                }
                Evaluate(posture, phase, 1f, grounded, jump, fall, true, name == "disable");
                var after = Sample(true);
                view.TerrainFootDiagnostics = null;
                object residual = null;
                if (residuals)
                {
                    var actualVertices = SkinVertices();
                    var cached = (Vector3[][])typeof(PlayerAnimationView).GetField("m_footSkinPoints", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
                    residual = new { fkBones, solverBones = FootBones(), feet = Enumerable.Range(0, 2).Select(side => {
                        if (!traces[side].HasValue) { return null; }
                        var t = traces[side].Value; var foot = feet[side];
                        var expectedRotation = t.AppliedRotation * t.FootRotation;
                        float actualCache = cached[side].Min(p => Vector3.Dot(foot.TransformPoint(p) - t.GroundPoint, t.GroundNormal));
                        return new { side, slopeBlend = t.RotationWeight, nativeRotationWeight = t.NativeRotationWeight, t.Sole, t.Lift, t.RotatedBottom, t.PredictedClearance,
                            groundPoint = V(t.GroundPoint), groundNormal = V(t.GroundNormal),
                            supportSkin = V(t.SupportSkin), supportPoint = V(t.SupportPoint), supportNormal = V(t.SupportNormal), t.SupportCount, t.SupportIsSole, t.RequiredClearance,
                            groundNormalAngle = Vector3.Angle(Vector3.up, t.GroundNormal),
                            inputFoot = V(t.FootPosition), inputRotation = Q(t.FootRotation), targetFoot = V(t.TargetFoot),
                            fullNormalRotation = Q(t.NormalRotation), appliedRotation = Q(t.AppliedRotation), targetGoalRotation = Q(t.TargetGoalRotation),
                            expectedBoneRotation = Q(expectedRotation), solverRotation = Q(foot.rotation),
                            solverRotationErrorDegrees = Quaternion.Angle(expectedRotation, foot.rotation),
                            actualRotationFromInputDegrees = Quaternion.Angle(t.FootRotation, foot.rotation), callbackBones = callbackBones[side],
                            solverPositionError = Vector3.Distance(t.TargetFoot, foot.position),
                            baselineSkinOnChosenPlane = PlaneSkin(fkVertices, side, t.GroundPoint, t.GroundNormal),
                            callbackSkinOnChosenPlane = callbackSkin[side], actualSkinOnChosenPlane = PlaneSkin(actualVertices, side, t.GroundPoint, t.GroundNormal),
                            actualSkinOnSupportPlane = PlaneSkin(actualVertices, side, t.SupportPoint, t.SupportNormal),
                            cacheOnSolverBonePlane = actualCache,
                            cacheOnInputBonePlane = callbackCache[side] };
                    }).ToArray() };
                }
                var weights = ((float[])typeof(PlayerAnimationView).GetField("m_terrainFootWeights", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view)).ToArray();
                bool release = name != "step" && name != "slope" && name != "edgeFront" && name != "edgeBack" && name != "meshReplacement";
                bool valid = relay.CallbackCount > 0 && relay.LastError == null && animator.isInitialized;
                bool weightsPass = release ? weights.All(w => w == 0f) : weights.Any(w => w > 0f);
                bool contactPass = true, swingPass = true;
                if (!release)
                {
                    for (int side = 0; side < 2; side++)
                    {
                        bool stance = Mathf.Repeat(phase + side * .5f, 1f) < .56f;
                        if (after.foot[side] < -.005f || (stance && after.sole[side] > .01f)) { contactPass = false; }
                        if (!stance && after.sole[side] < before.sole[side] - .005f) { swingPass = false; }
                    }
                }
                float unchanged = Enumerable.Range(0, 2).Max(side => Vector3.Distance(before.pivots[side], after.pivots[side]));
                bool cachePass = name != "meshReplacement" || ((Mesh[])typeof(PlayerAnimationView).GetField("m_footMeshes", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view))[0] == skins[0].sharedMesh;
                float pelvisShift = Vector3.Distance(before.hips, after.hips);
                bool pass = cachePass && valid && weightsPass && contactPass && swingPass && pelvisShift <= .001f && (!release || unchanged <= .001f);
                if (!pass) { failures.Add(character + "/" + name + "/" + posture + "/" + phase + ": native=" + valid + " weights=" + weightsPass + " contact=" + contactPass + " swing=" + swingPass + " unchanged=" + unchanged); }
                string fullImage = null, feetImage = null;
                if (visuals)
                {
                    string prefix = output + "/" + character + "_" + name + "_" + posture + "_" + phase.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                    var bounds = skins[0].bounds; foreach (var skin in skins.Skip(1)) { bounds.Encapsulate(skin.bounds); }
                    fullImage = prefix + "_side.png"; feetImage = prefix + "_feet-side.png";
                    CaptureSide(camera, bounds.center, Mathf.Max(.8f, bounds.extents.y * 1.2f), fullImage, name == "slope");
                    CaptureSide(camera, (feet[0].position + feet[1].position) * .5f + Vector3.forward * .07f, .34f, feetImage, name == "slope");
                }
                cases.Add(new { name, posture, phase, fullImage, feetImage, edgeGeometry, residual,
                    raycastCount = view.TerrainFootRaycastCount, raycastMilliseconds = view.TerrainFootRaycastMilliseconds, pass, valid, cachePass, weights, contactPass, swingPass, unchanged, pelvisShift,
                    before = new { before.sole, before.foot, pivots = before.pivots.Select(V).ToArray() }, after = new { after.sole, after.foot, pivots = after.pivots.Select(V).ToArray() }, relay.CallbackCount, relay.LastError });
            }
            var moving = new List<object>();
            var bridgeReset = new SerializedObject(bridge); bridgeReset.FindProperty("m_characterId").intValue = character == "Cat" ? 1 : 2; bridgeReset.ApplyModifiedPropertiesWithoutUndo();
            foreach (int posture in residuals || visuals ? Array.Empty<int>() : new[] { 0, 1 })
            {
                self.enabled = false; trigger.enabled = false; step.enabled = false; floor.enabled = true;
                var rotation = Quaternion.Euler(0f, 0f, 10f); var normal = rotation * Vector3.up;
                floor.transform.SetPositionAndRotation(arenaOrigin + Vector3.up * .04f - normal * .05f, rotation);
                float speed = posture == 0 ? 4f : 2f, delta = 1f / 60f;
                model.transform.position = arenaOrigin + Vector3.back * speed * .5f; Physics.SyncTransforms();
                Evaluate(posture, 0f, 1f, true, false, false, true);
                view.UpdateMoveState(speed, speed, true, posture == 1, false, Vector3.forward * speed);
                Vector3[] previous = null; bool[] previousStance = null;
                var frames = new List<object>(); var slips = new List<float>();
                for (int tick = 0; tick <= 60; tick++)
                {
                    model.transform.position = arenaOrigin + Vector3.forward * speed * (tick * delta - .5f); Physics.SyncTransforms();
                    relay.ResetCallbackCount(); animator.Update(tick == 0 ? 0f : delta);
                    var footSample = Sample(true); float phase = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                    var stance = new[] { Mathf.Repeat(phase, 1f) < .56f, Mathf.Repeat(phase + .5f, 1f) < .56f };
                    var slip = new float?[2];
                    for (int side = 0; side < 2; side++)
                    {
                        if (previous != null && stance[side] && previousStance[side])
                        { slip[side] = Vector3.ProjectOnPlane(footSample.centers[side] - previous[side], normal).magnitude / delta; slips.Add(slip[side].Value); }
                    }
                    bool contact = footSample.foot.All(y => y >= -.005f) && Enumerable.Range(0, 2).All(side => !stance[side] || footSample.sole[side] <= .01f);
                    bool valid = relay.CallbackCount > 0 && relay.LastError == null;
                    if (!contact || !valid) { failures.Add(character + "/movingSlope/" + posture + "/" + tick + ": contact=" + contact + " native=" + valid); }
                    frames.Add(new { tick, phase, stance, contact, valid,
                        raycastCount = view.TerrainFootRaycastCount, raycastMilliseconds = view.TerrainFootRaycastMilliseconds, sole = footSample.sole, foot = footSample.foot,
                        worldRoot = V(model.transform.position), soleCenters = footSample.centers.Select(V).ToArray(), stanceSlipMetersPerSecond = slip });
                    previous = footSample.centers; previousStance = stance;
                }
                moving.Add(new { posture, speed, playback = animator.GetFloat("AnimSpeed"), frames,
                    maximumStanceSlipMetersPerSecond = slips.Count == 0 ? 0f : slips.Max(),
                    meanStanceSlipMetersPerSecond = slips.Count == 0 ? 0f : slips.Average(),
                    note = "실제 월드이동과 스킨 sole 중심의 지지구간 속도. cadence/reach 제한으로 남는 slip을 접지 PASS로 숨기지 않습니다." });
            }
            return new { character, arenaOrigin = V(arenaOrigin), sceneHandle = scene.handle.ToString(),
                activeHandle = SceneManager.GetActiveScene().handle.ToString(), activeScenePreserved = SceneManager.GetActiveScene().Equals(originalActive),
                physicsScene = physicsScene.ToString(), physicsValid = physicsScene.IsValid(),
                sharedPhysicsScene = physicsScene.Equals(Physics.defaultPhysicsScene), cases, moving };

            Vector3[] SkinVertices()
            {
                var baked = new Vector3[skins.Length][];
                for (int skin = 0; skin < skins.Length; skin++) { skins[skin].BakeMesh(meshes[skin]); baked[skin] = meshes[skin].vertices; }
                return vertices.Select(v => skins[v.skin].transform.TransformPoint(baked[v.skin][v.vertex])).ToArray();
            }
            object PlaneSkin(Vector3[] world, int side, Vector3 point, Vector3 normal)
            {
                var ids = Enumerable.Range(0, vertices.Count).Where(i => vertices[i].side == side).ToArray();
                return new { foot = ids.Min(i => Vector3.Dot(world[i] - point, normal)),
                    sole = ids.Where(i => vertices[i].y <= bands[side]).Min(i => Vector3.Dot(world[i] - point, normal)) };
            }
            object FootBones() => new[] { HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightFoot, HumanBodyBones.RightToes }
                .Select(id => { var bone = animator.GetBoneTransform(id); return bone == null ? null : new {
                    bone = id.ToString(), position = V(bone.position), rotation = Q(bone.rotation), localRotation = Q(bone.localRotation),
                    scale = V(bone.lossyScale), up = V(bone.up), forward = V(bone.forward) }; }).ToArray();

            BoxCollider Box(string name, Vector3 position, Vector3 scale)
            {
                var go = visuals ? GameObject.CreatePrimitive(PrimitiveType.Cube) : new GameObject(name);
                go.name = name; SceneManager.MoveGameObjectToScene(go, scene);
                go.transform.position = arenaOrigin + position; go.transform.localScale = scale;
                if (visuals)
                {
                    var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    var material = new Material(shader); materials.Add(material);
                    material.color = name == "Step" ? new Color(.8f, .45f, .15f) : new Color(.45f, .5f, .55f);
                    go.GetComponent<Renderer>().sharedMaterial = material;
                    // 콜라이더 활성은 각 case가 제어합니다. 무시용 fixture는 렌더링하지 않습니다.
                    go.GetComponent<Renderer>().enabled = name == "Ground" || name == "Step";
                }
                return go.TryGetComponent<BoxCollider>(out var collider) ? collider : go.AddComponent<BoxCollider>();
            }
            void Evaluate(int posture, float phase, float ratio, bool grounded, bool jump, bool fall, bool enabled, bool disabled = false)
            {
                if ((bool)typeof(PlayerAnimationView).GetField("m_footIKDisabled", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view)) { Invoke(view, "OnEnable"); }
                var serialized = new SerializedObject(view); serialized.FindProperty("m_enableTerrainFootIK").boolValue = enabled; serialized.ApplyModifiedPropertiesWithoutUndo();
                animator.SetBool("Grounded", grounded); animator.SetBool("Jump", jump); animator.SetBool("FreeFall", fall);
                animator.SetBool("Crouch", posture == 1); animator.SetInteger("Posture", posture);
                animator.SetFloat("Speed", ratio); animator.SetFloat("VelocityX", 0f); animator.SetFloat("VelocityZ", ratio);
                animator.SetFloat("WalkSprintBlend", 0f); animator.SetFloat("AnimSpeed", 1f);
                int layer = animator.GetLayerIndex("Card Upper Body"); if (layer >= 0) { animator.SetLayerWeight(layer, 0f); }
                if (disabled) { Invoke(view, "OnDisable"); }
                relay.ResetCallbackCount(); animator.Play(posture == 1 ? "CrouchLocomotion" : "Locomotion", 0, phase); animator.Update(0f);
            }
            (float[] sole, float[] foot, Vector3[] pivots, Vector3[] centers, Vector3 hips) Sample(bool actualTerrain)
            {
                var sole = new[] { float.PositiveInfinity, float.PositiveInfinity }; var foot = new[] { float.PositiveInfinity, float.PositiveInfinity };
                var centers = new Vector3[2]; var counts = new int[2];
                var baked = new Vector3[skins.Length][];
                for (int skin = 0; skin < skins.Length; skin++) { skins[skin].BakeMesh(meshes[skin]); baked[skin] = meshes[skin].vertices; }
                foreach (var vertex in vertices)
                {
                    var world = skins[vertex.skin].transform.TransformPoint(baked[vertex.skin][vertex.vertex]);
                    Vector3 origin = arenaOrigin, normal = Vector3.up;
                    if (actualTerrain)
                    {
                        var ray = new Ray(world + Vector3.up, Vector3.down); float nearest = float.PositiveInfinity;
                        foreach (var surface in new[] { floor, step })
                        {
                            if (surface.enabled && surface.Raycast(ray, out var hit, 2f) && hit.distance < nearest)
                            { nearest = hit.distance; origin = hit.point; normal = hit.normal; }
                        }
                    }
                    float height = Vector3.Dot(world - origin, normal); foot[vertex.side] = Mathf.Min(foot[vertex.side], height);
                    if (vertex.y <= bands[vertex.side])
                    { sole[vertex.side] = Mathf.Min(sole[vertex.side], height); centers[vertex.side] += world; counts[vertex.side]++; }
                }
                for (int side = 0; side < 2; side++) { centers[side] /= counts[side]; }
                return (sole, foot, feet.Select(f => f.position).ToArray(), centers, animator.GetBoneTransform(HumanBodyBones.Hips).position);
            }
        }
        finally
        {
            foreach (var mesh in meshes) { Object.DestroyImmediate(mesh); }
            foreach (var material in materials) { Object.DestroyImmediate(material); }
            if (scene.IsValid()) { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }

    // ImprovePlayerMotions.Capture와 같은 RenderTexture 보존/해제 경로를 사용합니다.
    private static void CaptureSide(Camera camera, Vector3 center, float size, string path, bool downhill)
    {
        var previous = RenderTexture.active; var target = new RenderTexture(512, 512, 24);
        var image = new Texture2D(512, 512, TextureFormat.RGB24, false);
        try
        {
            camera.orthographicSize = size; camera.transform.position = center + Vector3.right * (downhill ? -3f : 3f); camera.transform.LookAt(center);
            camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 512, 512), 0, 0); image.Apply(); File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null; RenderTexture.active = previous; Object.DestroyImmediate(image);
            target.Release(); Object.DestroyImmediate(target);
        }
    }

    private static Quaternion[] CalibrateRotation(Animator animator, EditModeIKRelay relay, string character,
        List<object> reports, Action<int, float> evaluate, bool partialProbe)
    {
        var feet = new[] { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };
        Quaternion[] calibration = null;
        var rows = new List<object>(); var partialWeights = new List<object>(); bool valid = true;
        try
        {
            foreach (int posture in new[] { 0, 1 })
            foreach (float phase in new[] { 0f, .25f, .5f, .75f })
            {
                bool blendedTarget = false; int stage = 0; float testWeight = 1f, testLift = 0f; Quaternion testNormal = Quaternion.identity;
                relay.DiagnosticIKOverride = (a, layer) => {
                    if (layer != 0) { throw new InvalidOperationException("예상하지 않은 calibration IK layer"); }
                    for (int side = 0; side < 2; side++)
                    {
                        var goal = side == 0 ? AvatarIKGoal.LeftFoot : AvatarIKGoal.RightFoot;
                        var hint = side == 0 ? AvatarIKHint.LeftKnee : AvatarIKHint.RightKnee;
                        a.SetIKPositionWeight(goal, 0); a.SetIKRotationWeight(goal, 0); a.SetIKHintPositionWeight(hint, 0);
                        if (stage == 1) { a.SetIKRotation(goal, Quaternion.identity); a.SetIKRotationWeight(goal, 1); }
                        if (stage >= 2)
                        {
                            a.SetIKPosition(goal, feet[side].position + (stage == 4 ? Vector3.up * testLift : Vector3.zero)); a.SetIKPositionWeight(goal, 1);
                            var tilt = stage == 4 ? (blendedTarget ? Quaternion.Slerp(Quaternion.identity, testNormal, testWeight) : testNormal) : Quaternion.identity;
                            a.SetIKRotation(goal, tilt * feet[side].rotation * Quaternion.Inverse(calibration[side]));
                            a.SetIKRotationWeight(goal, stage == 4 && !blendedTarget ? testWeight : 1);
                            if (stage == 3)
                            {
                                var knee = a.GetBoneTransform(side == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                                a.SetIKHintPosition(hint, knee.position); a.SetIKHintPositionWeight(hint, 1);
                            }
                        }
                    }
                };
                Evaluate();
                var baselinePositions = feet.Select(f => f.position).ToArray();
                var baselineRotations = feet.Select(f => f.rotation).ToArray();
                stage = 1; Evaluate();
                var current = feet.Select(f => f.rotation).ToArray();
                if (calibration == null) { calibration = current; }
                var spread = Enumerable.Range(0, 2).Select(i => Quaternion.Angle(calibration[i], current[i])).ToArray();
                foreach (bool hint in new[] { false, true })
                {
                    stage = 0; Evaluate(); // 매번 같은 FK 포즈에서 시작하여 직전 solver 결과를 분리합니다.
                    stage = hint ? 3 : 2; Evaluate();
                    var shift = Enumerable.Range(0, 2).Select(i => Vector3.Distance(feet[i].position, baselinePositions[i])).ToArray();
                    var angle = Enumerable.Range(0, 2).Select(i => Quaternion.Angle(feet[i].rotation, baselineRotations[i])).ToArray();
                    bool identity = shift.All(v => v <= .001f) && angle.All(v => v <= .1f);
                    if (!hint) { valid &= identity && spread.All(v => v <= .1f); }
                    rows.Add(new { posture, phase, hint, identity, shift, angle, calibrationSpreadDegrees = spread,
                        calibration = current.Select(q => new[] { q.x, q.y, q.z, q.w }).ToArray() });
                }
                if (partialProbe && (phase == 0f || phase == .25f))
                {
                    foreach (bool blend in new[] { false, true })
                    foreach (float lift in new[] { 0f, .06f })
                    foreach (float tilt in new[] { 0f, 10f })
                    foreach (float weight in new[] { 0f, .25f, .5f, .75f, 1f })
                    {
                        stage = 0; Evaluate();
                        blendedTarget = blend; testLift = lift; testWeight = weight; testNormal = Quaternion.Euler(0f, 0f, tilt);
                        stage = 4; Evaluate();
                        var expected = baselineRotations.Select(q => Quaternion.Slerp(Quaternion.identity, testNormal, weight) * q).ToArray();
                        partialWeights.Add(new { posture, phase, lift, tilt, weight, blendedTarget, nativeRotationWeight = blend ? 1f : weight,
                            inputRotations = baselineRotations.Select(Q).ToArray(),
                            submittedGoalRotations = Enumerable.Range(0, 2).Select(i => Q((blend ? Quaternion.Slerp(Quaternion.identity, testNormal, weight) : testNormal) * baselineRotations[i] * Quaternion.Inverse(calibration[i]))).ToArray(),
                            expectedPositions = baselinePositions.Select(p => V(p + Vector3.up * lift)).ToArray(),
                            actualPositions = feet.Select(f => V(f.position)).ToArray(),
                            expectedRotations = expected.Select(Q).ToArray(), actualRotations = feet.Select(f => Q(f.rotation)).ToArray(),
                            positionError = Enumerable.Range(0, 2).Select(i => Vector3.Distance(baselinePositions[i] + Vector3.up * lift, feet[i].position)).ToArray(),
                            rotationErrorDegrees = Enumerable.Range(0, 2).Select(i => Quaternion.Angle(expected[i], feet[i].rotation)).ToArray(),
                            note = "무힌트. tilt0/lift0은 부분weight identity, lift.06은 위치IK에 의한 회전 변화, tilt10은 경사 보간. 진단값이며 접지 판정 대체 없음." });
                    }
                }
                void Evaluate()
                {
                    evaluate(posture, phase);
                    if (relay.CallbackCount != 1 || relay.LastError != null)
                    { throw new InvalidOperationException("calibration Native 관측 오류: " + relay.CallbackCount + "/" + relay.LastError); }
                }
            }
        }
        finally
        {
            relay.DiagnosticIKOverride = null;
            valid &= rows.Count == 16;
            reports.Add(new { character, avatar = animator.avatar.name, valid, rows, partialWeights });
        }
        if (!valid) { throw new InvalidOperationException("Avatar 회전 mapping/무힌트 위치 identity 계약 실패: " + character); }
        return calibration;
    }

    private static float[] Q(Quaternion value) => new[] { value.x, value.y, value.z, value.w };
    private static float[] V(Vector3 value) => new[] { value.x, value.y, value.z };

    private static void Invoke(PlayerAnimationView view, string method)
    { typeof(PlayerAnimationView).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null); }
}

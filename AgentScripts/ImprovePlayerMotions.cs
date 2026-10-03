using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>[기능]: 모션 제작 전 원본과 실제 캐릭터의 기준값을 관측합니다. [작성자]: 윤승종</summary>
public static class ImprovePlayerMotions
{
    private const string m_source = "Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx";
    private const string m_folder = "Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/";
    private const string m_controller = "Assets/_Game/Art_2D/Animations/Player/Controllers/PlayerAnimator.controller";

    /// <summary>[기능]: 에셋을 수정하지 않고 커브, 상태, 보폭, 메시 기준 PNG와 JSON을 기록합니다. [작성자]: 윤승종</summary>
    public static object Inspect()
    {
        if (EditorApplication.isPlaying)
        {
            throw new InvalidOperationException("[ImprovePlayerMotions] 기준 관측은 편집 모드에서 실행하세요.");
        }
        string output = "/tmp/gw-motion-improvement/baseline";
        Directory.CreateDirectory(output);
        var sources = AssetDatabase.LoadAllAssetsAtPath(m_source).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToArray();
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(m_controller);
        if (controller == null || sources.Length == 0)
        {
            throw new InvalidOperationException("[ImprovePlayerMotions] 원본 또는 컨트롤러가 없습니다.");
        }
        var measurements = new List<object>();
        foreach (string character in new[] { "Cat", "Dog" })
        {
            string prefabPath = character == "Monkey" ? "Assets/_Game/Prefabs/Player.prefab"
                : "Assets/_Game/Prefabs/Players/Player_" + character + ".prefab";
            var clips = new List<AnimationClip>();
            foreach (string name in new[] { "Walk", "Sprint", "CrouchWalk" })
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + name + "_" + character + ".anim");
                if (clip == null)
                {
                    clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + name + ".anim");
                }
                if (clip == null)
                {
                    throw new InvalidOperationException("[ImprovePlayerMotions] 기준 클립 누락: " + name);
                }
                clips.Add(clip);
            }
            clips.AddRange(sources.Where(c => new[] { "Crouch_Fwd_Loop", "Jog_Fwd_Loop", "Walk_Loop", "Sprint_Loop" }
                .Any(n => c.name == n || c.name.EndsWith("|" + n))));
            measurements.Add(Observe(character, prefabPath, clips, output));
        }
        var report = new
        {
            projectPath = Directory.GetParent(Application.dataPath).FullName,
            unityVersion = Application.unityVersion, capturedUtc = DateTime.UtcNow.ToString("O"),
            note = "클립 직접 샘플링 기준값입니다. 상태 전이·NativeIK·네트워크 실행 검증은 포함하지 않습니다.",
            sourceClips = sources.Select(DescribeClip).ToArray(),
            parameters = controller.parameters.Select(p => new { p.name, type = p.type.ToString(), p.defaultFloat, p.defaultBool, p.defaultInt }).ToArray(),
            layers = controller.layers.Select(l => new { l.name, l.defaultWeight, blending = l.blendingMode.ToString(),
                mask = AssetDatabase.GetAssetPath(l.avatarMask), machine = DescribeMachine(l.stateMachine) }).ToArray(),
            measurements = measurements.ToArray()
        };
        string reportPath = output + "/inspect.json";
        File.WriteAllText(reportPath, JsonConvert.SerializeObject(report, Formatting.Indented));
        return new { reportPath, output, characters = 2, assetsModified = false };
    }

    /// <summary>[기능]: 승인된 클립과 방향 블렌드 및 팔 전용 투척 레이어를 제작합니다. [작성자]: 윤승종</summary>
    public static object Run()
    {
        if (EditorApplication.isPlaying)
        {
            throw new InvalidOperationException("[ImprovePlayerMotions] 편집 모드에서 제작하세요.");
        }
        var source = AssetDatabase.LoadAllAssetsAtPath(m_source).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(m_controller);
        if (controller == null)
        {
            throw new InvalidOperationException("[ImprovePlayerMotions] 컨트롤러가 없습니다.");
        }
        var walk = Clone("Walk", source["Armature|Jog_Fwd_Loop"], true);
        var crouch = Clone("CrouchWalk", source["Armature|Crouch_Fwd_Loop"], true);
        PrepareGait(walk, false);
        PrepareGait(crouch, true);
        // Sprint의 기존 비행 구간은 유지합니다. 새 Walk는 전용 Jog 자세로 구분됩니다.
        var sprint = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + "Sprint.anim");
        if (sprint == null)
        {
            throw new InvalidOperationException("[ImprovePlayerMotions] Sprint가 없습니다.");
        }
        var bases = new Dictionary<string, AnimationClip> { {"Walk", walk}, {"CrouchWalk", crouch} };
        foreach (string prefix in new[] {"Walk", "Crouch"})
        {
            var forward = prefix == "Walk" ? walk : crouch;
            bases.Add(prefix + "Backward", DirectionClip(prefix + "Backward", forward));
            bases.Add(prefix + "Left", DirectionClip(prefix + "Left", forward));
            bases.Add(prefix + "Right", DirectionClip(prefix + "Right", forward));
        }
        BuildTrees(controller, bases);
        var throwClip = BuildThrow(walk);
        var proneThrow = BuildProneThrow(throwClip);
        BuildThrowLayer(controller, throwClip, proneThrow);
        var metrics = new List<object>();
        foreach (string character in new[] {"Cat", "Dog"})
        {
            string path = character == "Monkey" ? "Assets/_Game/Prefabs/Player.prefab"
                : "Assets/_Game/Prefabs/Players/Player_" + character + ".prefab";
            var prefab = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var animator = prefab.GetComponentInChildren<Animator>(true);
                var view = prefab.GetComponentInChildren<GW_Devpirot.Player.PlayerAnimationView>(true);
                if (animator == null || view == null)
                {
                    throw new InvalidOperationException("[ImprovePlayerMotions] Animator/View 누락: " + character);
                }
                string overridePath = m_folder + "Player_" + character + ".overrideController";
                var overrides = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(overridePath);
                if (overrides == null)
                {
                    throw new InvalidOperationException("[ImprovePlayerMotions] 기존 오버라이드 누락: " + character);
                }
                overrides.runtimeAnimatorController = controller;
                var gaitValues = new Dictionary<string, Vector2>();
                foreach (var pair in bases)
                {
                    var clip = Clone(pair.Key + "_" + character, pair.Value, true);
                    Vector2 direction = pair.Key.EndsWith("Backward") ? Vector2.down
                        : pair.Key.EndsWith("Left") ? Vector2.left : pair.Key.EndsWith("Right") ? Vector2.right : Vector2.up;
                    var authoring = AuthorFootTrajectory(prefab, clip, direction, pair.Key.StartsWith("Crouch"), false);
                    Vector2 gait = ContactAndMeasure(prefab, clip, direction);
                    gaitValues.Add(pair.Key, gait);
                    overrides[pair.Value] = clip;
                    metrics.Add(new { character, clip = clip.name, authoring, cycleDistance = gait.x, duration = gait.y,
                        playbackAtReference = (pair.Key.StartsWith("Crouch") ? 2f : 4f) * gait.y / gait.x,
                        cyclesPerSecond = (pair.Key.StartsWith("Crouch") ? 2f : 4f) / gait.x });
                }
                var sprintClip = Clone("Sprint_" + character, sprint, true);
                var sprintAuthoring = AuthorFootTrajectory(prefab, sprintClip, Vector2.up, false, true);
                Vector2 sprintGait = ContactAndMeasure(prefab, sprintClip, Vector2.up, true);
                overrides[sprint] = sprintClip;
                metrics.Add(new { character, clip = sprintClip.name, authoring = sprintAuthoring, cycleDistance = sprintGait.x,
                    duration = sprintGait.y, playbackAtReference = 7f * sprintGait.y / sprintGait.x,
                    cyclesPerSecond = 7f / sprintGait.x });
                var serialized = new SerializedObject(view);
                serialized.FindProperty("m_sprintGait").vector2Value = sprintGait;
                serialized.FindProperty("m_walkGait").vector2Value = gaitValues["Walk"];
                serialized.FindProperty("m_crouchGait").vector2Value = gaitValues["CrouchWalk"];
                serialized.FindProperty("m_walkBackwardGait").vector2Value = gaitValues["WalkBackward"];
                serialized.FindProperty("m_crouchBackwardGait").vector2Value = gaitValues["CrouchBackward"];
                serialized.FindProperty("m_walkLateralGait").vector2Value = (gaitValues["WalkLeft"] + gaitValues["WalkRight"]) * 0.5f;
                serialized.FindProperty("m_crouchLateralGait").vector2Value = (gaitValues["CrouchLeft"] + gaitValues["CrouchRight"]) * 0.5f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                animator.runtimeAnimatorController = overrides;
                EditorUtility.SetDirty(overrides);
                PrefabUtility.SaveAsPrefabAsset(prefab, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
        }
        AssetDatabase.SaveAssets();
        string output = "/tmp/gw-motion-improvement/run";
        Directory.CreateDirectory(output);
        File.WriteAllText(output + "/gaits.json", JsonConvert.SerializeObject(metrics, Formatting.Indented));
        return new { output, metrics, note = "제작 결과입니다. 실제 방향 전이·NativeIK·발 미끄러짐·시각 품질은 Verify에서 관측해야 합니다." };
    }

    /// <summary>[기능]: 기존 에셋의 GUID를 유지하며 Unity 직렬화 API로 클립을 복사합니다. [작성자]: 윤승종</summary>
    private static AnimationClip Clone(string name, AnimationClip source, bool loop)
    {
        string path = m_folder + name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
        EditorUtility.CopySerialized(source, clip);
        clip.name = name;
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop; settings.loopBlend = loop;
        settings.keepOriginalPositionXZ = false; settings.keepOriginalOrientation = false;
        settings.loopBlendPositionXZ = true; settings.loopBlendOrientation = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    /// <summary>[기능]: 실제 휴머노이드 커브를 읽고 없으면 제작을 중단합니다. [작성자]: 윤승종</summary>
    private static AnimationCurve Curve(AnimationClip clip, string property)
    {
        var curve = AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), property));
        if (curve == null)
        {
            throw new InvalidOperationException("[ImprovePlayerMotions] 커브 누락: " + clip.name + "/" + property);
        }
        return curve;
    }

    /// <summary>[기능]: 제작한 값의 루프 끝점과 접선을 맞춘 클램프 자동 곡선을 기록합니다. [작성자]: 윤승종</summary>
    private static void WriteCurve(AnimationClip clip, string property, float[] values, bool loop = true, float duration = 0f)
    {
        // 완전히 동일한 상수만 양 끝 키로 줄입니다. 비상수 키와 접선은 그대로 기록합니다.
        if (values.Length > 2 && values.All(value => value == values[0]))
        {
            values = new[] { values[0], values[values.Length - 1] };
        }
        var keys = new Keyframe[values.Length];
        if (loop)
        {
            values[values.Length - 1] = values[0];
        }
        for (int i = 0; i < values.Length; i++) keys[i] = new Keyframe((duration > 0f ? duration : clip.length) * i / (values.Length - 1f), values[i]);
        var curve = new AnimationCurve(keys);
        for (int i = 0; i < keys.Length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
        }
        if (loop && values.Length > 2)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve, 0, AnimationUtility.TangentMode.Free);
            AnimationUtility.SetKeyRightTangentMode(curve, 0, AnimationUtility.TangentMode.Free);
            AnimationUtility.SetKeyLeftTangentMode(curve, keys.Length - 1, AnimationUtility.TangentMode.Free);
            AnimationUtility.SetKeyRightTangentMode(curve, keys.Length - 1, AnimationUtility.TangentMode.Free);
            float tangent = (values[1] - values[values.Length - 2]) / (2f * clip.length / (values.Length - 1));
            var first = curve[0]; first.inTangent = tangent; first.outTangent = tangent;
            var last = curve[keys.Length - 1]; last.inTangent = tangent; last.outTangent = tangent;
            curve.MoveKey(0, first); curve.MoveKey(keys.Length - 1, last);
        }
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), property), curve);
        EditorUtility.SetDirty(clip);
    }

    /// <summary>[기능]: 원본의 낮은 자세와 양발 교대를 유지하면서 과한 팔 및 측방 흔들림을 줄입니다. [작성자]: 윤승종</summary>
    private static void PrepareGait(AnimationClip clip, bool crouching)
    {
        var phaseCurve = Curve(clip, "Left Upper Leg Front-Back");
        float phase = Enumerable.Range(0, 96).OrderByDescending(i => phaseCurve.Evaluate(clip.length * i / 96f)).First() / 96f;
        foreach (var binding in AnimationUtility.GetCurveBindings(clip))
        {
            string property = binding.propertyName;
            // 새 방향 클립의 FK 다리와 원본 foot goal이 서로 다른 방향을 가리키지 않게 합니다.
            if (property.StartsWith("LeftFoot") || property.StartsWith("RightFoot"))
            {
                AnimationUtility.SetEditorCurve(clip, binding, null);
                continue;
            }
            var curve = AnimationUtility.GetEditorCurve(clip, binding);
            var values = new float[97];
            float center = (curve.keys.Min(k => k.value) + curve.keys.Max(k => k.value)) * 0.5f;
            for (int i = 0; i <= 96; i++)
            {
                float value = curve.Evaluate(clip.length * Mathf.Repeat(i / 96f + phase, 1f));
                if (property.EndsWith("Upper Leg Front-Back"))
                {
                    value = center + (value - center) * 1f;
                }
                if (property.EndsWith("Arm Down-Up"))
                {
                    value += 0.1f;
                }
                if (property.EndsWith("Arm Front-Back") && !crouching)
                {
                    value = center + (value - center) * 0.7f;
                }
                if (property == "RootT.x")
                {
                    value *= 0.25f;
                }
                if (property == "RootT.z")
                {
                    value = curve.Evaluate(0f);
                }
                if (HumanTrait.MuscleName.Contains(property))
                {
                    value = Mathf.Clamp(value, -1f, 1f);
                }
                values[i] = value;
            }
            WriteCurve(clip, property, values);
        }
        var rotationX = Curve(clip, "RootQ.x");
        var rotationY = Curve(clip, "RootQ.y");
        var rotationZ = Curve(clip, "RootQ.z");
        var rotationW = Curve(clip, "RootQ.w");
        var pitchX = new float[97]; var pitchW = new float[97];
        for (int i = 0; i <= 96; i++)
        {
            float time = clip.length * i / 96f;
            var rotation = new Quaternion(rotationX.Evaluate(time), rotationY.Evaluate(time), rotationZ.Evaluate(time), rotationW.Evaluate(time)).normalized;
            var pitch = Quaternion.Euler(rotation.eulerAngles.x, 0f, 0f);
            pitchX[i] = pitch.x; pitchW[i] = pitch.w;
        }
        WriteCurve(clip, "RootQ.x", pitchX); WriteCurve(clip, "RootQ.w", pitchW);
        WriteCurve(clip, "RootQ.y", new float[97]); WriteCurve(clip, "RootQ.z", new float[97]);
        AnimationUtility.SetAnimationEvents(clip, new[] { new AnimationEvent { time = 0f, functionName = "OnFootstep" },
            new AnimationEvent { time = clip.length * 0.5f, functionName = "OnFootstep" } });
    }

    /// <summary>[기능]: 캐릭터별 발 궤적을 기록할 방향 클립의 GUID를 보존합니다. [작성자]: 윤승종</summary>
    private static AnimationClip DirectionClip(string name, AnimationClip forward)
    {
        var clip = Clone(name, forward, true);
        return clip;
    }

    /// <summary>[기능]: 캐릭터의 실제 다리 길이로 지지·회수 궤적을 풀고 휴머노이드 머슬에 기록합니다. [작성자]: 윤승종</summary>
    private static object AuthorFootTrajectory(GameObject prefab, AnimationClip clip, Vector2 direction, bool crouching, bool sprinting)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        HumanPoseHandler handler = null;
        try
        {
            var model = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(model, scene);
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) { behaviour.enabled = false; }
            var animator = model.GetComponentInChildren<Animator>(true);
            animator.runtimeAnimatorController = null;
            clip.SampleAnimation(animator.gameObject, 0f);
            handler = new HumanPoseHandler(animator.avatar, animator.transform);
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            var upper = new[] { animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), animator.GetBoneTransform(HumanBodyBones.RightUpperLeg) };
            var lower = new[] { animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg), animator.GetBoneTransform(HumanBodyBones.RightLowerLeg) };
            var feet = new[] { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };
            var neutralFeet = new HumanPose();
            handler.GetHumanPose(ref neutralFeet);
            foreach (string side in new[] { "Left", "Right" })
            {
                foreach (string axis in new[] { "Up-Down", "Twist In-Out" })
                {
                    int muscle = Array.IndexOf(HumanTrait.MuscleName, side + " Foot " + axis);
                    if (muscle < 0) { throw new InvalidOperationException("발목 머슬 누락: " + side + axis); }
                    neutralFeet.muscles[muscle] = 0f;
                }
            }
            handler.SetHumanPose(ref neutralFeet);
            var lengths = new float[2]; var widths = new float[2]; var footRotations = new Quaternion[2];
            float floor = Mathf.Min(feet[0].position.y, feet[1].position.y);
            for (int side = 0; side < 2; side++)
            {
                lengths[side] = Vector3.Distance(upper[side].position, lower[side].position)
                    + Vector3.Distance(lower[side].position, feet[side].position);
                widths[side] = Mathf.Max(Mathf.Abs(upper[side].position.x - hips.position.x), lengths[side] * 0.22f);
                footRotations[side] = feet[side].rotation;
            }
            var rawMuscles = new float[HumanTrait.MuscleCount][];
            var muscles = new float[HumanTrait.MuscleCount][];
            for (int muscle = 0; muscle < muscles.Length; muscle++)
            { muscles[muscle] = new float[97]; rawMuscles[muscle] = new float[97]; }
            var roots = new float[7][];
            for (int component = 0; component < 7; component++) { roots[component] = new float[97]; }
            var authoredFrames = new List<object>();
            var pose = new HumanPose();
            float duration = clip.length;
            handler.GetHumanPose(ref pose);
            Vector3 bodyCenter = pose.bodyPosition;
            for (int sample = 0; sample <= 96; sample++)
            {
                float phase = sample / 96f;
                clip.SampleAnimation(animator.gameObject, duration * (sample == 96 ? 0f : phase));
                handler.GetHumanPose(ref pose);
                pose.bodyPosition.x = bodyCenter.x; pose.bodyPosition.z = bodyCenter.z;
                pose.bodyRotation = Quaternion.Euler(crouching ? 18f : sprinting ? 12f : 4f, 0f, 0f);
                handler.SetHumanPose(ref pose);
                float height = lengths.Min() * (crouching ? 0.66f : 0.82f);
                float actualHeight = (upper[0].position.y + upper[1].position.y) * 0.5f - floor;
                pose.bodyPosition += Vector3.up * ((height - actualHeight) / animator.humanScale);
                handler.SetHumanPose(ref pose);
                var targets = new Vector3[2];
                for (int side = 0; side < 2; side++)
                {
                    float legPhase = Mathf.Repeat(phase + side * 0.5f, 1f);
                    float duty = sprinting ? 0.36f : 0.56f;
                    float reach = Mathf.Sqrt(Mathf.Max(0f, lengths[side] * lengths[side] - height * height)) * 0.8f;
                    // ponytail: 옆걸음 교차를 막는 실제 본 간격 상한. 체격·물리 속도는 변경하지 않습니다.
                    if (Mathf.Abs(direction.x) > 0.5f) { reach = Mathf.Min(reach, widths[side] * 0.85f); }
                    float travel, lift;
                    if (legPhase < duty)
                    {
                        travel = Mathf.Lerp(reach, -reach, legPhase / duty); lift = 0f;
                    }
                    else
                    {
                        float swing = (legPhase - duty) / (1f - duty);
                        travel = Mathf.Lerp(-reach, reach, Mathf.SmoothStep(0f, 1f, swing));
                        lift = Mathf.Sin(swing * Mathf.PI) * lengths[side] * (sprinting ? 0.32f : crouching ? 0.12f : 0.18f);
                    }
                    var target = new Vector3(hips.position.x + (side == 0 ? -widths[side] : widths[side]), floor + lift, hips.position.z)
                        + new Vector3(direction.x, 0f, direction.y) * travel;
                    targets[side] = target;
                    SolveLeg(upper[side], lower[side], feet[side], target, footRotations[side], side == 0 ? -1f : 1f);
                }
                var solvedLeft = Position(animator, HumanBodyBones.LeftFoot);
                var solvedRight = Position(animator, HumanBodyBones.RightFoot);
                handler.GetHumanPose(ref pose);
                for (int muscle = 0; muscle < muscles.Length; muscle++)
                {
                    rawMuscles[muscle][sample] = pose.muscles[muscle];
                    pose.muscles[muscle] = Mathf.Clamp(pose.muscles[muscle], -1f, 1f);
                }
                handler.SetHumanPose(ref pose);
                authoredFrames.Add(new { phase, targetLeft = new[] { targets[0].x, targets[0].y, targets[0].z },
                    targetRight = new[] { targets[1].x, targets[1].y, targets[1].z }, solvedLeft, solvedRight,
                    roundtripLeft = Position(animator, HumanBodyBones.LeftFoot),
                    roundtripRight = Position(animator, HumanBodyBones.RightFoot) });
                for (int muscle = 0; muscle < muscles.Length; muscle++) { muscles[muscle][sample] = pose.muscles[muscle]; }
                roots[0][sample] = pose.bodyPosition.x; roots[1][sample] = pose.bodyPosition.y; roots[2][sample] = pose.bodyPosition.z;
                roots[3][sample] = pose.bodyRotation.x; roots[4][sample] = pose.bodyRotation.y;
                roots[5][sample] = pose.bodyRotation.z; roots[6][sample] = pose.bodyRotation.w;
            }
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.propertyName.StartsWith("LeftFoot") || binding.propertyName.StartsWith("RightFoot"))
                { AnimationUtility.SetEditorCurve(clip, binding, null); }
            }
            for (int muscle = 0; muscle < muscles.Length; muscle++) { WriteCurve(clip, HumanTrait.MuscleName[muscle], muscles[muscle]); }
            string[] properties = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
            for (int component = 0; component < 7; component++) { WriteCurve(clip, properties[component], roots[component]); }
            AnimationUtility.SetAnimationEvents(clip, new[] { new AnimationEvent { time = 0f, functionName = "OnFootstep" },
                new AnimationEvent { time = duration * 0.5f, functionName = "OnFootstep" } });
            var exportedFrames = new List<object>();
            for (int sample = 0; sample <= 96; sample++)
            {
                clip.SampleAnimation(animator.gameObject, duration * sample / 96f);
                exportedFrames.Add(new { phase = sample / 96f, left = Position(animator, HumanBodyBones.LeftFoot),
                    right = Position(animator, HumanBodyBones.RightFoot) });
            }
            return new { lengths, widths, floor, duty = sprinting ? 0.36f : 0.56f, authoredFrames, exportedFrames,
                rawMuscles = rawMuscles.Select((v, index) => new { name = HumanTrait.MuscleName[index], min = v.Min(), max = v.Max(),
                    outsideNormalizedRange = v.Min() < -1f || v.Max() > 1f }).ToArray(),
                muscles = muscles.Select((v, index) => new { name = HumanTrait.MuscleName[index], min = v.Min(), max = v.Max(),
                    outsideNormalizedRange = v.Min() < -1f || v.Max() > 1f }).ToArray(),
                note = "FK 목표/해/포즈 왕복/클립 재생을 분리합니다. SampleAnimation 관측이며 Native 증명이 아닙니다." };
        }
        finally { handler?.Dispose(); EditorSceneManager.ClosePreviewScene(scene); }
    }

    /// <summary>[기능]: 다리 또는 팔의 두 본 해를 지정한 굽힘 방향으로 실제 Transform에 적용합니다. [작성자]: 윤승종</summary>
    private static void SolveLeg(Transform upper, Transform lower, Transform foot, Vector3 target, Quaternion footRotation, float side, Vector3? bendDirection = null)
    {
        float thigh = Vector3.Distance(upper.position, lower.position), shin = Vector3.Distance(lower.position, foot.position);
        var delta = target - upper.position;
        float distance = Mathf.Clamp(delta.magnitude, Mathf.Abs(thigh - shin) + 0.0001f, thigh + shin - 0.0001f);
        var axis = delta.normalized;
        var bend = Vector3.ProjectOnPlane(bendDirection ?? Vector3.zero, axis);
        if (bend.sqrMagnitude < 1e-8f)
        {
            // null·0벡터·목표축과 평행한 hint는 현재 실측 관절 평면으로 복원합니다.
            var currentAxis = (foot.position - upper.position).normalized;
            bend = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(lower.position - upper.position, currentAxis), axis);
            if (bend.sqrMagnitude < 1e-8f)
            {
                // 완전 신전은 굽힘 평면 자체가 없습니다. 월드 앞방향 대신 현재 본의 직교 기준을 사용합니다.
                var right = Vector3.ProjectOnPlane(upper.right, axis);
                var forward = Vector3.ProjectOnPlane(upper.forward, axis);
                bend = right.sqrMagnitude >= forward.sqrMagnitude ? right : forward;
            }
        }
        bend.Normalize();
        float along = (thigh * thigh - shin * shin + distance * distance) / (2f * distance);
        var knee = upper.position + axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, thigh * thigh - along * along));
        upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, knee - upper.position) * upper.rotation;
        lower.rotation = Quaternion.FromToRotation(foot.position - lower.position, target - lower.position) * lower.rotation;
        foot.rotation = footRotation;
    }

    /// <summary>[기능]: 접지 보정 전 양발 지지구간으로 방향별 보폭을 재고 실제 메시 최저점으로 RootT.y를 보정합니다. [작성자]: 윤승종</summary>
    private static Vector2 ContactAndMeasure(GameObject prefab, AnimationClip clip, Vector2 direction, bool preserveFlight = false)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var mesh = new Mesh();
        try
        {
            var model = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(model, scene);
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
            var animator = model.GetComponentInChildren<Animator>(true);
            animator.runtimeAnimatorController = null;
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.gameObject.activeInHierarchy).ToArray();
            if (skins.Length == 0)
            {
                throw new InvalidOperationException("[ImprovePlayerMotions] 측정할 메시가 없습니다.");
            }
            var left = new Vector3[97]; var right = new Vector3[97]; var roots = new float[97];
            var root = Curve(clip, "RootT.y");
            for (int i = 0; i <= 96; i++)
            {
                model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                float time = clip.length * i / 96f;
                clip.SampleAnimation(animator.gameObject, time);
                left[i] = animator.GetBoneTransform(HumanBodyBones.LeftFoot).position;
                right[i] = animator.GetBoneTransform(HumanBodyBones.RightFoot).position;
                float minY = float.PositiveInfinity;
                foreach (var skin in skins)
                {
                    skin.BakeMesh(mesh);
                    foreach (var vertex in mesh.vertices) minY = Mathf.Min(minY, skin.transform.TransformPoint(vertex).y);
                }
                roots[i] = root.Evaluate(time) + (0.015f - minY) / animator.humanScale;
            }
            if (preserveFlight)
            {
                float supportFloor = Mathf.Min(left.Min(p => p.y), right.Min(p => p.y));
                for (int i = 0; i <= 96; i++)
                {
                    roots[i] += Mathf.Max(0f, Mathf.Min(left[i].y, right[i].y) - supportFloor) / animator.humanScale;
                }
            }
            var rates = new List<float>();
            foreach (var feet in new[] { left, right })
            {
                float minY = feet.Min(p => p.y), maxY = feet.Max(p => p.y);
                for (int i = 1; i <= 96; i++)
                {
                    var delta = feet[i - 1] - feet[i];
                    float supportRate = (delta.x * direction.x + delta.z * direction.y) * 96f / clip.length;
                    if (feet[i].y <= minY + (maxY - minY) * 0.45f && supportRate > 0.03f)
                    {
                        rates.Add(supportRate);
                    }
                }
            }
            if (rates.Count < 4)
            {
                throw new InvalidOperationException("[ImprovePlayerMotions] 지지 구간 측정 부족: " + clip.name);
            }
            rates.Sort();
            float speed = rates[rates.Count / 2];
            WriteCurve(clip, "RootT.y", roots);
            return new Vector2(speed * clip.length, clip.length);
        }
        finally { Object.DestroyImmediate(mesh); EditorSceneManager.ClosePreviewScene(scene); }
    }

    /// <summary>[기능]: 보행 속도 gate와 웅크림 방향 트리를 구성하고 나머지 자세와 전이를 유지합니다. [작성자]: 윤승종</summary>
    private static void BuildTrees(AnimatorController controller, Dictionary<string, AnimationClip> clips)
    {
        BuildWalkSprintTree(controller, true);
        var state = controller.layers[0].stateMachine.states.Single(s => s.state.name == "CrouchLocomotion").state;
        var tree = state.motion as BlendTree;
        if (tree == null) { throw new InvalidOperationException("기존 웅크림 트리 누락"); }
        tree.blendType = BlendTreeType.FreeformDirectional2D;
        tree.blendParameter = "VelocityX"; tree.blendParameterY = "VelocityZ";
        tree.children = new[] {
            new ChildMotion { motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + "CrouchIdle.anim"), position = Vector2.zero, timeScale = 1f },
            new ChildMotion { motion = clips["CrouchWalk"], position = Vector2.up, timeScale = 1f },
            new ChildMotion { motion = clips["CrouchBackward"], position = Vector2.down, timeScale = 1f },
            new ChildMotion { motion = clips["CrouchLeft"], position = Vector2.left, timeScale = 1f },
            new ChildMotion { motion = clips["CrouchRight"], position = Vector2.right, timeScale = 1f }
        };
        state.iKOnFeet = false;
        EditorUtility.SetDirty(tree); EditorUtility.SetDirty(state); EditorUtility.SetDirty(controller);
    }

    /// <summary>[기능]: 실제 속도 gate와 방향 혼합을 분리합니다. apply=false는 저장 전 참조·충돌 검사만 수행합니다. [작성자]: 윤승종</summary>
    private static void BuildWalkSprintTree(AnimatorController controller, bool apply)
    {
        if (controller == null || AssetDatabase.GetAssetPath(controller) != m_controller)
        { throw new InvalidOperationException("승인된 PlayerAnimator controller 누락/불일치"); }
        var state = controller.layers[0].stateMachine.states.Single(s => s.state.name == "Locomotion").state;
        var gate = state.motion as BlendTree;
        if (gate == null || AssetDatabase.GetAssetPath(gate) != m_controller)
        { throw new InvalidOperationException("기존 Locomotion 트리 누락/경로 불일치"); }
        var parameters = controller.parameters.Where(p => p.name == "WalkSprintBlend").ToArray();
        if (parameters.Length > 1 || (parameters.Length == 1 && parameters[0].type != AnimatorControllerParameterType.Float))
        { throw new InvalidOperationException("WalkSprintBlend 파라미터 충돌"); }
        var clips = new[] { "Idle", "Walk", "WalkBackward", "WalkLeft", "WalkRight", "Sprint" }
            .Select(name => AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + name + ".anim")).ToArray();
        if (clips.Any(clip => clip == null)) { throw new InvalidOperationException("Walk/Sprint gate 원본 클립 누락"); }
        var names = new[] { "Walk Directions", "Run Directions" };
        var assets = AssetDatabase.LoadAllAssetsAtPath(m_controller).OfType<BlendTree>().ToArray();
        var trees = names.Select(name => assets.SingleOrDefault(tree => tree.name == name)).ToArray();
        if (trees.Any(tree => tree != null && (tree == gate || !gate.children.Any(child => child.motion == tree))))
        { throw new InvalidOperationException("Walk/Sprint 방향 subtree 이름/소유권 충돌"); }
        if (!apply) { return; }
        if (parameters.Length == 0) { controller.AddParameter("WalkSprintBlend", AnimatorControllerParameterType.Float); }
        for (int i = 0; i < trees.Length; i++)
        {
            if (trees[i] == null)
            {
                trees[i] = new BlendTree { name = names[i], hideFlags = HideFlags.HideInHierarchy };
                try { AssetDatabase.AddObjectToAsset(trees[i], controller); }
                catch { if (!AssetDatabase.Contains(trees[i])) { Object.DestroyImmediate(trees[i]); } throw; }
            }
            trees[i].blendType = BlendTreeType.FreeformDirectional2D;
            trees[i].blendParameter = "VelocityX"; trees[i].blendParameterY = "VelocityZ";
            trees[i].children = new[] {
                new ChildMotion { motion = clips[0], position = Vector2.zero, timeScale = 1f },
                new ChildMotion { motion = clips[i == 0 ? 1 : 5], position = Vector2.up, timeScale = 1f },
                new ChildMotion { motion = clips[2], position = Vector2.down, timeScale = 1f },
                new ChildMotion { motion = clips[3], position = Vector2.left, timeScale = 1f },
                new ChildMotion { motion = clips[4], position = Vector2.right, timeScale = 1f }
            };
            EditorUtility.SetDirty(trees[i]);
        }
        gate.blendType = BlendTreeType.Simple1D; gate.blendParameter = "WalkSprintBlend";
        gate.useAutomaticThresholds = false;
        gate.children = new[] {
            new ChildMotion { motion = trees[0], threshold = 0f, timeScale = 1f },
            new ChildMotion { motion = trees[1], threshold = 1f, timeScale = 1f }
        };
        state.iKOnFeet = false;
        EditorUtility.SetDirty(gate); EditorUtility.SetDirty(state); EditorUtility.SetDirty(controller);
    }

    /// <summary>[기능]: 현재 투척과 준비·릴리스·복귀 후보를 Cat/Dog Native 및 세 시점 PNG로 비저장 비교합니다. [작성자]: 윤승종</summary>
    public static object InspectCardThrowCandidates() => CardThrowCandidates(false);

    /// <summary>[기능]: 동일 카드 후보의 전체 Native 계약 통과 후 두 투척 클립만 저장합니다. [작성자]: 윤승종</summary>
    public static object RunCardThrowCandidates() => CardThrowCandidates(true);

    private static object CardThrowCandidates(bool save)
    {
        if (EditorApplication.isPlaying) { throw new InvalidOperationException("투척 후보 검사는 편집 모드에서 실행하세요."); }
        string output = "/tmp/gw-motion-improvement/card-candidates-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        Directory.CreateDirectory(output);
        var candidates = new Dictionary<string, AnimationClip>(); var sources = new Dictionary<string, AnimationClip>();
        var reports = new List<object>(); int contractFailureCount = 0;
        try
        {
            foreach (string name in new[] { "ThrowCard", "ThrowCardProne" })
            {
                var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + name + ".anim");
                if (source == null) { throw new InvalidOperationException("기존 투척 클립 누락: " + name); }
                var clone = Object.Instantiate(source); clone.name = source.name; candidates.Add(name, clone); sources.Add(name, source);
            }
            var standing = candidates["ThrowCard"];
            AuthorVisibleCardThrow(standing, false, output, new Vector3(1f, 0f, .05f), true);
            AuthorVisibleCardThrow(candidates["ThrowCardProne"], true, output, new Vector3(1f, -.55f, .25f), true);
            foreach (var clip in candidates.Values)
            foreach (string finger in new[] { "Index", "Middle", "Ring", "Little" })
            for (int joint = 1; joint <= 3; joint++)
            { WriteCurve(clip, "RightHand." + finger + "." + joint + " Stretched", new[] { .10f, .10f, .85f, .70f, .35f, 0f, -.30f }, false, .42f); }
            foreach (string variant in new[] { "baseline", "candidate" })
            {
                string directory = output + "/" + variant; Directory.CreateDirectory(directory);
                var failures = new List<string>(); var characters = new List<object>();
                foreach (string character in new[] { "Cat", "Dog" })
                { characters.Add(VerifyCharacter(character, directory, failures, false, variant == "candidate" ? candidates : null, null, true)); }
                contractFailureCount += failures.Count;
                var report = new { variant, characters, contractFailures = failures };
                File.WriteAllText(directory + "/verify.json", JsonConvert.SerializeObject(report, Formatting.Indented));
                reports.Add(report);
            }
            string reportPath = output + "/diagnostic.json";
            File.WriteAllText(reportPath, JsonConvert.SerializeObject(new { assetsModified = false, contractFailureCount, reports,
                visualAcceptancePending = true, note = "예약·종료·하체 소유권 계약과 Native 전면/측면/사선 비교. 스킨 관통·가시성은 PNG 추가 검수 필요; 카드 생성/물리/RPC는 실행하거나 수정하지 않습니다." }, Formatting.Indented));
            if (contractFailureCount != 0) { throw new InvalidOperationException("카드 후보 Native 계약 실패: " + reportPath); }
            if (!save) { return new { reportPath, assetsModified = false, contractFailureCount, visualAcceptancePending = true }; }
            // 검증한 바로 그 두 clone을 복사합니다. GUID/참조를 유지하고 다른 dirty 애셋은 저장하지 않습니다.
            var savedClips = new List<string>();
            foreach (var item in candidates)
            {
                var source = sources[item.Key];
                EditorUtility.CopySerialized(item.Value, source);
                EditorUtility.SetDirty(source); AssetDatabase.SaveAssetIfDirty(source);
                savedClips.Add(AssetDatabase.GetAssetPath(source));
            }
            string savedPath = output + "/saved.json";
            File.WriteAllText(savedPath, JsonConvert.SerializeObject(new { assetsModified = true, savedClips,
                nativeCandidateVerified = true, contractFailureCount,
                acceptedVisualReview = "/tmp/gw-motion-improvement/card-candidates-20261002T063024419Z/review/visual-review.json",
                note = "저장본 Native 검증은 별도 실행합니다. 다른 clip/controller/prefab은 저장하지 않습니다." }, Formatting.Indented));
            return new { reportPath, savedPath, assetsModified = true, savedClips, contractFailureCount };
        }
        finally { foreach (var clip in candidates.Values) { Object.DestroyImmediate(clip); } }
    }

    // 가시 공간 탐색 전용: 정지 crouch/prone, 세 방향, 준비/릴리스/복귀만 비저장 관측합니다.
    public static object InspectCardThrowDirections()
    {
        if (EditorApplication.isPlaying) { throw new InvalidOperationException("편집 모드에서 실행하세요."); }
        string output = "/tmp/gw-motion-improvement/card-directions-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        Directory.CreateDirectory(output);
        var reports = new List<object>(); int contractFailureCount = 0;
        var directions = new Dictionary<string, Vector3> {
            { "lateral", new Vector3(1f, 0f, .05f) },
            { "forward", new Vector3(.45f, -.15f, 1f) },
            { "lowLateral", new Vector3(1f, -.55f, .25f) }
        };
        foreach (var direction in directions)
        {
            string directory = output + "/" + direction.Key; Directory.CreateDirectory(directory);
            var candidates = new Dictionary<string, AnimationClip>();
            try
            {
                foreach (string name in new[] { "ThrowCard", "ThrowCardProne" })
                {
                    var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + name + ".anim");
                    if (source == null) { throw new InvalidOperationException("기존 투척 클립 누락: " + name); }
                    var clone = Object.Instantiate(source); clone.name = source.name; candidates.Add(name, clone);
                    AuthorVisibleCardThrow(clone, name == "ThrowCardProne", directory, direction.Value);
                }
                var failures = new List<string>(); var characters = new List<object>();
                foreach (string character in new[] { "Cat", "Dog" })
                { characters.Add(VerifyCharacter(character, directory, failures, false, candidates, null, true, true)); }
                contractFailureCount += failures.Count;
                reports.Add(new { direction = direction.Key, characters, contractFailures = failures });
            }
            finally { foreach (var clip in candidates.Values) { Object.DestroyImmediate(clip); } }
        }
        string reportPath = output + "/diagnostic.json";
        File.WriteAllText(reportPath, JsonConvert.SerializeObject(new { assetsModified = false, contractFailureCount, reports,
            visualAcceptancePending = true, scope = "세 방향 가시성 탐색. 연속/취소 전체 계약은 선택 후보의 InspectCardThrowCandidates에서 재검증." }, Formatting.Indented));
        if (contractFailureCount != 0) { throw new InvalidOperationException("Native 방향 관측 계약 실패: " + reportPath); }
        return new { reportPath, assetsModified = false, contractFailureCount, visualAcceptancePending = true };
    }

    /// <summary>[기능]: 기존 팔 풀이로 기준 포즈의 투척 목표를 제작하고 왕복·Native 위치를 구분 기록합니다. [작성자]: 윤승종</summary>
    private static void AuthorVisibleCardThrow(AnimationClip clip, bool prone, string output, Vector3? probeDirection = null, bool fullGesture = false, bool nativeReference = false)
    {
        var scene = EditorSceneManager.NewPreviewScene(); HumanPoseHandler handler = null; var mesh = new Mesh();
        try
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Players/Player_Cat.prefab"));
            SceneManager.MoveGameObjectToScene(model, scene);
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) { behaviour.enabled = false; }
            var animator = model.GetComponentInChildren<Animator>(true);
            var reference = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + (prone ? "ProneIdle" : "CrouchIdle") + ".anim");
            if (nativeReference)
            {
                var view = model.GetComponentInChildren<GW_Devpirot.Player.PlayerAnimationView>(true);
                typeof(GW_Devpirot.Player.PlayerAnimationView).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, null);
                typeof(GW_Devpirot.Player.PlayerAnimationView).GetField("m_currentCorrectionWeight", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(view, 1f);
                typeof(GW_Devpirot.Player.PlayerAnimationView).GetField("m_enablePoseCorrection", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(view, !prone);
                animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var relay = animator.gameObject.AddComponent<GW_Devpirot.Editor.EditModeIKRelay>(); relay.Bind(view, animator);
                relay.EnableLookAt = true; relay.LookMode = "head"; relay.LookYaw = 40f; relay.LookPitch = 20f;
                ResetNative(animator, relay, prone ? "Prone" : "Locomotion", prone ? 3 : 0, Vector2.zero, 1f);
                // Empty 상태의 팔 보정과 투척 진입의 보정 정책은 다릅니다. 실제 진입과 같은 분기에서 기준을 캡처합니다.
                view.PlayThrowCard(); relay.ResetCallbackCount(); animator.Update(0f);
                if (relay.CallbackCount <= 0 || relay.LastError != null) { throw new InvalidOperationException("투척 제작 Native 기준 관측 실패"); }
            }
            else { animator.runtimeAnimatorController = null; reference.SampleAnimation(animator.gameObject, 0); }
            handler = new HumanPoseHandler(animator.avatar, animator.transform);
            var nativePose = new HumanPose(); handler.GetHumanPose(ref nativePose);
            nativePose.muscles = (float[])nativePose.muscles.Clone();
            var upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var lower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            var indices = Enumerable.Range(0, HumanTrait.MuscleCount).Where(i => HumanTrait.MuscleName[i].StartsWith("Right ")
                && (HumanTrait.MuscleName[i].Contains("Shoulder") || HumanTrait.MuscleName[i].Contains("Arm") || HumanTrait.MuscleName[i].Contains("Forearm"))).ToArray();
            var curves = indices.ToDictionary(i => i, i => new float[7]); var frames = new List<object>();
            var roundtripHands = new Vector3[7];
            var headBounds = new Bounds(head.position, Vector3.zero);
            var torsoBones = new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck }
                .Select(animator.GetBoneTransform).Where(bone => bone != null).ToArray();
            var bodyBounds = new Bounds(animator.GetBoneTransform(HumanBodyBones.Chest).position, Vector3.zero);
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(skin => !nativeReference || !prone || skin.gameObject.activeInHierarchy))
            {
                skin.BakeMesh(mesh); var vertices = mesh.vertices;
                var counts = skin.sharedMesh.GetBonesPerVertex(); var weights = skin.sharedMesh.GetAllBoneWeights(); int offset = 0;
                for (int vertex = 0; vertex < vertices.Length; vertex++)
                {
                    float weight = 0, bodyWeight = 0;
                    for (int j = 0; j < counts[vertex]; j++)
                    {
                        var w = weights[offset + j]; var bone = skin.bones[w.boneIndex];
                        if (bone != null && bone.IsChildOf(head)) { weight += w.weight; }
                        if (bone != null && torsoBones.Contains(bone)) { bodyWeight += w.weight; }
                    }
                    if (weight >= .5f) { headBounds.Encapsulate(skin.transform.TransformPoint(vertices[vertex])); }
                    if (bodyWeight >= .5f) { bodyBounds.Encapsulate(skin.transform.TransformPoint(vertices[vertex])); }
                    offset += counts[vertex];
                }
            }
            float reach = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            var initialHand = hand.position;
            for (int frame = 0; frame < 7; frame++)
            {
                if (nativeReference) { handler.SetHumanPose(ref nativePose); }
                else { reference.SampleAnimation(animator.gameObject, 0); }
                var pose = new HumanPose(); handler.GetHumanPose(ref pose);
                var values = new float[indices.Length];
                // 우측 외곽에서 준비→전방 릴리스→회수. 모델의 머리 폭과 실제 팔 길이로 목표를 제한합니다.
                float lateral = new[] { .76f, .88f, .88f, .85f, .80f, .72f, .62f }[frame];
                float forward = new[] { -.25f, -.15f, .40f, .43f, .25f, .05f, -.05f }[frame];
                var target = upper.position + new Vector3(lateral, prone ? .65f : .35f, forward).normalized * reach * (frame == 0 ? .78f : frame == 1 ? .86f : frame < 4 ? .97f : .82f);
                if (probeDirection.HasValue)
                {
                    // X 보정으로 도달 반경을 다시 넘기지 않습니다. 세 후보는 동일 길이로 방향만 비교합니다.
                    var direction = probeDirection.Value + Vector3.forward * (frame < 2 ? -.12f : frame > 3 ? -.06f : 0f);
                    float extension = frame < 2 ? .94f : frame < 4 ? .98f : .82f;
                    if (fullGesture)
                    {
                        // 실측 가시 릴리스 방향은 유지하고, 준비에서 팔을 접어 이동 거리를 확보합니다.
                        direction = probeDirection.Value + Vector3.forward * new[] { -.18f, -.35f, 0f, 0f, -.06f, -.12f, -.18f }[frame];
                        extension = new[] { .78f, .68f, .98f, .98f, .82f, .72f, .65f }[frame];
                    }
                    target = upper.position + direction.normalized * reach * extension;
                }
                if (nativeReference)
                {
                    // 본의 forward는 리그 축입니다. 루트가 항등인 프리뷰에서 게임 전방 +Z를 사용합니다.
                    // 머리의 가장 넓은 X는 팔 도달영역 밖일 수 있습니다. 손과 팔꿈치는 실제 머리 아래 공간을 사용합니다.
                    var forwardTarget = new Vector3(Mathf.Max(initialHand.x, upper.position.x + reach * .35f),
                        Mathf.Min(initialHand.y, headBounds.min.y - reach * .10f), upper.position.z + reach * .90f);
                    if (prone)
                    {
                        // 엎드림은 지면 아래가 아니라 실제 torso 위·머리 오른쪽 바깥에서 게임 전방으로 뻗습니다.
                        forwardTarget = new Vector3(Mathf.Max(initialHand.x, Mathf.Max(bodyBounds.max.x, headBounds.max.x) + reach * .08f),
                            Mathf.Max(.05f, Mathf.Max(upper.position.y + reach * .15f, bodyBounds.max.y + reach * .10f)),
                            upper.position.z + reach * .75f);
                    }
                    var offset = forwardTarget - upper.position;
                    forwardTarget = upper.position + Vector3.ClampMagnitude(offset, reach * .94f);
                    target = Vector3.Lerp(initialHand, forwardTarget, new[] { 0f, .55f, 1f, 1f, .75f, .35f, 0f }[frame]);
                }
                if (!nativeReference || (frame != 0 && frame != 6))
                { SolveLeg(upper, lower, hand, target, hand.rotation, 1f, nativeReference ? (Vector3.right + (prone ? Vector3.up : Vector3.down)).normalized : Vector3.up); }
                var solvedHand = Position(animator, HumanBodyBones.RightHand);
                handler.GetHumanPose(ref pose);
                for (int i = 0; i < indices.Length; i++)
                { values[i] = Mathf.Clamp(pose.muscles[indices[i]], -1f, 1f); pose.muscles[indices[i]] = values[i]; curves[indices[i]][frame] = values[i]; }
                handler.SetHumanPose(ref pose);
                roundtripHands[frame] = hand.position;
                frames.Add(new { time = nativeReference ? new[] { 0f, .02f, .04f, .08f, .16f, .28f, .42f }[frame] : frame * .07f, target = new[] { target.x, target.y, target.z }, solvedHand,
                    roundtripHand = Position(animator, HumanBodyBones.RightHand), elbow = Position(animator, HumanBodyBones.RightLowerArm),
                    requestedReach = Vector3.Distance(target, upper.position), targetError = Vector3.Distance(target, hand.position), values = (float[])values.Clone() });
            }
            foreach (var curve in curves) { WriteCurve(clip, HumanTrait.MuscleName[curve.Key], curve.Value, false, .42f); }
            WriteCurve(clip, "Right Hand Down-Up", new[] { .15f, .3f, -.45f, -.2f, -.1f, -.06f, -.06f }, false, .42f);
            WriteCurve(clip, "Right Hand In-Out", new[] { -.1f, -.2f, .2f, .1f, 0f, -.1f, -.2f }, false, .42f);
            if (nativeReference)
            {
                float[] times = { 0f, .02f, .04f, .08f, .16f, .28f, .42f };
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                {
                    if (!binding.propertyName.StartsWith("Right ", StringComparison.Ordinal)) { continue; }
                    var curve = AnimationUtility.GetEditorCurve(clip, binding);
                    if (curve.length != times.Length) { continue; }
                    var keys = curve.keys;
                    for (int i = 0; i < keys.Length; i++) { keys[i].time = times[i]; keys[i].inTangent = 0f; keys[i].outTangent = 0f; }
                    if (prone && (binding.propertyName == "Right Hand Down-Up" || binding.propertyName == "Right Hand In-Out"))
                    {
                        int muscle = Array.IndexOf(HumanTrait.MuscleName, binding.propertyName);
                        keys[0].value = nativePose.muscles[muscle]; keys[keys.Length - 1].value = nativePose.muscles[muscle];
                    }
                    curve.keys = keys; AnimationUtility.SetEditorCurve(clip, binding, curve);
                }
            }
            var sampleFrames = new List<object>();
            foreach (float time in new[] { 0f, .07f, .14f, .15f, .2f, .21f, .42f })
            {
                if (nativeReference) { handler.SetHumanPose(ref nativePose); }
                else { reference.SampleAnimation(animator.gameObject, 0); }
                clip.SampleAnimation(animator.gameObject, time);
                sampleFrames.Add(new { time, hand = Position(animator, HumanBodyBones.RightHand),
                    elbow = Position(animator, HumanBodyBones.RightLowerArm), head = Position(animator, HumanBodyBones.Head) });
            }
            File.WriteAllText(output + "/" + clip.name + "-visible-authoring.json", JsonConvert.SerializeObject(new { frames, sampleFrames, fullGesture, nativeReference,
                gameplayForward = new[] { 0f, 0f, 1f },
                preparationToReleaseMeters = Vector3.Distance(roundtripHands[1], roundtripHands[2]),
                releaseToRecoveryMeters = Vector3.Distance(roundtripHands[3], roundtripHands[6]),
                reach, bodyMin = new[] { bodyBounds.min.x, bodyBounds.min.y, bodyBounds.min.z },
                bodyMax = new[] { bodyBounds.max.x, bodyBounds.max.y, bodyBounds.max.z },
                headMin = new[] { headBounds.min.x, headBounds.min.y, headBounds.min.z },
                headMax = new[] { headBounds.max.x, headBounds.max.y, headBounds.max.z },
                note = "Cat 팔 목표/왕복 관측 후보. 공유 standing/crouch 및 Dog 리타게팅·가시성은 Native 후속 측정으로 판정합니다. 이벤트/길이/RPC 변경 없음." }, Formatting.Indented));
        }
        finally { handler?.Dispose(); Object.DestroyImmediate(mesh); EditorSceneManager.ClosePreviewScene(scene); }
    }

    /// <summary>[기능]: 즉시 발사에 맞는 짧은 팔 뻗기·손목 릴리스·회수 커브를 작성합니다. [작성자]: 윤승종</summary>
    private static AnimationClip BuildThrow(AnimationClip source)
    {
        var clip = Clone("ThrowCard", source, false);
        foreach (var binding in AnimationUtility.GetCurveBindings(clip)) AnimationUtility.SetEditorCurve(clip, binding, null);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.startTime = 0f; settings.stopTime = 0.42f;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        // 첫 프레임은 이미 릴리스 자세입니다. 실제 발사를 애니메이션 이벤트로 지연시키지 않습니다.
        var poses = new Dictionary<string, float[]> {
            {"Right Arm Front-Back", new[] {0.5f, 0.75f, 0.65f, 0.12f}},
            {"Right Arm Down-Up", new[] {-0.05f, 0.05f, -0.05f, -0.25f}},
            {"Right Arm Twist In-Out", new[] {-0.2f, -0.35f, -0.1f, 0.2f}},
            {"Right Forearm Stretch", new[] {0.9f, 1f, 0.55f, -0.15f}},
            {"Right Hand Down-Up", new[] {0.35f, -0.65f, -0.15f, -0.06f}},
            {"Right Hand In-Out", new[] {-0.35f, 0.3f, 0f, -0.2f}},
            {"Left Arm Front-Back", new[] {0.12f, 0.1f, 0.08f, 0.05f}},
            {"Left Arm Down-Up", new[] {-0.2f, -0.2f, -0.22f, -0.25f}},
            {"Left Forearm Stretch", new[] {-0.2f, -0.15f, -0.15f, -0.15f}}
        };
        foreach (var pair in poses) WriteCurve(clip, pair.Key, pair.Value, false, 0.42f);
        foreach (string finger in new[] {"Index", "Middle", "Ring", "Little"})
            for (int joint = 1; joint <= 3; joint++)
                WriteCurve(clip, "RightHand." + finger + "." + joint + " Stretched", new[] {0.15f, 0.85f, 0.5f, -0.3f}, false, 0.42f);
        AnimationUtility.SetAnimationEvents(clip, new AnimationEvent[0]);
        return clip;
    }

    /// <summary>[기능]: 실제 prone 자세의 어깨 위로 팔을 전개하고 팔 머슬만 전용 클립에 기록합니다. [작성자]: 윤승종</summary>
    private static AnimationClip BuildProneThrow(AnimationClip standing, AnimationClip candidate = null, string reportDirectory = null)
    {
        var clip = candidate != null ? candidate : Clone("ThrowCardProne", standing, false);
        var scene = EditorSceneManager.NewPreviewScene();
        HumanPoseHandler handler = null;
        try
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(candidate != null ? "Assets/_Game/Prefabs/Players/Player_Cat.prefab" : "Assets/_Game/Prefabs/Player.prefab"));
            SceneManager.MoveGameObjectToScene(model, scene);
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) { behaviour.enabled = false; }
            var animator = model.GetComponentInChildren<Animator>(true); animator.runtimeAnimatorController = null;
            var prone = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + "ProneIdle.anim");
            handler = new HumanPoseHandler(animator.avatar, animator.transform);
            var frames = new List<object>();
            var curves = new Dictionary<string, float[]>();
            foreach (string name in HumanTrait.MuscleName.Where(n => n.Contains("Shoulder") || n.Contains("Arm") || n.Contains("Forearm") || n.Contains(" Hand ")))
            { curves[name] = new float[4]; }
            for (int frame = 0; frame < 4; frame++)
            {
                prone.SampleAnimation(animator.gameObject, 0f);
                var targets = new List<float[]>();
                foreach (bool left in new[] { true, false })
                {
                    var upper = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                    var lower = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                    var hand = animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                    float a = Vector3.Distance(upper.position, lower.position), b = Vector3.Distance(lower.position, hand.position);
                    float lateral = left ? 0.55f : new[] { 0.70f, 0.85f, 0.70f, 0.5f }[frame];
                    float forward = left ? 0.2f : new[] { 0.25f, 0.3f, 0.25f, 0.2f }[frame];
                    float elevation = 0.25f;
                    if (candidate != null && !left)
                    {
                        lateral = new[] { 0.65f, 0.82f, 0.70f, 0.50f }[frame];
                        forward = new[] { 0.10f, 0.35f, 0.25f, 0.20f }[frame];
                        elevation = new[] { 0.30f, 0.40f, 0.35f, 0.25f }[frame];
                    }
                    var target = upper.position + (Vector3.forward * forward + Vector3.up * elevation
                        + Vector3.right * (left ? -lateral : lateral)) * (a + b);
                    targets.Add(new[] { target.x, target.y, target.z });
                    SolveLeg(upper, lower, hand, target, hand.rotation, left ? -1f : 1f, Vector3.up);
                }
                var solvedLeft = Position(animator, HumanBodyBones.LeftHand);
                var solvedRight = Position(animator, HumanBodyBones.RightHand);
                var pose = new HumanPose(); handler.GetHumanPose(ref pose);
                foreach (string name in curves.Keys)
                {
                    float value = pose.muscles[Array.IndexOf(HumanTrait.MuscleName, name)];
                    if (name.StartsWith("Right Hand "))
                    {
                        var snap = Curve(standing, name);
                        value += (snap.Evaluate(frame * 0.14f) - snap.Evaluate(0.42f)) * 0.4f;
                    }
                    curves[name][frame] = Mathf.Clamp(value, -1f, 1f);
                    pose.muscles[Array.IndexOf(HumanTrait.MuscleName, name)] = curves[name][frame];
                }
                handler.SetHumanPose(ref pose);
                frames.Add(new { time = frame * 0.14f, targets, solvedLeft, solvedRight,
                    roundtripLeft = Position(animator, HumanBodyBones.LeftHand),
                    roundtripRight = Position(animator, HumanBodyBones.RightHand), head = Position(animator, HumanBodyBones.Head) });
            }
            string output = reportDirectory ?? "/tmp/gw-motion-improvement/run";
            Directory.CreateDirectory(output);
            File.WriteAllText(output + "/prone-authoring.json", JsonConvert.SerializeObject(new { frames,
                note = "팔 목표와 머리 위치의 SampleAnimation/HumanPose 관측입니다. Native 증명은 Verify의 pose/PNG/minY로 별도 확인합니다." }, Formatting.Indented));
            foreach (var pair in curves) { WriteCurve(clip, pair.Key, pair.Value, false, 0.42f); }
            // 후보는 Cat에서 제작하고 Cat/Dog Native 리타게팅·관통·가시성을 별도 검수합니다.
            return clip;
        }
        finally { handler?.Dispose(); EditorSceneManager.ClosePreviewScene(scene); }
    }

    /// <summary>[기능]: 머리·몸통·하체를 제외한 팔 마스크와 투척 종료 전이를 구성합니다. [작성자]: 윤승종</summary>
    private static void BuildThrowLayer(AnimatorController controller, AnimationClip clip, AnimationClip proneClip)
    {
        string path = m_folder + "ThrowUpperBody.mask";
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(path);
        if (mask == null) { mask = new AvatarMask(); AssetDatabase.CreateAsset(mask, path); }
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++) mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
        foreach (var part in new[] {AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers})
            mask.SetHumanoidBodyPartActive(part, true);
        var layers = controller.layers;
        int index = Array.FindIndex(layers, l => l.name == "Card Upper Body");
        if (index < 0) { controller.AddLayer("Card Upper Body"); layers = controller.layers; index = layers.Length - 1; }
        layers[index].avatarMask = mask; layers[index].defaultWeight = 0f;
        layers[index].blendingMode = AnimatorLayerBlendingMode.Override;
        layers[index].iKPass = false;
        var machine = layers[index].stateMachine;
        var empty = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Empty") ?? machine.AddState("Empty");
        var throwing = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "ThrowCard") ?? machine.AddState("ThrowCard");
        empty.motion = null; empty.writeDefaultValues = false;
        throwing.motion = clip; throwing.writeDefaultValues = false;
        machine.defaultState = empty;
        foreach (var transition in throwing.transitions) throwing.RemoveTransition(transition);
        var exit = throwing.AddTransition(empty); exit.hasExitTime = true; exit.exitTime = 1f; exit.duration = 0.12f;
        var proneThrow = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "ThrowCardProne") ?? machine.AddState("ThrowCardProne");
        proneThrow.motion = proneClip; proneThrow.writeDefaultValues = false;
        foreach (var transition in proneThrow.transitions) proneThrow.RemoveTransition(transition);
        var proneExit = proneThrow.AddTransition(empty); proneExit.hasExitTime = true; proneExit.exitTime = 1f; proneExit.duration = 0.12f;
        EditorUtility.SetDirty(proneThrow);
        controller.layers = layers;
        EditorUtility.SetDirty(mask); EditorUtility.SetDirty(machine); EditorUtility.SetDirty(empty);
        EditorUtility.SetDirty(throwing); EditorUtility.SetDirty(controller);
    }

    /// <summary>[기능]: Walk/Crouch 24클립과 Idle 6개 후보를 검사한 뒤 접지·보폭·Idle 연결 및 보행 속도 gate를 저장합니다. [작성자]: 윤승종</summary>
    public static object RunWalkGrounding()
    {
        if (EditorApplication.isPlaying) { throw new InvalidOperationException("접지 제작은 편집 모드에서 실행하세요."); }
        string output = "/tmp/gw-walk-remake/run-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        Directory.CreateDirectory(output);
        string[] names = { "Walk", "WalkBackward", "WalkLeft", "WalkRight", "CrouchWalk", "CrouchBackward", "CrouchLeft", "CrouchRight", "Idle", "CrouchIdle" };
        string[] fields = { "m_walkGait", "m_walkBackwardGait", "m_walkLateralGait", "m_crouchGait", "m_crouchBackwardGait", "m_crouchLateralGait" };
        var pending = new List<(AnimationClip asset, AnimationClip candidate, string path, AnimatorOverrideController overrides, AnimationClip key)>();
        var prefabs = new List<(string path, GameObject contents, Dictionary<string, Vector2> gaits)>();
        var reports = new List<object>(); var failures = new List<string>();
        bool savingStarted = false;
        try
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(m_controller);
            BuildWalkSprintTree(controller, false);
            foreach (string character in new[] { "Cat", "Dog" })
            {
                string path = character == "Monkey" ? "Assets/_Game/Prefabs/Player.prefab"
                    : "Assets/_Game/Prefabs/Players/Player_" + character + ".prefab";
                var prefab = PrefabUtility.LoadPrefabContents(path);
                var gaits = new Dictionary<string, Vector2>(); prefabs.Add((path, prefab, gaits));
                var view = prefab.GetComponentInChildren<GW_Devpirot.Player.PlayerAnimationView>(true);
                if (view == null) { throw new InvalidOperationException(character + " View 누락"); }
                var animator = prefab.GetComponentInChildren<Animator>(true);
                if (animator == null || animator.runtimeAnimatorController == null) { throw new InvalidOperationException(character + " Animator/컨트롤러 누락"); }
                var overrides = animator.runtimeAnimatorController as AnimatorOverrideController;
                if (overrides == null || AssetDatabase.GetAssetPath(overrides) != m_folder + "Player_" + character + ".overrideController")
                { throw new InvalidOperationException(character + " 승인된 오버라이드 연결 불일치"); }
                var clipOverrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
                overrides.GetOverrides(clipOverrides);
                var serialized = new SerializedObject(view);
                foreach (string field in fields)
                {
                    if (serialized.FindProperty(field) == null) { throw new InvalidOperationException(character + " 보폭 필드 누락: " + field); }
                }
                foreach (string name in names)
                {
                    bool idle = name == "Idle" || name == "CrouchIdle";
                    string clipPath = m_folder + name + "_" + character + ".anim";
                    var asset = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                    var key = idle ? AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + name + ".anim") : null;
                    var source = asset != null ? asset : key;
                    if (source == null) { throw new InvalidOperationException(character + " 기존 클립 누락: " + name); }
                    var mapping = idle ? clipOverrides.FirstOrDefault(pair => pair.Key == key) : default;
                    if (idle ? mapping.Key == null || (mapping.Value != null ? mapping.Value : mapping.Key) != source
                        : !overrides.animationClips.Contains(asset))
                    { throw new InvalidOperationException(character + " 실제 컨트롤러의 클립 연결 불일치: " + name); }
                    var candidate = Object.Instantiate(source); candidate.name = name + "_" + character;
                    pending.Add((asset, candidate, clipPath, idle ? overrides : null, key));
                    Vector2 direction = name.EndsWith("Backward") ? Vector2.down
                        : name.EndsWith("Left") ? Vector2.left : name.EndsWith("Right") ? Vector2.right : Vector2.up;
                    var poseResult = AuthorGroundedWalkPose(prefab, candidate, direction, idle);
                    var result = CorrectWalkSoles(prefab, candidate, direction, idle);
                    if (!idle) { gaits.Add(name, result.gait); }
                    reports.Add(new { character, clip = candidate.name, path = clipPath,
                        sourcePath = AssetDatabase.GetAssetPath(source), guidBefore = AssetDatabase.AssetPathToGUID(clipPath),
                        idle, gait = new[] { result.gait.x, result.gait.y }, result.report, result.failure, pose = poseResult.report });
                    if (poseResult.failure != null) { failures.Add(candidate.name + ": " + poseResult.failure); }
                    if (result.failure != null) { failures.Add(candidate.name + ": " + result.failure); }
                }
            }
            string reportPath = output + "/candidates.json";
            File.WriteAllText(reportPath, JsonConvert.SerializeObject(new { assetsModified = false, reports, failures,
                pendingController = new { path = m_controller, parameter = "WalkSprintBlend", type = "Float",
                    root = "Locomotion existing BlendTree -> Simple1D", children = new[] { "Walk Directions", "Run Directions" }, thresholds = new[] { 0f, 1f } },
                note = "원본을 보존한 임시 클립의 SampleAnimation 후보 측정입니다. Native/대각/Idle/전이 접지는 별도 검증이 필요합니다." }, Formatting.Indented));
            if (failures.Count > 0)
            {
                throw new InvalidOperationException("접지 후보 실패: 에셋 저장 없음. " + reportPath + "\n" + string.Join("\n", failures));
            }
            // 모든 후보 통과 후 하체 머슬·RootY만 저장합니다. GUID/상체 커브/이벤트는 보존합니다.
            savingStarted = true;
            BuildWalkSprintTree(controller, true);
            AssetDatabase.SaveAssetIfDirty(controller);
            foreach (var item in pending)
            {
                var asset = item.asset;
                if (asset == null)
                {
                    asset = new AnimationClip(); EditorUtility.CopySerialized(item.candidate, asset);
                    AssetDatabase.CreateAsset(asset, item.path);
                }
                else
                {
                    foreach (var binding in AnimationUtility.GetCurveBindings(asset))
                    {
                        if (binding.propertyName.StartsWith("LeftFoot") || binding.propertyName.StartsWith("RightFoot"))
                        { AnimationUtility.SetEditorCurve(asset, binding, null); }
                    }
                    foreach (var binding in AnimationUtility.GetCurveBindings(item.candidate))
                    {
                        if (binding.propertyName == "RootT.y" || IsWalkLegCurve(binding.propertyName))
                        { AnimationUtility.SetEditorCurve(asset, binding, AnimationUtility.GetEditorCurve(item.candidate, binding)); }
                    }
                    EditorUtility.SetDirty(asset);
                }
                AssetDatabase.SaveAssetIfDirty(asset);
                if (item.overrides != null)
                {
                    item.overrides[item.key] = asset; EditorUtility.SetDirty(item.overrides);
                    AssetDatabase.SaveAssetIfDirty(item.overrides);
                }
            }
            foreach (var item in prefabs)
            {
                var serialized = new SerializedObject(item.contents.GetComponentInChildren<GW_Devpirot.Player.PlayerAnimationView>(true));
                serialized.FindProperty("m_walkGait").vector2Value = item.gaits["Walk"];
                serialized.FindProperty("m_walkBackwardGait").vector2Value = item.gaits["WalkBackward"];
                serialized.FindProperty("m_walkLateralGait").vector2Value = (item.gaits["WalkLeft"] + item.gaits["WalkRight"]) * 0.5f;
                serialized.FindProperty("m_crouchGait").vector2Value = item.gaits["CrouchWalk"];
                serialized.FindProperty("m_crouchBackwardGait").vector2Value = item.gaits["CrouchBackward"];
                serialized.FindProperty("m_crouchLateralGait").vector2Value = (item.gaits["CrouchLeft"] + item.gaits["CrouchRight"]) * 0.5f;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(item.contents, item.path) == null)
                { throw new InvalidOperationException("보폭 프리팹 저장 실패: " + item.path); }
            }
            File.WriteAllText(output + "/saved.json", JsonConvert.SerializeObject(new { clips = pending.Select(p => p.path).ToArray(),
                controllerPath = m_controller, sprintGate = "WalkSprintBlend: 0=Walk directions, 1=Run directions",
                prefabPaths = prefabs.Select(p => p.path).ToArray(), note = "후보 저장 완료. 실제 Native 접지/시각 성공 판정은 아닙니다." }, Formatting.Indented));
            return new { output, reportPath, savedClips = pending.Count, nativeVerified = false };
        }
        catch (Exception error)
        {
            File.WriteAllText(output + "/failure.json", JsonConvert.SerializeObject(new { error = error.ToString(),
                assetsMayHaveChanged = savingStarted, reports, failures }, Formatting.Indented));
            throw;
        }
        finally
        {
            foreach (var item in pending) { Object.DestroyImmediate(item.candidate); }
            foreach (var item in prefabs) { PrefabUtility.UnloadPrefabContents(item.contents); }
        }
    }

    /// <summary>[기능]: Cat Walk 실패 위상 하나에서 FK·휴먼포즈·머슬 제한을 관측하며 애셋을 저장하지 않습니다. [작성자]: 윤승종</summary>
    public static object InspectWalkPoseFailure()
    {
        if (EditorApplication.isPlaying) { throw new InvalidOperationException("포즈 진단은 편집 모드에서 실행하세요."); }
        string output = "/tmp/gw-walk-remake/pose-diagnostic-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        Directory.CreateDirectory(output);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Players/Player_Cat.prefab");
        var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + "Walk_Cat.anim");
        if (prefab == null || source == null) { throw new InvalidOperationException("Cat Walk 진단 원본 누락"); }
        var candidate = Object.Instantiate(source);
        try
        {
            var result = AuthorGroundedWalkPose(prefab, candidate, Vector2.up, false, 6);
            string reportPath = output + "/diagnostic.json";
            File.WriteAllText(reportPath, JsonConvert.SerializeObject(new { assetsModified = false, sampleIndex = 6,
                phase = 6f / 96f, result.report, result.failure }, Formatting.Indented));
            return new { reportPath, assetsModified = false };
        }
        finally { Object.DestroyImmediate(candidate); }
    }

    /// <summary>[기능]: 전체 후보에서 확인된 swing·stance·도달 실패와 체형 대조군만 비저장 진단합니다. [작성자]: 윤승종</summary>
    public static object InspectWalkPoseRepresentatives()
    {
        if (EditorApplication.isPlaying) { throw new InvalidOperationException("포즈 진단은 편집 모드에서 실행하세요."); }
        string output = "/tmp/gw-walk-remake/pose-representatives-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        Directory.CreateDirectory(output);
        var cases = new[] {
            (character: "Cat", clip: "WalkBackward", sample: 43, direction: Vector2.down),
            (character: "Dog", clip: "WalkBackward", sample: 43, direction: Vector2.down),
            (character: "Cat", clip: "WalkLeft", sample: 40, direction: Vector2.left),
            (character: "Dog", clip: "WalkLeft", sample: 39, direction: Vector2.left),
            (character: "Cat", clip: "Walk", sample: 39, direction: Vector2.up)
        };
        var reports = new List<object>();
        foreach (var item in cases)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(item.character == "Monkey" ? "Assets/_Game/Prefabs/Player.prefab" : "Assets/_Game/Prefabs/Players/Player_" + item.character + ".prefab");
            var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + item.clip + "_" + item.character + ".anim");
            bool idle = item.clip.EndsWith("Idle", StringComparison.Ordinal);
            if (source == null && idle) { source = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + item.clip + ".anim"); }
            if (prefab == null || source == null) { throw new InvalidOperationException("대표 포즈 진단 원본 누락: " + item); }
            var candidate = Object.Instantiate(source);
            try
            {
                var result = AuthorGroundedWalkPose(prefab, candidate, item.direction, idle, item.sample);
                reports.Add(new { item.character, item.clip, sourcePath = AssetDatabase.GetAssetPath(source), sampleIndex = item.sample, phase = item.sample / 96f, result.report, result.failure });
            }
            finally { Object.DestroyImmediate(candidate); }
        }
        string reportPath = output + "/diagnostic.json";
        File.WriteAllText(reportPath, JsonConvert.SerializeObject(new { assetsModified = false, reports }, Formatting.Indented));
        return new { reportPath, assetsModified = false };
    }

    /// <summary>[기능]: 저장 클립을 보존하며 공통 웅크림 기준의 후보와 실제 Native 혼합을 비교합니다. [작성자]: 윤승종</summary>
    public static object InspectCrouchBlendCandidates() => BuildCrouchBlendCandidates(false);

    /// <summary>[기능]: 동일 후보의 포즈·Native 검사가 전부 통과한 뒤 웅크림 이동과 네 방향 실측 보폭만 저장합니다. [작성자]: 윤승종</summary>
    public static object RunCrouchBlendCandidates() => BuildCrouchBlendCandidates(true);

    private static object BuildCrouchBlendCandidates(bool save)
    {
        if (EditorApplication.isPlaying) { throw new InvalidOperationException("웅크림 혼합 제작은 편집 모드에서 실행하세요."); }
        string output = "/tmp/gw-walk-remake/crouch-blend-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        Directory.CreateDirectory(output);
        var reports = new List<object>(); var failures = new List<string>();
        var pending = new List<(AnimationClip source, AnimationClip candidate)>();
        var prefabs = new List<(string path, GameObject contents)>();
        bool savingStarted = false;
        try
        {
            foreach (string character in new[] { "Cat", "Dog" })
            {
                var candidates = new Dictionary<string, AnimationClip>(); var gaits = new Dictionary<string, Vector2>();
                string prefabPath = "Assets/_Game/Prefabs/Players/Player_" + character + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                var reference = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + "CrouchIdle_" + character + ".anim");
                if (prefab == null || reference == null) { throw new InvalidOperationException(character + " 웅크림 기준 누락"); }
                var poses = new List<object>();
                foreach (string name in new[] { "CrouchWalk", "CrouchBackward", "CrouchLeft", "CrouchRight" })
                {
                    var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + name + "_" + character + ".anim");
                    if (source == null) { throw new InvalidOperationException(character + " 웅크림 이동 누락: " + name); }
                    if (AnimationUtility.GetCurveBindings(source).Any(b => b.propertyName.StartsWith("LeftFoot") || b.propertyName.StartsWith("RightFoot")))
                    { throw new InvalidOperationException("후보에서 제거될 Foot IK 커브가 원본에 남아 있습니다: " + source.name); }
                    var candidate = Object.Instantiate(source); candidate.name = source.name;
                    pending.Add((source, candidate)); candidates.Add(source.name, candidate);
                    Vector2 direction = name.EndsWith("Backward") ? Vector2.down
                        : name.EndsWith("Left") ? Vector2.left : name.EndsWith("Right") ? Vector2.right : Vector2.up;
                    var pose = AuthorGroundedWalkPose(prefab, candidate, direction, false, -1, reference);
                    var contact = CorrectWalkSoles(prefab, candidate, direction, false);
                    gaits.Add(name, contact.gait);
                    poses.Add(new { clip = source.name, pose = pose.report, poseFailure = pose.failure,
                        contact = contact.report, contactFailure = contact.failure, gait = new[] { contact.gait.x, contact.gait.y } });
                    if (pose.failure != null || contact.failure != null) { failures.Add(source.name + ": " + pose.failure + "; " + contact.failure); }
                }
                File.WriteAllText(output + "/" + character + "_poses.json", JsonConvert.SerializeObject(new { assetsModified = false, poses }, Formatting.Indented));
                // 저장할 보폭도 동일 프리뷰에 적용한 후 기존 Native guard를 통과해야 합니다.
                var native = VerifyCharacter(character, output, failures, true, candidates, gaits);
                reports.Add(new { character, reference = reference.name, poses, native });
                if (save)
                {
                    var contents = PrefabUtility.LoadPrefabContents(prefabPath); prefabs.Add((prefabPath, contents));
                    SetCrouchGaits(contents.GetComponentInChildren<GW_Devpirot.Player.PlayerAnimationView>(true), gaits);
                }
            }
            string reportPath = output + "/diagnostic.json";
            File.WriteAllText(reportPath, JsonConvert.SerializeObject(new { assetsModified = false,
                variant = "CrouchIdle leg seed and RootXZ/RootQ; half XZ stride; unchanged swing height and contact guards", reports, failures }, Formatting.Indented));
            if (!save) { return new { reportPath, assetsModified = false, failureCount = failures.Count }; }
            if (failures.Count != 0) { throw new InvalidOperationException("웅크림 후보 검증 실패: 저장 없음. " + reportPath); }
            // 통과한 바로 그 clone의 허용 커브만 복사합니다. Idle/상체/이벤트/override/GUID는 보존합니다.
            string[] roots = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
            savingStarted = true;
            foreach (var item in pending)
            {
                foreach (var binding in AnimationUtility.GetCurveBindings(item.candidate))
                {
                    if (IsWalkLegCurve(binding.propertyName) || roots.Contains(binding.propertyName))
                    { AnimationUtility.SetEditorCurve(item.source, binding, AnimationUtility.GetEditorCurve(item.candidate, binding)); }
                }
                EditorUtility.SetDirty(item.source); AssetDatabase.SaveAssetIfDirty(item.source);
            }
            foreach (var item in prefabs)
            {
                if (PrefabUtility.SaveAsPrefabAsset(item.contents, item.path) == null)
                { throw new InvalidOperationException("웅크림 보폭 저장 실패: " + item.path); }
            }
            File.WriteAllText(output + "/saved.json", JsonConvert.SerializeObject(new { assetsModified = true,
                clips = pending.Select(p => AssetDatabase.GetAssetPath(p.source)).ToArray(),
                prefabPaths = prefabs.Select(p => p.path).ToArray(), nativeCandidateVerified = true,
                note = "저장한 현재 애셋의 Native68/compile/측면 검수는 별도 실행합니다." }, Formatting.Indented));
            return new { reportPath, output, assetsModified = true, savedClips = pending.Count };
        }
        catch (Exception error)
        {
            File.WriteAllText(output + "/failure.json", JsonConvert.SerializeObject(new { error = error.ToString(),
                assetsMayHaveChanged = savingStarted, reports, failures }, Formatting.Indented));
            throw;
        }
        finally
        {
            foreach (var item in pending) { Object.DestroyImmediate(item.candidate); }
            foreach (var item in prefabs) { PrefabUtility.UnloadPrefabContents(item.contents); }
        }
    }

    /// <summary>[기능]: 재측정한 웅크림 네 방향 보폭을 프리뷰 또는 아직 저장하지 않은 프리팹에 적용합니다. [작성자]: 윤승종</summary>
    private static void SetCrouchGaits(GW_Devpirot.Player.PlayerAnimationView view, Dictionary<string, Vector2> gaits)
    {
        if (view == null) { throw new InvalidOperationException("웅크림 보폭 View 누락"); }
        var serialized = new SerializedObject(view);
        string[] names = { "CrouchWalk", "CrouchBackward", "CrouchLeft", "CrouchRight" };
        string[] fields = { "m_crouchGait", "m_crouchBackwardGait", "m_crouchLeftGait", "m_crouchRightGait" };
        for (int i = 0; i < names.Length; i++)
        {
            var field = serialized.FindProperty(fields[i]); var gait = gaits[names[i]];
            if (field == null || !(gait.x > 0f) || !(gait.y > 0f) || float.IsInfinity(gait.x) || float.IsInfinity(gait.y))
            { throw new InvalidOperationException("웅크림 보폭 필드/실측 오류: " + fields[i]); }
            field.vector2Value = gait;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>[기능]: Idle 발바닥 방향과 실제 스킨 높이를 기준으로 기존 다리 솔버를 반복 적용하여 하체 포즈를 제작합니다. [작성자]: 윤승종</summary>
    private static (object report, string failure) AuthorGroundedWalkPose(GameObject prefab, AnimationClip clip, Vector2 direction, bool idle, int diagnosticSample = -1, AnimationClip crouchReference = null, bool commonStride = false, AnimationClip legSeed = null, bool preserveStandingRotation = true, float forwardCenterMeters = 0f, bool useLegSeedBody = false, bool freeRootHeight = false, bool allowRootZ = false, bool allowKneeRestart = false, bool useCalibrationKnee = false, float muscleLimit = 1f, bool allowRootX = false, float rootXLimitMeters = .03f)
    {
        var scene = EditorSceneManager.NewPreviewScene(); var meshes = new List<Mesh>();
        HumanPoseHandler handler = null;
        try
        {
            var model = Object.Instantiate(prefab); SceneManager.MoveGameObjectToScene(model, scene);
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) { behaviour.enabled = false; }
            var animator = model.GetComponentInChildren<Animator>(true); animator.runtimeAnimatorController = null;
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.gameObject.activeInHierarchy).ToArray();
            foreach (var skin in skins) { meshes.Add(new Mesh()); }
            var baked = meshes.ToArray();
            AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + "Idle.anim").SampleAnimation(animator.gameObject, 0f);
            BakeNative(skins, baked);
            var regions = IdentifySoles(animator, skins, baked);
            handler = new HumanPoseHandler(animator.avatar, animator.transform);
            var reference = new HumanPose(); handler.GetHumanPose(ref reference);
            var upper = new[] { animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), animator.GetBoneTransform(HumanBodyBones.RightUpperLeg) };
            var lower = new[] { animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg), animator.GetBoneTransform(HumanBodyBones.RightLowerLeg) };
            var feet = new[] { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };
            var rest = feet.Select(foot => foot.position).ToArray();
            var rotations = feet.Select(foot => foot.rotation).ToArray();
            var kneeDirections = Enumerable.Range(0, 2).Select(side => Vector3.ProjectOnPlane(
                lower[side].position - upper[side].position, (feet[side].position - upper[side].position).normalized).normalized).ToArray();
            if (kneeDirections.Any(bend => bend.sqrMagnitude < 0.5f))
            { throw new InvalidOperationException("Idle 무릎 굽힘 평면 식별 실패: " + clip.name); }
            var lengths = Enumerable.Range(0, 2).Select(side => Vector3.Distance(upper[side].position, lower[side].position)
                + Vector3.Distance(lower[side].position, feet[side].position)).ToArray();
            var calibration = new List<object>();
            for (int side = 0; side < 2; side++)
            {
                var points = new List<Vector3>();
                for (int skin = 0; skin < skins.Length; skin++)
                {
                    var vertices = baked[skin].vertices;
                    for (int vertex = 0; vertex < vertices.Length; vertex++)
                    {
                        int region = regions.soles[skin][vertex];
                        if (region > 0 && (region - 1) / 3 == side) { points.Add(skins[skin].transform.TransformPoint(vertices[vertex])); }
                    }
                }
                // Idle의 고정 sole 정점으로 y=ax+bz 평면을 맞춥니다. 정점 선택/접지 임계값은 바꾸지 않습니다.
                var center = points.Aggregate(Vector3.zero, (sum, point) => sum + point) / points.Count;
                float xx = 0f, zz = 0f, xz = 0f, xy = 0f, zy = 0f;
                foreach (var point in points)
                {
                    var d = point - center; xx += d.x * d.x; zz += d.z * d.z;
                    xz += d.x * d.z; xy += d.x * d.y; zy += d.z * d.y;
                }
                float determinant = xx * zz - xz * xz;
                if (determinant <= 1e-12f) { throw new InvalidOperationException("발바닥 평면 식별 실패: " + clip.name + "/" + side); }
                var normal = new Vector3(-(xy * zz - zy * xz) / determinant, 1f, -(zy * xx - xy * xz) / determinant).normalized;
                rotations[side] = Quaternion.FromToRotation(normal, Vector3.up) * rotations[side];
                calibration.Add(new { side, normal = new[] { normal.x, normal.y, normal.z },
                    footRotation = new[] { rotations[side].x, rotations[side].y, rotations[side].z, rotations[side].w }, points = points.Count });
            }
            var initial = MeasureSoles(skins, baked, regions.feet, regions.soles);
            for (int side = 0; side < 2; side++) { rest[side].y += 0.005f - initial.sole[side]; }
            var indices = Enumerable.Range(0, HumanTrait.MuscleCount).Where(i => IsWalkLegCurve(HumanTrait.MuscleName[i])).ToArray();
            var solveMuscles = indices.Where(i => !HumanTrait.MuscleName[i].Contains("Toes")).ToArray();
            var values = indices.Select(i => new float[97]).ToArray(); var roots = new float[97];
            var frames = new List<object>(); int failedFrames = 0;
            bool crouching = clip.name.StartsWith("Crouch", StringComparison.Ordinal);
            // Native 실측: 서서 후진/좌이동의 큰 swing은 고관절·발목 동시 한계를 넘습니다.
            // 성공한 전진/우이동/웅크림/Idle은 보존하고 이 두 방향의 제작 궤적만 줄입니다.
            bool boundedSwing = !idle && !crouching && (direction.y < -0.5f || direction.x < -0.5f);
            var sharedRoots = Enumerable.Range(0, 7).Select(i => new float[97]).ToArray();
            if (crouchReference != null)
            {
                if ((!crouching && !commonStride) || idle) { throw new InvalidOperationException("공통 웅크림 기준은 이동 후보에만 적용합니다."); }
                crouchReference.SampleAnimation(animator.gameObject, 0f);
                handler.GetHumanPose(ref reference);
                kneeDirections = Enumerable.Range(0, 2).Select(side => Vector3.ProjectOnPlane(
                    lower[side].position - upper[side].position, (feet[side].position - upper[side].position).normalized).normalized).ToArray();
            }
            // 성공한 웅크림의 실제 꼬리 방향을 재사용하되 다리/몸통 자세는 옮기지 않습니다.
            var tail = commonStride && !crouching ? model.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(node => node.name.Contains("Tail") && (node.parent == null || !node.parent.name.Contains("Tail"))) : null;
            var tailRest = tail == null ? Quaternion.identity : tail.localRotation;
            var tailReference = tail == null ? null : AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + "CrouchIdle_" + (clip.name.EndsWith("_Dog", StringComparison.Ordinal) ? "Dog" : "Cat") + ".anim");
            var tailRotations = new Quaternion[97];
            var tailVertices = new List<(int skin, int vertex)>();
            if (tail != null)
            {
                if (tailReference == null) { throw new InvalidOperationException("기존 꼬리 기준 클립 누락"); }
                for (int skin = 0; skin < skins.Length; skin++)
                {
                    var counts = skins[skin].sharedMesh.GetBonesPerVertex(); var weights = skins[skin].sharedMesh.GetAllBoneWeights();
                    int cursor = 0;
                    for (int vertex = 0; vertex < counts.Length; vertex++)
                    {
                        float tailWeight = 0f;
                        for (int influence = 0; influence < counts[vertex]; influence++)
                        { var weight = weights[cursor++]; var bone = skins[skin].bones[weight.boneIndex]; if (bone != null && (bone == tail || bone.IsChildOf(tail))) { tailWeight += weight.weight; } }
                        if (tailWeight >= .5f) { tailVertices.Add((skin, vertex)); }
                    }
                }
            }
            var stages = new List<object>(); var feedback = new List<object>();
            for (int sample = diagnosticSample < 0 ? 0 : diagnosticSample; sample <= (diagnosticSample < 0 ? 96 : diagnosticSample); sample++)
            {
                float phase = sample == 96 ? 0f : sample / 96f;
                var tailWorld = Quaternion.identity;
                if (tail != null)
                {
                    tail.localRotation = tailRest;
                    tailReference.SampleAnimation(animator.gameObject, tailReference.length * phase);
                    tailWorld = tail.rotation;
                    tail.localRotation = tailRest;
                }
                var legSeedPose = new HumanPose();
                if (legSeed != null)
                { legSeed.SampleAnimation(animator.gameObject, legSeed.length * phase); handler.GetHumanPose(ref legSeedPose); }
                var common = new HumanPose();
                if (crouchReference != null)
                {
                    crouchReference.SampleAnimation(animator.gameObject, commonStride && !crouching ? 0f : crouchReference.length * phase);
                    handler.GetHumanPose(ref common);
                }
                clip.SampleAnimation(animator.gameObject, clip.length * phase);
                var pose = new HumanPose(); handler.GetHumanPose(ref pose);
                if (crouchReference != null)
                {
                    pose.bodyPosition = common.bodyPosition;
                    if (!commonStride || crouching || !preserveStandingRotation) { pose.bodyRotation = common.bodyRotation; }
                    if (commonStride && !crouching && useLegSeedBody && legSeed != null) { pose.bodyRotation = legSeedPose.bodyRotation; }
                }
                var sourceMuscles = (float[])pose.muscles.Clone();
                var sourceBody = pose.bodyPosition; var sourceRotation = pose.bodyRotation;
                BakeNative(skins, baked);
                var sourceFeet = MeasureSoles(skins, baked, regions.feet, regions.soles).raw;
                if (diagnosticSample >= 0) { stages.Add(Snapshot("sourceBeforeSeed", -1, pose)); }
                foreach (int index in indices)
                {
                    // Idle의 기존 다리 자세는 보존하고, 이동만 고정 Idle 머슬에서 시작합니다.
                    float seed = legSeed != null ? legSeedPose.muscles[index] : crouchReference != null ? common.muscles[index]
                        : idle && !HumanTrait.MuscleName[index].Contains("Toes") ? sourceMuscles[index] : reference.muscles[index];
                    pose.muscles[index] = Mathf.Clamp(seed, -1f, 1f);
                }
                // 고관절 높이는 원본 포즈가 아니라 방금 선택한 허용 머슬 초기 자세에서 측정합니다.
                handler.SetHumanPose(ref pose);
                if (diagnosticSample >= 0) { stages.Add(Snapshot("seedBeforeHeight", -1, pose)); }
                float height = lengths.Min() * (crouching || commonStride ? 0.66f : 0.82f);
                float hipY = (upper[0].position.y + upper[1].position.y) * 0.5f;
                pose.bodyPosition.y += (height + (rest[0].y + rest[1].y) * 0.5f - hipY) / animator.humanScale;
                handler.SetHumanPose(ref pose);
                if (diagnosticSample >= 0) { stages.Add(Snapshot("seedAfterHeight", -1, pose)); }
                var targets = (Vector3[])rest.Clone(); var desiredSole = new[] { 0.005f, 0.005f };
                var seededPivots = feet.Select(foot => foot.position).ToArray();
                float neutralForward = 0f;
                float commonTravel = float.PositiveInfinity;
                if (commonStride)
                {
                    for (int side = 0; side < 2; side++)
                    {
                        targets[side].x = feet[side].position.x;
                        targets[side].z = feet[side].position.z;
                        var offset = targets[side] - upper[side].position; offset.y = 0f;
                        // 양발 중심을 고관절 아래에 맞추고 성공한 웅크림 중심과 좌우 발 간격은 보존합니다.
                        targets[side].z += neutralForward - offset.z;
                        offset = targets[side] - upper[side].position; offset.y = 0f;
                        float along = offset.x * direction.x + offset.z * direction.y;
                        float across = Mathf.Max(0f, offset.sqrMagnitude - along * along);
                        float vertical = upper[side].position.y - targets[side].y;
                        float available = Mathf.Sqrt(Mathf.Max(0f, lengths[side] * lengths[side] - vertical * vertical - across)) - Mathf.Abs(along);
                        float fraction = clip.name.StartsWith("Sprint", StringComparison.Ordinal) ? .8f : .65f;
                        commonTravel = Mathf.Min(commonTravel, Mathf.Max(0f, available) * fraction);
                    }
                    if (Mathf.Abs(direction.x) > .5f)
                    { commonTravel = Mathf.Min(commonTravel, Mathf.Abs(targets[0].x - targets[1].x) * .45f); }
                }
                for (int side = 0; side < 2; side++)
                {
                    float legPhase = Mathf.Repeat(phase + side * 0.5f, 1f);
                    // 선택한 초기 자세의 발 배치를 보존합니다. CrouchIdle도 서 있는 Idle의 세계 좌표를 강요하지 않습니다.
                    if (!commonStride)
                    { targets[side].x = feet[side].position.x; targets[side].z = feet[side].position.z; }
                    float vertical = upper[side].position.y - targets[side].y;
                    float horizontalReachSquared = Mathf.Max(0f, lengths[side] * lengths[side] - vertical * vertical);
                    var offset = targets[side] - upper[side].position; offset.y = 0f;
                    float along = offset.x * direction.x + offset.z * direction.y;
                    float acrossSquared = Mathf.Max(0f, offset.sqrMagnitude - along * along);
                    float reach = Mathf.Max(0f, Mathf.Sqrt(Mathf.Max(0f, horizontalReachSquared - acrossSquared)) - Mathf.Abs(along)) * 0.6f;
                    if (Mathf.Abs(direction.x) > 0.5f) { reach = Mathf.Min(reach, Mathf.Abs(rest[0].x - rest[1].x) * 0.35f); }
                    if (boundedSwing)
                    {
                        reach *= 0.5f;
                        // 전체 발 간격 대신 각 발의 실제 hip 바깥 여유를 사용해 교차/비틀림 목표를 막습니다.
                        if (direction.x < -0.5f) { reach = Mathf.Min(reach, Mathf.Abs(offset.x) * 0.8f); }
                    }
                    // 공통 웅크림 후보의 큰 방향별 보폭은 RootY/무릎 자세를 벌려 혼합 시 발을 관통시킵니다.
                    // 중립 발 배치 주위 XZ 진폭만 줄이고 swing 높이·접지 기준은 유지합니다.
                    if (crouchReference != null) { reach *= 0.5f; }
                    if (commonStride) { reach = commonTravel; }
                    float travel = 0f, lift = 0f;
                    if (!idle && legPhase < 0.56f) { travel = Mathf.Lerp(reach, -reach, legPhase / 0.56f); }
                    else if (!idle)
                    {
                        float swing = (legPhase - 0.56f) / 0.44f;
                        travel = Mathf.Lerp(-reach, reach, Mathf.SmoothStep(0f, 1f, swing));
                        lift = Mathf.Sin(swing * Mathf.PI) * lengths[side] * (crouching || (!commonStride && boundedSwing) ? 0.12f : 0.18f);
                    }
                    targets[side] += new Vector3(direction.x * travel, lift, direction.y * travel);
                    // 진폭 계산 뒤 중심만 이동하여 뒤쪽 관절 한계와 전체 폭의 관계를 독립 관측합니다.
                    if (commonStride && !crouching) { targets[side].z += forwardCenterMeters; }
                    desiredSole[side] += lift;
                }
                float maximumRootY = commonStride && !crouching && !freeRootHeight ? pose.bodyPosition.y : float.PositiveInfinity;
                var solveKneeDirections = legSeed == null || useCalibrationKnee ? kneeDirections : Enumerable.Range(0, 2).Select(side => {
                    var bend = Vector3.ProjectOnPlane(lower[side].position - upper[side].position,
                        (feet[side].position - upper[side].position).normalized);
                    // 0.1mm 미만 굽힘의 방향은 신전 잡음이므로 같은 쪽 실측 calibration 평면을 사용합니다.
                    return bend.sqrMagnitude < 1e-8f ? kneeDirections[side] : bend.normalized;
                }).ToArray();
                if (commonStride && !crouching)
                {
                    // 완전 신전에서 수치 미분이 소실되지 않도록 실제 두 본 길이의 굽힌 해에서 시작합니다.
                    for (int side = 0; side < 2; side++)
                    { SolveLeg(upper[side], lower[side], feet[side], targets[side], rotations[side], side == 0 ? -1f : 1f, solveKneeDirections[side]); }
                    handler.GetHumanPose(ref pose);
                    foreach (int index in indices) { pose.muscles[index] = Mathf.Clamp(pose.muscles[index], -muscleLimit, muscleLimit); }
                    handler.SetHumanPose(ref pose);
                }
                float bodyMin = 0f; float[] errors = null; int iterations = 0, muscleClampCount = 0;
                var kneeAlignment = new float[2]; var solverSteps = new List<object>(); bool restartUsed = false;
                for (; iterations < 12; iterations++)
                {
                    if (diagnosticSample >= 0) { stages.Add(Snapshot("beforeSolve", iterations, pose)); }
                    var solve = SolveBoundedWalkPose(handler, ref pose, solveMuscles, upper, lower, feet, targets, rotations,
                        solveKneeDirections, lengths, animator.humanScale, diagnosticSample >= 0 || (commonStride && !crouching), !idle, maximumRootY,
                        sourceBody.z, allowRootZ ? .03f / animator.humanScale : 0f, allowKneeRestart && !restartUsed, muscleLimit: muscleLimit,
                        rootXCenter: sourceBody.x, rootXRadius: allowRootX ? rootXLimitMeters / animator.humanScale : 0f);
                    restartUsed |= solve.restarted;
                    if (diagnosticSample >= 0 || (commonStride && !crouching)) { solverSteps.Add(new { iterations, solve.initialCost, solve.finalCost, solve.acceptedSteps, solve.activeBounds, solve.constraints, solve.restarted }); }
                    if (diagnosticSample >= 0) { stages.Add(Snapshot("afterBoundedSolve", iterations, pose)); }
                    // 출력에서 보존할 RootXZ/RootQ/상체를 왕복 측정에서도 동일하게 유지합니다.
                    pose.bodyPosition.x = allowRootX ? Mathf.Clamp(pose.bodyPosition.x,
                        sourceBody.x - rootXLimitMeters / animator.humanScale, sourceBody.x + rootXLimitMeters / animator.humanScale) : sourceBody.x;
                    pose.bodyPosition.z = allowRootZ ? Mathf.Clamp(pose.bodyPosition.z,
                        sourceBody.z - .03f / animator.humanScale, sourceBody.z + .03f / animator.humanScale) : sourceBody.z;
                    pose.bodyRotation = sourceRotation;
                    for (int index = 0; index < HumanTrait.MuscleCount; index++)
                    {
                        if (IsWalkLegCurve(HumanTrait.MuscleName[index]) && Mathf.Abs(pose.muscles[index]) > 1f) { muscleClampCount++; }
                        pose.muscles[index] = IsWalkLegCurve(HumanTrait.MuscleName[index])
                            ? Mathf.Clamp(pose.muscles[index], -muscleLimit, muscleLimit) : sourceMuscles[index];
                    }
                    if (diagnosticSample >= 0) { stages.Add(Snapshot("boundedBeforeSet", iterations, pose)); }
                    handler.SetHumanPose(ref pose);
                    if (diagnosticSample >= 0) { stages.Add(Snapshot("afterSet", iterations, pose)); }
                    if (tail != null) { tail.rotation = tailWorld; }
                    bodyMin = BakeNative(skins, baked);
                    for (int side = 0; side < 2; side++)
                    {
                        var axis = (feet[side].position - upper[side].position).normalized;
                        kneeAlignment[side] = Vector3.Dot(Vector3.ProjectOnPlane(lower[side].position - upper[side].position, axis).normalized,
                            Vector3.ProjectOnPlane(kneeDirections[side], axis).normalized);
                    }
                    var measured = MeasureSoles(skins, baked, regions.feet, regions.soles);
                    errors = new[] { desiredSole[0] - measured.sole[0], desiredSole[1] - measured.sole[1] };
                    if (diagnosticSample >= 0)
                    {
                        feedback.Add(new { iterations, bodyMin, errors, desiredSole, kneeAlignment = kneeAlignment.ToArray(), measured = measured.raw,
                            targets = targets.Select(v => new[] { v.x, v.y, v.z }).ToArray(),
                            hips = upper.Select(t => new[] { t.position.x, t.position.y, t.position.z }).ToArray(),
                            pivots = feet.Select(t => new[] { t.position.x, t.position.y, t.position.z }).ToArray(),
                            rotationErrors = Enumerable.Range(0, 2).Select(side => Quaternion.Angle(feet[side].rotation, rotations[side])).ToArray() });
                    }
                    if ((errors.All(error => Mathf.Abs(error) <= 0.00025f) && bodyMin >= -0.004f
                        && kneeAlignment.All(dot => dot >= 0f)
                        && (!commonStride || Enumerable.Range(0, 2).All(side => Vector3.ProjectOnPlane(feet[side].position - targets[side], Vector3.up).magnitude <= .005f))
                        && Enumerable.Range(0, 2).All(side => Quaternion.Angle(feet[side].rotation, rotations[side]) <= 5f)) || iterations == 11) { break; }
                    // ponytail: 최대 12회 국소 보정입니다. 도달 불가 체형은 실패로 남기고 다음 실측에서 궤적을 조정합니다.
                    for (int side = 0; side < 2; side++)
                    {
                        // Native 제약 풀이에서는 실측 pivot-sole 간격으로 목표를 다시 계산합니다.
                        // 미도달 목표 누적 및 현재 hip 기준 clamp는 활성 RootY와 충돌해 지지발을 띄웁니다.
                        targets[side].y = feet[side].position.y + errors[side];
                    }
                    // 이동 발 관통은 위의 발 목표 피드백으로 보정합니다. 같은 관통으로 전신까지 올리면
                    // 지지발 도달 거리가 증가합니다. 발보다 낮은 몸통 관통만 별도로 올립니다.
                    if (bodyMin < -0.004f && (idle || bodyMin < measured.foot.Min()))
                    { pose.bodyPosition.y += (0.005f - bodyMin) / animator.humanScale; }
                    handler.SetHumanPose(ref pose);
                }
                float? tailMinY = null;
                if (tail != null)
                {
                    tailRotations[sample] = tail.localRotation;
                    if (tailVertices.Count == 0) { throw new InvalidOperationException("꼬리 스킨 정점 식별 실패"); }
                    var tailPositions = baked.Select(mesh => mesh.vertices).ToArray();
                    tailMinY = tailVertices.Min(v => skins[v.skin].transform.TransformPoint(tailPositions[v.skin][v.vertex]).y);
                }
                var roundTripPose = new HumanPose(); handler.GetHumanPose(ref roundTripPose);
                int actualMaxIndex = indices.OrderByDescending(index => Mathf.Abs(roundTripPose.muscles[index])).First();
                float actualMaxMuscle = Mathf.Abs(roundTripPose.muscles[actualMaxIndex]);
                bool roundTripBounded = actualMaxMuscle <= 1.00001f;
                bool solved = (!(allowRootZ || allowRootX || muscleLimit < 1f) || roundTripBounded) && errors.All(error => Mathf.Abs(error) <= 0.001f) && bodyMin >= -0.005f
                    && (!tailMinY.HasValue || tailMinY.Value >= -0.005f)
                    && (!commonStride || Enumerable.Range(0, 2).All(side => Vector3.ProjectOnPlane(feet[side].position - targets[side], Vector3.up).magnitude <= .005f))
                    && kneeAlignment.All(dot => dot >= 0f)
                    && Enumerable.Range(0, 2).All(side => Quaternion.Angle(feet[side].rotation, rotations[side]) <= 5f);
                if (!solved) { failedFrames++; }
                for (int i = 0; i < indices.Length; i++) { values[i][sample] = pose.muscles[indices[i]]; }
                roots[sample] = pose.bodyPosition.y;
                if (crouchReference != null)
                {
                    var root = new[] { pose.bodyPosition.x, pose.bodyPosition.y, pose.bodyPosition.z,
                        pose.bodyRotation.x, pose.bodyRotation.y, pose.bodyRotation.z, pose.bodyRotation.w };
                    for (int component = 0; component < root.Length; component++) { sharedRoots[component][sample] = root[component]; }
                }
                frames.Add(new { phase, iterations, solved, errors, desiredSole, bodyMin, tailMinY, muscleClampCount, kneeAlignment, solverSteps, before = sourceFeet,
                    hipHeights = upper.Select(t => t.position.y).ToArray(), footWidth = Mathf.Abs(feet[1].position.x - feet[0].position.x),
                    kneeFlexionDegrees = Enumerable.Range(0, 2).Select(side => 180f - Vector3.Angle(
                        upper[side].position - lower[side].position, feet[side].position - lower[side].position)).ToArray(),
                    commonStride, preserveStandingRotation, forwardCenterMeters, useLegSeedBody, freeRootHeight, allowRootZ, allowKneeRestart, useCalibrationKnee, muscleLimit, allowRootX, rootXLimitMeters, restartUsed,
                    solveKneeDirections = solveKneeDirections.Select(v => new[] { v.x, v.y, v.z }).ToArray(),
                    rootZOffsetMeters = (pose.bodyPosition.z - sourceBody.z) * animator.humanScale,
                    rootXOffsetMeters = (pose.bodyPosition.x - sourceBody.x) * animator.humanScale,
                    requestedMaxMuscle = indices.Max(index => Mathf.Abs(pose.muscles[index])), actualMaxMuscle,
                    actualMaxMuscleName = HumanTrait.MuscleName[actualMaxIndex], actualMaxMuscleValue = roundTripPose.muscles[actualMaxIndex],
                    roundTripBounded, roundTripMuscleDelta = indices.Max(index => Mathf.Abs(roundTripPose.muscles[index] - pose.muscles[index])),
                    sourceBodyRotation = new[] { sourceRotation.x, sourceRotation.y, sourceRotation.z, sourceRotation.w },
                    referenceBodyRotation = new[] { common.bodyRotation.x, common.bodyRotation.y, common.bodyRotation.z, common.bodyRotation.w },
                    legSeed = legSeed == null ? null : legSeed.name,
                    solvedMuscles = indices.Select(index => new { name = HumanTrait.MuscleName[index], value = pose.muscles[index] }).ToArray(),
                    neutralForward, maximumRootY = float.IsPositiveInfinity(maximumRootY) ? (float?)null : maximumRootY, commonTravel = commonStride ? commonTravel : 0f,
                    seededPivots = seededPivots.Select(v => new[] { v.x, v.y, v.z }).ToArray(),
                    horizontalErrors = Enumerable.Range(0, 2).Select(side => Vector3.ProjectOnPlane(feet[side].position - targets[side], Vector3.up).magnitude).ToArray(),
                    targetDistances = Enumerable.Range(0, 2).Select(side => Vector3.Distance(upper[side].position, targets[side])).ToArray(),
                    pivotErrors = Enumerable.Range(0, 2).Select(side => Vector3.Distance(feet[side].position, targets[side])).ToArray(),
                    targetPivots = targets.Select(v => new[] { v.x, v.y, v.z }).ToArray(),
                    rotationErrors = Enumerable.Range(0, 2).Select(side => Quaternion.Angle(feet[side].rotation, rotations[side])).ToArray(),
                    after = MeasureSoles(skins, baked, regions.feet, regions.soles).raw, leftPivot = Position(animator, HumanBodyBones.LeftFoot), rightPivot = Position(animator, HumanBodyBones.RightFoot) });
            }
            if (diagnosticSample < 0)
            {
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                {
                    if (binding.propertyName.StartsWith("LeftFoot") || binding.propertyName.StartsWith("RightFoot"))
                    { AnimationUtility.SetEditorCurve(clip, binding, null); }
                }
                for (int i = 0; i < indices.Length; i++) { WriteCurve(clip, HumanTrait.MuscleName[indices[i]], values[i]); }
                WriteCurve(clip, "RootT.y", roots);
                if (tail != null)
                {
                    string path = AnimationUtility.CalculateTransformPath(tail, animator.transform);
                    for (int component = 0; component < 4; component++)
                    {
                        var keys = tailRotations.Select((rotation, frame) => new Keyframe(clip.length * frame / 96f, rotation[component])).ToArray();
                        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation." + "xyzw"[component]), new AnimationCurve(keys));
                    }
                    clip.EnsureQuaternionContinuity();
                }
                if (crouchReference != null)
                {
                    string[] bindings = { "RootT.x", "RootT.y", "RootT.z", "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
                    for (int component = 0; component < bindings.Length; component++) { WriteCurve(clip, bindings[component], sharedRoots[component]); }
                }
            }
            return (new { calibration, soleSelection = regions.metadata, lengths, rest = rest.Select(v => new[] { v.x, v.y, v.z }).ToArray(),
                kneeDirections = kneeDirections.Select(v => new[] { v.x, v.y, v.z }).ToArray(),
                solver = "boundedHumanPose", maximumFootRotationErrorDegrees = 5f, failedFrames, frames, stages, feedback, note = "하체 머슬+RootY 후보. 동일 sole 정의로 pose 왕복 측정; 저장 전 클립 재생/Native 검증 필요." },
                failedFrames == 0 ? null : "하체 접지 pose 수렴 실패=" + failedFrames);

            object Snapshot(string stage, int iteration, HumanPose captured)
            {
                return new { stage, iteration, bodyPosition = new[] { captured.bodyPosition.x, captured.bodyPosition.y, captured.bodyPosition.z },
                    bodyRotation = new[] { captured.bodyRotation.x, captured.bodyRotation.y, captured.bodyRotation.z, captured.bodyRotation.w },
                    upper = upper.Select(t => new[] { t.position.x, t.position.y, t.position.z }).ToArray(),
                    lower = lower.Select(t => new[] { t.position.x, t.position.y, t.position.z }).ToArray(),
                    feet = feet.Select(t => new[] { t.position.x, t.position.y, t.position.z }).ToArray(),
                    footRotations = feet.Select(t => new[] { t.rotation.x, t.rotation.y, t.rotation.z, t.rotation.w }).ToArray(),
                    muscles = indices.Select(i => new { name = HumanTrait.MuscleName[i], value = captured.muscles[i],
                        reference = reference.muscles[i], clamped = Mathf.Abs(captured.muscles[i]) > 1f }).ToArray() };
            }
        }
        finally { handler?.Dispose(); foreach (var mesh in meshes) { Object.DestroyImmediate(mesh); } EditorSceneManager.ClosePreviewScene(scene); }
    }

    /// <summary>[기능]: 실제 Humanoid 머슬 범위 안에서 양발 위치·회전과 기준 무릎 방향을 함께 풉니다. [작성자]: 윤승종</summary>
    private static (float initialCost, float finalCost, int acceptedSteps, int activeBounds, object[] constraints, bool restarted) SolveBoundedWalkPose(HumanPoseHandler handler, ref HumanPose pose, int[] muscles,
        Transform[] upper, Transform[] lower, Transform[] feet, Vector3[] targets, Quaternion[] rotations,
        Vector3[] kneeDirections, float[] lengths, float humanScale, bool captureConstraints, bool moving, float maximumRootY = float.PositiveInfinity, float rootZCenter = 0f, float rootZRadius = 0f, bool allowKneeRestart = false, int maximumIterations = 3, float muscleLimit = 1f, float rootXCenter = 0f, float rootXRadius = 0f)
    {
        var work = pose; work.muscles = (float[])pose.muscles.Clone();
        bool solveRootZ = rootZRadius > 0f, solveRootX = rootXRadius > 0f;
        int rootYIndex = muscles.Length;
        int rootZIndex = solveRootZ ? muscles.Length + 1 : -1;
        int rootXIndex = solveRootX ? muscles.Length + 1 + (solveRootZ ? 1 : 0) : -1;
        float minimumRootZ = rootZCenter - rootZRadius, maximumRootZ = rootZCenter + rootZRadius;
        float minimumRootX = rootXCenter - rootXRadius, maximumRootX = rootXCenter + rootXRadius;
        int count = muscles.Length + 1 + (solveRootZ ? 1 : 0) + (solveRootX ? 1 : 0); float initialCost = 0f; int acceptedSteps = 0, activeBounds = 0;
        var constraints = captureConstraints ? new List<object>() : null;
        bool stalled = false, restarted = false;
        var values = muscles.Select(i => Mathf.Clamp(work.muscles[i], -muscleLimit, muscleLimit)).Concat(new[] { Mathf.Min(work.bodyPosition.y, maximumRootY) }).ToArray();
        if (solveRootZ) { values = values.Concat(new[] { Mathf.Clamp(work.bodyPosition.z, minimumRootZ, maximumRootZ) }).ToArray(); }
        if (solveRootX) { values = values.Concat(new[] { Mathf.Clamp(work.bodyPosition.x, minimumRootX, maximumRootX) }).ToArray(); }
        // ponytail: 기본 3회, 새 seed는 stall 또는 최대 12회까지 풉니다. 최종 스킨 guard는 호출자가 그대로 검사합니다.
        for (int iteration = 0; iteration < maximumIterations; iteration++)
        {
            Apply(values); var residual = Residual(); float cost = residual.Sum(v => v * v);
            if (iteration == 0) { initialCost = cost; }
            var jacobian = new float[residual.Length, count];
            for (int column = 0; column < count; column++)
            {
                var probe = (float[])values.Clone();
                float step = column == rootYIndex ? (values[column] >= maximumRootY ? -0.001f : 0.001f)
                    : column == rootZIndex ? (values[column] >= maximumRootZ - .001f ? -.001f : .001f)
                    : column == rootXIndex ? (values[column] >= maximumRootX - .001f ? -.001f : .001f)
                    : (values[column] > 0.99f ? -0.001f : 0.001f);
                probe[column] += step; Apply(probe); var perturbed = Residual();
                for (int row = 0; row < residual.Length; row++) { jacobian[row, column] = (perturbed[row] - residual[row]) / step; }
            }
            var system = new double[count, count + 1]; var gradientStep = new float[count];
            for (int i = 0; i < count; i++)
            {
                for (int j = 0; j < count; j++)
                {
                    for (int row = 0; row < residual.Length; row++) { system[i, j] += jacobian[row, i] * jacobian[row, j]; }
                    if (i == j) { system[i, j] += 0.0001; }
                }
                for (int row = 0; row < residual.Length; row++) { system[i, count] -= jacobian[row, i] * residual[row]; }
                gradientStep[i] = (float)(system[i, count] / system[i, i]);
            }
            var boundary = captureConstraints ? Enumerable.Range(0, muscles.Length)
                .Where(i => Mathf.Abs(values[i]) >= muscleLimit).Select(i => new {
                    name = HumanTrait.MuscleName[muscles[i]], value = values[i], descent = gradientStep[i],
                    fixedByActiveSet = (values[i] >= muscleLimit && gradientStep[i] > 0f) || (values[i] <= -muscleLimit && gradientStep[i] < 0f)
                }).ToArray() : null;
            // 한계에서 바깥쪽으로 내려가는 변수는 고정한 뒤 나머지 변수의 Newton 해를 다시 풉니다.
            // 해를 구한 뒤 잘라내기만 하면 불가능한 관절 이동에 기대어 나머지 관절의 보정도 지연됩니다.
            for (int i = 0; i < count; i++)
            {
                bool outward = i == rootYIndex ? values[i] >= maximumRootY && gradientStep[i] > 0f
                    : i == rootZIndex ? (values[i] >= maximumRootZ && gradientStep[i] > 0f) || (values[i] <= minimumRootZ && gradientStep[i] < 0f)
                    : i == rootXIndex ? (values[i] >= maximumRootX && gradientStep[i] > 0f) || (values[i] <= minimumRootX && gradientStep[i] < 0f)
                    : (values[i] >= muscleLimit && gradientStep[i] > 0f) || (values[i] <= -muscleLimit && gradientStep[i] < 0f);
                if (!outward) { continue; }
                for (int j = 0; j < count; j++) { system[i, j] = 0d; system[j, i] = 0d; }
                system[i, i] = 1d; system[i, count] = 0d; gradientStep[i] = 0f; activeBounds++;
            }
            // 감쇠로 양의 정부호인 작은 정규방정식을 부분 피벗 소거로 풉니다.
            for (int column = 0; column < count; column++)
            {
                int pivot = column;
                for (int row = column + 1; row < count; row++)
                { if (Math.Abs(system[row, column]) > Math.Abs(system[pivot, column])) { pivot = row; } }
                for (int j = column; j <= count; j++)
                { double swap = system[column, j]; system[column, j] = system[pivot, j]; system[pivot, j] = swap; }
                double divisor = system[column, column];
                for (int j = column; j <= count; j++) { system[column, j] /= divisor; }
                for (int row = 0; row < count; row++)
                {
                    if (row == column) { continue; }
                    double factor = system[row, column];
                    for (int j = column; j <= count; j++) { system[row, j] -= factor * system[column, j]; }
                }
            }
            bool improved = false; int acceptedDirection = -1; float acceptedScale = 0f;
            // 성분별 제한은 Newton 방향을 바꾸므로 모든 변수에 단일 축소율을 적용합니다.
            for (int attempt = 0; attempt < 2 && !improved; attempt++)
            {
                var direction = Enumerable.Range(0, count).Select(i => attempt == 0 ? (float)system[i, count] : gradientStep[i]).ToArray();
                float ratio = 1f;
                for (int i = 0; i < count; i++)
                {
                    float limit = i >= muscles.Length ? 0.025f / humanScale : 0.15f;
                    ratio = Mathf.Max(ratio, Mathf.Abs(direction[i]) / limit);
                }
                // 제한 경계에서 Newton 방향이 막히면 전처리한 경사 방향으로 남은 변수의 감소를 시도합니다.
                for (float scale = 1f / ratio; scale >= 0.0078125f / ratio; scale *= 0.5f)
                {
                    var trial = (float[])values.Clone();
                    for (int i = 0; i < count; i++)
                    {
                        trial[i] += scale * direction[i];
                        if (i < muscles.Length) { trial[i] = Mathf.Clamp(trial[i], -muscleLimit, muscleLimit); }
                        else if (i == rootYIndex) { trial[i] = Mathf.Min(trial[i], maximumRootY); }
                        else if (i == rootZIndex) { trial[i] = Mathf.Clamp(trial[i], minimumRootZ, maximumRootZ); }
                        else if (i == rootXIndex) { trial[i] = Mathf.Clamp(trial[i], minimumRootX, maximumRootX); }
                    }
                    Apply(trial); var candidate = Residual();
                    if (candidate.Sum(v => v * v) < cost)
                    { values = trial; improved = true; acceptedSteps++; acceptedDirection = attempt; acceptedScale = scale; break; }
                }
            }
            if (captureConstraints)
            {
                Apply(values);
                constraints.Add(new { iteration, boundary, rootY = values[rootYIndex], rootAtCeiling = values[rootYIndex] >= maximumRootY,
                    rootZOffsetMeters = (solveRootZ ? values[rootZIndex] - rootZCenter : 0f) * humanScale,
                    rootXOffsetMeters = (solveRootX ? values[rootXIndex] - rootXCenter : 0f) * humanScale,
                    rootXAtBound = solveRootX && (values[rootXIndex] <= minimumRootX || values[rootXIndex] >= maximumRootX),
                    rootZAtBound = solveRootZ && (values[rootZIndex] <= minimumRootZ || values[rootZIndex] >= maximumRootZ), acceptedDirection, acceptedScale, initialCost = cost,
                    kneeBendMeters = Enumerable.Range(0, 2).Select(side => Vector3.ProjectOnPlane(lower[side].position - upper[side].position,
                        (feet[side].position - upper[side].position).normalized).magnitude).ToArray(),
                    finalCost = Residual().Sum(v => v * v) });
            }
            if (!improved) { stalled = true; break; }
        }
        Apply(values); pose = work;
        float finalCost = Residual().Sum(v => v * v);
        float minimumBend = Enumerable.Range(0, 2).Min(side => Vector3.ProjectOnPlane(lower[side].position - upper[side].position,
            (feet[side].position - upper[side].position).normalized).magnitude);
        if (allowKneeRestart && stalled && minimumBend < .001f)
        {
            restarted = true;
            var stalledPose = pose; stalledPose.muscles = (float[])pose.muscles.Clone();
            // 한 프레임에서 두 seed만 비교합니다. 목표·몸통 회전·머슬 범위·최종 guard는 바꾸지 않습니다.
            foreach (float lowering in new[] { .01f, .02f })
            {
                var seed = stalledPose; seed.muscles = (float[])stalledPose.muscles.Clone();
                seed.bodyPosition.y -= lowering / humanScale;
                handler.SetHumanPose(ref seed);
                var seedStages = captureConstraints ? new List<object> { MeasureSeed("loweredBeforeAnalytic", seed) } : null;
                for (int side = 0; side < 2; side++)
                { SolveLeg(upper[side], lower[side], feet[side], targets[side], rotations[side], side == 0 ? -1f : 1f, kneeDirections[side]); }
                var measuredSeed = new HumanPose(); handler.GetHumanPose(ref measuredSeed);
                if (captureConstraints) { seedStages.Add(MeasureSeed("analyticBeforeCanonicalClamp", measuredSeed)); }
                foreach (int index in muscles) { seed.muscles[index] = Mathf.Clamp(measuredSeed.muscles[index], -muscleLimit, muscleLimit); }
                handler.SetHumanPose(ref seed);
                if (captureConstraints) { seedStages.Add(MeasureSeed("canonicalAfterClamp", seed)); }
                var seedBendMeters = Enumerable.Range(0, 2).Select(side => Vector3.ProjectOnPlane(lower[side].position - upper[side].position,
                    (feet[side].position - upper[side].position).normalized).magnitude).ToArray();
                var retry = SolveBoundedWalkPose(handler, ref seed, muscles, upper, lower, feet, targets, rotations,
                    kneeDirections, lengths, humanScale, captureConstraints, moving, maximumRootY, rootZCenter, rootZRadius, false, 12, muscleLimit, rootXCenter, rootXRadius);
                bool accepted = retry.finalCost < finalCost;
                if (captureConstraints) { constraints.Add(new { restartLoweringMeters = lowering, minimumBend, seedBendMeters, seedStages, maximumIterations = 12,
                    retryAcceptedSteps = retry.acceptedSteps, previousCost = finalCost, retry.initialCost, retry.finalCost, accepted, retry.constraints }); }
                if (accepted)
                {
                    pose = seed; pose.muscles = (float[])seed.muscles.Clone(); finalCost = retry.finalCost;
                    acceptedSteps += retry.acceptedSteps; activeBounds += retry.activeBounds;
                }
            }
            handler.SetHumanPose(ref pose);
        }
        return (initialCost, finalCost, acceptedSteps, activeBounds, constraints?.ToArray(), restarted);

        /// <summary>[기능]: analytic 해와 canonical clamp 전후의 실제 본 도달거리·굽힘·머슬·몸통 기준을 분리 기록합니다. [작성자]: 윤승종</summary>
        object MeasureSeed(string stage, HumanPose requested)
        {
            var actual = new HumanPose(); handler.GetHumanPose(ref actual);
            return new { stage, requestedRoot = new[] { requested.bodyPosition.x, requested.bodyPosition.y, requested.bodyPosition.z },
                actualRoot = new[] { actual.bodyPosition.x, actual.bodyPosition.y, actual.bodyPosition.z },
                requestedBodyQ = new[] { requested.bodyRotation.x, requested.bodyRotation.y, requested.bodyRotation.z, requested.bodyRotation.w },
                actualBodyQ = new[] { actual.bodyRotation.x, actual.bodyRotation.y, actual.bodyRotation.z, actual.bodyRotation.w },
                bodyRoundTripAngle = Quaternion.Angle(requested.bodyRotation, actual.bodyRotation),
                legMuscles = muscles.Select(index => new { name = HumanTrait.MuscleName[index], requested = requested.muscles[index], actual = actual.muscles[index] }).ToArray(),
                legs = Enumerable.Range(0, 2).Select(side => {
                    float thigh = Vector3.Distance(upper[side].position, lower[side].position);
                    float shin = Vector3.Distance(lower[side].position, feet[side].position);
                    var axis = (feet[side].position - upper[side].position).normalized;
                    var bend = Vector3.ProjectOnPlane(lower[side].position - upper[side].position, axis);
                    return new { side, thigh, shin, targetDistance = Vector3.Distance(upper[side].position, targets[side]),
                        actualDistance = Vector3.Distance(upper[side].position, feet[side].position),
                        targetReachMargin = thigh + shin - Vector3.Distance(upper[side].position, targets[side]),
                        bendMeters = bend.magnitude, kneeDirection = new[] { kneeDirections[side].x, kneeDirections[side].y, kneeDirections[side].z },
                        bendDirection = new[] { bend.normalized.x, bend.normalized.y, bend.normalized.z },
                        pivotError = Vector3.Distance(feet[side].position, targets[side]), flatError = Quaternion.Angle(feet[side].rotation, rotations[side]) };
                }).ToArray() };
        }

        /// <summary>[기능]: 허용 머슬과 기하 높이 상한 안의 후보를 실제 Humanoid에 적용합니다. [작성자]: 윤승종</summary>
        void Apply(float[] input)
        {
            for (int i = 0; i < muscles.Length; i++) { work.muscles[muscles[i]] = Mathf.Clamp(input[i], -muscleLimit, muscleLimit); }
            work.bodyPosition.y = Mathf.Min(input[rootYIndex], maximumRootY);
            if (solveRootZ) { work.bodyPosition.z = Mathf.Clamp(input[rootZIndex], minimumRootZ, maximumRootZ); }
            if (solveRootX) { work.bodyPosition.x = Mathf.Clamp(input[rootXIndex], minimumRootX, maximumRootX); }
            handler.SetHumanPose(ref work);
        }
        /// <summary>[기능]: 목표 발 위치·회전과 기존 무릎 방향의 오차를 같은 비용으로 반환합니다. [작성자]: 윤승종</summary>
        float[] Residual()
        {
            // 추정 초기 RootY로 되돌리는 비용은 실제 발 접지와 충돌합니다.
            // RootY도 발 위치·회전 제약으로 결정하고 감쇠/스텝 한계로 급변만 제한합니다.
            var result = new float[18];
            for (int side = 0; side < 2; side++)
            {
                var position = feet[side].position - targets[side];
                var delta = feet[side].rotation * Quaternion.Inverse(rotations[side]);
                delta.ToAngleAxis(out float angle, out Vector3 axis);
                var rotation = Mathf.Abs(Mathf.DeltaAngle(0f, angle)) < 0.001f ? Vector3.zero
                    : axis.normalized * (Mathf.DeltaAngle(0f, angle) * Mathf.Deg2Rad * lengths[side] * 0.5f);
                var legAxis = (feet[side].position - upper[side].position).normalized;
                var bend = Vector3.ProjectOnPlane(lower[side].position - upper[side].position, legAxis);
                var reference = Vector3.ProjectOnPlane(kneeDirections[side], legAxis).normalized;
                // 이동 중 완전 신전에서는 무릎 평면이 사라집니다. 미소 벡터 정규화 대신 실제 굽힘 거리로 비용을 연속화합니다.
                // 검증된 Idle 비용은 유지하며, 이동도 기존 앞방향 무릎/발 회전/접지 guard를 그대로 통과해야 합니다.
                var knee = moving ? (bend - reference * bend.magnitude) * 0.1f
                    : (bend.normalized - reference) * (lengths[side] * 0.1f);
                int offset = side * 9;
                for (int component = 0; component < 3; component++)
                { result[offset + component] = position[component]; result[offset + 3 + component] = rotation[component]; result[offset + 6 + component] = knee[component]; }
            }
            return result;
        }
    }

    /// <summary>[기능]: 접지 제작·저장이 함께 사용하는 허용 하체 머슬 이름을 판별합니다. [작성자]: 윤승종</summary>
    private static bool IsWalkLegCurve(string property)
    {
        return (property.StartsWith("Left ", StringComparison.Ordinal) || property.StartsWith("Right ", StringComparison.Ordinal))
            && (property.Contains("Upper Leg") || property.Contains("Lower Leg") || property.Contains("Foot") || property.Contains("Toes"));
    }

    /// <summary>[기능]: sole 식별을 재사용하여 공통 RootY의 지지발 허용구간을 풀고 후보 재샘플링 오차를 기록합니다. [작성자]: 윤승종</summary>
    private static (Vector2 gait, object report, string failure) CorrectWalkSoles(GameObject prefab, AnimationClip clip, Vector2 direction, bool idle)
    {
        var scene = EditorSceneManager.NewPreviewScene(); var meshes = new List<Mesh>();
        try
        {
            var model = Object.Instantiate(prefab); SceneManager.MoveGameObjectToScene(model, scene);
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) { behaviour.enabled = false; }
            var animator = model.GetComponentInChildren<Animator>(true); animator.runtimeAnimatorController = null;
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.gameObject.activeInHierarchy).ToArray();
            foreach (var skin in skins) { meshes.Add(new Mesh()); }
            var baked = meshes.ToArray();
            AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + "Idle.anim").SampleAnimation(animator.gameObject, 0f);
            BakeNative(skins, baked);
            var regions = IdentifySoles(animator, skins, baked);
            var root = Curve(clip, "RootT.y");
            var roots = new float[97]; var before = new List<object>(); var after = new List<object>();
            var rates = new List<float>(); var previous = new Vector3[2];
            var originalBodyMin = new float[97];
            int infeasible = 0, contactFailures = 0, newBodyPenetration = 0, wrongDirection = 0;
            for (int sample = 0; sample <= 96; sample++)
            {
                float phase = sample / 96f, time = clip.length * phase;
                clip.SampleAnimation(animator.gameObject, time);
                originalBodyMin[sample] = BakeNative(skins, baked);
                var feet = MeasureSoles(skins, baked, regions.feet, regions.soles);
                var stance = new[] { idle || Mathf.Repeat(phase, 1f) < 0.56f, idle || Mathf.Repeat(phase + 0.5f, 1f) < 0.56f };
                float lowerShift = -0.005f - feet.foot.Min(), upperShift = float.PositiveInfinity, sum = 0f;
                int supportCount = 0;
                for (int side = 0; side < 2; side++)
                {
                    var position = animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot).position;
                    if (stance[side])
                    {
                        lowerShift = Mathf.Max(lowerShift, -feet.sole[side]);
                        upperShift = Mathf.Min(upperShift, 0.01f - feet.sole[side]);
                        sum += feet.sole[side]; supportCount++;
                        // 높이 외 커브는 변경하지 않으므로 수평 stance 속도는 원본 클립에서 실측합니다.
                        float previousPhase = (sample - 1) / 96f + side * 0.5f;
                        if (!idle && sample > 0 && Mathf.Repeat(previousPhase, 1f) < 0.56f)
                        {
                            var delta = previous[side] - position;
                            float rate = (delta.x * direction.x + delta.z * direction.y) * 96f / clip.length;
                            rates.Add(rate); if (rate <= 0f) { wrongDirection++; }
                        }
                    }
                    previous[side] = position;
                }
                bool feasible = lowerShift <= upperShift;
                if (!feasible) { infeasible++; }
                float shift = feasible ? Mathf.Clamp(0.005f - sum / supportCount, lowerShift, upperShift) : lowerShift;
                roots[sample] = root.Evaluate(time) + shift / animator.humanScale;
                before.Add(new { phase, feet = feet.raw, stance, lowerShift, upperShift, feasible, requestedShiftMeters = shift,
                    originalRootY = root.Evaluate(time), candidateRootY = roots[sample] });
            }
            WriteCurve(clip, "RootT.y", roots);
            for (int sample = 0; sample <= 96; sample++)
            {
                float phase = sample / 96f;
                clip.SampleAnimation(animator.gameObject, clip.length * phase);
                float bodyMin = BakeNative(skins, baked);
                var feet = MeasureSoles(skins, baked, regions.feet, regions.soles);
                var stance = new[] { idle || Mathf.Repeat(phase, 1f) < 0.56f, idle || Mathf.Repeat(phase + 0.5f, 1f) < 0.56f };
                bool contact = feet.foot.All(y => y >= -0.005f)
                    && (!stance[0] || (feet.sole[0] >= 0f && feet.sole[0] <= 0.01f))
                    && (!stance[1] || (feet.sole[1] >= 0f && feet.sole[1] <= 0.01f));
                bool worsenedBody = originalBodyMin[sample] >= -0.005f && bodyMin < -0.005f;
                if (!contact) { contactFailures++; }
                if (worsenedBody) { newBodyPenetration++; }
                after.Add(new { phase, feet = feet.raw, stance, contact, worsenedBody });
            }
            rates.Sort();
            float medianRate = rates.Count == 0 ? 0f : rates[rates.Count / 2];
            string failure = infeasible > 0 || contactFailures > 0 || newBodyPenetration > 0 || (!idle && medianRate <= 0f)
                ? $"공통 RootY 불가능={infeasible}, 재측정 접지 실패={contactFailures}, 새 전신 관통={newBodyPenetration}, stance 속도 중앙값={medianRate}" : null;
            return (new Vector2(medianRate * clip.length, clip.length), new { soleSelection = regions.metadata, before, after,
                infeasible, contactFailures, newBodyPenetration, wrongDirection, medianRate,
                note = "SampleAnimation 후보 측정입니다. 양발 높이 차이/전신 관통은 RootY로 숨기지 않으며 실패 후보는 저장하지 않습니다. 보폭은 지지구간 foot pivot 수평 이동의 부호 있는 중앙값으로 재측정합니다." }, failure);
        }
        finally { foreach (var mesh in meshes) { Object.DestroyImmediate(mesh); } EditorSceneManager.ClosePreviewScene(scene); }
    }

    /// <summary>[기능]: 현재 모션을 수정하지 않고 발 스킨의 접지 실패 baseline을 저장합니다. [작성자]: 윤승종</summary>
    public static object InspectWalkGrounding()
    {
        return MeasureWalkGrounding(false);
    }

    /// <summary>[기능]: 성공한 웅크림 다리 초기값과 서기 상체를 분리하여 지정 보행 한 프레임의 실제 제약을 기록합니다. [작성자]: 윤승종</summary>
    public static object InspectMotionQualityCandidateFrame(string motion = "Sprint", int sample = 0, bool preserveStandingRotation = true, float forwardCenterMeters = 0f, bool useLegSeedBody = false, bool freeRootHeight = false, bool useLegSeed = false, bool allowRootZ = false, bool allowKneeRestart = false, bool useCalibrationKnee = false, float muscleLimit = 1f, bool allowRootX = false, float rootXLimitMeters = .03f)
    {
        if (EditorApplication.isPlaying || (motion != "Walk" && motion != "Sprint" && motion != "WalkBackward") || sample < 0 || sample > 96 || float.IsNaN(forwardCenterMeters) || float.IsInfinity(forwardCenterMeters))
        { throw new InvalidOperationException("편집 모드 Walk/WalkBackward/Sprint의 0~96 프레임만 지정하세요."); }
        if (float.IsNaN(muscleLimit) || muscleLimit <= 0f || muscleLimit > 1f) { throw new InvalidOperationException("제작 입력 머슬 한계는 0 초과 1 이하만 허용합니다."); }
        if (float.IsNaN(rootXLimitMeters) || rootXLimitMeters <= 0f || rootXLimitMeters > .045f
            || (motion != "WalkBackward" && rootXLimitMeters != .03f))
        { throw new InvalidOperationException("RootX 반경 변경은 후진 단일 검사에서 최대 45mm만 허용합니다."); }
        string output = "/tmp/gw-motion-quality-20261003/frame-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        Directory.CreateDirectory(output);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Players/Player_Cat.prefab");
        string seedName = motion == "WalkBackward" ? "CrouchBackward_Cat" : "CrouchWalk_Cat";
        Vector2 direction = motion == "WalkBackward" ? Vector2.down : Vector2.up;
        var crouch = Object.Instantiate(AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + seedName + ".anim")); crouch.name = seedName;
        var candidate = Object.Instantiate(AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + motion + "_Cat.anim")); candidate.name = motion + "_Cat";
        try
        {
            object seedReport = null;
            if (motion == "Sprint" || useLegSeedBody || useLegSeed)
            {
                var seed = AuthorGroundedWalkPose(prefab, crouch, direction, false,
                    crouchReference: AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + "CrouchIdle_Cat.anim"), commonStride: true);
                seedReport = new { seed.report, seed.failure };
            }
            var result = AuthorGroundedWalkPose(prefab, candidate, direction, false, diagnosticSample: sample,
                crouchReference: AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + "Idle_Cat.anim"), commonStride: true,
                legSeed: motion == "Sprint" || useLegSeedBody || useLegSeed ? crouch : null, preserveStandingRotation: preserveStandingRotation,
                forwardCenterMeters: forwardCenterMeters, useLegSeedBody: useLegSeedBody, freeRootHeight: freeRootHeight, allowRootZ: allowRootZ, allowKneeRestart: allowKneeRestart, useCalibrationKnee: useCalibrationKnee, muscleLimit: muscleLimit, allowRootX: allowRootX, rootXLimitMeters: rootXLimitMeters);
            string reportPath = output + "/frame.json";
            File.WriteAllText(reportPath, JsonConvert.SerializeObject(new { assetsModified = false, motion, sample, preserveStandingRotation, forwardCenterMeters, useLegSeedBody, freeRootHeight, useLegSeed, allowRootZ, allowKneeRestart, useCalibrationKnee, muscleLimit, allowRootX, rootXLimitMeters, seedReport, result.report, result.failure,
                note = "단일 제작 프레임 진단이며 Native 재생/혼합/시각 품질 증명이 아닙니다." }, Formatting.Indented));
            return new { reportPath, assetsModified = false, result.failure };
        }
        catch (Exception error)
        { File.WriteAllText(output + "/failure.json", error.ToString()); throw; }
        finally { Object.DestroyImmediate(crouch); Object.DestroyImmediate(candidate); }
    }

    /// <summary>[기능]: 대표 세 보행과 서기 투척을 메모리에서 제작하여 도달성과 Native 품질을 먼저 관측합니다. [작성자]: 윤승종</summary>
    public static object InspectMotionQualityCandidates() => MotionQualityCandidates(false, true);

    /// <summary>[기능]: 두 투척 후보만 메모리에서 제작하고 Cat/Dog 전체 자세·연속·취소 Native 계약을 비저장 검사합니다. [작성자]: 윤승종</summary>
    public static object InspectMotionQualityThrowCandidates()
    {
        if (EditorApplication.isPlaying) { throw new InvalidOperationException("투척 후보는 편집 모드에서 실행하세요."); }
        string output = "/tmp/gw-motion-quality-20261003/throw-candidates-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        Directory.CreateDirectory(output);
        var candidates = new Dictionary<string, AnimationClip>(); var failures = new List<string>(); var reports = new List<object>();
        string reportPath = output + "/throwing.json";
        try
        {
            foreach (string name in new[] { "ThrowCard", "ThrowCardProne" })
            {
                var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + name + ".anim");
                if (source == null) { throw new InvalidOperationException("기존 투척 클립 누락: " + name); }
                var candidate = Object.Instantiate(source); candidate.name = source.name; candidates.Add(name, candidate);
                AuthorVisibleCardThrow(candidate, name == "ThrowCardProne", output, nativeReference: true);
            }
            foreach (string character in new[] { "Cat", "Dog" })
            { reports.Add(VerifyCharacter(character, output, failures, candidates: candidates, throwOnly: true)); }
            File.WriteAllText(reportPath, JsonConvert.SerializeObject(new { assetsModified = false, failures, reports, visualAcceptancePending = true }, Formatting.Indented));
            return new { reportPath, assetsModified = false, failureCount = failures.Count };
        }
        catch (Exception error)
        { File.WriteAllText(output + "/failure.json", JsonConvert.SerializeObject(new { error = error.ToString(), assetsModified = false, failures, reports }, Formatting.Indented)); throw; }
        finally { foreach (var clip in candidates.Values) { Object.DestroyImmediate(clip); } }
    }

    /// <summary>[기능]: 전체 Cat/Dog 후보를 메모리에서 검사하며 에셋은 저장하지 않습니다. [작성자]: 윤승종</summary>
    public static object InspectAllMotionQualityCandidates() => MotionQualityCandidates(false, false);

    /// <summary>[기능]: 전체 후보의 제작·Native 계약 통과 후 기존 에셋과 보폭 필드만 저장합니다. [작성자]: 윤승종</summary>
    public static object RunMotionQualityCandidates() => MotionQualityCandidates(true, false);

    /// <summary>[기능]: 기존 제작기와 Native 관측기를 재사용하고 실패 포즈도 저장 전에 보고합니다. [작성자]: 윤승종</summary>
    private static object MotionQualityCandidates(bool save, bool representative)
    {
        if (EditorApplication.isPlaying) { throw new InvalidOperationException("모션 후보는 편집 모드에서 실행하세요."); }
        string output = "/tmp/gw-motion-quality-20261003/candidates-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        Directory.CreateDirectory(output);
        var pending = new List<(AnimationClip source, AnimationClip candidate)>();
        var reports = new List<object>(); var failures = new List<string>();
        var prefabGaits = new Dictionary<string, Dictionary<string, Vector2>>();
        bool savingStarted = false;
        string reportPath = output + "/candidates.json";
        try
        {
            var throws = new Dictionary<string, AnimationClip>();
            foreach (string name in representative ? new[] { "ThrowCard" } : new[] { "ThrowCard", "ThrowCardProne" })
            {
                var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + name + ".anim");
                if (source == null) { throw new InvalidOperationException("기존 투척 클립 누락: " + name); }
                var candidate = Object.Instantiate(source); candidate.name = source.name;
                pending.Add((source, candidate)); throws.Add(source.name, candidate);
                AuthorVisibleCardThrow(candidate, name == "ThrowCardProne", output, nativeReference: true);
            }
            foreach (string character in representative ? new[] { "Cat" } : new[] { "Cat", "Dog" })
            {
                string prefabPath = "Assets/_Game/Prefabs/Players/Player_" + character + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                var candidates = new Dictionary<string, AnimationClip>(throws);
                var gaits = new Dictionary<string, Vector2>(); var poses = new List<object>();
                foreach (string name in representative ? new[] { "CrouchWalk", "Walk", "Sprint" }
                    : new[] { "CrouchWalk", "CrouchBackward", "CrouchLeft", "CrouchRight", "Walk", "WalkBackward", "WalkLeft", "WalkRight", "Sprint" })
                {
                    var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + name + "_" + character + ".anim");
                    var reference = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + (name.StartsWith("Crouch", StringComparison.Ordinal) ? "CrouchIdle_" : "Idle_") + character + ".anim");
                    if (prefab == null || source == null || reference == null) { throw new InvalidOperationException("기존 모션 참조 누락: " + character + "/" + name); }
                    var candidate = Object.Instantiate(source); candidate.name = source.name;
                    pending.Add((source, candidate)); candidates.Add(source.name, candidate);
                    Vector2 direction = name.EndsWith("Backward", StringComparison.Ordinal) ? Vector2.down
                        : name.EndsWith("Left", StringComparison.Ordinal) ? Vector2.left : name.EndsWith("Right", StringComparison.Ordinal) ? Vector2.right : Vector2.up;
                    bool centeredStanding = name.StartsWith("Walk", StringComparison.Ordinal) || name == "Sprint";
                    string legSeedName = name == "Walk" || name == "Sprint" ? "CrouchWalk"
                        : centeredStanding ? "Crouch" + name.Substring("Walk".Length) : null;
                    var pose = AuthorGroundedWalkPose(prefab, candidate, direction, false, crouchReference: reference, commonStride: true,
                        legSeed: centeredStanding ? candidates[legSeedName + "_" + character] : null,
                        preserveStandingRotation: !centeredStanding || name == "Sprint", forwardCenterMeters: name == "WalkBackward" ? .03f : centeredStanding ? .06f : 0f,
                        useLegSeedBody: false, freeRootHeight: centeredStanding, allowRootZ: centeredStanding,
                        allowKneeRestart: centeredStanding, useCalibrationKnee: centeredStanding, muscleLimit: centeredStanding ? .997f : 1f,
                        allowRootX: centeredStanding && name != "Walk", rootXLimitMeters: name == "WalkBackward" ? .045f : .03f);
                    var contact = CorrectWalkSoles(prefab, candidate, direction, false);
                    gaits.Add(name, contact.gait);
                    var detail = new { clip = candidate.name, pose = pose.report, poseFailure = pose.failure, contact = contact.report, contactFailure = contact.failure };
                    poses.Add(detail);
                    File.WriteAllText(output + "/" + candidate.name + ".json", JsonConvert.SerializeObject(detail, Formatting.Indented));
                    if (pose.failure != null || contact.failure != null) { failures.Add(candidate.name + ": " + pose.failure + "; " + contact.failure); }
                }
                // 서기 기준에서 목표를 함께 풉니다. 사후 RootQ 교체는 world 발목표와 Tail 회전을 손상하므로 적용하지 않습니다.
                prefabGaits.Add(prefabPath, gaits);
                var gait = VerifyCharacter(character, output, failures, walkGrounding: true, candidates: candidates,
                    crouchGaits: gaits, motionQuality: true, representativeQuality: representative);
                var throwing = VerifyCharacter(character, output, failures, candidates: candidates,
                    crouchGaits: gaits, throwOnly: true, representativeQuality: representative);
                reports.Add(new { character, poses, gait, throwing });
            }
            var manifest = pending.Select(item => AssetDatabase.GetAssetPath(item.source)).Concat(prefabGaits.Keys).ToArray();
            File.WriteAllText(reportPath, JsonConvert.SerializeObject(new {
                assetsModified = false, representative, manifest, failures, reports, visualAcceptancePending = true,
                note = "소지/발 IK와 물리/RPC는 변경하지 않습니다. 대표 후보는 전체 회귀 증명이 아닙니다. 제작 도달성·접지 통과와 가시 품질은 별개입니다."
            }, Formatting.Indented));
            if (!save) { return new { reportPath, output, assetsModified = false, failureCount = failures.Count, representative }; }
            if (failures.Count > 0) { throw new InvalidOperationException("후보 실패: 저장 없음. " + reportPath); }
            savingStarted = true;
            foreach (var item in pending)
            {
                EditorUtility.CopySerialized(item.candidate, item.source);
                EditorUtility.SetDirty(item.source); AssetDatabase.SaveAssetIfDirty(item.source);
            }
            foreach (var item in prefabGaits)
            {
                var contents = PrefabUtility.LoadPrefabContents(item.Key);
                try
                {
                    SetMotionQualityGaits(contents.GetComponentInChildren<GW_Devpirot.Player.PlayerAnimationView>(true), item.Value);
                    if (PrefabUtility.SaveAsPrefabAsset(contents, item.Key) == null) { throw new InvalidOperationException("보폭 저장 실패: " + item.Key); }
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
            }
            File.WriteAllText(output + "/saved.json", JsonConvert.SerializeObject(new { assetsModified = true, manifest }, Formatting.Indented));
            return new { reportPath, output, assetsModified = true, manifest };
        }
        catch (Exception error)
        {
            File.WriteAllText(output + "/failure.json", JsonConvert.SerializeObject(new { error = error.ToString(), savingStarted, failures, reports }, Formatting.Indented));
            throw;
        }
        finally { foreach (var item in pending) { Object.DestroyImmediate(item.candidate); } }
    }

    /// <summary>[기능]: 후보에서 실측한 기존 보폭 필드만 프리뷰나 지정 프리팹에 적용합니다. [작성자]: 윤승종</summary>
    private static void SetMotionQualityGaits(GW_Devpirot.Player.PlayerAnimationView view, Dictionary<string, Vector2> gaits)
    {
        var serialized = new SerializedObject(view);
        string[] names = { "Walk", "WalkBackward", "WalkLeft", "Sprint", "CrouchWalk", "CrouchBackward", "CrouchLeft", "CrouchRight" };
        string[] fields = { "m_walkGait", "m_walkBackwardGait", "m_walkLateralGait", "m_sprintGait", "m_crouchGait", "m_crouchBackwardGait", "m_crouchLeftGait", "m_crouchRightGait" };
        for (int i = 0; i < names.Length; i++)
        {
            if (!gaits.TryGetValue(names[i], out var gait)) { continue; }
            if (names[i] == "WalkLeft" && gaits.TryGetValue("WalkRight", out var right)) { gait = (gait + right) * .5f; }
            var field = serialized.FindProperty(fields[i]);
            if (field == null || !(gait.x > 0f) || !(gait.y > 0f) || float.IsInfinity(gait.x) || float.IsInfinity(gait.y))
            { throw new InvalidOperationException("후보 보폭 필드/실측 오류: " + fields[i]); }
            field.vector2Value = gait;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>[기능]: 저장 없이 기존 걷기와 실제 달리기 입력의 좌우 보폭·위상 및 투척 연속 포즈를 기록합니다. [작성자]: 윤승종</summary>
    public static object InspectMotionQuality(bool terrainFootIK = true)
    {
        if (EditorApplication.isPlaying) { throw new InvalidOperationException("품질 관측은 편집 모드에서 실행하세요."); }
        string output = "/tmp/gw-motion-quality-20261003/inspect-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        Directory.CreateDirectory(output);
        var failures = new List<string>();
        var characters = new List<object>();
        foreach (string character in new[] { "Cat", "Dog" })
        {
            var gait = VerifyCharacter(character, output, failures, walkGrounding: true, motionQuality: true, terrainFootIK: terrainFootIK);
            var throwing = VerifyCharacter(character, output, failures, throwOnly: true);
            characters.Add(new { character, gait, throwing });
        }
        string reportPath = output + "/quality.json";
        File.WriteAllText(reportPath, JsonConvert.SerializeObject(new {
            assetsModified = false, terrainFootIK, observationMode = terrainFootIK ? "NativeTerrainIK" : "NativeWithoutTerrainIK", projectPath = Directory.GetParent(Application.dataPath).FullName,
            characters, contractFailures = failures,
            note = "접지와 가시 품질은 별개입니다. Sprint는 비행 구간의 실제 접촉 여부를 기록하며 기존 Walk/Crouch 계약은 유지합니다. 위상 샘플은 정적 Native 관측이며 시간 연속 게임 영상이나 네트워크 증명이 아닙니다. 품질 PASS를 자동 선언하지 않습니다."
        }, Formatting.Indented));
        return new { reportPath, output, assetsModified = false, contractFailureCount = failures.Count };
    }

    /// <summary>[기능]: 같은 Native 발바닥 관측에서 접지 계약 위반 시 증거 저장 후 실패합니다. [작성자]: 윤승종</summary>
    public static object VerifyWalkGrounding()
    {
        return MeasureWalkGrounding(true);
    }

    /// <summary>[기능]: 접지 baseline과 재발 검증의 동일 측정을 실행하고 이전 증거와 분리합니다. [작성자]: 윤승종</summary>
    private static object MeasureWalkGrounding(bool enforceContact)
    {
        if (EditorApplication.isPlaying) { throw new InvalidOperationException("접지 관측은 편집 모드에서 실행하세요."); }
        string output = "/tmp/gw-walk-remake/" + (enforceContact ? "verify-" : "baseline-") + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        Directory.CreateDirectory(output);
        var characters = new List<object>();
        var contactFailures = new List<string>();
        var observationFailures = new List<string>();
        foreach (string character in new[] { "Cat", "Dog" })
        {
            try { characters.Add(VerifyCharacter(character, output, contactFailures, true)); }
            catch (Exception error) { observationFailures.Add(character + ": " + error); }
        }
        string reportPath = output + "/grounding.json";
        File.WriteAllText(reportPath, JsonConvert.SerializeObject(new {
            projectPath = Directory.GetParent(Application.dataPath).FullName, unityVersion = Application.unityVersion,
            capturedUtc = DateTime.UtcNow.ToString("O"), assetsModified = false, enforceContact,
            contactGapLimitMeters = 0.01f, penetrationLimitMeters = 0.005f,
            characters, contactFailures, observationFailures,
            note = "Native 위상별 정적 속도 관측이며 실제 게임/네트워크 증명이 아닙니다. 발 pivot 대신 스킨 정점을 측정합니다. 제작 stance와 실제 지면 접촉 판정을 분리합니다. baseline 접지 실패는 기록만 하며 관측 불능은 항상 명령 실패입니다."
        }, Formatting.Indented));
        if (observationFailures.Count > 0 || (enforceContact && contactFailures.Count > 0))
        {
            throw new InvalidOperationException("접지 관측/계약 실패: " + reportPath + "\n"
                + string.Join("\n", observationFailures.Concat(contactFailures)));
        }
        return new { reportPath, output, assetsModified = false, contactFailureCount = contactFailures.Count };
    }

    /// <summary>[기능]: 발/발가락 스킨 가중치와 Idle 실측 바닥띠로 재사용할 sole·heel·toe 정점을 식별합니다. [작성자]: 윤승종</summary>
    private static (int[][] feet, int[][] soles, object metadata) IdentifySoles(Animator animator, SkinnedMeshRenderer[] skins, Mesh[] meshes)
    {
        var feet = new int[skins.Length][];
        var soles = new int[skins.Length][];
        var vertices = new List<(int skin, int vertex, int side, Vector3 world)>();
        var footBones = new[] { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };
        var toes = new[] { animator.GetBoneTransform(HumanBodyBones.LeftToes), animator.GetBoneTransform(HumanBodyBones.RightToes) };
        for (int skin = 0; skin < skins.Length; skin++)
        {
            var source = skins[skin].sharedMesh;
            var positions = meshes[skin].vertices;
            feet[skin] = new int[positions.Length]; soles[skin] = new int[positions.Length];
            // 모든 가중치를 사용하여 4개 초과 influence도 발 선택에서 누락하지 않습니다.
            var counts = source.GetBonesPerVertex();
            var weights = source.GetAllBoneWeights();
            // Mesh가 소유한 읽기 전용 NativeArray 뷰는 직접 Dispose하지 않습니다.
            if (counts.Length != positions.Length) { throw new InvalidOperationException("스킨 가중치/정점 불일치: " + skins[skin].name); }
            int cursor = 0;
            for (int vertex = 0; vertex < positions.Length; vertex++)
            {
                float left = 0f, right = 0f;
                for (int influence = 0; influence < counts[vertex]; influence++)
                {
                    var weight = weights[cursor++];
                    var bone = skins[skin].bones[weight.boneIndex];
                    if (bone == null) { continue; }
                    if (bone == footBones[0] || bone.IsChildOf(footBones[0])) { left += weight.weight; }
                    if (bone == footBones[1] || bone.IsChildOf(footBones[1])) { right += weight.weight; }
                }
                int side = left >= 0.5f && left > right ? 0 : right >= 0.5f && right > left ? 1 : -1;
                if (side < 0) { continue; }
                feet[skin][vertex] = side + 1;
                vertices.Add((skin, vertex, side, skins[skin].transform.TransformPoint(positions[vertex])));
            }
        }
        var metadata = new List<object>();
        for (int side = 0; side < 2; side++)
        {
            var foot = vertices.Where(v => v.side == side).ToArray();
            if (foot.Length < 3) { throw new InvalidOperationException("발 스킨 정점 부족: side=" + side); }
            float minY = foot.Min(v => v.world.y), maxY = foot.Max(v => v.world.y);
            float band = Mathf.Max(0.001f, (maxY - minY) * 0.15f);
            var sole = foot.Where(v => v.world.y <= minY + band).ToArray();
            Vector3 axis = toes[side] == null ? Vector3.forward
                : Vector3.ProjectOnPlane(toes[side].position - footBones[side].position, Vector3.up).normalized;
            bool toeAxisFallback = toes[side] == null || axis.sqrMagnitude < 0.5f;
            if (toeAxisFallback) { axis = Vector3.forward; }
            float back = sole.Min(v => Vector3.Dot(v.world, axis)), front = sole.Max(v => Vector3.Dot(v.world, axis));
            if (sole.Length < 3 || front - back < 0.001f) { throw new InvalidOperationException("발바닥 길이/정점 식별 실패: side=" + side); }
            foreach (var vertex in sole)
            {
                float longitudinal = Mathf.InverseLerp(back, front, Vector3.Dot(vertex.world, axis));
                soles[vertex.skin][vertex.vertex] = side * 3 + (longitudinal < 0.3f ? 1 : longitudinal > 0.7f ? 3 : 2);
            }
            metadata.Add(new { side, footBone = footBones[side].name, footVertexCount = foot.Length, soleVertexCount = sole.Length,
                heelVertexCount = sole.Count(v => soles[v.skin][v.vertex] == side * 3 + 1),
                toeVertexCount = sole.Count(v => soles[v.skin][v.vertex] == side * 3 + 3),
                referenceFootMinY = minY, referenceFootMaxY = maxY, soleBandMeters = band,
                longitudinalAxis = new[] { axis.x, axis.y, axis.z }, toeAxisFallback,
                vertices = sole.Select(v => { var local = footBones[side].InverseTransformPoint(v.world);
                    return new { skin = skins[v.skin].name, v.vertex, region = soles[v.skin][v.vertex], localOffset = new[] { local.x, local.y, local.z } }; }).ToArray() });
        }
        return (feet, soles, metadata);
    }

    /// <summary>[기능]: 베이크 메시에서 전신 최저점과 양발 스킨·고정 sole·heel·toe 높이를 독립 측정합니다. [작성자]: 윤승종</summary>
    private static (float[] sole, float[] foot, object raw) MeasureSoles(SkinnedMeshRenderer[] skins, Mesh[] meshes, int[][] feet, int[][] soles)
    {
        float bodyMin = float.PositiveInfinity;
        string lowestSkin = null, lowestBone = null;
        var footMin = new[] { float.PositiveInfinity, float.PositiveInfinity };
        var soleMin = new[] { float.PositiveInfinity, float.PositiveInfinity };
        var soleMax = new[] { float.NegativeInfinity, float.NegativeInfinity };
        var heelMin = new float?[2];
        var toeMin = new float?[2];
        for (int skin = 0; skin < skins.Length; skin++)
        {
            var positions = meshes[skin].vertices;
            int lowestVertex = -1;
            for (int vertex = 0; vertex < positions.Length; vertex++)
            {
                float y = skins[skin].transform.TransformPoint(positions[vertex]).y;
                if (y < bodyMin) { bodyMin = y; lowestSkin = skins[skin].name; lowestVertex = vertex; }
                int side = feet[skin][vertex] - 1;
                if (side < 0) { continue; }
                footMin[side] = Mathf.Min(footMin[side], y);
                int region = soles[skin][vertex];
                if (region == 0) { continue; }
                soleMin[side] = Mathf.Min(soleMin[side], y); soleMax[side] = Mathf.Max(soleMax[side], y);
                if ((region - 1) % 3 == 0) { heelMin[side] = Mathf.Min(heelMin[side] ?? y, y); }
                if ((region - 1) % 3 == 2) { toeMin[side] = Mathf.Min(toeMin[side] ?? y, y); }
            }
            if (lowestVertex >= 0)
            {
                var counts = skins[skin].sharedMesh.GetBonesPerVertex(); var weights = skins[skin].sharedMesh.GetAllBoneWeights();
                lowestBone = null;
                int offset = 0; for (int vertex = 0; vertex < lowestVertex; vertex++) { offset += counts[vertex]; }
                float dominant = -1f;
                for (int influence = 0; influence < counts[lowestVertex]; influence++)
                {
                    var weight = weights[offset + influence];
                    if (weight.weight > dominant) { dominant = weight.weight; lowestBone = skins[skin].bones[weight.boneIndex]?.name; }
                }
            }
        }
        return (soleMin, footMin, new { bodyMinY = bodyMin, lowestSkin, lowestBone, footMinY = footMin,
            soleMinY = soleMin, soleMaxY = soleMax, heelMinY = heelMin, toeMinY = toeMin,
            missingRegions = Enumerable.Range(0, 2).Where(side => !heelMin[side].HasValue || !toeMin[side].HasValue)
                .Select(side => new { side, heelMissing = !heelMin[side].HasValue, toeMissing = !toeMin[side].HasValue,
                    reason = "영역 정점 없음: 해당 높이는 null이며 접지 증거로 사용하지 않습니다." }).ToArray(),
            soleAboveBodyMin = soleMin.Select(v => v - bodyMin).ToArray(),
            suggestedWholeBodyShiftMeters = 0.015f - bodyMin,
            soleAfterWholeBodyShift = soleMin.Select(v => v + 0.015f - bodyMin).ToArray() });
    }

    /// <summary>[기능]: 기존 프리뷰 자원과 Native 콜백으로 양발 접지·저속 블렌드 및 발 측면 PNG를 기록합니다. [작성자]: 윤승종</summary>
    private static object ObserveWalkGrounding(string character, Animator animator, GW_Devpirot.Player.PlayerAnimationView view,
        GW_Devpirot.Editor.EditModeIKRelay relay, Camera camera, SkinnedMeshRenderer[] skins, Mesh[] meshes,
        string output, List<string> failures, bool crouchOnly = false, bool motionQuality = false, bool representativeQuality = false, bool terrainFootIK = true)
    {
        relay.EnableLookAt = false;
        var physicsScene = animator.gameObject.scene.GetPhysicsScene();
        var actualFootWeights = new float[2];
        if (motionQuality)
        {
            var settings = new SerializedObject(view);
            settings.FindProperty("m_enableTerrainFootIK").boolValue = terrainFootIK;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var nativeIK = typeof(GW_Devpirot.Player.PlayerAnimationView).GetMethod("OnAnimatorIK", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            // 실제 getter는 Native IK 패스 안에서만 읽습니다. 제품 콜백을 그대로 호출하고 정책은 바꾸지 않습니다.
            relay.DiagnosticIKOverride = (native, layer) => {
                native.SetLookAtWeight(0f, 0f, 0f, 0f, 0f);
                nativeIK.Invoke(view, new object[] { layer });
                actualFootWeights[0] = native.GetIKPositionWeight(AvatarIKGoal.LeftFoot);
                actualFootWeights[1] = native.GetIKPositionWeight(AvatarIKGoal.RightFoot);
            };
        }

        ResetNative(animator, relay, "Locomotion", 0, Vector2.zero, 1f);
        BakeNative(skins, meshes);
        var regions = IdentifySoles(animator, skins, meshes);
        File.WriteAllText(output + "/" + character + "_sole-selection.json", JsonConvert.SerializeObject(regions.metadata, Formatting.Indented));
        bool hasSprintParameter = animator.parameters.Any(p => p.name == "WalkSprintBlend" && p.type == AnimatorControllerParameterType.Float);
        var controller = (animator.runtimeAnimatorController as AnimatorOverrideController)?.runtimeAnimatorController as AnimatorController;
        var gate = controller == null ? null : controller.layers[0].stateMachine.states
            .FirstOrDefault(s => s.state.name == "Locomotion").state?.motion as BlendTree;
        var children = gate == null ? new ChildMotion[0] : gate.children;
        bool gateStructureValid = hasSprintParameter && gate != null && gate.blendType == BlendTreeType.Simple1D
            && gate.blendParameter == "WalkSprintBlend" && children.Length == 2
            && children[0].threshold == 0f && children[1].threshold == 1f
            && children[0].motion is BlendTree walkTree && children[1].motion is BlendTree runTree
            && walkTree.blendType == BlendTreeType.FreeformDirectional2D && runTree.blendType == BlendTreeType.FreeformDirectional2D
            && walkTree.blendParameter == "VelocityX" && walkTree.blendParameterY == "VelocityZ"
            && runTree.blendParameter == "VelocityX" && runTree.blendParameterY == "VelocityZ"
            && walkTree.children.Length == 5 && runTree.children.Length == 5
            && walkTree.children.All(c => c.motion is AnimationClip && !c.motion.name.StartsWith("Sprint", StringComparison.Ordinal))
            && runTree.children.Any(c => c.motion != null && c.motion.name == "Sprint");
        if (!gateStructureValid) { failures.Add(character + ": WalkSprintBlend 파라미터/1D gate 구조 미적용"); }
        // 기본값 0만 읽어 통과하지 않도록 실제 View로 달리기→걷기 입력을 연속 전달합니다.
        // Native 전이/형상 검증이 아닌 제품 파라미터 쓰기 계약이며 각 접지 case는 다시 ResetNative합니다.
        view.UpdateMoveState(7f, 4f, true, false, false, Vector3.forward * 7f);
        float? sprintRequested = hasSprintParameter ? animator.GetFloat("WalkSprintBlend") : (float?)null;
        view.UpdateMoveState(4f, 4f, true, false, false, Vector3.forward * 4f);
        float? walkRequested = hasSprintParameter ? animator.GetFloat("WalkSprintBlend") : (float?)null;
        bool gateWritePass = sprintRequested == 1f && walkRequested == 0f;
        if (!gateWritePass) { failures.Add(character + ": View의 Sprint 1→Walk 0 gate 입력 실패"); }
        var cases = new List<object>();
        foreach (int posture in crouchOnly ? new[] { 1 } : new[] { 0, 1 })
        foreach (float ratio in representativeQuality ? (posture == 0 ? new[] { 1f, 1.375f, 1.75f } : new[] { 1f }) : motionQuality && posture == 0 ? new[] { 0f, 0.25f, 1f, 1.375f, 1.75f } : new[] { 0f, 0.25f, 1f })
        for (int directionIndex = 0; directionIndex < (representativeQuality || ratio == 0f ? 1 : ratio > 1f ? 3 : 8); directionIndex++)
        {
            int sampledDirection = ratio > 1f && directionIndex == 2 ? 7 : directionIndex;
            float angle = sampledDirection * Mathf.PI / 4f;
            var direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            float moveSpeed = posture == 1 ? 2f : 4f, speed = ratio * moveSpeed;
            string state = posture == 1 ? "CrouchLocomotion" : "Locomotion";
            ResetNative(animator, relay, state, posture, direction * ratio, 1f);
            view.UpdateMoveState(speed, moveSpeed, true, posture == 1, false, new Vector3(direction.x, 0f, direction.y) * speed);
            float playback = animator.GetFloat("AnimSpeed");
            float? sprintBlend = hasSprintParameter ? animator.GetFloat("WalkSprintBlend") : (float?)null;
            bool sprintInputPass = sprintBlend.HasValue && sprintBlend.Value == Mathf.Clamp01((ratio - 1f) / .75f);
            float radius = Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y));
            // 기존 Verify와 동일한 EditMode damping(dt=0) 보완. 실제 게임 입력/전이 증명으로 사용하지 않습니다.
            animator.SetFloat("VelocityX", direction.x * ratio / radius); animator.SetFloat("VelocityZ", direction.y * ratio / radius);
            animator.SetFloat("Speed", ratio);
            var raw = new List<object>(); var lowestSupport = new List<float>();
            var footPositions = new[] { new List<Vector3>(), new List<Vector3>() };
            int imageFrames = motionQuality ? 16 : 8;
            var authoredGaps = new[] { new List<float>(), new List<float>() };
            int contactFailures = 0, invalidSamples = 0, sprintFailures = 0;
            float[] firstPose = null, lastPose = null;
            string caseName = character + "_" + state + "_d" + sampledDirection + "_r" + ratio.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            var front = new Texture2D(256 * imageFrames, 256, TextureFormat.RGB24, false);
            var side = new Texture2D(256 * imageFrames, 256, TextureFormat.RGB24, false);
            var fullSide = motionQuality ? new Texture2D(256 * imageFrames, 256, TextureFormat.RGB24, false) : null;
            try
            {
                for (int sample = 0; sample <= 64; sample++)
                {
                    float phase = sample / 64f;
                    actualFootWeights[0] = 0f; actualFootWeights[1] = 0f;
                    relay.ResetCallbackCount(); animator.Play(state, 0, phase); animator.Update(0f);
                    bool valid = animator.isInitialized && relay.CallbackCount > 0 && relay.LastError == null
                        && animator.GetCurrentAnimatorStateInfo(0).shortNameHash == Animator.StringToHash(state);
                    if (!valid) { invalidSamples++; }
                    BakeNative(skins, meshes);
                    var feet = MeasureSoles(skins, meshes, regions.feet, regions.soles);
                    float lowest = Mathf.Min(feet.sole[0], feet.sole[1]); lowestSupport.Add(lowest);
                    float statePhase = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                    bool leftStance = ratio == 0f || Mathf.Repeat(statePhase, 1f) < 0.56f;
                    bool rightStance = ratio == 0f || Mathf.Repeat(statePhase + 0.5f, 1f) < 0.56f;
                    if (leftStance) { authoredGaps[0].Add(feet.sole[0]); }
                    if (rightStance) { authoredGaps[1].Add(feet.sole[1]); }
                    var geometricContact = feet.sole.Select(y => y >= -0.005f && y <= 0.01f).ToArray();
                    // Idle은 양발, full-ratio는 제작 stance의 각 발을 독립 판정합니다.
                    // 저속 혼합은 제작 위상을 강제하지 않고 최소 한 발의 실제 접촉을 요구합니다.
                    var requiredContact = new[] { ratio == 0f || (ratio == 1f && leftStance),
                        ratio == 0f || (ratio == 1f && rightStance) };
                    bool contactPass = feet.foot.All(y => y >= -0.005f)
                        && (!requiredContact[0] || geometricContact[0]) && (!requiredContact[1] || geometricContact[1])
                        && (ratio > 1f || geometricContact.Any(contact => contact));
                    if (!contactPass) { contactFailures++; }
                    float sprintWeight = animator.GetCurrentAnimatorClipInfo(0)
                        .Where(info => info.clip.name == "Sprint" || info.clip.name.StartsWith("Sprint_", StringComparison.Ordinal))
                        .Sum(info => info.weight);
                    bool sprintPass = gateStructureValid && sprintInputPass && (ratio > 1f ? sprintWeight > 0f && sprintWeight <= sprintBlend.Value + .00001f
                        && (sampledDirection != 0 || Mathf.Abs(sprintWeight - sprintBlend.Value) <= .00001f) : sprintWeight <= 0.00001f);
                    if (!sprintPass) { sprintFailures++; }
                    var pose = ProbeBones(animator);
                    if (sample == 0) { firstPose = pose; }
                    lastPose = pose;
                    footPositions[0].Add(animator.GetBoneTransform(HumanBodyBones.LeftFoot).position);
                    footPositions[1].Add(animator.GetBoneTransform(HumanBodyBones.RightFoot).position);
                    var groundProbe = footPositions.Select(points => {
                        var origin = points[points.Count - 1] + Vector3.up * .5f;
                        RaycastHit hit = default;
                        bool found = physicsScene.IsValid() && physicsScene.Raycast(origin, Vector3.down, out hit, 2f, ~0, QueryTriggerInteraction.Ignore);
                        return new { physicsSceneValid = physicsScene.IsValid(), hit = found,
                            collider = found ? hit.collider.name : null, pointY = found ? (float?)hit.point.y : null,
                            distance = found ? (float?)hit.distance : null };
                    }).ToArray();
                    raw.Add(new { phase, statePhase, feet = feet.raw, groundProbe,
                        terrainFootIK, raycastCount = view.TerrainFootRaycastCount,
                        actualFootPositionWeights = motionQuality ? (float[])actualFootWeights.Clone() : null, authoredStance = new[] { leftStance, rightStance },
                        requiredContact, geometricContact, contactPass, sprintWeight, sprintPass,
                        footBones = new[] { Position(animator, HumanBodyBones.LeftFoot), Position(animator, HumanBodyBones.RightFoot) },
                        pose, native = NativeStamp(animator, relay) });
                    if (sample < 64 && sample % (64 / imageFrames) == 0)
                    {
                        camera.orthographicSize = motionQuality ? 1.35f : .9f; camera.transform.position = new Vector3(0f, motionQuality ? 1.1f : .7f, 3f);
                        camera.transform.LookAt(new Vector3(0f, motionQuality ? 1.1f : .7f, 0f)); Capture(camera, front, sample / (64 / imageFrames));
                        if (fullSide != null)
                        {
                            camera.transform.position = new Vector3(3f, 1.1f, 0f);
                            camera.transform.LookAt(new Vector3(0f, 1.1f, 0f)); Capture(camera, fullSide, sample / (64 / imageFrames));
                        }
                        camera.orthographicSize = 0.45f; camera.transform.position = new Vector3(3f, 0.25f, 0f);
                        camera.transform.LookAt(new Vector3(0f, 0.25f, 0f)); Capture(camera, side, sample / (64 / imageFrames));
                    }
                }
                front.Apply(); side.Apply();
                File.WriteAllBytes(output + "/" + caseName + "_front.png", front.EncodeToPNG());
                File.WriteAllBytes(output + "/" + caseName + "_feet-side.png", side.EncodeToPNG());
                if (fullSide != null)
                { fullSide.Apply(); File.WriteAllBytes(output + "/" + caseName + "_full-side.png", fullSide.EncodeToPNG()); }
            }
            finally { Object.DestroyImmediate(front); Object.DestroyImmediate(side); if (fullSide != null) { Object.DestroyImmediate(fullSide); } }
            var axis = new Vector3(direction.x, 0f, direction.y);
            var along = footPositions.Select(points => points.Select(p => Vector3.Dot(p, axis)).ToArray()).ToArray();
            float[] means = along.Select(points => points.Take(64).Average()).ToArray();
            float halfCycleError = Mathf.Sqrt(Enumerable.Range(0, 64).Average(i =>
                Mathf.Pow(along[0][i] - means[0] - (along[1][(i + 32) % 64] - means[1]), 2f)));
            var clips = animator.GetCurrentAnimatorClipInfo(0);
            float weightedClipSeconds = clips.Sum(info => info.clip.length * info.weight);
            float cyclesPerSecond = weightedClipSeconds > 0f ? Mathf.Abs(playback) / weightedClipSeconds : 0f;
            var stride = footPositions.Select((points, foot) => new {
                foot, rangeX = points.Max(p => p.x) - points.Min(p => p.x),
                rangeY = points.Max(p => p.y) - points.Min(p => p.y), rangeZ = points.Max(p => p.z) - points.Min(p => p.z),
                alongRange = along[foot].Max() - along[foot].Min(),
                forwardExtremePhase = Array.IndexOf(along[foot], along[foot].Max()) / 64f,
                backwardExtremePhase = Array.IndexOf(along[foot], along[foot].Min()) / 64f,
                halfCycleCenteredRmsMeters = halfCycleError,
                estimatedCycleSecondsFromClipAndPlayback = cyclesPerSecond > 0f ? 1f / cyclesPerSecond : 0f,
                estimatedCyclesPerSecond = cyclesPerSecond, estimatedPhysicalTravelPerCycle = cyclesPerSecond > 0f ? speed / cyclesPerSecond : 0f
            }).ToArray();
            var report = new { character, posture, directionIndex = sampledDirection, speed, ratio, playback,
                stride, imageFrames,
                hasSprintParameter, gateStructureValid, sprintBlend, sprintInputPass,
                stancePhaseRule = "현재 제작 Walk/Crouch 방향 클립은 공통 주기이며 Native statePhase 기준 Left [0,.56), Right [.5,1) 및 [0,.06). 실제 혼합 clip 이름/가중치는 raw.native.clips 기록. ratio 1에서만 각 제작 지지발 계약을 적용하고 Idle은 양발, 저속은 실제 접촉을 판정합니다.",
                editModeDeltaTime = Time.deltaTime, samples = raw.Count, invalidSamples, contactFailureSamples = contactFailures,
                sprintFailureSamples = sprintFailures, sprintWeightLimit = 0.00001f,
                lowestSoleMinY = lowestSupport.Min(), lowestSoleMaxY = lowestSupport.Max(),
                authoredStance = authoredGaps.Select((gaps, foot) => new { foot, minY = gaps.Min(), maxY = gaps.Max(), meanY = gaps.Average() }).ToArray(),
                loopPositionDeltaMeters = MaxBoneDifference(firstPose, lastPose, 0, 14, false),
                loopRotationDeltaDegrees = MaxBoneDifference(firstPose, lastPose, 0, 14, true), raw };
            File.WriteAllText(output + "/" + caseName + ".json", JsonConvert.SerializeObject(report, Formatting.Indented));
            cases.Add(report);
            if (invalidSamples > 0) { throw new InvalidOperationException(caseName + " Native 관측 불능 " + invalidSamples + "회. 개별 JSON 확인."); }
            if (sprintFailures > 0) { failures.Add(caseName + ": 걷기 속도 Sprint 혼합 " + sprintFailures + "/65"); }
            if (contactFailures > 0) { failures.Add(caseName + ": 접지 실패 " + contactFailures + "/65, 양발 중 낮은 sole 범위=" + lowestSupport.Min() + "~" + lowestSupport.Max() + "m"); }
        }
        return new { character, soleSelection = regions.metadata, lookAtStress = false,
            physicsSceneValid = physicsScene.IsValid(), physicsSceneIsDefault = physicsScene.Equals(Physics.defaultPhysicsScene),
            transformsExplicitlySynced = true, terrainFootIK, observationMode = terrainFootIK ? "NativeTerrainIK" : "NativeWithoutTerrainIK",
            hasSprintParameter, gateStructureValid, sprintGate = DescribeMotion(gate),
            productGateWrites = new { sprintRequested, walkRequested, gateWritePass },
            note = "foot/toes 합산 skin weight>=0.5 정점. Idle 세계높이 하위15%를 고정 sole로 추적하고 전후30%를 heel/toe로 분류. 실제 foot 전체 최저점도 별도 기록. authored stance는 제작 위상일 뿐 접촉 증거가 아니며 geometricContact가 실측 지면 조건입니다.", cases };
    }

    /// <summary>[기능]: 실제 Animator와 기존 NativeIK 릴레이로 방향, 발 지지, 투척 종료 및 액션 우선순위를 관측합니다. [작성자]: 윤승종</summary>
    public static object Verify()
    {
        if (EditorApplication.isPlaying)
        {
            throw new InvalidOperationException("[ImprovePlayerMotions] Native 기준 관측은 편집 모드에서 실행하세요.");
        }
        string output = "/tmp/gw-motion-improvement/verify";
        Directory.CreateDirectory(output);
        var characters = new List<object>();
        var contractFailures = new List<string>();
        foreach (string character in new[] {"Cat", "Dog"})
        {
            characters.Add(VerifyCharacter(character, output, contractFailures));
        }
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(m_controller);
        var throwClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(m_folder + "ThrowCard.anim");
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(m_folder + "ThrowUpperBody.mask");
        var report = new {
            projectPath = Directory.GetParent(Application.dataPath).FullName, unityVersion = Application.unityVersion,
            capturedUtc = DateTime.UtcNow.ToString("O"), characters, contractFailures,
            throwLength = throwClip.length,
            throwCurveEnd = AnimationUtility.GetCurveBindings(throwClip).Max(b => AnimationUtility.GetEditorCurve(throwClip, b).keys.Last().time),
            mask = Enumerable.Range(0, (int)AvatarMaskBodyPart.LastBodyPart).Select(i => new {
                part = ((AvatarMaskBodyPart)i).ToString(), active = mask.GetHumanoidBodyPartActive((AvatarMaskBodyPart)i) }).ToArray(),
            layers = controller.layers.Select(l => new { l.name, l.defaultWeight, l.iKPass, machine = DescribeMachine(l.stateMachine) }).ToArray(),
            note = "관측 JSON입니다. 판정은 메인 검수자가 수치와 PNG를 확인하여 수행합니다. EditMode damping/네트워크 세션은 별도 미검증입니다."
        };
        string reportPath = output + "/verify.json";
        File.WriteAllText(reportPath, JsonConvert.SerializeObject(report, Formatting.Indented));
        if (contractFailures.Count > 0)
        {
            throw new InvalidOperationException("[ImprovePlayerMotions] 투척 계약 실패. JSON/PNG: " + output
                + "\n" + string.Join("\n", contractFailures));
        }
        return new { reportPath, output, assetsModified = false };
    }

    /// <summary>[기능]: 프리뷰 캐릭터 하나의 8방향 실제 배속, 위상, 지지발 이동과 상체 레이어를 관측합니다. [작성자]: 윤승종</summary>
    private static object VerifyCharacter(string character, string output, List<string> contractFailures, bool walkGrounding = false, Dictionary<string, AnimationClip> candidates = null, Dictionary<string, Vector2> crouchGaits = null, bool throwOnly = false, bool directionProbe = false, bool motionQuality = false, bool representativeQuality = false, bool terrainFootIK = true)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var owned = new List<Object>();
        try
        {
            string path = character == "Monkey" ? "Assets/_Game/Prefabs/Player.prefab"
                : "Assets/_Game/Prefabs/Players/Player_" + character + ".prefab";
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true))
            {
                behaviour.enabled = false;
            }
            var animator = model.GetComponentInChildren<Animator>(true);
            var view = model.GetComponentInChildren<GW_Devpirot.Player.PlayerAnimationView>(true);
            if (animator == null || view == null || !animator.isHuman)
            {
                throw new InvalidOperationException("[ImprovePlayerMotions] Native 관측 참조 누락: " + character);
            }
            if (candidates != null)
            {
                var original = animator.runtimeAnimatorController as AnimatorOverrideController;
                if (original == null) { throw new InvalidOperationException(character + " 원본 override 누락"); }
                var temporary = new AnimatorOverrideController(original.runtimeAnimatorController); owned.Add(temporary);
                var mappings = new List<KeyValuePair<AnimationClip, AnimationClip>>(); original.GetOverrides(mappings);
                int replaced = 0;
                for (int i = 0; i < mappings.Count; i++)
                {
                    var source = mappings[i].Value != null ? mappings[i].Value : mappings[i].Key;
                    if (candidates.TryGetValue(source.name, out var candidate))
                    { mappings[i] = new KeyValuePair<AnimationClip, AnimationClip>(mappings[i].Key, candidate); replaced++; }
                }
                if (replaced != candidates.Count) { throw new InvalidOperationException(character + " 임시 후보 연결 누락: " + replaced); }
                temporary.ApplyOverrides(mappings); animator.runtimeAnimatorController = temporary;
            }
            if (crouchGaits != null)
            {
                if (crouchGaits.ContainsKey("Walk")) { SetMotionQualityGaits(view, crouchGaits); }
                else { SetCrouchGaits(view, crouchGaits); }
            }
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            typeof(GW_Devpirot.Player.PlayerAnimationView).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, null);
            typeof(GW_Devpirot.Player.PlayerAnimationView).GetField("m_currentCorrectionWeight", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(view, 1f);
            var relay = animator.gameObject.AddComponent<GW_Devpirot.Editor.EditModeIKRelay>();
            relay.Bind(view, animator);
            relay.EnableLookAt = true; relay.LookMode = "head"; relay.LookYaw = 40f; relay.LookPitch = 20f;
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.gameObject.activeInHierarchy).ToArray();
            var meshes = new Mesh[skins.Length];
            for (int i = 0; i < skins.Length; i++)
            {
                meshes[i] = new Mesh(); owned.Add(meshes[i]);
                var baked = new GameObject("Native 측정 메시", typeof(MeshFilter), typeof(MeshRenderer));
                baked.transform.SetParent(skins[i].transform, false);
                baked.GetComponent<MeshFilter>().sharedMesh = meshes[i];
                baked.GetComponent<MeshRenderer>().sharedMaterials = skins[i].sharedMaterials;
                skins[i].enabled = false;
            }
            var visibilityColliders = new List<MeshCollider>(); var bodyColliders = new List<MeshCollider>();
            var bodyMeshes = new List<Mesh>(); var handSamples = new List<(int skin, int vertex)>();
            if (throwOnly)
            {
                var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                var head = animator.GetBoneTransform(HumanBodyBones.Head);
                var torso = new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck }
                    .Select(animator.GetBoneTransform).Where(b => b != null).ToArray();
                for (int skinIndex = 0; skinIndex < skins.Length; skinIndex++)
                {
                    var skin = skins[skinIndex]; var body = new bool[skin.sharedMesh.vertexCount];
                    var counts = skin.sharedMesh.GetBonesPerVertex(); var weights = skin.sharedMesh.GetAllBoneWeights(); int offset = 0;
                    for (int vertex = 0; vertex < body.Length; vertex++)
                    {
                        float handWeight = 0, bodyWeight = 0;
                        for (int j = 0; j < counts[vertex]; j++)
                        {
                            var w = weights[offset + j]; var bone = skin.bones[w.boneIndex]; if (bone == null) { continue; }
                            if (bone.IsChildOf(hand)) { handWeight += w.weight; }
                            if (bone.IsChildOf(head) || torso.Contains(bone)) { bodyWeight += w.weight; }
                        }
                        if (handWeight >= .5f) { handSamples.Add((skinIndex, vertex)); }
                        body[vertex] = bodyWeight >= .5f; offset += counts[vertex];
                    }
                    var triangles = skin.sharedMesh.triangles; var selected = new List<int>();
                    for (int i = 0; i < triangles.Length; i += 3)
                    { if (body[triangles[i]] && body[triangles[i + 1]] && body[triangles[i + 2]]) { selected.AddRange(new[] { triangles[i], triangles[i + 1], triangles[i + 2] }); } }
                    var bodyMesh = new Mesh(); owned.Add(bodyMesh); bodyMesh.vertices = skin.sharedMesh.vertices; bodyMesh.triangles = selected.ToArray(); bodyMeshes.Add(bodyMesh);
                    var fullObject = new GameObject("Visibility skin", typeof(MeshCollider)); fullObject.transform.SetParent(skin.transform, false);
                    visibilityColliders.Add(fullObject.GetComponent<MeshCollider>());
                    var bodyObject = new GameObject("Body intersection skin", typeof(MeshCollider)); bodyObject.transform.SetParent(skin.transform, false);
                    bodyColliders.Add(bodyObject.GetComponent<MeshCollider>());
                }
                if (handSamples.Count == 0) { throw new InvalidOperationException("오른손 스킨 표본 없음"); }
                int stride = Mathf.Max(1, handSamples.Count / 32); handSamples = handSamples.Where((p, i) => i % stride == 0).ToList();
            }
            var cameraObject = new GameObject("Native 측정 카메라", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.scene = scene; camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
            camera.cameraType = CameraType.Preview; camera.orthographic = true; camera.orthographicSize = throwOnly ? 1.35f : 1.5f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(0.17f, 0.20f, 0.24f);
            camera.nearClipPlane = 0.01f; camera.farClipPlane = 20f;
            cameraObject.transform.position = new Vector3(3.4f, 1.7f, 3.8f);
            cameraObject.transform.LookAt(new Vector3(0f, 1f, 0f));
            var lightObject = new GameObject("Native 측정 조명", typeof(Light));
            SceneManager.MoveGameObjectToScene(lightObject, scene);
            lightObject.GetComponent<Light>().type = LightType.Directional;
            lightObject.GetComponent<Light>().intensity = 1.6f;
            lightObject.transform.rotation = Quaternion.Euler(40f, -25f, 0f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(floor, scene);
            floor.transform.position = new Vector3(0f, -0.025f, 0f);
            floor.transform.localScale = new Vector3(4f, 0.05f, 4f);
            if (walkGrounding)
            {
                Physics.SyncTransforms();
                return ObserveWalkGrounding(character, animator, view, relay, camera, skins, meshes, output, contractFailures, candidates != null && !motionQuality, motionQuality, representativeQuality, terrainFootIK);
            }
            var cases = new List<object>();
            foreach (bool crouching in throwOnly ? Array.Empty<bool>() : new[] { false, true })
            {
                for (int directionIndex = 0; directionIndex < 8; directionIndex++)
                {
                    float angle = directionIndex * Mathf.PI / 4f;
                    var direction = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                    float speed = crouching ? 2f : 4f;
                    int posture = crouching ? 1 : 0;
                    string state = crouching ? "CrouchLocomotion" : "Locomotion";
                    cases.Add(ObserveNativeGait(character, directionIndex, state, posture, direction, speed, model,
                        animator, view, relay, camera, skins, meshes, output));
                }
            }
            if (!throwOnly)
            { cases.Add(ObserveNativeGait(character, 0, "Locomotion", 0, Vector2.up, 7f, model,
                animator, view, relay, camera, skins, meshes, output)); }
            var throwObservations = new List<object>(); var throwForward40 = new List<object>();
            foreach (int posture in representativeQuality ? new[] { 0 } : directionProbe ? new[] { 1, 3 } : throwOnly ? new[] { 0, 1, 3 } : new[] { 0, 1, 2, 3 })
            {
                string state = posture == 0 ? "Locomotion" : posture == 1 ? "CrouchLocomotion" : posture == 2 ? "Sitting" : "Prone";
                typeof(GW_Devpirot.Player.PlayerAnimationView).GetField("m_enablePoseCorrection", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(view, posture < 2);
                foreach (float ratio in representativeQuality || directionProbe ? new[] { 0f } : new[] { 0f, 1f })
                {
                    var baseline = new List<float[]>();
                    for (int attempt = 0; attempt < 2; attempt++)
                    {
                        ResetNative(animator, relay, state, posture, Vector2.up * ratio, 1f);
                        if (attempt == 1)
                        {
                            view.PlayThrowCard();
                        }
                        float elapsed = 0f; Vector3 entryHand = Vector3.zero;
                        var sampleTimes = directionProbe ? new[] { 0f, .07f, .14f, .15f, .2f, .21f, .42f, 1.2f } : throwOnly ? Enumerable.Range(0, 31).Select(i => i / 60f).Concat(new[] { .008333333f, .025f, .04f, .7f, 1.2f }).OrderBy(t => t).ToArray()
                            : new[] { 0f, .04f, .1f, .18f, .28f, .42f, .7f, 1.2f };
                        var sheet = new Texture2D(256 * sampleTimes.Length, 256, TextureFormat.RGB24, false); owned.Add(sheet);
                        var front = throwOnly ? new Texture2D(256 * sampleTimes.Length, 256, TextureFormat.RGB24, false) : null;
                        var side = throwOnly ? new Texture2D(256 * sampleTimes.Length, 256, TextureFormat.RGB24, false) : null;
                        if (throwOnly) { owned.Add(front); owned.Add(side); }
                        int column = 0;
                        foreach (float time in sampleTimes)
                        {
                            relay.ResetCallbackCount();
                            while (elapsed < time - 0.00001f)
                            {
                                float delta = Mathf.Min(1f / 120f, time - elapsed);
                                animator.Update(delta); elapsed += delta;
                            }
                            if (time == 0f)
                            {
                                animator.Update(0f);
                            }
                            var handPosition = animator.GetBoneTransform(HumanBodyBones.RightHand).position;
                            if (time == 0f) { entryHand = handPosition; }
                            if (attempt == 1 && Mathf.Abs(time - .04f) < .00001f)
                            {
                                var delta = handPosition - entryHand;
                                bool forwardPass = delta.z >= .03f;
                                if (throwOnly && !forwardPass)
                                { contractFailures.Add($"투척 40ms 전방 이동 부족 character={character} posture={posture} ratio={ratio}: {delta.z}m < 0.03m"); }
                                throwForward40.Add(new { posture, ratio, time, gameplayForwardMeters = delta.z, requiredForwardMeters = .03f, forwardPass,
                                    worldHandDelta = new[] { delta.x, delta.y, delta.z },
                                    note = "실제 투척 진입부터 40ms 이동입니다. 교차 계약 통과와 가시 전방 스트로크 품질을 별도로 판단합니다." });
                            }
                            var pose = ProbeBones(animator);
                            float lowerDelta = 0f, armDelta = 0f, headDelta = 0f;
                            float lowerAngle = 0f, armAngle = 0f, headAngle = 0f;
                            if (attempt == 0)
                            {
                                baseline.Add(pose);
                            }
                            else
                            {
                                // Probe 순서: 하체 7본, 팔 6본, 머리 1본. 위치(m)와 회전성분 차이를 함께 raw 기록합니다.
                                lowerDelta = MaxBoneDifference(baseline[column], pose, 0, 7, false);
                                armDelta = MaxBoneDifference(baseline[column], pose, 7, 6, false);
                                headDelta = MaxBoneDifference(baseline[column], pose, 13, 1, false);
                                lowerAngle = MaxBoneDifference(baseline[column], pose, 0, 7, true);
                                armAngle = MaxBoneDifference(baseline[column], pose, 7, 6, true);
                                headAngle = MaxBoneDifference(baseline[column], pose, 13, 1, true);
                            }
                            if (attempt == 1 && time == 1.2f)
                            {
                                int layer = animator.GetLayerIndex("Card Upper Body");
                                float weight = layer < 0 ? -1f : animator.GetLayerWeight(layer);
                                if (weight != 0f || !(armDelta < 0.001f) || !(armAngle < 0.1f))
                                {
                                    contractFailures.Add($"종료 character={character} posture={posture} speedRatio={ratio} time={time}: weight={weight}, armMeters={armDelta}, armDegrees={armAngle}");
                                }
                            }
                            if (throwOnly && attempt == 1 && (lowerDelta > 0.001f || lowerAngle > 0.1f || headDelta > 0.001f || headAngle > 0.1f))
                            { contractFailures.Add($"투척 팔 외 소유권 character={character} posture={posture} time={time}: lower={lowerDelta}/{lowerAngle}, head={headDelta}/{headAngle}"); }
                            if (throwOnly && (relay.CallbackCount <= 0 || relay.LastError != null || !animator.isInitialized))
                            { contractFailures.Add($"투척 Native 관측 실패 character={character} posture={posture} time={time}"); }
                            float minY = BakeNative(skins, meshes);
                            object frontVisibility = null, sideVisibility = null;
                            if (throwOnly)
                            {
                                for (int i = 0; i < skins.Length; i++)
                                {
                                    visibilityColliders[i].sharedMesh = null; visibilityColliders[i].sharedMesh = meshes[i];
                                    bodyMeshes[i].vertices = meshes[i].vertices; bodyMeshes[i].RecalculateBounds();
                                    bodyColliders[i].sharedMesh = null; bodyColliders[i].sharedMesh = bodyMeshes[i];
                                }
                                Physics.SyncTransforms();
                            }
                            Capture(camera, sheet, column);
                            if (throwOnly)
                            {
                                var position = camera.transform.position; var rotation = camera.transform.rotation;
                                camera.transform.position = new Vector3(0f, 1f, 3.4f); camera.transform.LookAt(new Vector3(0f, 1.1f, 0f)); Capture(camera, front, column); frontVisibility = HandVisibility();
                                camera.transform.position = new Vector3(3.4f, 1f, 0f); camera.transform.LookAt(new Vector3(0f, 1.1f, 0f)); Capture(camera, side, column); sideVisibility = HandVisibility();
                                camera.transform.SetPositionAndRotation(position, rotation);
                            }
                            bool forearmCrossing = throwOnly && ForearmBodyCrossing();
                            if (throwOnly && attempt == 1 && forearmCrossing)
                            { contractFailures.Add($"투척 전완-몸통 교차 character={character} posture={posture} ratio={ratio} time={time}"); }
                            throwObservations.Add(new { posture, ratio, withThrow = attempt == 1, time, frontVisibility, sideVisibility,
                                rightHand = Position(animator, HumanBodyBones.RightHand), rightElbow = Position(animator, HumanBodyBones.RightLowerArm),
                                rightShoulder = Position(animator, HumanBodyBones.RightUpperArm),
                                bodyBasis = new[] { HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.RightShoulder }.Select(bone => {
                                    var node = animator.GetBoneTransform(bone);
                                    return new { bone = bone.ToString(), present = node != null, position = Position(animator, bone),
                                        forward = node == null ? null : new[] { node.forward.x, node.forward.y, node.forward.z },
                                        rotation = node == null ? null : new[] { node.rotation.x, node.rotation.y, node.rotation.z, node.rotation.w } }; }).ToArray(),
                                forearmBodyCrossing = forearmCrossing,
                                lowerDeltaMeters = lowerDelta, armDeltaMeters = armDelta, headDeltaMeters = headDelta,
                                lowerAngleDegrees = lowerAngle, armAngleDegrees = armAngle, headAngleDegrees = headAngle, pose, minY,
                                native = NativeStamp(animator, relay), note = "동일 Native 재생 시각의 비투척 기준과 비교. 앉기/기어가기는 유효한 NetworkObject가 없으므로 제품의 보정 비활성 정책을 관측에만 명시 적용." });
                            column++;
                        }
                        sheet.Apply();
                        File.WriteAllBytes(output + "/" + character + "_throw_" + posture + "_" + ratio + "_" + attempt + ".png", sheet.EncodeToPNG());
                        if (throwOnly)
                        {
                            front.Apply(); side.Apply();
                            string prefix = output + "/" + character + "_throw_" + posture + "_" + ratio + "_" + attempt;
                            File.WriteAllBytes(prefix + "_front.png", front.EncodeToPNG()); File.WriteAllBytes(prefix + "_side.png", side.EncodeToPNG());
                            WriteCardPlayback(prefix, sampleTimes);
                        }
                    }
                }
            }
            typeof(GW_Devpirot.Player.PlayerAnimationView).GetField("m_enablePoseCorrection", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(view, true);
            object HandVisibility()
            {
                int visible = 0, onScreen = 0, headBodyOccluded = 0;
                foreach (var sample in handSamples)
                {
                    var world = skins[sample.skin].transform.TransformPoint(meshes[sample.skin].vertices[sample.vertex]);
                    var screen = camera.WorldToViewportPoint(world);
                    if (screen.z <= 0 || screen.x < 0 || screen.x > 1 || screen.y < 0 || screen.y > 1) { continue; }
                    onScreen++; var ray = camera.ViewportPointToRay(screen); float distance = Vector3.Dot(world - ray.origin, ray.direction);
                    float nearest = float.PositiveInfinity;
                    foreach (var collider in visibilityColliders) { if (collider.Raycast(ray, out var hit, distance + .01f)) { nearest = Mathf.Min(nearest, hit.distance); } }
                    if (!float.IsPositiveInfinity(nearest) && nearest >= distance - .003f) { visible++; }
                    if (bodyColliders.Any(c => c.Raycast(ray, out var hit, Mathf.Max(0, distance - .003f)))) { headBodyOccluded++; }
                }
                return new { samples = handSamples.Count, onScreen, visible, visibleFraction = visible / (float)handSamples.Count, headBodyOccluded,
                    note = "실제 BakeMesh 손 표본의 전면 깊이 가림. 픽셀 면적/관통 완전판정이 아닌 표본 가시성입니다." };
            }
            bool ForearmBodyCrossing()
            {
                var elbow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm).position;
                var hand = animator.GetBoneTransform(HumanBodyBones.RightHand).position;
                var delta = hand - elbow;
                return bodyColliders.Any(c => c.Raycast(new Ray(elbow, delta.normalized), out var hit, delta.magnitude));
            }
            var actions = new List<object>();
            foreach (int actionPosture in representativeQuality ? new[] { 0 } : directionProbe ? Array.Empty<int>() : throwOnly ? new[] { 0, 1, 3 } : new[] { 0 })
            foreach (string action in new[] { "PickUp", "Kick", "StrongKick", "RepeatThrow", "Disable" })
            {
                var disabledField = typeof(GW_Devpirot.Player.PlayerAnimationView).GetField("m_footIKDisabled", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                bool disabledBeforeEnable = (bool)disabledField.GetValue(view);
                // 독립 행동마다 실제 재활성화 경로를 호출하여 앞 Disable의 상태가 다음 관측에 새지 않게 합니다.
                typeof(GW_Devpirot.Player.PlayerAnimationView).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, null);
                bool disabledAfterEnable = (bool)disabledField.GetValue(view);
                if (disabledAfterEnable) { contractFailures.Add(character + ": OnEnable 이후 IK 비활성 상태 잔류"); }
                string actionState = actionPosture == 0 ? "Locomotion" : actionPosture == 1 ? "CrouchLocomotion" : "Prone";
                typeof(GW_Devpirot.Player.PlayerAnimationView).GetField("m_enablePoseCorrection", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(view, actionPosture < 2);
                ResetNative(animator, relay, actionState, actionPosture, Vector2.up, 1f);
                view.PlayThrowCard(); animator.Update(0.08f);
                if (action == "PickUp") { view.PlayPickUp(); }
                else if (action == "Kick") { view.PlayKick(); }
                else if (action == "StrongKick") { view.PlayStrongKick(); }
                else if (action == "Disable")
                {
                    // Preview의 View는 관측 중 비활성 상태이므로 실제 종료 메서드를 호출하여 소유권만 관측합니다.
                    typeof(GW_Devpirot.Player.PlayerAnimationView).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, null);
                }
                else { view.PlayThrowCard(); }
                animator.Update(0.08f);
                var transition = NativeStamp(animator, relay);
                if (throwOnly && action == "RepeatThrow")
                {
                    int layer = animator.GetLayerIndex("Card Upper Body");
                    if (layer < 0 || animator.GetLayerWeight(layer) <= 0f || animator.GetCurrentAnimatorStateInfo(layer).normalizedTime >= 0.3f)
                    { contractFailures.Add(character + ": 연속 투척이 처음부터 재시작하지 않았습니다."); }
                }
                for (int tick = 0; tick < (throwOnly ? 144 : 36); tick++) { animator.Update(1f / 120f); }
                if (throwOnly)
                {
                    int layer = animator.GetLayerIndex("Card Upper Body");
                    if (layer < 0 || animator.GetLayerWeight(layer) != 0f)
                    { contractFailures.Add(character + ": 행동/연속 투척 종료 후 팔 레이어 잔류: " + action); }
                }
                bool disabledAfterAction = (bool)disabledField.GetValue(view);
                if (disabledAfterAction != (action == "Disable"))
                { contractFailures.Add(character + ": 행동별 enable/disable 수명 불일치: " + action); }
                actions.Add(new { actionPosture, action, disabledBeforeEnable, disabledAfterEnable, disabledAfterAction, transition, destination = NativeStamp(animator, relay) });
            }
            // Animator 평가 전에 제품 이동 갱신이 투척 예약을 취소하는지 동일 순서로 관측합니다.
            typeof(GW_Devpirot.Player.PlayerAnimationView).GetField("m_enablePoseCorrection", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(view, true);
            typeof(GW_Devpirot.Player.PlayerAnimationView).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(view, null);
            var scheduledThrows = new List<object>();
            foreach (float speed in directionProbe ? Array.Empty<float>() : new[] { 0f, 4f })
            {
                float[] baselinePose = null;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    ResetNative(animator, relay, "Locomotion", 0, speed > 0f ? Vector2.up : Vector2.zero, 1f);
                    relay.ResetCallbackCount();
                    if (attempt == 1) { view.PlayThrowCard(); }
                    var afterReservation = NativeStamp(animator, relay);
                    // 여기서는 Animator.Update를 끼우지 않고 실제 제품의 공유 경로를 호출합니다.
                    view.UpdateMoveState(speed, 4f, true, false, false, Vector3.forward * speed);
                    var afterMoveState = NativeStamp(animator, relay);
                    animator.Update(0.10f);
                    var pose = ProbeBones(animator);
                    if (attempt == 0) { baselinePose = pose; }
                    if (attempt == 1)
                    {
                        int layer = animator.GetLayerIndex("Card Upper Body");
                        float weight = layer < 0 ? -1f : animator.GetLayerWeight(layer);
                        float angle = MaxBoneDifference(baselinePose, pose, 7, 6, true);
                        if (!(weight > 0f) || !(angle > 0.1f) || relay.CallbackCount <= 0 || relay.LastError != null)
                        {
                            contractFailures.Add($"예약 character={character} posture=0 speed={speed} time=0.10: weight={weight}, armDegrees={angle}, callbacks={relay.CallbackCount}, error={relay.LastError}");
                        }
                    }
                    scheduledThrows.Add(new { speed, withThrow = attempt == 1,
                        sequence = "PlayThrowCard -> View.UpdateMoveState -> Animator.Update(0.10)",
                        afterReservation, afterMoveState, afterNative = NativeStamp(animator, relay),
                        armDeltaMeters = attempt == 0 ? 0f : MaxBoneDifference(baselinePose, pose, 7, 6, false),
                        armAngleDegrees = attempt == 0 ? 0f : MaxBoneDifference(baselinePose, pose, 7, 6, true), pose,
                        deltaTime = Time.deltaTime });
                }
            }
            var transitions = new List<object>();
            foreach (int target in throwOnly ? Array.Empty<int>() : new[] {1, 2, 3, 0})
            {
                ResetNative(animator, relay, "Locomotion", 0, Vector2.up, 1f);
                animator.SetBool("Crouch", target == 1); animator.SetInteger("Posture", target);
                for (int tick = 0; tick < 60; tick++) { animator.Update(1f / 120f); }
                transitions.Add(new { requestedPosture = target, observation = NativeStamp(animator, relay) });
            }
            return new { character, cases, throwObservations, throwForward40, actions, scheduledThrows, transitions };
        }
        finally
        {
            foreach (var resource in owned) { if (resource != null) { Object.DestroyImmediate(resource); } }
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    /// <summary>[기능]: 제품 View의 실제 배속 호출과 별도 Native 방향 파라미터 관측을 구분하여 2초간 양발 궤적을 기록합니다. [작성자]: 윤승종</summary>
    private static object ObserveNativeGait(string character, int directionIndex, string state, int posture, Vector2 direction,
        float speed, GameObject model, Animator animator, GW_Devpirot.Player.PlayerAnimationView view,
        GW_Devpirot.Editor.EditModeIKRelay relay, Camera camera, SkinnedMeshRenderer[] skins, Mesh[] meshes, string output)
    {
        ResetNative(animator, relay, state, posture, direction, 1f);
        view.UpdateMoveState(speed, posture == 1 ? 2f : 4f, true, posture == 1, false,
            new Vector3(direction.x, 0f, direction.y) * speed);
        float playback = animator.GetFloat("AnimSpeed");
        var productParameters = new { x = animator.GetFloat("VelocityX"), z = animator.GetFloat("VelocityZ"),
            speed = animator.GetFloat("Speed"), playback, deltaTime = Time.deltaTime };
        // EditMode의 Time.deltaTime=0 damping 한계를 기록하고 Native 관측에만 방향 값을 직접 지정합니다.
        float ratio = speed / (posture == 1 ? 2f : 4f);
        float blendScale = ratio / Mathf.Max(0.001f, Mathf.Max(Mathf.Abs(direction.x), Mathf.Abs(direction.y)));
        animator.SetFloat("VelocityX", direction.x * blendScale); animator.SetFloat("VelocityZ", direction.y * blendScale);
        animator.SetFloat("Speed", ratio); animator.SetFloat("AnimSpeed", playback);
        animator.Play(state, 0, 0f); animator.Update(0f);
        relay.ResetCallbackCount();
        var left = new List<Vector3>(); var right = new List<Vector3>(); var raw = new List<object>();
        var phases = new List<float>();
        float firstPhase = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
        float dt = 1f / 240f;
        for (int tick = 0; tick <= 480; tick++)
        {
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (tick > 0) { animator.Update(dt); }
            var l = animator.GetBoneTransform(HumanBodyBones.LeftFoot).position;
            var r = animator.GetBoneTransform(HumanBodyBones.RightFoot).position;
            left.Add(l); right.Add(r);
            phases.Add(animator.GetCurrentAnimatorStateInfo(0).normalizedTime);
            raw.Add(new { seconds = tick * dt, normalizedTime = animator.GetCurrentAnimatorStateInfo(0).normalizedTime,
                left = new[] {l.x, l.y, l.z}, right = new[] {r.x, r.y, r.z},
                hips = Position(animator, HumanBodyBones.Hips), head = Position(animator, HumanBodyBones.Head) });
        }
        float cyclesPerSecond = (animator.GetCurrentAnimatorStateInfo(0).normalizedTime - firstPhase) / 2f;
        var stamp = NativeStamp(animator, relay);
        var sheet = new Texture2D(256 * 8, 256, TextureFormat.RGB24, false);
        var poses = new List<object>();
        try
        {
            for (int phase = 0; phase < 8; phase++)
            {
                animator.Play(state, 0, phase / 8f);
                relay.ResetCallbackCount();
                animator.Update(0f);
                float minY = BakeNative(skins, meshes);
                Capture(camera, sheet, phase);
                poses.Add(new { phase = phase / 8f, minY, pose = ProbeBones(animator), native = NativeStamp(animator, relay) });
            }
            sheet.Apply();
            File.WriteAllBytes(output + "/" + character + "_" + state + "_" + directionIndex + "_" + speed + ".png", sheet.EncodeToPNG());
        }
        finally { Object.DestroyImmediate(sheet); }
        animator.Play(state, 0, 0f); animator.Update(0f); var start = ProbeBones(animator);
        animator.Play(state, 0, 1f); animator.Update(0f); var end = ProbeBones(animator);
        return new { state, posture, directionIndex, x = direction.x, z = direction.y, speed, productParameters,
            note = "Native 방향은 관측용 직접 지정입니다. 지지 구간은 발Y 범위 하위45% 전체를 포함하며 잘못된 지지 방향도 제외하지 않습니다.",
            playback, cyclesPerSecond, footstepsPerSecondEstimate = 2f * cyclesPerSecond,
            visualCadencePolicy = "Walk 최대2/Crouch1.5/Sprint3cycle/s. gait 실측값을 유지하며 남는 물리 slip을 기록합니다.",
            leftAuthoredStance = SupportSlip(left, direction, speed, dt, phases, 0f, speed > 4f ? 0.36f : 0.56f),
            rightAuthoredStance = SupportSlip(right, direction, speed, dt, phases, 0.5f, speed > 4f ? 0.36f : 0.56f),
            leftSupport = SupportSlip(left, direction, speed, dt), rightSupport = SupportSlip(right, direction, speed, dt),
            loopPositionDeltaMeters = MaxBoneDifference(start, end, 0, 14, false),
            loopRotationDeltaDegrees = MaxBoneDifference(start, end, 0, 14, true), stamp, poses, raw };
    }

    /// <summary>[기능]: 가상 월드 이동 경로에서 낮은 지지발의 이동속도와 분류 근거를 기록합니다. [작성자]: 윤승종</summary>
    private static object SupportSlip(List<Vector3> feet, Vector2 direction, float speed, float dt,
        List<float> phases = null, float phaseOffset = 0f, float duty = 0.56f)
    {
        float low = feet.Min(p => p.y), high = feet.Max(p => p.y);
        var slips = new List<float>();
        int wrongDirection = 0, lowSamples = 0;
        for (int i = 1; i < feet.Count; i++)
        {
            if (phases != null ? Mathf.Repeat(phases[i] + phaseOffset, 1f) >= duty
                : feet[i].y > low + (high - low) * 0.45f) { continue; }
            lowSamples++;
            Vector3 rate = (feet[i] - feet[i - 1]) / dt;
            if (rate.x * direction.x + rate.z * direction.y >= 0f) { wrongDirection++; }
            var worldRate = new Vector2(rate.x + direction.x * speed, rate.z + direction.y * speed);
            slips.Add(worldRate.magnitude);
        }
        return new { classification = phases == null ? "all-low-Y" : "authored-phase-stance",
            footMinY = low, footMaxY = high, lowSamples, wrongDirection, supportSamples = slips.Count,
            meanSlipMetersPerSecond = slips.Count == 0 ? (float?)null : slips.Average(),
            maxSlipMetersPerSecond = slips.Count == 0 ? (float?)null : slips.Max(),
            rmsSlipMetersPerSecond = slips.Count == 0 ? (float?)null : Mathf.Sqrt(slips.Average(v => v * v)) };
    }

    /// <summary>[기능]: Native Animator 초기화와 위상 파라미터 설정 후 누적 콜백을 분리합니다. [작성자]: 윤승종</summary>
    private static void ResetNative(Animator animator, GW_Devpirot.Editor.EditModeIKRelay relay, string state,
        int posture, Vector2 direction, float playback)
    {
        animator.Rebind();
        animator.SetBool("Grounded", true); animator.SetBool("Jump", false); animator.SetBool("FreeFall", false);
        animator.SetBool("Crouch", posture == 1); animator.SetInteger("Posture", posture);
        animator.SetFloat("Speed", direction.magnitude); animator.SetFloat("MotionSpeed", 1f);
        animator.SetFloat("VelocityX", direction.x); animator.SetFloat("VelocityZ", direction.y);
        animator.SetFloat("AnimSpeed", playback);
        animator.Play(state, 0, 0f); animator.Update(0f);
        relay.ResetCallbackCount();
        animator.Update(0.0001f);
    }

    /// <summary>[기능]: 실제 콜백 수와 상태 해시, 블렌드 가중치 및 네이티브 IK 오류를 기록합니다. [작성자]: 윤승종</summary>
    private static object NativeStamp(Animator animator, GW_Devpirot.Editor.EditModeIKRelay relay)
    {
        int layer = animator.GetLayerIndex("Card Upper Body");
        return new { initialized = animator.isInitialized, callbacks = relay.CallbackCount, error = relay.LastError,
            observationValid = animator.isInitialized && relay.CallbackCount > 0 && relay.LastError == null,
            baseHash = animator.GetCurrentAnimatorStateInfo(0).shortNameHash,
            basePhase = animator.GetCurrentAnimatorStateInfo(0).normalizedTime,
            baseInTransition = animator.IsInTransition(0),
            throwHash = layer < 0 ? 0 : animator.GetCurrentAnimatorStateInfo(layer).shortNameHash,
            baseNextHash = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0).shortNameHash : 0,
            throwPhase = layer < 0 ? 0f : animator.GetCurrentAnimatorStateInfo(layer).normalizedTime,
            throwWeight = layer < 0 ? 0f : animator.GetLayerWeight(layer),
            clips = animator.GetCurrentAnimatorClipInfo(0).Select(c => new { c.clip.name, c.weight, c.clip.length }).ToArray(),
            weights = relay.LastWeights };
    }

    /// <summary>[기능]: 하체 7본, 팔 6본, 머리 1본의 위치와 회전을 순서가 고정된 값 배열로 기록합니다. [작성자]: 윤승종</summary>
    private static float[] ProbeBones(Animator animator)
    {
        var bones = new[] { HumanBodyBones.Hips, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.Head };
        var values = new List<float>();
        foreach (var bone in bones)
        {
            var transform = animator.GetBoneTransform(bone);
            if (transform == null) { throw new InvalidOperationException("[ImprovePlayerMotions] 관측 본 누락: " + bone); }
            var pos = transform.position; var rot = transform.rotation;
            values.AddRange(new[] { pos.x, pos.y, pos.z, rot.x, rot.y, rot.z, rot.w });
        }
        return values.ToArray();
    }

    /// <summary>[기능]: 본 범위의 월드 위치 거리(m) 또는 회전 각도(도) 최대 차이를 계산합니다. [작성자]: 윤승종</summary>
    private static float MaxBoneDifference(float[] first, float[] second, int firstBone, int count, bool rotation)
    {
        float max = 0f;
        for (int bone = firstBone; bone < firstBone + count; bone++)
        {
            int i = bone * 7;
            float difference;
            if (rotation)
            {
                difference = Quaternion.Angle(new Quaternion(first[i + 3], first[i + 4], first[i + 5], first[i + 6]),
                    new Quaternion(second[i + 3], second[i + 4], second[i + 5], second[i + 6]));
            }
            else
            {
                difference = Vector3.Distance(new Vector3(first[i], first[i + 1], first[i + 2]),
                    new Vector3(second[i], second[i + 1], second[i + 2]));
            }
            max = Mathf.Max(max, difference);
        }
        return max;
    }

    /// <summary>[기능]: 실제 평가된 메시를 베이크하고 지면 최저점을 반환합니다. [작성자]: 윤승종</summary>
    private static float BakeNative(SkinnedMeshRenderer[] skins, Mesh[] meshes)
    {
        float minY = float.PositiveInfinity;
        for (int i = 0; i < skins.Length; i++)
        {
            skins[i].BakeMesh(meshes[i]);
            foreach (var vertex in meshes[i].vertices)
            {
                minY = Mathf.Min(minY, skins[i].transform.TransformPoint(vertex).y);
            }
        }
        return minY;
    }

    /// <summary>[기능]: 클립의 커브 범위, 루프 끝점 차이와 이벤트를 기록합니다. [작성자]: 윤승종</summary>
    private static object DescribeClip(AnimationClip clip)
    {
        return new { clip.name, path = AssetDatabase.GetAssetPath(clip), clip.length, clip.frameRate,
            clip.isHumanMotion, clip.isLooping,
            curves = AnimationUtility.GetCurveBindings(clip).Select(b =>
            {
                var curve = AnimationUtility.GetEditorCurve(clip, b);
                return new { b.path, b.propertyName, type = b.type.Name, keys = curve.length,
                    min = curve.keys.Min(k => k.value), max = curve.keys.Max(k => k.value),
                    endpointDelta = curve.Evaluate(clip.length) - curve.Evaluate(0f) };
            }).ToArray(),
            events = AnimationUtility.GetAnimationEvents(clip).Select(e => new { e.time, e.functionName }).ToArray() };
    }

    /// <summary>[기능]: 중첩 상태 머신과 방향 블렌드 자식 및 전이 조건을 기록합니다. [작성자]: 윤승종</summary>
    private static object DescribeMachine(AnimatorStateMachine machine)
    {
        return new { machine.name, states = machine.states.Select(s => new { s.state.name,
            s.state.speed, s.state.speedParameter, s.state.speedParameterActive, s.state.iKOnFeet,
            motion = DescribeMotion(s.state.motion),
            transitions = s.state.transitions.Select(t => new { target = t.destinationState == null ? "" : t.destinationState.name,
                t.isExit, t.hasExitTime, t.exitTime, t.duration,
                conditions = t.conditions.Select(c => new { c.parameter, mode = c.mode.ToString(), c.threshold }).ToArray() }).ToArray() }).ToArray(),
            children = machine.stateMachines.Select(s => DescribeMachine(s.stateMachine)).ToArray() };
    }

    /// <summary>[기능]: 블렌드 트리의 실제 좌표와 속도 배율을 기록합니다. [작성자]: 윤승종</summary>
    private static object DescribeMotion(Motion motion)
    {
        if (motion == null)
        {
            return null;
        }
        if (!(motion is BlendTree tree))
        {
            return new { motion.name, path = AssetDatabase.GetAssetPath(motion) };
        }
        return new { tree.name, type = tree.blendType.ToString(), tree.blendParameter, tree.blendParameterY,
            children = tree.children.Select(c => new { c.threshold, x = c.position.x, y = c.position.y,
                c.timeScale, c.mirror, motion = DescribeMotion(c.motion) }).ToArray() };
    }

    /// <summary>[기능]: 임시 씬에서 양발·머리·메시를 97회 측정하고 8위상 기준 이미지를 만듭니다. [작성자]: 윤승종</summary>
    private static object Observe(string character, string prefabPath, List<AnimationClip> clips, string output)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        var owned = new List<Object>();
        try
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                throw new InvalidOperationException("[ImprovePlayerMotions] 프리팹 누락: " + prefabPath);
            }
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
            var animator = model.GetComponentInChildren<Animator>(true);
            if (animator == null || !animator.isHuman)
            {
                throw new InvalidOperationException("[ImprovePlayerMotions] 휴머노이드 누락: " + character);
            }
            string runtimeController = AssetDatabase.GetAssetPath(animator.runtimeAnimatorController);
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s => s.gameObject.activeInHierarchy).ToArray();
            var meshes = new Mesh[skins.Length];
            for (int i = 0; i < skins.Length; i++)
            {
                meshes[i] = new Mesh(); owned.Add(meshes[i]);
                var baked = new GameObject("기준 메시", typeof(MeshFilter), typeof(MeshRenderer));
                baked.transform.SetParent(skins[i].transform, false);
                baked.GetComponent<MeshFilter>().sharedMesh = meshes[i];
                baked.GetComponent<MeshRenderer>().sharedMaterials = skins[i].sharedMaterials;
                skins[i].enabled = false;
            }
            var cameraObject = new GameObject("기준 카메라", typeof(Camera));
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            var camera = cameraObject.GetComponent<Camera>();
            camera.scene = scene;
            camera.overrideSceneCullingMask = EditorSceneManager.GetSceneCullingMask(scene);
            camera.cameraType = CameraType.Preview;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.17f, 0.20f, 0.24f);
            camera.orthographic = true; camera.orthographicSize = 1.5f;
            camera.nearClipPlane = 0.01f; camera.farClipPlane = 20f;
            cameraObject.transform.position = new Vector3(3.4f, 1.7f, 3.8f);
            cameraObject.transform.LookAt(new Vector3(0f, 1f, 0f));
            var lightObject = new GameObject("기준 조명", typeof(Light));
            SceneManager.MoveGameObjectToScene(lightObject, scene);
            lightObject.GetComponent<Light>().type = LightType.Directional;
            lightObject.GetComponent<Light>().intensity = 1.6f;
            lightObject.transform.rotation = Quaternion.Euler(40f, -25f, 0f);
            var results = new List<object>();
            foreach (var clip in clips)
            {
                var samples = new List<object>();
                var sheet = new Texture2D(256 * 8, 256, TextureFormat.RGB24, false); owned.Add(sheet);
                for (int frame = 0; frame <= 96; frame++)
                {
                    model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    clip.SampleAnimation(animator.gameObject, clip.length * frame / 96f);
                    float minY = float.PositiveInfinity;
                    for (int i = 0; i < skins.Length; i++)
                    {
                        skins[i].BakeMesh(meshes[i]);
                        foreach (var vertex in meshes[i].vertices) minY = Mathf.Min(minY, skins[i].transform.TransformPoint(vertex).y);
                    }
                    samples.Add(new { phase = frame / 96f, leftFoot = Position(animator, HumanBodyBones.LeftFoot),
                        rightFoot = Position(animator, HumanBodyBones.RightFoot), hips = Position(animator, HumanBodyBones.Hips),
                        head = Position(animator, HumanBodyBones.Head), rightHand = Position(animator, HumanBodyBones.RightHand), minY });
                    if (frame < 96 && frame % 12 == 0)
                    {
                        Capture(camera, sheet, frame / 12);
                    }
                }
                sheet.Apply();
                string image = output + "/" + character + "_" + clip.name.Replace('|', '_') + ".png";
                File.WriteAllBytes(image, sheet.EncodeToPNG());
                results.Add(new { clip = DescribeClip(clip), image, samples = samples.ToArray() });
            }
            return new { character, prefabPath, runtimeController, animator.humanScale,
                gaitFields = File.ReadAllLines(prefabPath).Where(l => l.Contains("Gait:")).ToArray(), clips = results.ToArray() };
        }
        finally
        {
            foreach (var resource in owned) if (resource != null) Object.DestroyImmediate(resource);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    /// <summary>[기능]: JSON에 엔진 타입의 순환 참조 없이 관절 위치를 기록합니다. [작성자]: 윤승종</summary>
    private static object Position(Animator animator, HumanBodyBones bone)
    {
        var transform = animator.GetBoneTransform(bone);
        if (transform == null)
        {
            return null;
        }
        var point = transform.position;
        return new { point.x, point.y, point.z };
    }

    /// <summary>[기능]: 렌더 상태를 복구하고 캡처 자원을 항상 해제합니다. [작성자]: 윤승종</summary>
    private static void WriteCardPlayback(string prefix, float[] times)
    {
        string name = Path.GetFileName(prefix);
        string html = "<!doctype html><meta charset='utf-8'><title>Native card throw</title><style>body{background:#232a32;color:white;font:16px sans-serif}.frame{display:inline-block;width:256px;height:256px;overflow:hidden}img{max-width:none}</style>"
            + "<p>" + name + " · 실제 Native 시각별 표본 · 카드 생성 타이밍 변경 없음</p><button id='play'>재생/정지</button><input id='slow' type='checkbox'>0.25배속 <span id='time'></span><br>"
            + "<div class='frame'><img src='" + name + "_front.png'></div><div class='frame'><img src='" + name + "_side.png'></div>"
            + "<script>const times=" + JsonConvert.SerializeObject(times) + ";let running=true,t=0,last=performance.now();document.querySelector('#play').onclick=()=>running=!running;function frame(now){if(running)t+=(now-last)/1000*(document.querySelector('#slow').checked?.25:1);last=now;t%=1.5;let i=0;while(i+1<times.length&&times[i+1]<=t)i++;document.querySelectorAll('img').forEach(x=>x.style.transform='translateX('+(-i*256)+'px)');document.querySelector('#time').textContent=t.toFixed(3)+'s';requestAnimationFrame(frame)}requestAnimationFrame(frame)</script>";
        File.WriteAllText(prefix + "_playback.html", html);
    }

    private static void Capture(Camera camera, Texture2D sheet, int column)
    {
        var previous = RenderTexture.active;
        var target = new RenderTexture(256, 256, 24);
        var image = new Texture2D(256, 256, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
            image.Apply();
            sheet.SetPixels(column * 256, 0, 256, 256, image.GetPixels());
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            Object.DestroyImmediate(image);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }
}

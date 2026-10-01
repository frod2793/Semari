using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

// Run through the connected Editor: unity command run_script --file AgentScripts/TunePlayerAnimations.cs --entry TunePlayerAnimations.Run
public static class TunePlayerAnimations
{
    const string Source = "Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx";
    const string ControllerPath = "Assets/_Game/Art_2D/Animations/Player/Controllers/PlayerAnimator.controller";
    const string Folder = "Assets/_Game/Art_2D/Animations/Player/Clips/Tuned";
    static Dictionary<string, AnimationClip> sources;

    public static object Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before editing animation assets.");
        sources = AssetDatabase.LoadAllAssetsAtPath(Source).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/Art_2D/Animations/Player/Clips", "Tuned");
        var idle = Copy("Idle", "Idle_Loop", true);
        // The slow source walk has tiny chibi steps. Author a relaxed brisk gait from
        // the longer reaching cycle so 4 m/s does not require twenty steps per second.
        var walk = Copy("Walk", "Sprint_Loop", true);
        var sprint = Copy("Sprint", "Sprint_Loop", true);
        var crouchIdle = Copy("CrouchIdle", "Crouch_Idle_Loop", true);
        var crouchWalk = Copy("CrouchWalk", "Sprint_Loop", true);
        var jump = Copy("JumpStart", "Jump_Start", false);
        var fall = Copy("Falling", "Jump_Loop", true);
        var land = Copy("Land", "Jump_Land", false);

        // Edit the actual humanoid muscle curves: less arm penetration, tighter gait,
        // bent sprint elbows, stable crouch torso and a compact airborne tuck.
        foreach (var clip in new[] {idle, walk, sprint, crouchIdle, crouchWalk})
        {
            Adjust(clip, "Left Arm Down-Up", 0.85f, 0.10f);
            Adjust(clip, "Right Arm Down-Up", 0.85f, 0.10f);
            Adjust(clip, "Spine Twist Left-Right", 0.70f, 0f);
            Adjust(clip, "Chest Twist Left-Right", 0.70f, 0f);
        }
        foreach (var side in new[] {"Left", "Right"})
        {
            Adjust(walk, side + " Arm Front-Back", 0.85f, 0f);
            Adjust(sprint, side + " Forearm Stretch", 0.75f, -0.15f);
            Adjust(crouchWalk, side + " Upper Leg In-Out", 0.85f, 0.05f);
            Adjust(jump, side + " Forearm Stretch", 0.85f, -0.10f);
            Adjust(fall, side + " Upper Leg Front-Back", 0.85f, -0.06f);
        }
        Adjust(crouchIdle, "Chest Front-Back", 0.75f, 0.04f);
        Adjust(crouchWalk, "Chest Front-Back", 0.75f, 0.04f);
        Adjust(crouchWalk, "Spine Front-Back", 0.5f, 0.18f);
        Adjust(land, "Spine Front-Back", 0.8f, 0.03f);
        foreach (var side in new[] {"Left", "Right"})
        {
            Adjust(crouchWalk, side + " Upper Leg Front-Back", 0.85f, -0.15f);
            Adjust(crouchWalk, side + " Lower Leg Stretch", 0.55f, -0.35f);
        }
        // Jump_Start includes a long anticipation; trim it to the push-off for input response.
        Retime(jump, 0.18f, 0.53f, 0.24f);
        Retime(land, 0f, 0.72f, 0.24f);
        var sit = Sitting();
        var sitMove = Sitting("SitMove", true);
        var prone = Prone("ProneIdle", false);
        var crawl = Prone("ProneCrawl", true);
        foreach (var clip in new[] {walk, sprint, crouchWalk}) Footsteps(clip);

        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        Undo.RecordObject(controller, "Tune player animation clips and postures");
        var machine = controller.layers[0].stateMachine;
        var states = machine.states.ToDictionary(s => s.state.name, s => s.state);
        var locomotion = (BlendTree)states["Locomotion"].motion;
        SetTree(locomotion, new[] {idle, walk, sprint}, new[] {0f, 1f, 1.75f});
        var crouchTree = (BlendTree)states["CrouchLocomotion"].motion;
        SetTree(crouchTree, new[] {crouchIdle, crouchWalk}, new[] {0f, 1f});
        foreach (var stateName in new[] {"Locomotion", "CrouchLocomotion"})
        {
            states[stateName].speedParameterActive = true;
            states[stateName].speedParameter = "AnimSpeed";
        }
        states["JumpStart"].motion = jump;
        states["Falling"].motion = fall;
        states["Land"].motion = land;
        // Keep authored action clips but give them editable curves as well.
        foreach (var name in new[] {"PickUp", "Kick", "StrongKick"})
        {
            var source = states[name].motion as AnimationClip;
            if (source == null) continue;
            // On re-run load the original from its FBX, so adjustments never accumulate.
            if (AssetDatabase.GetAssetPath(source).EndsWith(".anim"))
            {
                string fbx = name == "PickUp" ? "X Bot@Picking Up.fbx"
                    : name == "Kick" ? "X Bot@Kicking.fbx" : "X Bot@Meia Lua De Compasso.fbx";
                source = AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art_2D/Animations/Player/Models/" + fbx)
                    .OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
            }
            var action = SaveClone(name, source, false);
            Adjust(action, "Spine Twist Left-Right", 0.85f, 0f);
            Adjust(action, "Left Arm Down-Up", 0.9f, 0.08f);
            Adjust(action, "Right Arm Down-Up", 0.9f, 0.08f);
            states[name].motion = action;
        }
        if (!controller.parameters.Any(p => p.name == "Posture")) controller.AddParameter("Posture", AnimatorControllerParameterType.Int);
        var sitTree = AssetDatabase.LoadAllAssetsAtPath(ControllerPath).OfType<BlendTree>().FirstOrDefault(t => t.name == "Seated Locomotion Tree");
        if (sitTree == null)
        {
            sitTree = new BlendTree {name = "Seated Locomotion Tree"};
            AssetDatabase.AddObjectToAsset(sitTree, controller);
        }
        SetTree(sitTree, new[] {sit, sitMove}, new[] {0f, 1f});
        var sitState = State(machine, "Sitting", sitTree);
        sitState.speedParameterActive = true;
        sitState.speedParameter = "AnimSpeed";
        var proneTree = AssetDatabase.LoadAllAssetsAtPath(ControllerPath).OfType<BlendTree>().FirstOrDefault(t => t.name == "Prone Locomotion Tree");
        if (proneTree == null)
        {
            proneTree = new BlendTree {name = "Prone Locomotion Tree"};
            AssetDatabase.AddObjectToAsset(proneTree, controller);
        }
        SetTree(proneTree, new[] {prone, crawl}, new[] {0f, 1f});
        var proneState = State(machine, "Prone", proneTree);
        proneState.speedParameterActive = true;
        proneState.speedParameter = "AnimSpeed";
        GroundClips(new[] {idle, walk, sprint, crouchIdle, crouchWalk, sit, prone, crawl});
        foreach (var character in new[] {"Dog", "Cat", "Monkey"})
        {
            string prefabPath = character == "Monkey" ? "Assets/_Game/Prefabs/Player.prefab"
                : "Assets/_Game/Prefabs/Players/Player_" + character + ".prefab";
            var seated = Sitting("SitIdle_" + character);
            GroundClips(new[] {seated}, new[] {prefabPath}, true);
            var moving = Sitting("SitMove_" + character, true);
            var characterWalk = SaveClone("Walk_" + character, walk, true);
            var characterCrouch = SaveClone("CrouchWalk_" + character, crouchWalk, true);
            var characterProne = SaveClone("ProneCrawl_" + character, crawl, true);
            ConformContact(new[] {moving, characterWalk, characterCrouch, characterProne}, prefabPath);
            string overridePath = Folder + "/Player_" + character + ".overrideController";
            var overrides = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(overridePath);
            if (overrides == null)
            {
                overrides = new AnimatorOverrideController(controller);
                AssetDatabase.CreateAsset(overrides, overridePath);
            }
            overrides.runtimeAnimatorController = controller;
            overrides[sit.name] = seated;
            overrides[sitMove.name] = moving;
            overrides[walk.name] = characterWalk;
            overrides[crouchWalk.name] = characterCrouch;
            overrides[crawl.name] = characterProne;
            EditorUtility.SetDirty(overrides);
            var prefabContents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                prefabContents.GetComponentInChildren<Animator>(true).runtimeAnimatorController = overrides;
                // Use the authored contact phase before vertical floor compensation;
                // conforming Y must not change which part of the cycle bears weight.
                CalibrateGaits(prefabContents, new[] {walk, sprint, crouchWalk, sitMove, crawl});
                PrefabUtility.SaveAsPrefabAsset(prefabContents, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(prefabContents); }
        }
        // Add a posture guard to existing AnyState actions, so they cannot interrupt low poses.
        foreach (var transition in machine.anyStateTransitions)
            if (transition.destinationState != sitState && transition.destinationState != proneState
                && !transition.conditions.Any(c => c.parameter == "Posture"))
                transition.AddCondition(AnimatorConditionMode.Less, 2f, "Posture");
        Enter(machine, sitState, 2);
        Enter(machine, proneState, 3);
        Exit(sitState, states["Locomotion"], 0);
        Exit(sitState, states["CrouchLocomotion"], 1);
        Exit(proneState, states["Locomotion"], 0);
        Exit(proneState, states["CrouchLocomotion"], 1);
        foreach (var state in machine.states.Select(s => s.state)) EditorUtility.SetDirty(state);
        EditorUtility.SetDirty(controller);
        EditorUtility.SetDirty(machine);
        BindInput();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return new {clips = AssetDatabase.FindAssets("t:AnimationClip", new[] {Folder}).Length,
            states = machine.states.Select(s => s.state.name).ToArray(), input = "Z: Sit, X: Prone"};
    }

    static AnimationClip Copy(string name, string source, bool loop) => SaveClone(name, sources["Armature|" + source], loop);
    static AnimationClip SaveClone(string name, AnimationClip source, bool loop)
    {
        string path = Folder + "/" + name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) {clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path);}
        EditorUtility.CopySerialized(source, clip);
        clip.name = name;
        clip.frameRate = 30f;
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        settings.loopBlend = loop;
        settings.keepOriginalPositionXZ = false;
        settings.keepOriginalOrientation = false;
        settings.loopBlendPositionXZ = true;
        settings.loopBlendOrientation = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }
    static EditorCurveBinding Binding(string name) => EditorCurveBinding.FloatCurve("", typeof(Animator), name);
    static void Adjust(AnimationClip clip, string muscle, float scale, float offset)
    {
        var binding = Binding(muscle);
        var curve = AnimationUtility.GetEditorCurve(clip, binding);
        if (curve == null) throw new InvalidOperationException("Missing muscle: " + muscle + " in " + clip.name);
        var keys = curve.keys;
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i].value = Mathf.Clamp(keys[i].value * scale + offset, -1f, 1f);
            keys[i].inTangent *= scale;
            keys[i].outTangent *= scale;
        }
        curve.keys = keys;
        AnimationUtility.SetEditorCurve(clip, binding, curve);
    }
    static void Set(AnimationClip clip, string property, float value, float duration, float wave = 0f, float phase = 0f)
    {
        var keys = new Keyframe[31];
        for (int i = 0; i < keys.Length; i++)
        {
            float t = duration * i / (keys.Length - 1);
            float angle = 2f * Mathf.PI * t / duration + phase;
            float tangent = wave * Mathf.Cos(angle) * 2f * Mathf.PI / duration;
            keys[i] = new Keyframe(t, value + wave * Mathf.Sin(angle), tangent, tangent);
        }
        AnimationUtility.SetEditorCurve(clip, Binding(property), new AnimationCurve(keys));
    }
    static void Retime(AnimationClip clip, float start, float end, float duration)
    {
        foreach (var binding in AnimationUtility.GetCurveBindings(clip))
        {
            var source = AnimationUtility.GetEditorCurve(clip, binding);
            var keys = new Keyframe[31];
            for (int i = 0; i < keys.Length; i++) keys[i] = new Keyframe(duration * i / 30f, source.Evaluate(Mathf.Lerp(start, end, i / 30f)));
            var curve = new AnimationCurve(keys);
            for (int i = 0; i < keys.Length; i++) AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }
        AnimationUtility.SetAnimationEvents(clip, new AnimationEvent[0]);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.startTime = 0f;
        settings.stopTime = duration;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
    }
    static AnimationClip Sitting(string name = "SitIdle", bool moving = false)
    {
        var clip = Copy(name, "Sitting_Idle_Loop", true);
        float duration = clip.length;
        if (moving) { Retime(clip, 0f, duration, 1.1f); duration = 1.1f; }
        RemoveGoals(clip);
        Set(clip, "RootT.y", 0.36f, duration, 0.002f);
        Set(clip, "RootT.x", 0f, duration);
        Set(clip, "RootT.z", 0f, duration);
        for (int i = 0; i < 4; i++) Set(clip, "RootQ." + "xyzw"[i], i == 3 ? 1f : 0f, duration);
        foreach (var side in new[] {"Left", "Right"})
        {
            Set(clip, side + " Upper Leg Front-Back", -1f, duration);
            Set(clip, side + " Upper Leg In-Out", 0.38f, duration);
            Set(clip, side + " Lower Leg Stretch", -0.85f, duration);
            Set(clip, side + " Arm Down-Up", -0.75f, duration);
            Set(clip, side + " Arm Front-Back", -0.10f, duration);
            Set(clip, side + " Forearm Stretch", 0.2f, duration);
        }
        if (moving)
        {
            Set(clip, "RootT.x", 0f, duration, 0.018f);
            Set(clip, "Spine Front-Back", -0.12f, duration, 0.035f);
            Set(clip, "Chest Twist Left-Right", 0f, duration, 0.055f);
            int sideIndex = 0;
            foreach (var side in new[] {"Left", "Right"})
            {
                float phase = sideIndex++ * 0.5f;
                ContactCycle(clip, side + " Arm Front-Back", -0.1f, 0.2f, duration, phase);
                ContactCycle(clip, side + " Arm Down-Up", -0.78f, 0.05f, duration, phase);
                ContactCycle(clip, side + " Forearm Stretch", 0.25f, 0.1f, duration, phase);
                ContactCycle(clip, side + " Upper Leg Front-Back", -0.82f, 0.18f, duration, phase + 0.5f);
                ContactCycle(clip, side + " Lower Leg Stretch", -0.7f, 0.22f, duration, phase + 0.5f);
            }
        }
        AnimationUtility.SetAnimationEvents(clip, new AnimationEvent[0]);
        return clip;
    }
    static AnimationClip Prone(string name, bool crawl)
    {
        var clip = Copy(name, "A_TPose", true);
        float duration = crawl ? 1.2f : 1.6f;
        // All humanoid curves are authored afresh; retain the imported humanoid metadata.
        foreach (var binding in AnimationUtility.GetCurveBindings(clip)) AnimationUtility.SetEditorCurve(clip, binding, null);
        foreach (var muscle in HumanTrait.MuscleName) Set(clip, muscle, 0f, duration);
        Set(clip, "RootT.x", 0f, duration);
        Set(clip, "RootT.y", 0.25f, duration, crawl ? 0.005f : 0.002f);
        Set(clip, "RootT.z", 0f, duration);
        Quaternion rotation = Quaternion.Euler(90f, 0f, 0f);
        for (int i = 0; i < 4; i++) Set(clip, "RootQ." + "xyzw"[i], rotation[i], duration);
        Set(clip, "Spine Front-Back", -0.08f, duration, 0.015f);
        Set(clip, "Neck Nod Down-Up", 0.35f, duration);
        Set(clip, "Head Nod Down-Up", 0.65f, duration);
        int index = 0;
        foreach (var side in new[] {"Left", "Right"})
        {
            float phase = index++ * Mathf.PI;
            Set(clip, side + " Upper Leg Front-Back", 0.2f, duration, crawl ? 0.16f : 0f, phase);
            Set(clip, side + " Upper Leg In-Out", 0.12f, duration, crawl ? 0.05f : 0f, phase);
            Set(clip, side + " Lower Leg Stretch", 0.95f, duration, crawl ? 0.04f : 0f, phase);
            Set(clip, side + " Foot Up-Down", -0.35f, duration);
            Set(clip, side + " Shoulder Front-Back", 0.12f, duration);
            Set(clip, side + " Arm Down-Up", -0.30f, duration, crawl ? 0.10f : 0f, phase);
            Set(clip, side + " Arm Front-Back", -0.55f, duration, crawl ? 0.18f : 0f, phase);
            Set(clip, side + " Forearm Stretch", -0.45f, duration, crawl ? 0.15f : 0f, phase);
        }
        if (crawl)
        {
            Set(clip, "RootT.x", 0f, duration, 0.012f);
            Set(clip, "Spine Twist Left-Right", 0f, duration, 0.055f);
            Set(clip, "Chest Twist Left-Right", 0f, duration, -0.04f);
            int sideIndex = 0;
            foreach (var side in new[] {"Left", "Right"})
            {
                float phase = sideIndex++ * 0.5f;
                ContactCycle(clip, side + " Arm Front-Back", -0.55f, -0.36f, duration, phase);
                RecoveryLift(clip, side + " Arm Down-Up", -0.03f, -0.28f, duration, phase);
                ContactCycle(clip, side + " Forearm Stretch", -0.4f, 0.32f, duration, phase);
                ContactCycle(clip, side + " Upper Leg Front-Back", 0.24f, 0.23f, duration, phase + 0.5f);
                ContactCycle(clip, side + " Lower Leg Stretch", 0.76f, 0.18f, duration, phase + 0.5f);
                ContactCycle(clip, side + " Foot Up-Down", -0.25f, 0.15f, duration, phase + 0.5f);
            }
        }
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.startTime = 0f;
        settings.stopTime = duration;
        settings.keepOriginalPositionY = true;
        settings.loopBlendPositionY = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AnimationUtility.SetAnimationEvents(clip, new AnimationEvent[0]);
        return clip;
    }
    static void ContactCycle(AnimationClip clip, string muscle, float center, float amplitude, float duration, float phase)
    {
        var keys = new Keyframe[49];
        for (int i = 0; i < keys.Length; i++)
        {
            float t = Mathf.Repeat(i / 48f + phase, 1f);
            // Long weight-bearing pull, followed by a shorter smooth recovery.
            float value = t < 0.65f ? Mathf.Lerp(1f, -1f, t / 0.65f)
                : Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, (t - 0.65f) / 0.35f));
            keys[i] = new Keyframe(i / 48f * duration, Mathf.Clamp(center + amplitude * value, -1f, 1f));
        }
        var curve = new AnimationCurve(keys);
        for (int i = 0; i < keys.Length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
        }
        AnimationUtility.SetEditorCurve(clip, Binding(muscle), curve);
    }
    static void RecoveryLift(AnimationClip clip, string muscle, float center, float amplitude, float duration, float phase)
    {
        var keys = new Keyframe[49];
        for (int i = 0; i < keys.Length; i++)
        {
            float t = Mathf.Repeat(i / 48f + phase, 1f);
            float lift = t <= 0.65f ? 0f : Mathf.Sin((t - 0.65f) / 0.35f * Mathf.PI);
            keys[i] = new Keyframe(i / 48f * duration, center + amplitude * lift);
        }
        AnimationUtility.SetEditorCurve(clip, Binding(muscle), new AnimationCurve(keys));
    }
    static void RemoveGoals(AnimationClip clip)
    {
        foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            if (binding.propertyName.StartsWith("LeftFoot") || binding.propertyName.StartsWith("RightFoot")
                || binding.propertyName.StartsWith("LeftHand") || binding.propertyName.StartsWith("RightHand"))
                AnimationUtility.SetEditorCurve(clip, binding, null);
    }
    static void ConformContact(AnimationClip[] clips, string prefabPath)
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        GameObject model = null;
        var mesh = new Mesh();
        try
        {
            model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath), scene);
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
            var animator = model.GetComponentInChildren<Animator>(true);
            animator.runtimeAnimatorController = null;
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var clip in clips)
            {
                var root = AnimationUtility.GetEditorCurve(clip, Binding("RootT.y"));
                var keys = new Keyframe[49];
                for (int frame = 0; frame <= 48; frame++)
                {
                    float time = clip.length * frame / 48f;
                    clip.SampleAnimation(animator.gameObject, time);
                    float minY = float.PositiveInfinity;
                    foreach (var skin in skins)
                    {
                        skin.BakeMesh(mesh);
                        foreach (var vertex in mesh.vertices) minY = Mathf.Min(minY, skin.transform.TransformPoint(vertex).y);
                    }
                    keys[frame] = new Keyframe(time, root.Evaluate(time) + (0.015f - minY) / animator.humanScale);
                }
                keys[48].value = keys[0].value;
                var curve = new AnimationCurve(keys);
                for (int i = 0; i < keys.Length; i++)
                {
                    AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                    AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
                }
                AnimationUtility.SetEditorCurve(clip, Binding("RootT.y"), curve);
            }
        }
        finally
        {
            Object.DestroyImmediate(mesh);
            if (model != null) Object.DestroyImmediate(model);
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
        }
    }
    static void CalibrateGaits(GameObject prefabContents, AnimationClip[] clips)
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        GameObject model = null;
        try
        {
            model = Object.Instantiate(prefabContents);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(model, scene);
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>(true)) behaviour.enabled = false;
            var animator = model.GetComponentInChildren<Animator>(true);
            animator.runtimeAnimatorController = null;
            var view = prefabContents.GetComponentInChildren<GW_Devpirot.Player.PlayerAnimationView>(true);
            if (view == null) view = prefabContents.GetComponentInChildren<Animator>(true).gameObject.AddComponent<GW_Devpirot.Player.PlayerAnimationView>();
            var serialized = new SerializedObject(view);
            string[] properties = {"m_walkGait", "m_sprintGait", "m_crouchGait", "m_seatedGait", "m_proneGait"};
            for (int index = 0; index < clips.Length; index++)
            {
                var clip = clips[index];
                var bone = index >= 3 ? HumanBodyBones.LeftHand : HumanBodyBones.LeftFoot;
                var samples = new Vector3[97];
                for (int frame = 0; frame <= 96; frame++)
                {
                    clip.SampleAnimation(animator.gameObject, clip.length * frame / 96f);
                    samples[frame] = animator.GetBoneTransform(bone).position;
                }
                float minY = samples.Min(p => p.y), maxY = samples.Max(p => p.y);
                var rates = new List<float>();
                for (int frame = 1; frame < samples.Length; frame++)
                {
                    // Forward recovery is not contact. Only the backward support stroke
                    // cancels the player's forward world movement.
                    float rate = (samples[frame - 1].z - samples[frame].z) * 96f / clip.length;
                    if (samples[frame].y <= minY + (maxY - minY) * 0.45f && rate > 0.03f) rates.Add(rate);
                }
                rates.Sort();
                float speed = rates.Count == 0 ? 0.15f : rates[rates.Count / 2];
                serialized.FindProperty(properties[index]).vector2Value = new Vector2(speed * clip.length, clip.length);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        finally
        {
            if (model != null) Object.DestroyImmediate(model);
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
        }
    }
    static void GroundClips(AnimationClip[] clips, string[] prefabPaths = null, bool lowerToFloor = false)
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        GameObject model = null;
        var mesh = new Mesh();
        try
        {
            foreach (var path in prefabPaths ?? new[] {"Assets/_Game/Prefabs/Players/Player_Dog.prefab",
                "Assets/_Game/Prefabs/Players/Player_Cat.prefab", "Assets/_Game/Prefabs/Player.prefab"})
            {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var behaviour in model.GetComponentsInChildren<MonoBehaviour>()) behaviour.enabled = false;
            var animator = model.GetComponentInChildren<Animator>();
            animator.runtimeAnimatorController = null;
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            foreach (var clip in clips)
            {
                float minY = float.PositiveInfinity;
                for (int frame = 0; frame <= 24; frame++)
                {
                    clip.SampleAnimation(animator.gameObject, clip.length * frame / 24f);
                    skin.BakeMesh(mesh);
                    foreach (var vertex in mesh.vertices) minY = Mathf.Min(minY, skin.transform.TransformPoint(vertex).y);
                }
                if (minY < 0.015f || lowerToFloor)
                {
                    var binding = Binding("RootT.y");
                    var curve = AnimationUtility.GetEditorCurve(clip, binding);
                    var keys = curve.keys;
                    float correction = (0.015f - minY) / animator.humanScale;
                    for (int i = 0; i < keys.Length; i++) keys[i].value += correction;
                    curve.keys = keys;
                    AnimationUtility.SetEditorCurve(clip, binding, curve);
                }
            }
            UnityEngine.Object.DestroyImmediate(model);
            model = null;
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mesh);
            if (model != null) UnityEngine.Object.DestroyImmediate(model);
            UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
        }
    }
    static void Footsteps(AnimationClip clip)
    {
        AnimationUtility.SetAnimationEvents(clip, new[] {
            new AnimationEvent {time = clip.length * 0.1f, functionName = "OnFootstep"},
            new AnimationEvent {time = clip.length * 0.6f, functionName = "OnFootstep"}
        });
    }
    static void SetTree(BlendTree tree, AnimationClip[] clips, float[] thresholds)
    {
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.children = clips.Select((c, i) => new ChildMotion {motion = c, threshold = thresholds[i], timeScale = 1f}).ToArray();
        EditorUtility.SetDirty(tree);
    }
    static AnimatorState State(AnimatorStateMachine machine, string name, Motion motion)
    {
        var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == name) ?? machine.AddState(name);
        state.motion = motion;
        state.iKOnFeet = false;
        state.writeDefaultValues = true;
        return state;
    }
    static void Enter(AnimatorStateMachine machine, AnimatorState state, int posture)
    {
        var t = machine.anyStateTransitions.FirstOrDefault(x => x.destinationState == state) ?? machine.AddAnyStateTransition(state);
        t.conditions = new AnimatorCondition[0];
        t.hasExitTime = false;
        t.hasFixedDuration = true;
        t.duration = 0.22f;
        t.canTransitionToSelf = false;
        t.AddCondition(AnimatorConditionMode.Equals, posture, "Posture");
        EditorUtility.SetDirty(t);
    }
    static void Exit(AnimatorState from, AnimatorState to, int posture)
    {
        var t = from.transitions.FirstOrDefault(x => x.destinationState == to) ?? from.AddTransition(to);
        t.conditions = new AnimatorCondition[0];
        t.hasExitTime = false;
        t.hasFixedDuration = true;
        t.duration = 0.22f;
        t.AddCondition(AnimatorConditionMode.Equals, posture, "Posture");
        EditorUtility.SetDirty(t);
    }
    static void BindInput()
    {
        const string path = "Assets/_Game/Input/DevPirot.inputactions";
        var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(path);
        var editable = InputActionAsset.FromJson(asset.ToJson());
        var map = editable.FindActionMap("Player", true);
        if (map.FindAction("Sit") == null) map.AddAction("Sit", InputActionType.Button, "<Keyboard>/z", groups: "Keyboard&Mouse");
        if (map.FindAction("Prone") == null) map.AddAction("Prone", InputActionType.Button, "<Keyboard>/x", groups: "Keyboard&Mouse");
        // SendMessages forwards canceled only for Value actions, so held posture keys must use Value.
        var serialized = new SerializedObject(editable);
        var maps = serialized.FindProperty("m_ActionMaps");
        for (int mapIndex = 0; mapIndex < maps.arraySize; mapIndex++)
        {
            var serializedMap = maps.GetArrayElementAtIndex(mapIndex);
            if (serializedMap.FindPropertyRelative("m_Name").stringValue != "Player") continue;
            var actions = serializedMap.FindPropertyRelative("m_Actions");
            for (int actionIndex = 0; actionIndex < actions.arraySize; actionIndex++)
            {
                var action = actions.GetArrayElementAtIndex(actionIndex);
                string name = action.FindPropertyRelative("m_Name").stringValue;
                if (name == "Crouch" || name == "Sit" || name == "Prone")
                {
                    action.FindPropertyRelative("m_Type").intValue = (int)InputActionType.Value;
                    action.FindPropertyRelative("m_ExpectedControlType").stringValue = "Button";
                }
            }
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        System.IO.File.WriteAllText(path, editable.ToJson());
        UnityEngine.Object.DestroyImmediate(editable);
        AssetDatabase.ImportAsset(path);
    }
}

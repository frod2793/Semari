using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>[기능]: 승인된 세 동물 액션 import와 공용 상태·override만 갱신한다. [작성자]: 윤승종</summary>
public static class ApplySemariActionAnimations
{
    const string Root = "Assets/_Game/Art/Characters/Controllers/";
    static readonly string[] Animals = { "Dog", "Cat", "Hamster" };
    static readonly string[] Actions = { "Kick", "Punch", "Crawl" };
    static string Prefab(string animal) => "Assets/_Game/Prefabs/Animals/Semari_" + animal + ".prefab";
    public static string ClipPath(string animal, int action) => (animal == "Hamster" ? "Assets/Asset/Game/DesignSource/Character/Anim/Hamster/" : "Assets/_Game/Art_2D/Animations/Player/Sources/" + animal + "/") + "Cha_" + animal + "@" + (action == 2 ? "Crawling" : action == 1 && animal == "Hamster" ? "Punching" : Actions[action]) + ".fbx";
    static AnimationClip Clip(string animal, int action) => AssetDatabase.LoadAllAssetsAtPath(ClipPath(animal, action)).OfType<AnimationClip>().Single(c => !c.name.StartsWith("__preview"));
    static void Check() { if (Application.unityVersion != "6000.6.9f1" || Path.GetFullPath(Application.dataPath + "/..").TrimEnd('/') != "/Users/woodenshield/Desktop/UNITY/Projects/Personal/GW_Devpirot" || EditorApplication.isPlayingOrWillChangePlaymode) throw new Exception("Editor identity/state mismatch"); }
    static float Measure(string animal, AnimationClip clip)
    {
        var root = PrefabUtility.LoadPrefabContents(Prefab(animal));
        var graph = PlayableGraph.Create("ActionRootMeasurement");
        try
        {
            var animator = root.GetComponentInChildren<Animator>();
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var playable = AnimationClipPlayable.Create(graph, clip);
            AnimationPlayableOutput.Create(graph, "Action", animator).SetSourcePlayable(playable);
            graph.Play();
            var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Vector3 first = Vector3.zero; float maximum = 0;
            for (int n = 0; n <= 8; n++)
            {
                playable.SetTime(clip.length * n / 8.0); graph.Evaluate(0);
                if (n == 0) first = hips.position;
                Vector3 offset = hips.position - first;
                maximum = Mathf.Max(maximum, new Vector2(offset.x, offset.z).magnitude);
            }
            return maximum;
        }
        finally { graph.Destroy(); PrefabUtility.UnloadPrefabContents(root); }
    }
    /// <summary>[기능]: 기존·액션·AnyState 전이를 같은 중단 순서 계약으로 보정한다. [작성자]: 윤승종</summary>
    public static string FixOrderedInterruption()
    {
        Check();
        var common = AssetDatabase.LoadAssetAtPath<AnimatorController>(Root + "Semari_Animal.controller");
        int count = 0;
        foreach (var layer in common.layers) { count += SetOrdered(layer.stateMachine); }
        EditorUtility.SetDirty(common); AssetDatabase.SaveAssets();
        return "orderedInterruption=true: " + count + " transitions";
    }
    static int SetOrdered(AnimatorStateMachine machine)
    {
        int count = 0;
        foreach (var transition in machine.anyStateTransitions) { transition.orderedInterruption = true; count++; }
        foreach (var child in machine.states)
            foreach (var transition in child.state.transitions) { transition.orderedInterruption = true; count++; }
        foreach (var child in machine.stateMachines) { count += SetOrdered(child.stateMachine); }
        return count;
    }
    public static string Apply()
    {
        Check(); var measurements = new List<object>();
        foreach (string animal in Animals)
        {
            var avatar = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab(animal)).GetComponentInChildren<Animator>().avatar;
            for (int a = 0; a < 3; a++)
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(ClipPath(animal, a));
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; importer.sourceAvatar = avatar;
                importer.materialImportMode = ModelImporterMaterialImportMode.None; importer.importCameras = importer.importLights = false; importer.importAnimation = true;
                var definitions = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations.Where(c => c.takeName == "mixamo.com").ToArray();
                if (definitions.Length != 1) throw new Exception("Ambiguous take: " + ClipPath(animal, a));
                var definition = definitions[0];
                definition.name = (a == 2 ? "Crawling" : a == 1 && animal == "Hamster" ? "Punching" : Actions[a]) + "_" + animal;
                definition.loopTime = a == 2; definition.lockRootRotation = true; definition.keepOriginalPositionY = true;
                bool originalBake = definition.lockRootPositionXZ;
                definition.lockRootPositionXZ = true;
                importer.clipAnimations = definitions; importer.SaveAndReimport();
                float before = Measure(animal, Clip(animal, a));
                float unbaked = before;
                if (before > 0.02f)
                {
                    definition.lockRootPositionXZ = false;
                    importer.clipAnimations = definitions; importer.SaveAndReimport();
                    unbaked = Measure(animal, Clip(animal, a));
                    definition.lockRootPositionXZ = unbaked >= before;
                    if (definition.lockRootPositionXZ) { importer.clipAnimations = definitions; importer.SaveAndReimport(); }
                }
                float after = Measure(animal, Clip(animal, a));
                measurements.Add(new { animal, action = Actions[a], length = Clip(animal, a).length, before, unbaked, after, originalBake, baked = definition.lockRootPositionXZ });
            }
        }
        var common = AssetDatabase.LoadAssetAtPath<AnimatorController>(Root + "Semari_Animal.controller");
        var machine = common.layers[0].stateMachine;
        if (!common.parameters.Any(p => p.name == "Crawl")) common.AddParameter("Crawl", AnimatorControllerParameterType.Bool);
        var idle = machine.states.Single(s => s.state.name == "Idle").state;
        for (int a = 0; a < 3; a++)
        {
            var state = machine.states.Where(s => s.state.name == Actions[a]).Select(s => s.state).FirstOrDefault() ?? machine.AddState(Actions[a], new Vector3(500, 50 + a * 100));
            state.motion = Clip("Dog", a); state.writeDefaultValues = true;
            if (state.transitions.Length == 0)
            {
                var exit = state.AddTransition(idle); exit.duration = 0.06f; exit.orderedInterruption = true;
                exit.hasExitTime = a != 2; exit.exitTime = 1;
                if (a == 2) exit.AddCondition(AnimatorConditionMode.IfNot, 0, "Crawl");
            }
        }
        var crawl = machine.states.Single(s => s.state.name == "Crawl").state;
        if (!machine.anyStateTransitions.Any(t => t.destinationState == crawl))
        {
            var transition = machine.AddAnyStateTransition(crawl); transition.duration = 0.06f; transition.hasExitTime = false; transition.canTransitionToSelf = false; transition.orderedInterruption = true;
            transition.AddCondition(AnimatorConditionMode.If, 0, "Crawl");
        }
        SetOrdered(machine);
        EditorUtility.SetDirty(common); AssetDatabase.SaveAssets();
        foreach (string animal in Animals)
        {
            string path = Root + "Semari_" + animal + ".overrideController";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if (controller == null) { controller = new AnimatorOverrideController(common); AssetDatabase.CreateAsset(controller, path); }
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>(); controller.GetOverrides(pairs);
            for (int i = 0; i < pairs.Count; i++)
            {
                for (int a = 0; a < 3; a++) if (pairs[i].Key == Clip("Dog", a)) pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, Clip(animal, a));
            }
            controller.ApplyOverrides(pairs); EditorUtility.SetDirty(controller);
            var root = PrefabUtility.LoadPrefabContents(Prefab(animal));
            try
            {
                var animator = root.GetComponentInChildren<Animator>(); animator.runtimeAnimatorController = controller;
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator); PrefabUtility.SaveAsPrefabAsset(root, Prefab(animal));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
        AssetDatabase.SaveAssets();
        string json = JsonConvert.SerializeObject(measurements, Formatting.Indented);
        Directory.CreateDirectory("Temp/semari-actions"); File.WriteAllText("Temp/semari-actions/import.json", json); return json;
    }
}

using System.Linq;
using UnityEditor;
using UnityEngine;

public static class InspectPlayerAnimations
{
    public static object Run()
    {
        var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>("Assets/_Game/Art_2D/Animations/Player/Controllers/PlayerAnimator.controller");
        var clips = AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx").OfType<AnimationClip>();
        return new {
            prefabs = new[] {"Assets/_Game/Prefabs/Player.prefab", "Assets/_Game/Prefabs/Players/Player_Dog.prefab", "Assets/_Game/Prefabs/Players/Player_Cat.prefab"}
                .Select(p => new {path = p, controller = AssetDatabase.GetAssetPath(AssetDatabase.LoadAssetAtPath<GameObject>(p).GetComponentInChildren<Animator>(true).runtimeAnimatorController)}).ToArray(),
            states = controller.layers[0].stateMachine.states.Select(s => new { s.state.name, motion = s.state.motion != null ? s.state.motion.name : "null" }).ToArray(),
            clips = clips.Where(c => new[] {"Armature|Idle_Loop", "Armature|Walk_Loop", "Armature|Crouch_Idle_Loop", "Armature|Sitting_Idle_Loop", "Armature|Swim_Idle_Loop"}.Contains(c.name))
                .Select(c => new { c.name, c.length, bindings = AnimationUtility.GetCurveBindings(c)
                    .Where(b => b.propertyName.StartsWith("Root") || b.propertyName.Contains("Arm ") || b.propertyName.Contains("Leg "))
                    .Select(b => new {b.propertyName, value = AnimationUtility.GetEditorCurve(c, b).Evaluate(0f)}).ToArray() }).ToArray()
        };
    }
}

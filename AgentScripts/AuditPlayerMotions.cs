using System.Linq;
using UnityEditor;
using UnityEngine;
using TMPro;
using GW_Devpirot.UI;

public static class AuditPlayerMotions
{
    public static object Run()
    {
        var view = Resources.FindObjectsOfTypeAll<RoomWaitingPanelView>().FirstOrDefault(v => v.gameObject.scene.IsValid());
        TMP_FontAsset font = null;
        if (view != null)
        {
            var serialized = new SerializedObject(view);
            var label = serialized.FindProperty("m_readyButtonText").objectReferenceValue as TMP_Text;
            if (label == null) label = serialized.FindProperty("m_roomNameText").objectReferenceValue as TMP_Text;
            if (label != null) font = label.font;
        }
        if (font == null) font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Game/Art_2D/Fonts/EF_jejudoldam SDF.asset");
        var source = AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art_2D/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx")
            .OfType<AnimationClip>().First(c => c.name == "Armature|Walk_Loop");
        var walk = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/Walk.anim");
        var binding = AnimationUtility.GetCurveBindings(walk).First(b => b.propertyName == "Left Arm Down-Up");
        var originalCurve = AnimationUtility.GetEditorCurve(source, binding);
        var editedCurve = AnimationUtility.GetEditorCurve(walk, binding);
        return new {
            messageFont = font == null ? "missing" : font.name,
            readyMessageGlyphsAvailable = font != null && font.HasCharacters("레디하세요", out uint[] missingGlyphs, true, true),
            sourceArm = originalCurve.Evaluate(0.2f), editedArm = editedCurve.Evaluate(0.2f),
            authoredMotionChanged = Mathf.Abs(originalCurve.Evaluate(0.2f) - editedCurve.Evaluate(0.2f)) > 0.001f,
            characterOverrides = new[] {"Dog", "Cat", "Monkey"}.Select(character => {
                string path = character == "Monkey" ? "Assets/_Game/Prefabs/Player.prefab" : "Assets/_Game/Prefabs/Players/Player_" + character + ".prefab";
                var controller = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentInChildren<Animator>(true).runtimeAnimatorController as AnimatorOverrideController;
                return new {character, controller = controller == null ? "missing" : AssetDatabase.GetAssetPath(controller),
                    seatedClip = controller == null ? "missing" : controller["SitIdle"].name};
            }).ToArray()
        };
    }
}

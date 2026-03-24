using UnityEngine;
using UnityEditor;
using System.Linq;

/// <summary>
/// [기능]: 발차기 애니메이션의 회전 오프셋 및 루트 모션 설정을 보정하는 에디터 윈도우입니다.
/// [작성자]: 윤승종
/// </summary>
public class AnimationRotatorEditor : EditorWindow
{
    #region 내부 필드
    private readonly string[] m_targetFiles = new string[]
    {
        "Assets/_Game/Art/Animations/Player/Models/X Bot@Kicking.fbx",
        "Assets/_Game/Art/Animations/Player/Models/X Bot@Meia Lua De Compasso.fbx"
    };

    private float m_rotationOffset = 90f;
    #endregion

    #region 초기화
    /// <summary>
    /// [기능]: 보정 도구 윈도우를 생성하여 화면에 표시합니다.
    /// </summary>
    [MenuItem("Tools/Animation/Fix Kick Rotation")]
    public static void ShowWindow()
    {
        GetWindow<AnimationRotatorEditor>("Kick Animation Fix");
    }
    #endregion

    #region 유니티 생명주기
    private void OnGUI()
    {
        GUILayout.Label("발차기 애니메이션 Rotation 보정", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        m_rotationOffset = EditorGUILayout.FloatField("Rotation Offset (도)", m_rotationOffset);
        EditorGUILayout.Space();

        if (GUILayout.Button("발차기 애니메이션 회전 보정 적용"))
        {
            FixKickAnimations();
        }

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "이 스크립트는 선택된 FBX 파일의 Animation Import Settings에서\n" +
            "rotationOffset을 지정된 값으로 설정합니다.\n\n" +
            "대상 파일:\n" +
            "- X Bot@Kicking.fbx (일반 발차기)\n" +
            "- X Bot@Meia Lua De Compasso.fbx (강력 발차기)",
            MessageType.Info);
    }
    #endregion

    #region 내부 로직
    /// <summary>
    /// [기능]: 지정된 파일들에 대해 회전 보정 및 Bake Into Pose 설정을 적용합니다.
    /// </summary>
    private void FixKickAnimations()
    {
        int fixedCount = 0;

        foreach (var filePath in m_targetFiles)
        {
            if (!System.IO.File.Exists(filePath))
            {
                Debug.LogWarning($"[AnimationRotator] 파일을 찾을 수 없음: {filePath}");
                continue;
            }

            var importer = AssetImporter.GetAtPath(filePath) as ModelImporter;
            if (importer == null)
            {
                Debug.LogError($"[AnimationRotator] ModelImporter를 가져올 수 없음: {filePath}");
                continue;
            }

            var clipAnimations = importer.clipAnimations;
            if (clipAnimations == null || clipAnimations.Length == 0)
            {
                clipAnimations = importer.defaultClipAnimations;
            }

            bool modified = false;

            for (int i = 0; i < clipAnimations.Length; i++)
            {
                var clip = clipAnimations[i];

                // rotationOffset은 Vector3가 아니라 float입니다. (Unity UI의 Root Transform Rotation Offset)
                clip.rotationOffset = clip.rotationOffset + m_rotationOffset;

                // Bake Into Pose 설정 (캐릭터가 튀어 나가는 것 방지)
                clip.lockRootRotation = true;
                clip.keepOriginalOrientation = true;
                
                clip.lockRootHeightY = true;
                clip.keepOriginalPositionY = true;

                clip.lockRootPositionXZ = true;
                clip.keepOriginalPositionXZ = true;

                clipAnimations[i] = clip;
                modified = true;
            }

            if (modified)
            {
                importer.clipAnimations = clipAnimations;
                importer.SaveAndReimport();
                Debug.Log($"[AnimationRotator] 보정 완료: {filePath}");
                fixedCount++;
            }
        }

        Debug.Log($"[AnimationRotator] 총 {fixedCount}개 파일 보정 완료");
        AssetDatabase.Refresh();
    }
    #endregion
}
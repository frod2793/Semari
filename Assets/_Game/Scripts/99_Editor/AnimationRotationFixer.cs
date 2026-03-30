#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.IO;

namespace GW_Devpirot.Editor
{
    /// <summary>
    /// [설명]: 발차기 애니메이션의 회전 오프셋 및 루트 모션 설정을 보정하는 에디터 스크립트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class AnimationRotationFixer
    {
        private const string KICK_ANIM_PATH_1 = "Assets/_Game/Art/Animations/Player/Models/X Bot@Kicking.fbx";
        private const string KICK_ANIM_PATH_2 = "Assets/_Game/Art/Animations/Player/Models/X Bot@Meia Lua De Compasso.fbx";
        private const string KICK_ANIM_PATH_3 = "Assets/_Game/Art/Animations/Player/Models/X Bot@Chapaeu De Couro.fbx";

        [MenuItem("Tools/Animation/Fix Kick Rotation/-90 Degrees")]
        public static void FixKickRotationMinus90() => ExecuteFix(-90f);

        [MenuItem("Tools/Animation/Fix Kick Rotation/90 Degrees")]
        public static void FixKickRotationPlus90() => ExecuteFix(90f);

        [MenuItem("Tools/Animation/Fix Kick Rotation/180 Degrees")]
        public static void FixKickRotation180() => ExecuteFix(180f);

        private static void ExecuteFix(float offset)
        {
            FixRotation(KICK_ANIM_PATH_1, 0f); // 일반 발차기는 0도 기본값 유지 시도
            FixRotation(KICK_ANIM_PATH_2, offset); 
            FixRotation(KICK_ANIM_PATH_3, offset);

            AssetDatabase.Refresh();
            Debug.Log($"[AnimationFixer] 발차기 애니메이션 회전 보정 완료 (Offset: {offset}). 인스펙터 프리뷰를 확인하세요.");
        }

        private static void FixRotation(string assetPath, float yRotationOffset)
        {
            ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (importer == null) return;

            // clipAnimations를 직접 가져와서 수정 (없으면 defaultClipAnimations에서 복제)
            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }

            if (clips != null && clips.Length > 0)
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    // 회전 오프셋 적용
                    clips[i].rotationOffset = yRotationOffset;

                    // Bake Into Pose 설정 (캐릭터가 튀어 나가는 것 방지)
                    clips[i].lockRootRotation = true;
                    clips[i].keepOriginalOrientation = true;
                    
                    clips[i].lockRootHeightY = true;
                    clips[i].keepOriginalPositionY = true;

                    clips[i].lockRootPositionXZ = true;
                    clips[i].keepOriginalPositionXZ = true;
                    
                    // 루프 방지 (공격 애니메이션이므로)
                    clips[i].loopTime = false;
                }
                importer.clipAnimations = clips;
            }

            importer.SaveAndReimport();
        }
    }
}
#endif

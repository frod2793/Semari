using System;
using Fusion;
using GW_Devpirot.Player;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Editor
{
    /// <summary>
    /// [기능]: 기존 플레이어 기능 프리팹에 신규 Humanoid 모델을 결합한 플레이어 변형을 생성합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class PlayerCharacterPrefabBuilder
    {
        private const string BasePlayerPath = "Assets/_Game/Prefabs/Player.prefab";
        private const string OutputFolderPath = "Assets/_Game/Prefabs/Players";
        private const string AnimatorControllerPath = "Assets/_Game/Art_2D/Animations/Player/Controllers/PlayerAnimator.controller";

        /// <summary>
        /// [기능]: 고양이와 강아지 플레이어 프리팹을 일괄 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-21
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 신규 Humanoid 캐릭터 두 종의 플레이어블 프리팹 생성을 추가했습니다.
        /// </summary>
        [MenuItem("Tools/DevPirot/Build Player Character Prefabs")]
        public static void BuildAll()
        {
            EnsureOutputFolder();
            BuildVariant(
                "Assets/Asset/Game/DesignSource/Character/Mesh/Cha_Cat.fbx",
                $"{OutputFolderPath}/Player_Cat.prefab",
                "CharacterVisual_Cat");
            BuildVariant(
                "Assets/Asset/Game/DesignSource/Character/Mesh/Cha_Dog.fbx",
                $"{OutputFolderPath}/Player_Dog.prefab",
                "CharacterVisual_Dog");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PlayerCharacterPrefabBuilder] 고양이·강아지 플레이어 프리팹 생성을 완료했습니다.");
        }

        /// <summary>
        /// [기능]: 단일 Humanoid 모델을 기존 플레이어 기능 루트와 결합합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="modelPath">결합할 FBX 모델 경로입니다.</param>
        /// <param name="outputPath">저장할 플레이어 프리팹 경로입니다.</param>
        /// <param name="visualName">생성할 비주얼 루트 이름입니다.</param>
        private static void BuildVariant(string modelPath, string outputPath, string visualName)
        {
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            RuntimeAnimatorController animatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimatorControllerPath);
            if (modelAsset == null)
            {
                throw new InvalidOperationException($"캐릭터 모델을 찾을 수 없습니다: {modelPath}");
            }

            if (animatorController == null)
            {
                throw new InvalidOperationException($"플레이어 Animator Controller를 찾을 수 없습니다: {AnimatorControllerPath}");
            }

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(BasePlayerPath);
            try
            {
                RemoveExistingVisual(prefabRoot);

                GameObject visualRoot = UnityEngine.Object.Instantiate(modelAsset);
                visualRoot.name = visualName;
                visualRoot.transform.SetParent(prefabRoot.transform, false);
                visualRoot.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                visualRoot.transform.localScale = Vector3.one;

                Animator animator = visualRoot.GetComponentInChildren<Animator>(true);
                if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
                {
                    throw new InvalidOperationException($"Humanoid Animator를 찾을 수 없습니다: {modelPath}");
                }

                animator.runtimeAnimatorController = animatorController;
                Transform headBone = RequireHumanBone(animator, HumanBodyBones.Head, modelPath);
                Transform rightHandBone = RequireHumanBone(animator, HumanBodyBones.RightHand, modelPath);
                Transform cameraRoot = CreateCameraRoot(prefabRoot.transform);
                Transform holdPoint = CreateHoldPoint(rightHandBone);

                NetworkCharacterBridge bridge = prefabRoot.GetComponent<NetworkCharacterBridge>();
                PlayerInteractionController interaction = prefabRoot.GetComponentInChildren<PlayerInteractionController>(true);
                PlayerEquipment equipment = prefabRoot.GetComponentInChildren<PlayerEquipment>(true);
                if (bridge == null || interaction == null || equipment == null)
                {
                    throw new InvalidOperationException($"기존 플레이어 필수 컴포넌트가 없습니다: {BasePlayerPath}");
                }

                SetTransformReference(bridge, "m_headBone", headBone);
                SetTransformReference(bridge, "m_cameraRoot", cameraRoot);
                SetTransformReference(interaction, "m_holdPoint", holdPoint);
                SetTransformReference(equipment, "m_handTransform", holdPoint);

                prefabRoot.name = System.IO.Path.GetFileNameWithoutExtension(outputPath);
                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(prefabRoot, outputPath);
                if (savedPrefab == null)
                {
                    throw new InvalidOperationException($"플레이어 프리팹 저장에 실패했습니다: {outputPath}");
                }

                AssetDatabase.SetLabels(savedPrefab, new[] { "FusionPrefab" });
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        /// <summary>
        /// [기능]: 기존 플레이어의 Animator 비주얼 루트를 제거합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="prefabRoot">편집 중인 플레이어 프리팹 루트입니다.</param>
        private static void RemoveExistingVisual(GameObject prefabRoot)
        {
            Animator existingAnimator = prefabRoot.GetComponentInChildren<Animator>(true);
            if (existingAnimator == null)
            {
                throw new InvalidOperationException($"기존 플레이어 Animator를 찾을 수 없습니다: {BasePlayerPath}");
            }

            UnityEngine.Object.DestroyImmediate(existingAnimator.gameObject);
        }

        /// <summary>
        /// [기능]: 플레이어 루트 바로 아래에 안정적인 카메라 기준점을 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="playerRoot">플레이어 루트 Transform입니다.</param>
        /// <returns>생성된 카메라 기준점입니다.</returns>
        private static Transform CreateCameraRoot(Transform playerRoot)
        {
            GameObject cameraRootObject = new GameObject("StableCameraRoot");
            Transform cameraRoot = cameraRootObject.transform;
            cameraRoot.SetParent(playerRoot, false);
            cameraRoot.localPosition = new Vector3(0.0f, 1.2f, 0.07f);
            return cameraRoot;
        }

        /// <summary>
        /// [기능]: 오른손 본 아래에 장비와 상호작용이 공유하는 기준점을 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="rightHandBone">Humanoid 오른손 본입니다.</param>
        /// <returns>생성된 손 기준점입니다.</returns>
        private static Transform CreateHoldPoint(Transform rightHandBone)
        {
            GameObject holdPointObject = new GameObject("HoldPoint");
            Transform holdPoint = holdPointObject.transform;
            holdPoint.SetParent(rightHandBone, false);
            holdPoint.localPosition = Vector3.zero;
            holdPoint.localRotation = Quaternion.identity;
            return holdPoint;
        }

        /// <summary>
        /// [기능]: 지정한 Humanoid 본을 반환하고 누락 시 생성을 중단합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="animator">Humanoid Animator입니다.</param>
        /// <param name="bone">찾을 Humanoid 본입니다.</param>
        /// <param name="modelPath">오류 메시지에 사용할 모델 경로입니다.</param>
        /// <returns>찾은 본 Transform입니다.</returns>
        private static Transform RequireHumanBone(Animator animator, HumanBodyBones bone, string modelPath)
        {
            Transform boneTransform = animator.GetBoneTransform(bone);
            if (boneTransform == null)
            {
                throw new InvalidOperationException($"{bone} 본을 찾을 수 없습니다: {modelPath}");
            }

            return boneTransform;
        }

        /// <summary>
        /// [기능]: 비공개 Transform 직렬화 필드에 프리팹 내부 참조를 할당합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="target">참조를 보유한 컴포넌트입니다.</param>
        /// <param name="propertyName">직렬화 필드 이름입니다.</param>
        /// <param name="value">할당할 Transform입니다.</param>
        private static void SetTransformReference(UnityEngine.Object target, string propertyName, Transform value)
        {
            SerializedObject serializedObject = new SerializedObject(target);
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException($"직렬화 필드를 찾을 수 없습니다: {target.GetType().Name}.{propertyName}");
            }

            property.objectReferenceValue = value;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// [기능]: 플레이어 변형 출력 폴더가 없으면 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void EnsureOutputFolder()
        {
            if (!AssetDatabase.IsValidFolder(OutputFolderPath))
            {
                AssetDatabase.CreateFolder("Assets/_Game/Prefabs", "Players");
            }
        }
    }
}

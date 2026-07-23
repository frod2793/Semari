#if UNITY_EDITOR
using System.Collections.Generic;
using GW_Devpirot.Items;
using GW_Devpirot.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GW_Devpirot.Editor.Items
{
    /// <summary>
    /// [기능]: 씬 내 정적 ItemPickup과 시작 로드아웃을 추출하여 이모지 스테이지 용량 규칙을 검증하는 에디터 헬퍼입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class EmojiStageCapacityValidator
    {
        public const string DefaultStartingLoadoutAssetPath = "Assets/_Game/Data/Items/EmojiStartingLoadout.asset";

        /// <summary>
        /// [기능]: 씬 내의 모든 정적 ItemPickup의 ItemData 및 Amount를 추출하여 이모지 용량을 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="scene">검증 대상 씬</param>
        /// <param name="startingLoadout">시작 로드아웃 (null인 경우 기본 에셋 경로에서 로드)</param>
        /// <returns>검증 결과 DTO</returns>
        public static StageCapacityValidationResult ValidateScene(Scene scene, EmojiStartingLoadoutData startingLoadout = null)
        {
            if (startingLoadout == null)
            {
                startingLoadout = AssetDatabase.LoadAssetAtPath<EmojiStartingLoadoutData>(DefaultStartingLoadoutAssetPath);
            }

            Dictionary<int, (int starting, int staticWorld)> dict = new Dictionary<int, (int, int)>();

            if (startingLoadout != null && startingLoadout.ValidateLoadout(out _))
            {
                if (startingLoadout.Card1 != null) dict[startingLoadout.Card1.ID] = (startingLoadout.Card1Count, 0);
                if (startingLoadout.Card2 != null) dict[startingLoadout.Card2.ID] = (startingLoadout.Card2Count, 0);
                if (startingLoadout.Card3 != null) dict[startingLoadout.Card3.ID] = (startingLoadout.Card3Count, 0);
            }

            if (scene.IsValid() && scene.isLoaded)
            {
                GameObject[] roots = scene.GetRootGameObjects();
                for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
                {
                    ItemPickup[] pickups = roots[rootIndex].GetComponentsInChildren<ItemPickup>(true);
                    for (int pickupIndex = 0; pickupIndex < pickups.Length; pickupIndex++)
                    {
                        ItemPickup pickup = pickups[pickupIndex];
                        if (pickup == null)
                        {
                            continue;
                        }

                        SerializedObject serializedPickup = new SerializedObject(pickup);
                        ItemData itemData = serializedPickup.FindProperty("m_itemData").objectReferenceValue as ItemData;
                        int amount = serializedPickup.FindProperty("m_amount").intValue;

                        if (itemData is EmojiCardData emojiCard)
                        {
                            int id = emojiCard.ID;
                            int currentStarting = dict.TryGetValue(id, out var pair) ? pair.starting : 0;
                            int currentStatic = dict.TryGetValue(id, out pair) ? pair.staticWorld : 0;
                            dict[id] = (currentStarting, currentStatic + amount);
                        }
                    }
                }
            }

            List<EmojiStageCapacityEntry> entries = new List<EmojiStageCapacityEntry>(dict.Count);
            foreach (var kvp in dict)
            {
                entries.Add(new EmojiStageCapacityEntry(kvp.Key, kvp.Value.starting, kvp.Value.staticWorld));
            }

            bool isValid = EmojiStageCapacityRules.Validate(entries, out string error);
            List<string> errors = new List<string>();
            if (!isValid)
            {
                errors.Add(error);
            }

            return new StageCapacityValidationResult(isValid, errors);
        }

        /// <summary>
        /// [기능]: 지정된 씬 경로의 씬을 로드하고 이모지 스테이지 용량을 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="scenePath">검증할 씬 에셋 경로</param>
        /// <param name="startingLoadout">시작 로드아웃 (null인 경우 기본 에셋 경로에서 로드)</param>
        /// <returns>검증 결과 DTO</returns>
        public static StageCapacityValidationResult ValidateScenePath(string scenePath, EmojiStartingLoadoutData startingLoadout = null)
        {
            Scene previousActiveScene = SceneManager.GetActiveScene();
            Scene targetScene = SceneManager.GetSceneByPath(scenePath);
            bool openedScene = !targetScene.IsValid() || !targetScene.isLoaded;

            try
            {
                if (openedScene)
                {
                    targetScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                }

                return ValidateScene(targetScene, startingLoadout);
            }
            finally
            {
                if (openedScene && targetScene.IsValid() && targetScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(targetScene, true);
                }

                if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                }
            }
        }
    }
}
#endif

using GW_Devpirot.Editor.Items;
using GW_Devpirot.Items;
using GW_Devpirot.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using NUnit.Framework;
using UnityEngine.SceneManagement;
using System.Linq;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: GameScene.unity 정적 배치가 이모지 스테이지 용량 규칙을 준수하는지 에디터 검증 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class EmojiStageCapacityValidatorTests
    {
        private const string GameScenePath = "Assets/_Game/Scenes/GameScene.unity";

        /// <summary>
        /// [기능]: 기본 GameScene.unity의 정적 ItemPickup 배치가 이모지 스테이지 용량 규칙을 준수하는지 검증합니다.
        /// </summary>
        [Test]
        public void GameScene_StaticItemPickups_ComplyWithEmojiStageCapacityRules()
        {
            StageCapacityValidationResult result = EmojiStageCapacityValidator.ValidateScenePath(GameScenePath);

            Assert.IsTrue(
                result.IsValid,
                $"GameScene 이모지 용량 검증 실패: {string.Join("; ", result.Errors)}");
        }

        [Test]
        public void GameScene_StartingAndStaticEmojiUnion_ContainsExactlyEightKinds()
        {
            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var startingLoadout = AssetDatabase.LoadAssetAtPath<EmojiStartingLoadoutData>(
                    "Assets/_Game/Data/Items/EmojiStartingLoadout.asset");
                Assert.IsNotNull(startingLoadout, "EmojiStartingLoadout.asset을 로드할 수 없습니다.");

                StageCapacityValidationResult result = EmojiStageCapacityValidator.ValidateScenePath(
                    GameScenePath,
                    startingLoadout);

                Assert.IsTrue(
                    result.IsValid,
                    $"GameScene 이모지 용량 검증 실패: {string.Join("; ", result.Errors)}");

                Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
                var ids = scene
                    .GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<ItemPickup>(true))
                    .Select(pickup =>
                    {
                        var serializedPickup = new SerializedObject(pickup);
                        return serializedPickup.FindProperty("m_itemData").objectReferenceValue;
                    })
                    .OfType<EmojiCardData>()
                    .Select(item => item.ID)
                    .ToList();

                ids.Add(startingLoadout.Card1.ID);
                ids.Add(startingLoadout.Card2.ID);
                ids.Add(startingLoadout.Card3.ID);

                CollectionAssert.AreEquivalent(new[] { 201, 202, 207, 208, 209, 210, 211, 214 }, ids.Distinct().OrderBy(value => value));
            }
            finally
            {
                if (setup != null && setup.Length > 0)
                {
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
                }
            }
        }
    }
}

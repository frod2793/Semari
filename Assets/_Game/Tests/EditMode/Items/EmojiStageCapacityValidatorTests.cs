using GW_Devpirot.Editor.Items;
using GW_Devpirot.Items;
using GW_Devpirot.Player;
using NUnit.Framework;
using UnityEditor;

namespace GW_Devpirot.Tests
{
    public sealed class EmojiStageCapacityValidatorTests
    {
        private const string GameScenePath = "Assets/_Game/Scenes/GameScene.unity";

        [Test]
        public void GameScene_StaticItemPickups_ComplyWithEmojiStageCapacityRules()
        {
            StageCapacityValidationResult result = EmojiStageCapacityValidator.ValidateScenePath(GameScenePath);

            Assert.IsTrue(
                result.IsValid,
                $"GameScene emoji capacity validation failed: {string.Join("; ", result.Errors)}");
        }

        [Test]
        public void StartingLoadout_ProvidesTheThreeDemoCommunicationCards()
        {
            var startingLoadout = AssetDatabase.LoadAssetAtPath<EmojiStartingLoadoutData>(
                "Assets/_Game/Data/Items/EmojiStartingLoadout.asset");
            Assert.IsNotNull(startingLoadout);

            CollectionAssert.AreEquivalent(
                new[] { 217, 214, 202 },
                new[] { startingLoadout.Card1.ID, startingLoadout.Card2.ID, startingLoadout.Card3.ID });
            Assert.That(startingLoadout.Card1Count, Is.EqualTo(5));
            Assert.That(startingLoadout.Card2Count, Is.EqualTo(5));
            Assert.That(startingLoadout.Card3Count, Is.EqualTo(5));
        }
    }
}

using GW_Devpirot.Editor.Items;
using GW_Devpirot.Player;
using NUnit.Framework;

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
    }
}

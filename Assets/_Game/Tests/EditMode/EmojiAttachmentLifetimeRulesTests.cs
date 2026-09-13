using GW_Devpirot.Player;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 이모지 표면 부착 수명의 경계값을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class EmojiAttachmentLifetimeRulesTests
    {
        /// <summary>
        /// [기능]: 현재 횟수와 최대 횟수로 다음 부착 및 폭발 여부가 결정되는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="currentCount">현재 누적 부착 횟수</param>
        /// <param name="configuredMaximum">설정된 최대 부착 횟수</param>
        /// <param name="expectedNextCount">기대하는 다음 누적 횟수</param>
        /// <param name="expectedExplosion">기대하는 폭발 여부</param>
        [TestCase(0, 3, 1, false)]
        [TestCase(1, 3, 2, false)]
        [TestCase(2, 3, 3, false)]
        [TestCase(3, 3, 4, true)]
        [TestCase(-1, 3, 1, false)]
        [TestCase(0, 0, 1, false)]
        [TestCase(1, 0, 2, true)]
        [TestCase(0, -5, 1, false)]
        [TestCase(1, -5, 2, true)]
        public void ResolveNextAttachment_ReturnsClampedCountAndExplosionDecision(
            int currentCount,
            int configuredMaximum,
            int expectedNextCount,
            bool expectedExplosion)
        {
            EmojiAttachmentLifetimeResult result =
                EmojiAttachmentLifetimeRules.ResolveNextAttachment(currentCount, configuredMaximum);

            Assert.AreEqual(expectedNextCount, result.NextAttachmentCount);
            Assert.AreEqual(expectedExplosion, result.ShouldExplode);
        }
    }
}

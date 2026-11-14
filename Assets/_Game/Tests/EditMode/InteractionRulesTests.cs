using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>[기능]: 겹치는 E 동작과 actor별 연타 억제를 검증한다. [작성자]: 윤승종</summary>
    public sealed class InteractionRulesTests
    {
        /// <summary>[기능]: 모든 후보 조합에서 고정 우선순위의 단일 동작을 선택한다. [작성자]: 윤승종</summary>
        [Test]
        public void AllCandidateCombinations_SelectExactlyOnePriority()
        {
            for (int bits = 0; bits < 32; bits++)
            {
                bool dismount = (bits & 1) != 0, pick = (bits & 2) != 0, open = (bits & 4) != 0, drop = (bits & 8) != 0, sign = (bits & 16) != 0;
                var expected = open ? LevelInteraction.OpenDoor : dismount ? LevelInteraction.Dismount : pick ? LevelInteraction.PickUpKey : drop ? LevelInteraction.DropKey : sign ? LevelInteraction.SetSign : LevelInteraction.None;
                Assert.AreEqual(expected, InteractionRules.Choose(dismount, pick, open, drop, sign), "bits=" + bits);
            }
        }
        /// <summary>[기능]: 같은 프레임과 200ms 이내 연타를 거절하며 다른 actor의 입력은 독립적이다. [작성자]: 윤승종</summary>
        [Test]
        public void Debounce_RejectsDuplicateAndRapidPressButNotOtherActor()
        {
            var first = new InteractionCooldown(); var second = new InteractionCooldown();
            Assert.IsFalse(first.TryConsume(double.NaN)); Assert.IsFalse(first.TryConsume(double.PositiveInfinity));
            Assert.IsTrue(first.TryConsume(0)); Assert.IsFalse(first.TryConsume(0));
            Assert.IsFalse(first.TryConsume(0.199)); Assert.IsTrue(second.TryConsume(0.1));
            Assert.IsTrue(first.TryConsume(0.2)); Assert.IsFalse(first.TryConsume(0.3));
        }
    }
}

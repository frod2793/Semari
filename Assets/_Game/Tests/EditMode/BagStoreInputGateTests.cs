using GW_Devpirot.Player;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 가방 보관 B 입력의 release latch 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class BagStoreInputGateTests
    {
        /// <summary>
        /// [기능]: 성공 뒤 B를 release한 후에만 다음 press를 허용하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void SuccessfulStore_RequiresRelease_ThenAllowsSecondPress()
        {
            BagStoreInputDecision held = BagStoreInputGate.Evaluate(true, true, false);
            Assert.IsTrue(held.BlockInput);
            Assert.IsTrue(held.ReleaseRequired);

            BagStoreInputDecision released = BagStoreInputGate.Evaluate(held.ReleaseRequired, false, false);
            Assert.IsTrue(released.BlockInput);
            Assert.IsFalse(released.ReleaseRequired);

            BagStoreInputDecision secondPress = BagStoreInputGate.Evaluate(released.ReleaseRequired, true, true);
            Assert.IsFalse(secondPress.BlockInput);
            Assert.IsTrue(secondPress.AllowStore);
        }

        /// <summary>
        /// [기능]: 누르고 있기만 한 입력은 신규 가방 보관을 허용하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void HeldInputWithoutPressEdge_DoesNotAllowStore()
        {
            BagStoreInputDecision decision = BagStoreInputGate.Evaluate(false, true, false);

            Assert.IsFalse(decision.BlockInput);
            Assert.IsFalse(decision.AllowStore);
        }
    }
}

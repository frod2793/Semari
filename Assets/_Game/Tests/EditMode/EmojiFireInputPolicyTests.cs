using NUnit.Framework;
using GW_Devpirot.Player.Logic;

namespace GW_Devpirot.Tests.EditMode
{
    [TestFixture]
    public class EmojiFireInputPolicyTests
    {
        [TestCase(3, false, false, 0, 6, 2, true)]
        [TestCase(0, true, false, 4, 6, 4, true)]
        [TestCase(3, true, false, 0, 6, 2, true)]
        [TestCase(7, false, false, 1, 6, 1, false)]
        [TestCase(2, false, true, 0, 6, 0, false)]
        public void Evaluate_ResolvesSingleFire(
            int requested, bool throwPressed, bool blocked, int current,
            int count, int expectedIndex, bool shouldFire)
        {
            EmojiFireInputDecision result = EmojiFireInputPolicy.Evaluate(
                requested, throwPressed, blocked, current, count);
            Assert.That(result.SlotIndex, Is.EqualTo(expectedIndex));
            Assert.That(result.ShouldFire, Is.EqualTo(shouldFire));
        }
    }
}

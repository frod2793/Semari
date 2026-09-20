using GW_Devpirot.Player.Logic;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    public sealed class HotbarCooldownPolicyTests
    {
        [TestCase(2, 2, 0.25f, 0.5f, 0.5f)]
        [TestCase(1, 2, 0.25f, 0.5f, 0f)]
        [TestCase(2, 2, 0f, 0.5f, 0f)]
        [TestCase(2, 2, 1f, 0.5f, 1f)]
        [TestCase(-1, 2, 0.25f, 0.5f, 0f)]
        public void ResolveRatio_ReturnsOnlyActiveSlotRemainingRatio(
            int slotIndex,
            int activeSlotIndex,
            float remainingSeconds,
            float durationSeconds,
            float expected)
        {
            float actual = HotbarCooldownPolicy.ResolveRatio(
                slotIndex,
                activeSlotIndex,
                remainingSeconds,
                durationSeconds);

            Assert.That(actual, Is.EqualTo(expected).Within(0.0001f));
        }
    }
}

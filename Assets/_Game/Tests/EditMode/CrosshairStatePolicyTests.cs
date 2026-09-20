using NUnit.Framework;
using GW_Devpirot.Player.Logic;

namespace GW_Devpirot.Tests.EditMode
{
    [TestFixture]
    public class CrosshairStatePolicyTests
    {
        [TestCase(false, false, false, false, false, CrosshairState.Default)]
        [TestCase(true, true, false, false, false, CrosshairState.Interactable)]
        [TestCase(true, false, true, false, false, CrosshairState.Grabbable)]
        [TestCase(true, false, false, true, false, CrosshairState.BagStorable)]
        [TestCase(true, true, true, true, true, CrosshairState.Blocked)]
        public void Resolve_ReturnsExpectedState(
            bool hasTarget, bool canInteract, bool canGrab, bool canBagStore,
            bool blocked, CrosshairState expected)
        {
            Assert.That(CrosshairStatePolicy.Resolve(
                hasTarget, canInteract, canGrab, canBagStore, blocked), Is.EqualTo(expected));
        }
    }
}

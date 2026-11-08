using NUnit.Framework;
using Semari.Adapters.Network.Photon;

namespace Semari.Tests.EditMode.P2P
{
    public sealed class PhotonRoomPolicyTests
    {
        [Test]
        public void HostClaimAndPhaseCas_RequireServerConfirmationAndExpireAtFiveSeconds()
        {
            var policy = new PhotonRoomPolicy(7);
            Assert.IsTrue(policy.BeginHostClaim(123, 0));
            Assert.IsFalse(policy.IsHostConfirmed);
            Assert.AreEqual("hs", policy.PendingKey);
            Assert.AreEqual(0, policy.ExpectedValue);
            Assert.AreEqual(7, policy.DesiredValue);
            Assert.IsFalse(policy.IsExpired(4.99));
            Assert.IsTrue(policy.Observe(123, 7, 0, true, 1));
            Assert.IsTrue(policy.IsHostConfirmed);
            Assert.IsTrue(policy.BeginPhase(0, 1, 2));
            Assert.IsFalse(policy.BeginPhase(0, 1, 2));
            Assert.IsTrue(policy.Observe(123, 7, 1, true, 3));
            Assert.IsTrue(policy.BeginPhase(1, 2, 4));
            Assert.IsTrue(policy.Observe(123, 7, 2, true, 5));
            Assert.IsTrue(policy.BeginPhase(2, 0, 6));
            Assert.IsTrue(policy.IsExpired(11));
            Assert.IsFalse(policy.Observe(123, 7, 0, true, 11));
        }

        [Test]
        public void HostIdentityAndEpoch_CannotMigrateAfterObservation()
        {
            var policy = new PhotonRoomPolicy(8);
            Assert.IsTrue(policy.Observe(0xffffffff, 7, 0, true, 0));
            Assert.IsFalse(policy.Observe(0xffffffff, 8, 0, true, 1));
            Assert.IsFalse(policy.Observe(2, 7, 0, true, 1));
            Assert.IsFalse(new PhotonRoomPolicy(8).Observe(1, 7, 0, false, 0));
        }

        [TestCase(false, false, true, PhotonLossAction.EndSession)]
        [TestCase(false, false, false, PhotonLossAction.RemovePeer)]
        [TestCase(true, true, true, PhotonLossAction.Detach)]
        [TestCase(true, true, false, PhotonLossAction.Detach)]
        [TestCase(true, false, true, PhotonLossAction.EndSession)]
        [TestCase(true, false, false, PhotonLossAction.RemovePeer)]
        public void PhotonLoss_TableSeparatesCommittedP2PFromRoomMembership(bool committed, bool healthy, bool host, PhotonLossAction expected)
        {
            Assert.AreEqual(expected, PhotonRoomPolicy.DecideLoss(committed, healthy, host));
        }
        [Test]
        public void FailedStartingRecovery_UsesSeparateOneToZeroCasAndDetachedHostStaysBound()
        {
            var host = new PhotonRoomPolicy(1);
            host.Observe(7, 1, 0, true, 0);
            host.BeginPhase(0, 1, 0);
            host.Observe(7, 1, 1, true, 1);
            Assert.IsFalse(host.BeginPhase(1, 0, 1));
            Assert.IsTrue(host.BeginFailedStartRecovery(1));
            Assert.AreEqual(1, host.ExpectedValue);
            Assert.AreEqual(0, host.DesiredValue);
            Assert.IsTrue(host.Observe(7, 1, 0, true, 2));
            var client = new PhotonRoomPolicy(2);
            Assert.IsFalse(client.Observe(7, 1, 2, false, 0, allowDetachedHost: true));
            Assert.IsTrue(client.Observe(7, 1, 2, true, 0));
            Assert.IsTrue(client.Observe(7, 1, 2, false, 1, allowDetachedHost: true));
            Assert.IsFalse(client.Observe(7, 3, 2, false, 1, allowDetachedHost: true));
        }
    }
}

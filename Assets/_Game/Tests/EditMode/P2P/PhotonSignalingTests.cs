using System.Collections.Generic;
using NUnit.Framework;
using Semari.Adapters.Network.Photon;
using Semari.Adapters.P2P.Wire;

namespace Semari.Tests.EditMode.P2P
{
    public sealed class PhotonSignalingTests
    {
        [Test]
        public void Send_AllowsOnlyPairedMemberAndSignalCodes_OfferTokenIsNonzero()
        {
            int sent = 0;
            using var signaling = new PhotonSignaling(1, 1, 7, actor => actor == 2,
                (code, target, payload) => { sent++; Assert.AreEqual(101, code); Assert.AreEqual(2, target); return true; });
            ulong token = PhotonSignaling.CreateOfferToken();
            Assert.AreNotEqual(0ul, token);
            Assert.IsTrue(signaling.Send(2, SignalEventCode.Offer, 1, "v=0", token: token));
            Assert.IsFalse(signaling.Send(3, SignalEventCode.Offer, 1, "v=0", token: token));
            Assert.IsFalse(signaling.Send(2, (SignalEventCode)12, 1, "lobby"));
            Assert.AreEqual(1, sent);
        }

        [Test]
        public void Receive_RejectsSenderEpochDuplicateAndStaleAttempt_DrainsCandidatesAfterOffer()
        {
            using var signaling = new PhotonSignaling(2, 1, 7, actor => actor == 1, (code, target, payload) => true);
            var received = new List<SignalEventCode>();
            signaling.Received += (actor, message) => received.Add(message.EventCode);
            var candidate = SignalMessage.CreateCandidate(7, 1, 2, "0", "candidate:test");
            SignalCodec.TryEncode(in candidate, out byte[] bytes);
            Assert.IsFalse(signaling.Receive(3, 103, bytes));
            Assert.IsTrue(signaling.Receive(1, 103, bytes));
            Assert.IsFalse(signaling.Receive(1, 103, bytes));
            Assert.AreEqual(0, received.Count);
            var offer = SignalMessage.CreateOffer(7, 1, 1, 123, "v=0");
            SignalCodec.TryEncode(in offer, out bytes);
            Assert.IsTrue(signaling.Receive(1, 101, bytes));
            CollectionAssert.AreEqual(new[] { SignalEventCode.Offer }, received);
            signaling.MarkRemoteDescriptionSet(1);
            CollectionAssert.AreEqual(new[] { SignalEventCode.Offer, SignalEventCode.Candidate }, received);
            var next = SignalMessage.CreateOffer(7, 2, 1, 456, "v=0");
            SignalCodec.TryEncode(in next, out bytes);
            Assert.IsTrue(signaling.Receive(1, 101, bytes));
            SignalCodec.TryEncode(in candidate, out bytes);
            Assert.IsFalse(signaling.Receive(1, 103, bytes));
            var otherEpoch = SignalMessage.CreateOffer(8, 3, 1, 123, "v=0");
            SignalCodec.TryEncode(in otherEpoch, out bytes);
            Assert.IsFalse(signaling.Receive(1, 101, bytes));
        }

        [Test]
        public void CandidateBuffer_ThirtyThirdFailsAndDisposeStopsDelivery()
        {
            var signaling = new PhotonSignaling(2, 1, 7, actor => actor == 1, (code, target, payload) => true);
            int failures = 0;
            signaling.Overflowed += _ => failures++;
            for (ushort i = 0; i < 33; i++)
            {
                var candidate = SignalMessage.CreateCandidate(7, 1, i, "0", "candidate:test");
                SignalCodec.TryEncode(in candidate, out byte[] bytes);
                Assert.AreEqual(i < 32, signaling.Receive(1, 103, bytes));
            }
            Assert.AreEqual(1, failures);
            signaling.Dispose();
            var offer = SignalMessage.CreateOffer(7, 2, 1, 123, "v=0");
            SignalCodec.TryEncode(in offer, out byte[] final);
            Assert.IsFalse(signaling.Receive(1, 101, final));
        }
        [Test]
        public void LeavingPeer_ReleasesBoundedSlotForNewActor()
        {
            using var signaling = new PhotonSignaling(1, 1, 7, actor => actor >= 2 && actor <= 4, (code, actor, bytes) => true);
            Assert.IsTrue(signaling.Send(2, SignalEventCode.Offer, 1, "v=0", token: 9));
            Assert.IsTrue(signaling.Send(3, SignalEventCode.Offer, 1, "v=0", token: 10));
            signaling.RemovePeer(2);
            Assert.IsTrue(signaling.Send(4, SignalEventCode.Offer, 1, "v=0", token: 11));
        }
    }
}

using NUnit.Framework;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;
namespace Semari.Tests.EditMode.P2P
{
    public sealed class EmojiWireCodecTests
    {
        [Test]
        public void ValidRequestsHaveNoPerRoundQuota()
        {
            for (uint sequence = 1; sequence <= 100; sequence++)
            {
                byte[] packet = EmojiWireCodec.EncodeRequest(7, 1, sequence, EmojiKind.ThumbsUp);
                Assert.IsTrue(EmojiWireCodec.TryReadRequest(packet, out uint read, out EmojiKind kind));
                Assert.AreEqual(sequence, read);
                Assert.AreEqual(EmojiKind.ThumbsUp, kind);
            }
        }
        [Test]
        public void InvalidKindAndLengthAreRejected()
        {
            byte[] packet = EmojiWireCodec.EncodeRequest(7, 1, 1, (EmojiKind)4);
            Assert.IsFalse(EmojiWireCodec.TryReadRequest(packet, out _, out _));
            Assert.IsFalse(EmojiWireCodec.TryReadRequest(new byte[14], out _, out _));
        }
    }
}

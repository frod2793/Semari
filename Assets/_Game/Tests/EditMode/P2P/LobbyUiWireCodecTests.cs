using NUnit.Framework;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode.P2P
{
    public sealed class LobbyUiWireCodecTests
    {
        [Test]
        public void LoadingStatus_RejectsBadShapeFlagsAndGeneration()
        {
            byte[] packet = LobbyUiWireCodec.EncodeLoadingStatus(7, 4, 1, 3, false);
            Assert.AreEqual(16, packet.Length);
            Assert.IsTrue(LobbyUiWireCodec.TryReadLoadingStatus(packet, out ushort generation, out ushort stage, out byte mask, out bool failed));
            Assert.AreEqual(4, generation);
            Assert.AreEqual(1, stage);
            Assert.AreEqual(3, mask);
            Assert.IsFalse(failed);
            packet[14] = 8;
            Assert.IsFalse(LobbyUiWireCodec.TryReadLoadingStatus(packet, out _, out _, out _, out _));
            packet[14] = 0;
            packet[15] = 2;
            Assert.IsFalse(LobbyUiWireCodec.TryReadLoadingStatus(packet, out _, out _, out _, out _));
            packet[15] = 0;
            packet[10]++;
            Assert.IsFalse(LobbyUiWireCodec.TryReadLoadingStatus(packet, out _, out _, out _, out _));
        }

        [Test]
        public void Snapshot_RoundTripsUiFields_AndRejectsPadding()
        {
            var roster = new LobbyRoster();
            roster.Reset(10);
            roster.SyncPlayers(new[] { 10, 20, 30 }, 3);
            roster.EnsureUiDefaults(7);
            Assert.IsTrue(roster.TryRequestSwap(10, 20, roster.Snapshot.Revision, 1));
            byte[] packet = LobbyUiWireCodec.EncodeSnapshot(7, roster.Snapshot);
            Assert.AreEqual(262, packet.Length);
            Assert.IsTrue(LobbyUiWireCodec.TryReadSnapshot(packet, out LobbySnapshot decoded));
            Assert.AreEqual(roster.Snapshot, decoded);
            int padding = 40 + packet[39];
            packet[padding] = 1;
            Assert.IsFalse(LobbyUiWireCodec.TryReadSnapshot(packet, out _));
        }

        [Test]
        public void Nickname_RejectsInvalidUtf8AndPadding()
        {
            byte[] packet = LobbyUiWireCodec.EncodeNickname(7, 1, "이름");
            Assert.AreEqual(79, packet.Length);
            Assert.IsTrue(LobbyUiWireCodec.TryReadNickname(packet, out uint command, out string name));
            Assert.AreEqual(1, command);
            Assert.AreEqual("이름", name);
            packet[15] = 0xff;
            Assert.IsFalse(LobbyUiWireCodec.TryReadNickname(packet, out _, out _));
        }
    }
}

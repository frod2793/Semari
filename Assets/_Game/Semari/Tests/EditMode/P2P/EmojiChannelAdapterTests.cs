using NUnit.Framework;
using Semari.Adapters.Level;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;
namespace Semari.Tests.EditMode.P2P
{
    public sealed class EmojiChannelAdapterTests
    {
        [Test]
        public void DisposedAdapterDoesNotSendRequests()
        {
            var channel = new N5bChannel();
            var level = new FakeLevelStatePort { Current = new LevelSnapshot(LevelPhase.Playing, false, 0, 0, 0, AbortReason.None) };
            var adapter = new EmojiChannelAdapter(channel, new N5bLobby(), new N5bFlow(), level);
            adapter.Dispose();
            adapter.RequestEmoji(EmojiKind.Question);
            Assert.IsNull(channel.LastPacket);
        }

        [Test]
        public void DuplicateAndOlderRequestsAreRejectedAndNewGenerationResets()
        {
            var channel = new N5bChannel();
            var flow = new FakeLevelFlowPort { CurrentLevelLoad = new LevelLoadContext(7, 0) };
            var level = new FakeLevelStatePort { Current = new LevelSnapshot(LevelPhase.Playing, false, 0, 0, 0, AbortReason.None) };
            using (var adapter = new EmojiChannelAdapter(channel, new N5bLobby(), flow, level))
            {
                channel.Deliver(2, EmojiWireCodec.EncodeRequest(7, 7, 10, EmojiKind.Question));
                byte[] last = channel.LastPacket;
                channel.Deliver(2, EmojiWireCodec.EncodeRequest(7, 7, 10, EmojiKind.Question));
                Assert.AreSame(last, channel.LastPacket);
                channel.Deliver(2, EmojiWireCodec.EncodeRequest(7, 7, 9, EmojiKind.Question));
                Assert.AreSame(last, channel.LastPacket);
                flow.CurrentLevelLoad = new LevelLoadContext(8, 0);
                channel.Deliver(2, EmojiWireCodec.EncodeRequest(7, 8, 1, EmojiKind.Question));
                Assert.AreNotSame(last, channel.LastPacket);
                Assert.IsTrue(EmojiWireCodec.TryReadEvent(channel.LastPacket, out EmojiEvent value));
                Assert.AreEqual(1, value.Sequence);
            }
        }

        [Test]
        public void HostAcceptsDistinctRequestsAndDropsDuplicates()
        {
            var channel = new N5bChannel();
            var lobby = new N5bLobby();
            var flow = new N5bFlow();
            var level = new FakeLevelStatePort { Current = new LevelSnapshot(LevelPhase.Playing, false, 0, 0, 0, AbortReason.None) };
            using (var adapter = new EmojiChannelAdapter(channel, lobby, flow, level))
            {
                int received = 0;
                adapter.Received += _ => received++;
                for (uint i = 1; i <= 100; i++)
                {
                    channel.Deliver(2, EmojiWireCodec.EncodeRequest(7, 7, i, EmojiKind.Question));
                    Assert.IsTrue(EmojiWireCodec.TryReadEvent(channel.LastPacket, out EmojiEvent value));
                    Assert.AreEqual(i, value.Sequence);
                    channel.Deliver(1, channel.LastPacket);
                }
                channel.Deliver(1, channel.LastPacket);
                Assert.AreEqual(100, received);
            }
        }
    }
}

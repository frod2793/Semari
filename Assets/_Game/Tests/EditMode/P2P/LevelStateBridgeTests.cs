using System;
using NUnit.Framework;
using Cysharp.Threading.Tasks;
using Semari.Adapters.Level;
using Semari.Adapters.P2P.Link;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;
using Semari.Core.Ports;

namespace Semari.Tests.EditMode.P2P
{
    public sealed class LevelStateBridgeTests
    {
        [Test]
        public void ClientRequestsUsePlaceholderHeaderCurrentGenerationAndOnlyHostExecutes()
        {
            var channel = new N5bChannel { IsHost = false, LocalActor = 2 };
            var flow = new N5bFlow();
            using var bridge = new LevelStateBridge(channel, new N5bLobby(), flow);
            bridge.RequestRestart();
            Assert.That(WireHeader.TryRead(channel.LastPacket, out var header), Is.True);
            Assert.That(header.SessionEpoch, Is.Zero);
            Assert.That(header.Sequence, Is.Zero);
            Assert.That(header.LevelGeneration, Is.EqualTo(7));
            Assert.That(header.MessageType, Is.EqualTo(WireMessageType.RequestRestart));
            Assert.That(channel.LastTarget, Is.EqualTo(1));
            Assert.That(flow.Restarts, Is.Zero);
            bridge.Dispose();
            Assert.That(channel.ListenerCount, Is.Zero);
        }

        [Test]
        public void HostRejectsClientReturnAndUnknownActorButAcceptsClientRestartOnce()
        {
            var channel = new N5bChannel();
            var flow = new N5bFlow();
            using var bridge = new LevelStateBridge(channel, new N5bLobby(), flow);
            bridge.Publish(new LevelStateRecord(LevelPhase.Playing, false, 0, 0, 0, AbortReason.None));
            channel.Deliver(2, N5bPackets.Empty(WireMessageType.RequestReturnToRoom));
            channel.Deliver(99, N5bPackets.Empty(WireMessageType.RequestRestart));
            Assert.That(flow.Returns, Is.Zero);
            Assert.That(flow.Restarts, Is.Zero);
            channel.Deliver(2, N5bPackets.Empty(WireMessageType.RequestRestart));
            Assert.That(flow.Restarts, Is.EqualTo(1));
            bridge.RequestReturnToRoom();
            Assert.That(flow.Returns, Is.Zero, "로컬도 Send loopback 배달 전에는 실행하지 않음");
            channel.Deliver(1, channel.LastPacket);
            Assert.That(flow.Returns, Is.EqualTo(1));
        }

        [Test]
        public void StateEventsFireOnlyOnChangeAndClientCannotPublishAuthority()
        {
            var channel = new N5bChannel { IsHost = false, LocalActor = 2 };
            using var bridge = new LevelStateBridge(channel, new N5bLobby(), new N5bFlow());
            int count = 0;
            bridge.Changed += _ => count++;
            var record = new LevelStateRecord(LevelPhase.Playing, true, -1, 7, 4, AbortReason.None);
            bridge.Publish(record);
            Assert.That(count, Is.Zero);
            channel.Deliver(1, N5bPackets.State(record));
            channel.Deliver(1, N5bPackets.State(record));
            Assert.That(count, Is.EqualTo(1));
            Assert.That(bridge.Current.IsDoorOpen, Is.True);
            Assert.That(bridge.Current.RetryCount, Is.EqualTo(4));
        }
    }

    internal sealed class N5bChannel : IGameChannel
    {
        public bool IsHost { get; set; } = true;
        public int LocalActor { get; set; } = 1;
        public event GameMessageHandler MessageReceived;
        public event Action<int> PeerReady;
        public event Action<int> PeerLeft;
        public byte[] LastPacket;
        public int LastTarget;
        public int ListenerCount => (MessageReceived?.GetInvocationList().Length ?? 0) + (PeerReady?.GetInvocationList().Length ?? 0) + (PeerLeft?.GetInvocationList().Length ?? 0);
        public bool Send(int actor, WireChannel ch, ReadOnlySpan<byte> msg) { LastTarget = actor; LastPacket = msg.ToArray(); return true; }
        public void Broadcast(WireChannel ch, ReadOnlySpan<byte> msg) { LastPacket = msg.ToArray(); }
        public void Deliver(int actor, byte[] packet, WireChannel channel = WireChannel.Ctrl) { MessageReceived?.Invoke(actor, channel, packet); }
        public void Ready(int actor) { PeerReady?.Invoke(actor); }
        public void Left(int actor) { PeerLeft?.Invoke(actor); }
    }

    internal sealed class N5bFlow : ILevelFlowPort
    {
        public LevelLoadContext CurrentLevelLoad => new LevelLoadContext(7, 0);
        public event Action LinkStatusChanged;
        public int Restarts;
        public int Returns;
        public UniTask<SessionResult> RestartLevelAsync() { Restarts++; return UniTask.FromResult(SessionResult.Success); }
        public UniTask<SessionResult> ReturnToRoomAsync() { Returns++; return UniTask.FromResult(SessionResult.Success); }
        public LinkStatus GetLinkStatus(int playerId) { return LinkStatus.Connected; }
        public void Notify() { LinkStatusChanged?.Invoke(); }
    }

    internal sealed class N5bLobby : ILobbyPort
    {
        public LobbySnapshot Current => new LobbySnapshot(1, LobbyStage.Starting, 1, new LobbySlot(1, Animal.Dog, true), new LobbySlot(2, Animal.Cat, true), new LobbySlot(3, Animal.Hamster, true));
        public int LocalPlayerId => 1;
        public event Action<LobbySnapshot> LobbyChanged;
        public void RequestSelectAnimal(Animal animal) { }
        public void RequestSetReady(bool isReady) { }
        public UniTask<SessionResult> StartLevelAsync() { return UniTask.FromResult(SessionResult.Success); }
        public void Notify() { LobbyChanged?.Invoke(Current); }
    }

    internal static class N5bPackets
    {
        public static byte[] Empty(WireMessageType type) { var b = new byte[10]; new WireHeader(type, 0, 7, 0).TryWrite(b); return b; }
        public static byte[] Begin(ushort gen) { var b = new byte[16]; var w = new WireWriter(b); new WireHeader(WireMessageType.LevelBegin, 0, gen, 0).TryWrite(ref w); w.TryWriteUInt16(gen); w.TryWriteUInt32(0); return b; }
        public static byte[] Input(uint seq, InputFrame frame) { var b = new byte[38]; var w = new WireWriter(b); InputFrame.TryWritePacket(ref w, 0, 7, 0, seq, frame, frame, frame); return b; }
        public static byte[] State(LevelStateRecord record) { var b = new byte[LevelStateRecord.PacketByteSize]; var w = new WireWriter(b); LevelStateRecord.TryWritePacket(ref w, 0, 7, 0, record); return b; }
    }
}

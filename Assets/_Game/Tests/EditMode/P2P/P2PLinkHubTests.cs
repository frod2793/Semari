using System;
using System.Buffers.Binary;
using NUnit.Framework;
using Semari.Adapters.P2P.Link;
using Semari.Adapters.P2P.Protocol;
using Semari.Adapters.P2P.Rtc;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode.P2P
{
    public sealed class P2PLinkHubTests
    {
        private static byte[] Packet(WireMessageType type, uint epoch, ushort gen, ushort seq, int body)
        {
            var bytes = new byte[10 + body];
            new WireHeader(type, epoch, gen, seq).TryWrite(bytes);
            return bytes;
        }
        private static void Welcome(FakeRtcDriver driver, P2PLinkHub hub, int handle = 1, ushort seq = 0)
        {
            byte[] bytes = new byte[PeerHandshake.WelcomePacketBytes];
            var writer = new WireWriter(bytes);
            PeerHandshake.TryWriteWelcomePacket(ref writer, 7, seq, 1, 1);
            driver.Open(handle); driver.Message(handle, bytes); hub.Poll();
        }
        private static void Hello(FakeRtcDriver driver, P2PLinkHub hub, int handle = 1, ulong token = 9)
        {
            byte[] bytes = new byte[PeerHandshake.HelloPacketBytes];
            var writer = new WireWriter(bytes);
            PeerHandshake.TryWriteHelloPacket(ref writer, 7, 0, 2, token, 123);
            driver.Open(handle); driver.Message(handle, bytes); hub.Poll();
        }
        [Test]
        public void WelcomeBoundary_PeerReadyOnce_UnknownDirectRelayAndHostPausedRestore()
        {
            double now = 0;
            var driver = new FakeRtcDriver();
            using var hub = new P2PLinkHub(driver, 2, 1, 7, 123, new LevelLoadBarrier(), () => now);
            hub.AddPeer(1, 0, 1, 9);
            int ready = 0;
            hub.PeerReady += _ => ready++;
            Welcome(driver, hub);
            Assert.AreEqual(1, ready);
            Assert.AreEqual(LinkStatus.Connected, hub.GetLinkStatus(1));
            driver.SelectedObserved = true;
            Assert.AreEqual(LinkStatus.Direct, hub.GetLinkStatus(1));
            driver.SelectedRelay = true;
            Assert.AreEqual(LinkStatus.Relayed, hub.GetLinkStatus(1));
            byte[] hb = new byte[20]; var writer = new WireWriter(hb);
            var hidden = new HeartbeatPayload(0, false, HeartbeatSource.CSharp, 0);
            hidden.TryWritePacket(ref writer, 7, 0, 1);
            driver.Message(1, hb); hub.Poll();
            Assert.AreEqual(LinkStatus.HostPaused, hub.GetLinkStatus(1));
            writer.Reset(); var visible = new HeartbeatPayload(0, true, HeartbeatSource.CSharp, 1);
            visible.TryWritePacket(ref writer, 7, 0, 2);
            driver.Message(1, hb); hub.Poll();
            Assert.AreEqual(LinkStatus.Relayed, hub.GetLinkStatus(1));
            driver.Message(1, Packet(WireMessageType.Welcome, 7, 0, 3, 5)); hub.Poll();
            Assert.AreEqual(1, ready);
        }
        [Test]
        public void HostHandshake_RejectsForgedTokenAndClosesPeer()
        {
            var driver = new FakeRtcDriver();
            using var hub = new P2PLinkHub(driver, 1, 1, 7, 123, new LevelLoadBarrier(), () => 0);
            hub.AddPeer(2, 1, 1, 9);
            Hello(driver, hub, token: 10);
            Assert.AreEqual(1, driver.Closed.Count);
            Assert.AreEqual(WireMessageType.Reject, (WireMessageType)driver.Sent[0].Bytes[1]);
            Assert.AreEqual(LinkStatus.Failed, hub.GetLinkStatus(2));
        }
        [Test]
        public void Loopback_IsBoundedCopiedEpochStampedAndNeverReentersHandler()
        {
            var driver = new FakeRtcDriver();
            using var hub = new P2PLinkHub(driver, 1, 1, 7, 123, new LevelLoadBarrier(), () => 0);
            byte[] packet = Packet(WireMessageType.LobbyReady, 0, 0, 99, 2);
            packet[10] = 2; packet[11] = 1;
            int received = 0;
            hub.MessageReceived += (actor, channel, bytes) =>
            {
                received++;
                Assert.AreEqual(7u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(2, 4)));
                if (received == 1) { Assert.IsTrue(hub.Send(1, WireChannel.Ctrl, packet)); hub.Poll(); }
            };
            Assert.IsTrue(hub.Send(1, WireChannel.Ctrl, packet));
            hub.Poll(); Assert.AreEqual(1, received);
            hub.Poll(); Assert.AreEqual(2, received);
            Assert.AreEqual(0u, BinaryPrimitives.ReadUInt32LittleEndian(packet.AsSpan(2)));
            Assert.AreEqual(0, driver.Sent.Count);
            int accepted = 0;
            for (int i = 0; i < 100; i++) { if (hub.Send(1, WireChannel.Ctrl, packet)) { accepted++; } }
            Assert.LessOrEqual(accepted, 16);
        }
        [Test]
        public void Send_StampsNativeSequenceAndCachesHostTickBeforeStateBackpressure()
        {
            double now = 0; var driver = new FakeRtcDriver();
            using var hub = new P2PLinkHub(driver, 1, 1, 7, 123, new LevelLoadBarrier(), () => now);
            hub.AddPeer(2, 1, 1, 9); Hello(driver, hub);
            byte[] snapshot = Packet(WireMessageType.Snapshot, 0, 1, 999, 5);
            BinaryPrimitives.WriteUInt32LittleEndian(snapshot.AsSpan(10), 123);
            driver.BufferedState = 40000;
            Assert.IsFalse(hub.Send(2, WireChannel.State, snapshot));
            now = 1; hub.Poll();
            var last = driver.Sent[driver.Sent.Count - 1].Bytes;
            Assert.AreEqual(WireMessageType.Heartbeat, (WireMessageType)last[1]);
            Assert.AreEqual(123u, BinaryPrimitives.ReadUInt32LittleEndian(last.AsSpan(16)));
            Assert.AreEqual(999, BinaryPrimitives.ReadUInt16LittleEndian(snapshot.AsSpan(8)));
        }
        [Test]
        public void AttemptsAreBounded_DetachedNeverRecreatesAndStaleHandleCannotReady()
        {
            double now = 0; var driver = new FakeRtcDriver();
            using var hub = new P2PLinkHub(driver, 1, 1, 7, 123, new LevelLoadBarrier(), () => now);
            hub.AddPeer(2, 1, 1, 9);
            now = 15; hub.Poll(); now = 30; hub.Poll(); now = 45; hub.Poll();
            Assert.AreEqual(3, driver.Created);
            Assert.AreEqual(LinkStatus.Failed, hub.GetLinkStatus(2));
            var driver2 = new FakeRtcDriver(); now = 0;
            using var detached = new P2PLinkHub(driver2, 1, 1, 7, 123, new LevelLoadBarrier(), () => now);
            detached.AddPeer(2, 1, 1, 9); Hello(driver2, detached);
            detached.MarkSignalingDetached(2);
            driver2.Emit(new RtcEvent(RtcEventKind.PeerState, 1, peerState: RtcPeerState.Disconnected));
            detached.Poll(); now = 5; detached.Poll();
            Assert.AreEqual(1, driver2.Created);
            Assert.AreEqual(LinkStatus.Failed, detached.GetLinkStatus(2));
        }
        [Test]
        public void ResetSession_PreservesRootChannelAndDriverButRemovesOldIdentity()
        {
            var driver = new FakeRtcDriver();
            using var hub = new P2PLinkHub(driver, 1, 1, 7, 123, new LevelLoadBarrier(), () => 0);
            IGameChannel stable = hub;
            hub.AddPeer(2, 1, 1, 9); Hello(driver, hub);
            hub.ResetSession();
            Assert.IsFalse(driver.IsDisposed);
            Assert.AreEqual(LinkStatus.None, hub.GetLinkStatus(2));
            Assert.AreEqual(1, driver.Closed.Count);
            hub.ConfigureSession(3, 3, 9, 123);
            Assert.AreSame(stable, hub);
            Assert.AreEqual(3, hub.LocalActor);
            hub.AddPeer(4, 1, 1, 10);
            byte[] bytes = new byte[26]; var writer = new WireWriter(bytes);
            PeerHandshake.TryWriteHelloPacket(ref writer, 9, 0, 4, 10, 123);
            driver.Open(2); driver.Message(2, bytes); hub.Poll();
            Assert.AreEqual(LinkStatus.Connected, hub.GetLinkStatus(4));
            Assert.AreEqual(9u, BinaryPrimitives.ReadUInt32LittleEndian(driver.Sent[driver.Sent.Count - 1].Bytes.AsSpan(2)));
        }
        [Test]
        public void CommittedHostLevelBeginLoopback_DeliversOnceWithoutRecommitOrDriverSend()
        {
            var barrier = PlayingBarrier();
            var driver = new FakeRtcDriver();
            using var hub = new P2PLinkHub(driver, 1, 1, 7, 123, barrier, () => 0);
            int seen = 0;
            hub.MessageReceived += (actor, channel, bytes) => { seen++; Assert.AreEqual(1, actor); };
            var bytes = Packet(WireMessageType.LevelBegin, 0, 1, 0, 6);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(10), 1);
            hub.Broadcast(WireChannel.Ctrl, bytes);
            Assert.IsTrue(hub.Send(1, WireChannel.Ctrl, bytes));
            hub.Poll(); hub.Poll();
            Assert.AreEqual(1, seen);
            Assert.AreEqual(1, barrier.CommittedGeneration);
            Assert.AreEqual(0, barrier.PendingGeneration);
            Assert.AreEqual(0, driver.Sent.Count);
        }
        [Test]
        public void InputJump_ValidPacketCancelsTimerButOneSecondLargeJumpRecreates()
        {
            double now = 0; var driver = new FakeRtcDriver();
            using var hub = new P2PLinkHub(driver, 1, 1, 7, 123, PlayingBarrier(), () => now);
            hub.SetLevelPhase(LevelPhase.Playing);
            hub.AddPeer(2, 1, 1, 9); Hello(driver, hub);
            var input = Packet(WireMessageType.Input, 7, 1, 0, 28);
            BinaryPrimitives.WriteUInt32LittleEndian(input.AsSpan(10), 200);
            driver.Message(1, input, 1); hub.Poll();
            now = 0.9; input = Packet(WireMessageType.Input, 7, 1, 1, 28);
            BinaryPrimitives.WriteUInt32LittleEndian(input.AsSpan(10), 1);
            driver.Message(1, input, 1); hub.Poll(); now = 1.1; hub.Poll();
            Assert.AreEqual(1, driver.Created);
            now = 1.2; input = Packet(WireMessageType.Input, 7, 1, 2, 28);
            BinaryPrimitives.WriteUInt32LittleEndian(input.AsSpan(10), 200);
            driver.Message(1, input, 1); hub.Poll(); now = 2.21; hub.Poll();
            Assert.AreEqual(2, driver.Created);
        }
        private static LevelLoadBarrier PlayingBarrier()
        {
            var barrier = new LevelLoadBarrier(); barrier.SetActors(1, 2, 3);
            barrier.TryBeginHostLevelLoad(1, false, 0, out ushort gen, out _);
            barrier.RecordSceneReady(1, gen, BarrierSceneKind.Level);
            barrier.RecordSceneReady(2, gen, BarrierSceneKind.Level);
            barrier.RecordSceneReady(3, gen, BarrierSceneKind.Level);
            Assert.AreEqual(TransitionAcceptStatus.AcceptedNew, barrier.TryCommitLevelBegin(gen));
            return barrier;
        }
        [Test]
        public void MalformedTransitionBodyAndInvalidLevelPhase_AreNotForwarded()
        {
            var driver = new FakeRtcDriver(); var barrier = new LevelLoadBarrier();
            using var hub = new P2PLinkHub(driver, 2, 1, 7, 123, barrier, () => 0);
            hub.AddPeer(1, 0, 1, 9); Welcome(driver, hub);
            int received = 0; hub.MessageReceived += (actor, channel, bytes) => received++;
            byte[] load = Packet(WireMessageType.LevelLoad, 7, 1, 1, 6);
            BinaryPrimitives.WriteUInt16LittleEndian(load.AsSpan(10), 2);
            driver.Message(1, load); hub.Poll();
            Assert.AreEqual(0, received, "헤더/본문 generation 불일치");
            barrier.SetActors(1, 2, 3);
            barrier.TryBeginHostLevelLoad(1, false, 0, out ushort generation, out _);
            barrier.RecordSceneReady(1, generation, BarrierSceneKind.Level);
            barrier.RecordSceneReady(2, generation, BarrierSceneKind.Level);
            barrier.RecordSceneReady(3, generation, BarrierSceneKind.Level);
            barrier.TryCommitLevelBegin(generation); hub.SetLevelPhase(LevelPhase.Playing);
            byte[] state = Packet(WireMessageType.LevelState, 7, generation, 2, LevelStateRecord.BodyByteSize); state[10] = 255;
            driver.Message(1, state); hub.Poll();
            Assert.AreEqual(0, received, "잘못된 LevelState phase");
        }
        [Test]
        public void DefaultDriverConfiguration_IsStunOnlyWithoutReadingTurnCredentials()
        {
            var driver = new FakeRtcDriver();
            using var hub = new P2PLinkHub(driver, 1, 1, 7, 123, new LevelLoadBarrier(), () => 0);
            hub.AddPeer(2, 1, 1, 9);
            Assert.IsNotNull(driver.LastConfig.IceServers);
            Assert.AreEqual(1, driver.LastConfig.IceServers.Length);
            Assert.IsTrue(driver.LastConfig.IceServers[0].Url.StartsWith("stun:"));
            Assert.IsFalse(driver.LastConfig.ForceRelay);
        }
    }
}

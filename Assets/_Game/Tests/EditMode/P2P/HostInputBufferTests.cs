using NUnit.Framework;
using System.Reflection;
using Semari.Adapters.Input;
using UnityEditor;
using UnityEngine;
using Semari.Adapters.Level;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode.P2P
{
    public sealed class HostInputBufferTests
    {
        /// <summary>[기능]: 비포커스 호스트의 실제 FixedUpdate가 원격 동물 입력을 계속 적용한다. [작성자]: 윤승종</summary>
        [Test]
        public void UnfocusedHost_ContinuesApplyingRemoteInput()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var channel = new N5bChannel();
            using var buffer = new HostInputBuffer(channel, () => Time.realtimeSinceStartupAsDouble);
            buffer.SetActors(1, 2, 3);
            var animal = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Animals/Semari_Cat.prefab"));
            var root = new GameObject("UnfocusedHost", typeof(LevelNetSync), typeof(KeyItem), typeof(KeyDoor));
            try
            {
                var motor = animal.GetComponent<AnimalMotor>();
                Assert.IsTrue(motor.Initialize(2, 1, Animal.Cat));
                Assert.IsTrue(motor.Entity.Initialize(102, true));
                var sync = root.GetComponent<LevelNetSync>();
                void Set(string name, object value) => typeof(LevelNetSync).GetField(name, flags).SetValue(sync, value);
                Set("m_isBound", true); Set("m_isRegistered", true); Set("m_channel", channel);
                Set("m_phase", LevelPhase.Playing); Set("m_hostInput", buffer); Set("m_entityCount", 1);
                Set("m_key", root.GetComponent<KeyItem>()); Set("m_door", root.GetComponent<KeyDoor>());
                Set("m_interactions", new InteractionResolver(new RiderMount[3], null, null));
                ((NetEntity[])typeof(LevelNetSync).GetField("m_entities", flags).GetValue(sync))[0] = motor.Entity;
                ((AnimalMotor[])typeof(LevelNetSync).GetField("m_motors", flags).GetValue(sync))[1] = motor;
                typeof(LevelNetSync).GetMethod("SetPlaying", flags).Invoke(sync, new object[] { true });
                typeof(LevelNetSync).GetMethod("OnApplicationFocus", flags).Invoke(sync, new object[] { false });
                channel.Deliver(2, N5bPackets.Input(1, new InputFrame(0, 127, 0, 0, 0, 0, 0)), WireChannel.State);
                typeof(LevelNetSync).GetMethod("FixedUpdate", flags).Invoke(sync, null);
                Assert.Greater(motor.Entity.Body.linearVelocity.z, 0, "비포커스 호스트에서 원격 이동 적용 중단");
                Assert.IsTrue(motor.Entity.CanSimulate);
                typeof(LevelNetSync).GetMethod("OnApplicationPause", flags).Invoke(sync, new object[] { true });
                Assert.IsFalse(motor.Entity.CanSimulate, "실제 앱 백그라운드 정지는 유지");
                typeof(LevelNetSync).GetMethod("OnApplicationPause", flags).Invoke(sync, new object[] { false });
                Assert.IsTrue(motor.Entity.CanSimulate);
            }
            finally
            {
                typeof(LevelNetSync).GetField("m_isBound", flags).SetValue(root.GetComponent<LevelNetSync>(), false);
                System.Array.Clear((AnimalMotor[])typeof(LevelNetSync).GetField("m_motors", flags).GetValue(root.GetComponent<LevelNetSync>()), 0, 3);
                Object.DestroyImmediate(root); Object.DestroyImmediate(animal);
            }
        }

        /// <summary>[기능]: 포커스 상실은 held/이동을 중립 패킷으로 비우며 시퀀스와 누름 카운터를 되감지 않는다. [작성자]: 윤승종</summary>
        [Test]
        public void FocusLoss_SendsNeutralInputWithoutResettingSequence()
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var root = new GameObject("FocusInput", typeof(SemariInputCollector));
            try
            {
                var channel = new N5bChannel(); var input = root.GetComponent<SemariInputCollector>();
                input.Construct(channel, new N5bLobby(), new N5bFlow());
                typeof(SemariInputCollector).GetField("m_isPlaying", flags).SetValue(input, true);
                var stream = (SemariInputStream)typeof(SemariInputCollector).GetField("m_stream", flags).GetValue(input);
                var packet = new byte[InputFrame.PacketTotalByteSize];
                stream.ObserveButtons((byte)InputHeldFlags.Jump); Assert.IsTrue(stream.TryWrite(packet, 7, 1, 0, 0));
                typeof(SemariInputCollector).GetMethod("OnApplicationFocus", flags).Invoke(input, new object[] { false });
                Assert.IsNotNull(channel.LastPacket, "포커스 상실 즉시 중립 패킷이 필요함");
                var reader = new WireReader(channel.LastPacket, WireHeader.ByteSize, InputFrame.PacketBodyByteSize);
                Assert.IsTrue(InputFrame.TryReadPacketBody(ref reader, out uint sequence, out _, out _, out InputFrame latest));
                Assert.AreEqual(2u, sequence);
                Assert.AreEqual(0, latest.MoveX); Assert.AreEqual(0, latest.MoveY); Assert.AreEqual(0, latest.Held);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void RedundantFramesFireEachCounterOnceAndTimeoutStopsMovement()
        {
            var channel = new N5bChannel();
            double now = 1;
            using var buffer = new HostInputBuffer(channel, () => now);
            buffer.SetActors(1, 2, 3);
            channel.Deliver(1, N5bPackets.Begin(7));
            var frame = new InputFrame(127, 127, 0, 1, 1, 0, 0);
            byte[] packet = N5bPackets.Input(3, frame);
            channel.Deliver(2, packet, WireChannel.State);
            channel.Deliver(2, packet, WireChannel.State);
            int edges = 0;
            for (int i = 0; i < 5; i++)
            {
                var step = buffer.Read(2, now);
                if (step.JumpPressed) edges++;
                Assert.That(step.MoveX * step.MoveX + step.MoveY * step.MoveY, Is.LessThanOrEqualTo(1.001));
            }
            Assert.That(edges, Is.EqualTo(1));
            now = 1.201;
            Assert.That(buffer.Read(2, now).MoveX, Is.Zero);
        }

        [Test]
        public void PeerReadyAndLoopbackLevelBeginResetTheInputStream()
        {
            var channel = new N5bChannel();
            using var buffer = new HostInputBuffer(channel, () => 1);
            buffer.SetActors(1, 2, 3);
            channel.Deliver(1, N5bPackets.Begin(2));
            channel.Deliver(2, N5bPackets.Input(4, new InputFrame(10, 0, 0, 0, 1, 0, 0)), WireChannel.State);
            channel.Ready(2);
            channel.Deliver(2, N5bPackets.Input(1, new InputFrame(20, 0, 0, 0, 1, 0, 0)), WireChannel.State);
            Assert.That(buffer.Read(2, 1).JumpPressed, Is.True);
            channel.Deliver(1, N5bPackets.Begin(3));
            Assert.That(buffer.Read(2, 1).MoveX, Is.Zero);
            buffer.Dispose();
            Assert.That(channel.ListenerCount, Is.Zero);
        }

        [Test]
        public void TemporaryUnstableDoesNotResetSequenceWithoutPeerReady()
        {
            var channel = new N5bChannel();
            using var buffer = new HostInputBuffer(channel, () => 1);
            buffer.SetActors(1, 2, 3);
            channel.Deliver(1, N5bPackets.Begin(7));
            var frame = new InputFrame(127, 0, 0, 0, 0, 0, 0);
            channel.Deliver(2, N5bPackets.Input(90, frame), WireChannel.State);
            for (int i = 0; i < 3; i++) { buffer.Read(2, 1); }
            buffer.SetSuspended(2, true);
            buffer.SetSuspended(2, false);
            channel.Deliver(2, N5bPackets.Input(91, frame), WireChannel.State);
            Assert.That(buffer.Read(2, 1).InputSequence, Is.EqualTo(91));
        }

        [Test]
        public void AsymmetricUnstableConsumesSequenceAndCountersWithoutReplayingPausedEdges()
        {
            var channel = new N5bChannel();
            double now = 1;
            using var buffer = new HostInputBuffer(channel, () => now);
            buffer.SetActors(1, 2, 3);
            channel.Deliver(1, N5bPackets.Begin(7));
            channel.Deliver(2, N5bPackets.Input(90, new InputFrame(127, 0, 0, 0, 0, 0, 0)), WireChannel.State);
            buffer.SetSuspended(2, true);
            for (uint seq = 100; seq <= 500; seq += 10)
            {
                now += 0.1;
                byte count = (byte)((seq - 90) / 10);
                channel.Deliver(2, N5bPackets.Input(seq, new InputFrame(127, 0, 0, 1, count, 0, 0)), WireChannel.State);
                Assert.That(buffer.Read(2, now).InputSequence, Is.Zero);
            }
            buffer.SetSuspended(2, false);
            now += 0.03;
            channel.Deliver(2, N5bPackets.Input(501, new InputFrame(127, 0, 0, 0, 41, 0, 0)), WireChannel.State);
            var resumed = buffer.Read(2, now);
            Assert.That(resumed.InputSequence, Is.EqualTo(501));
            Assert.That(resumed.MoveX, Is.EqualTo(1));
            Assert.That(resumed.JumpPressed, Is.False);
            now += 0.03;
            channel.Deliver(2, N5bPackets.Input(502, new InputFrame(127, 0, 0, 1, 42, 0, 0)), WireChannel.State);
            Assert.That(buffer.Read(2, now).JumpPressed, Is.True);
            Assert.That(buffer.Read(2, now).JumpPressed, Is.False);
        }

        [Test]
        public void LoadingAndSuspendedInputCannotReachTheSimulation()
        {
            var channel = new N5bChannel();
            using var buffer = new HostInputBuffer(channel, () => 1);
            buffer.SetActors(1, 2, 3);
            var packet = N5bPackets.Input(1, new InputFrame(127, 0, 0, 0, 0, 0, 0));
            channel.Deliver(2, packet, WireChannel.State);
            Assert.That(buffer.Read(2, 1).MoveX, Is.Zero);
            channel.Deliver(1, N5bPackets.Begin(2));
            buffer.SetSuspended(2, true);
            channel.Deliver(2, packet, WireChannel.State);
            Assert.That(buffer.Read(2, 1).MoveX, Is.Zero);
        }
    }
}

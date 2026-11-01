using NUnit.Framework;
using Semari.Adapters.Level;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode.P2P
{
    public sealed class HostInputBufferTests
    {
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

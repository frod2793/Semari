using NUnit.Framework;
using Semari.Adapters.Level;
using Semari.Adapters.P2P.Wire;

namespace Semari.Tests.EditMode.P2P
{
    public sealed class ClientInterpolatorTests
    {
        private static EntityRecord Pose(float x, byte flags = 0)
        {
            return EntityRecord.CreateFromFloats(100, flags, x, 0, 0, 0, 0, 0, 1, 1.25f, 0, 0);
        }

        [Test]
        public void ReceptionTimeInterpolationUsesOneHundredMillisecondsAndHoldsAfterGap()
        {
            var buffer = new ClientInterpolator();
            buffer.Push(Pose(0), 1);
            buffer.Push(Pose(10), 1.1);
            Assert.That(buffer.TrySample(1.15, out var pose), Is.True);
            Assert.That(pose.PosX, Is.EqualTo(5).Within(0.001));
            Assert.That(pose.VelX, Is.EqualTo(125));
            buffer.TrySample(2, out pose);
            Assert.That(pose.PosX, Is.EqualTo(10));
        }

        [Test]
        public void TeleportDropsHistoryAndRemainsImmediate()
        {
            var buffer = new ClientInterpolator();
            buffer.Push(Pose(0), 1);
            buffer.Push(Pose(90, (byte)EntityRecordFlags.Teleport), 1.02);
            buffer.TrySample(1.02, out var pose);
            Assert.That(pose.PosX, Is.EqualTo(90));
            buffer.Push(Pose(91), 1.03);
            buffer.TrySample(1.03, out pose);
            Assert.That(pose.PosX, Is.EqualTo(90));
            buffer.Clear();
            Assert.That(buffer.TrySample(2, out _), Is.False);
        }

        [Test]
        public void RingRetainsLatestEightAndUsesShortestQuaternionArc()
        {
            var buffer = new ClientInterpolator();
            for (int i = 0; i < 12; i++) buffer.Push(Pose(i), 1 + i * 0.05);
            buffer.TrySample(1, out var pose);
            Assert.That(pose.PosX, Is.EqualTo(4));
            buffer.Clear();
            buffer.Push(EntityRecord.CreateFromFloats(100, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0), 1);
            buffer.Push(EntityRecord.CreateFromFloats(100, 0, 1, 0, 0, 0, 0, 0, -1, 0, 0, 0), 1.1);
            buffer.TrySample(1.15, out pose);
            Assert.That(System.Math.Abs(pose.RotW), Is.EqualTo(32767));
        }
    }
}

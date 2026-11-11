using NUnit.Framework;
using Semari.Adapters.P2P.Protocol;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode.P2P
{
    /// <summary>
    /// [기능]: InputSequencer의 최근 3프레임 중복 1회 실행, 패킷 손실 시 버튼 카운터 증가분 최대 1회 제한,
    ///         오래된/큰 점프(+90 초과) 폐기, 초당 60메시지 레이트 리밋,
    ///         200ms 무입력 만료 시 미소비 큐 폐기 및 0 폴백을 검증하는 단위 테스트.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class InputSequencerTests
    {
        /// <summary>
        /// [기능]: 연속 패킷이 최근 3프레임을 중복 포함해 도착해도 각 프레임과 버튼 에지가 정확히 1회만 실행되는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ReceiveInputPacket_ThreeFrameRedundancy_ExecutesButtonEdgeOnce()
        {
            InputSequencer sequencer = new InputSequencer();
            sequencer.SetActors(1, 2, 3);

            InputFrame f1 = new InputFrame(64, 0, 0, (byte)InputHeldFlags.Jump, 1, 0, 0);
            InputFrame f2 = new InputFrame(64, 0, 0, 0, 1, 0, 0);
            InputFrame f3 = new InputFrame(64, 0, 0, 0, 1, 0, 0);

            // 패킷 1 (seq=1)
            Assert.AreEqual(
                InputPacketAcceptStatus.Accepted,
                sequencer.ReceiveInputPacket(2, 1u, default, default, in f1, 1.00, LevelPhase.Playing, out int count1));
            Assert.AreEqual(1, count1);

            // 패킷 2 (seq=2, f1 중복 포함)
            Assert.AreEqual(
                InputPacketAcceptStatus.Accepted,
                sequencer.ReceiveInputPacket(2, 2u, default, in f1, in f2, 1.03, LevelPhase.Playing, out int count2));
            Assert.AreEqual(1, count2);

            // 패킷 3 (seq=3, f1·f2 중복 포함)
            Assert.AreEqual(
                InputPacketAcceptStatus.Accepted,
                sequencer.ReceiveInputPacket(2, 3u, in f1, in f2, in f3, 1.06, LevelPhase.Playing, out int count3));
            Assert.AreEqual(1, count3);

            ProcessedInputStep step1 = sequencer.DequeueOrGetCurrentStep(2, 1.06);
            ProcessedInputStep step2 = sequencer.DequeueOrGetCurrentStep(2, 1.06);
            ProcessedInputStep step3 = sequencer.DequeueOrGetCurrentStep(2, 1.06);

            Assert.AreEqual(1u, step1.InputSequence);
            Assert.IsTrue(step1.JumpPressed);

            Assert.AreEqual(2u, step2.InputSequence);
            Assert.IsFalse(step2.JumpPressed);

            Assert.AreEqual(3u, step3.InputSequence);
            Assert.IsFalse(step3.JumpPressed);
        }

        /// <summary>
        /// [기능]: 4프레임 이상 손실 구간에 버튼이 여러 번 눌려 카운터가 +3 증가했거나 u8 wrap(255->0)이 발생해도 프레임당 최대 1회만 실행되는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ReceiveInputPacket_LossGapWithMultiplePressesAndU8Wrap_FiresAtMostOncePerFrame()
        {
            InputSequencer sequencer = new InputSequencer();
            sequencer.SetActors(1, 2, 3);

            InputFrame f1 = new InputFrame(0, 0, 0, 0, 254, 0, 0);
            Assert.AreEqual(
                InputPacketAcceptStatus.Accepted,
                sequencer.ReceiveInputPacket(1, 1u, default, default, in f1, 0.0, LevelPhase.Playing, out _));
            ProcessedInputStep s1 = sequencer.DequeueOrGetCurrentStep(1, 0.0);
            Assert.IsFalse(s1.JumpPressed);

            InputFrame f2 = new InputFrame(0, 0, 0, 0, 100, 0, 0);
            InputFrame f3 = new InputFrame(0, 0, 0, 0, 200, 0, 0);
            InputFrame f4 = new InputFrame(0, 0, 0, 0, 254, 0, 0);
            sequencer.ReceiveInputPacket(1, 4u, in f2, in f3, in f4, 0.1, LevelPhase.Playing, out _);
            while (sequencer.GetPendingStepCount(1) > 0)
            {
                sequencer.DequeueOrGetCurrentStep(1, 0.1);
            }

            // seq 5~8 손실 동안 점프가 3번 눌려 카운터가 254 -> 255 -> 0 -> 1(wrap 포함 +3)로 증가한 후 seq 9 패킷 도착
            InputFrame f7 = new InputFrame(0, 0, 0, 0, 1, 5, 0);
            InputFrame f8 = new InputFrame(0, 0, 0, 0, 1, 5, 0);
            InputFrame f9 = new InputFrame(0, 0, 0, 0, 1, 5, 0);

            Assert.AreEqual(
                InputPacketAcceptStatus.Accepted,
                sequencer.ReceiveInputPacket(1, 9u, in f7, in f8, in f9, 0.2, LevelPhase.Playing, out int accepted));
            Assert.AreEqual(3, accepted);

            ProcessedInputStep step7 = sequencer.DequeueOrGetCurrentStep(1, 0.2);
            ProcessedInputStep step8 = sequencer.DequeueOrGetCurrentStep(1, 0.2);
            ProcessedInputStep step9 = sequencer.DequeueOrGetCurrentStep(1, 0.2);

            Assert.IsTrue(step7.JumpPressed);
            Assert.IsTrue(step7.InteractPressed);
            Assert.IsFalse(step8.JumpPressed);
            Assert.IsFalse(step8.InteractPressed);
            Assert.IsFalse(step9.JumpPressed);
        }

        /// <summary>
        /// [기능]: 미소비 프레임 3개가 큐에 남아 있어도 201ms(>200ms)가 경과한 뒤 DequeueOrGetCurrentStep을 호출하면
        ///         오래된 큐를 즉시 폐기하고 이동 0·버튼 에지 없음을 반환하는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void DequeueOrGetCurrentStep_WithUnconsumedFramesAfter201Ms_DiscardsQueueAndReturnsZero()
        {
            InputSequencer sequencer = new InputSequencer();
            sequencer.SetActors(1, 2, 3);

            InputFrame f1 = new InputFrame(127, 0, 0, (byte)InputHeldFlags.Jump, 1, 0, 0);
            InputFrame f2 = new InputFrame(127, 0, 0, 0, 1, 1, 0);
            InputFrame f3 = new InputFrame(127, 0, 0, 0, 1, 1, 1);

            Assert.AreEqual(
                InputPacketAcceptStatus.Accepted,
                sequencer.ReceiveInputPacket(1, 3u, in f1, in f2, in f3, 1.000, LevelPhase.Playing, out int accepted));
            Assert.AreEqual(3, accepted);
            Assert.AreEqual(3, sequencer.GetPendingStepCount(1));

            // 201ms 경과(t=1.201s) 후 소비 시도 -> 오래된 이동·버튼 큐 전체 폐기 및 ProcessedInputStep.Zero 반환
            ProcessedInputStep expiredStep = sequencer.DequeueOrGetCurrentStep(1, 1.201);
            Assert.AreEqual(ProcessedInputStep.Zero, expiredStep);
            Assert.AreEqual(0f, expiredStep.MoveX);
            Assert.AreEqual(0f, expiredStep.MoveY);
            Assert.IsFalse(expiredStep.JumpPressed);
            Assert.IsFalse(expiredStep.InteractPressed);
            Assert.IsFalse(expiredStep.DismountPressed);
            Assert.AreEqual(0, sequencer.GetPendingStepCount(1));
        }

        /// <summary>[기능]: 일시 정지 폐기는 큐·이동만 비우며 seq와 카운터를 보존해 이전 누름을 재생하지 않는다. [작성자]: 윤승종</summary>
        [Test]
        public void DiscardPendingInput_PreservesSequenceCountersAndActorRegistration()
        {
            var sequencer = new InputSequencer();
            sequencer.SetActors(1, 2, 3);
            var first = new InputFrame(127, 0, 0, 1, 1, 0, 0);
            sequencer.ReceiveInputPacket(2, 1, default, default, first, 1, LevelPhase.Playing, out _);
            sequencer.DiscardPendingInput(2);
            Assert.That(sequencer.DequeueOrGetCurrentStep(2, 1), Is.EqualTo(ProcessedInputStep.Zero));
            Assert.That(sequencer.GetLastProcessedSeq(2), Is.EqualTo(1));
            Assert.That(sequencer.ReceiveInputPacket(2, 1, default, default, first, 1.01, LevelPhase.Playing, out _), Is.EqualTo(InputPacketAcceptStatus.RejectedStaleOrDuplicate));
            Assert.That(sequencer.ReceiveInputPacket(2, 2, default, first, first, 1.02, LevelPhase.Playing, out _), Is.EqualTo(InputPacketAcceptStatus.Accepted));
            var resumed = sequencer.DequeueOrGetCurrentStep(2, 1.02);
            Assert.That(resumed.MoveX, Is.EqualTo(1));
            Assert.That(resumed.JumpPressed, Is.False);
            var next = new InputFrame(127, 0, 0, 1, 2, 0, 0);
            sequencer.ReceiveInputPacket(2, 3, first, first, next, 1.03, LevelPhase.Playing, out _);
            Assert.That(sequencer.DequeueOrGetCurrentStep(2, 1.03).JumpPressed, Is.True);
            Assert.That(sequencer.DequeueOrGetCurrentStep(2, 1.03).JumpPressed, Is.False);
        }

        /// <summary>[기능]: 일시 정지 폐기를 반복해도 초당60 메시지 제한이 초기화되지 않는다. [작성자]: 윤승종</summary>
        [Test]
        public void DiscardPendingInput_DoesNotResetRateLimit()
        {
            var sequencer = new InputSequencer();
            sequencer.SetActors(1, 2, 3);
            for (uint sequence = 1; sequence <= 60; sequence++)
            {
                Assert.That(sequencer.ReceiveInputPacket(2, sequence, default, default, default, 1, LevelPhase.Playing, out _), Is.EqualTo(InputPacketAcceptStatus.Accepted));
                sequencer.DiscardPendingInput(2);
            }
            Assert.That(sequencer.ReceiveInputPacket(2, 61, default, default, default, 1, LevelPhase.Playing, out _), Is.EqualTo(InputPacketAcceptStatus.RejectedRateLimited));
            Assert.That(sequencer.GetLastProcessedSeq(2), Is.EqualTo(60));
        }

        /// <summary>
        /// [기능]: 오래된/중복 inputSeq 폐기, +90 초과 점프 폐기, 초당 60메시지 초과 폐기, 200ms 무입력 시 0 반환을 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ReceiveInputPacket_StaleAndLargeJumpAndRateLimitAndNoInputTimeout()
        {
            InputSequencer sequencer = new InputSequencer();
            sequencer.SetActors(1, 2, 3);

            InputFrame moveFrame = new InputFrame(127, 127, 0, 0, 1, 0, 0);

            // 1. 첫 패킷 seq=10 수락
            Assert.AreEqual(
                InputPacketAcceptStatus.Accepted,
                sequencer.ReceiveInputPacket(1, 10u, in moveFrame, in moveFrame, in moveFrame, 1.0, LevelPhase.Playing, out _));

            // 2. 중복(10) 및 오래된(9) seq 폐기
            Assert.AreEqual(
                InputPacketAcceptStatus.RejectedStaleOrDuplicate,
                sequencer.ReceiveInputPacket(1, 10u, in moveFrame, in moveFrame, in moveFrame, 1.01, LevelPhase.Playing, out _));
            Assert.AreEqual(
                InputPacketAcceptStatus.RejectedStaleOrDuplicate,
                sequencer.ReceiveInputPacket(1, 9u, in moveFrame, in moveFrame, in moveFrame, 1.02, LevelPhase.Playing, out _));

            // 3. +91 점프(10 -> 101) 폐기, +90 점프(10 -> 100) 수락
            Assert.AreEqual(
                InputPacketAcceptStatus.RejectedJumpTooLarge,
                sequencer.ReceiveInputPacket(1, 101u, in moveFrame, in moveFrame, in moveFrame, 1.03, LevelPhase.Playing, out _));
            Assert.AreEqual(
                InputPacketAcceptStatus.Accepted,
                sequencer.ReceiveInputPacket(1, 100u, in moveFrame, in moveFrame, in moveFrame, 1.04, LevelPhase.Playing, out _));

            // 큐 소진 후 200ms 이내에는 연속 이동 값(길이 <= 1 클램프) 유지, 200ms 초과 시 0(정지)
            while (sequencer.GetPendingStepCount(1) > 0)
            {
                ProcessedInputStep s = sequencer.DequeueOrGetCurrentStep(1, 1.04);
                float len = (s.MoveX * s.MoveX) + (s.MoveY * s.MoveY);
                Assert.LessOrEqual(len, 1.0001f);
            }

            ProcessedInputStep within200ms = sequencer.DequeueOrGetCurrentStep(1, 1.15);
            Assert.Greater(within200ms.MoveX, 0.5f);

            ProcessedInputStep after200ms = sequencer.DequeueOrGetCurrentStep(1, 1.25);
            Assert.AreEqual(ProcessedInputStep.Zero, after200ms);

            // 4. 초당 60메시지 초과 시 61번째 메시지 거절
            for (uint i = 1u; i <= 60u; i++)
            {
                InputPacketAcceptStatus status = sequencer.ReceiveInputPacket(
                    2,
                    i,
                    in moveFrame,
                    in moveFrame,
                    in moveFrame,
                    10.0 + (i * 0.005),
                    LevelPhase.Playing,
                    out _);
                Assert.AreEqual(InputPacketAcceptStatus.Accepted, status);
            }

            Assert.AreEqual(
                InputPacketAcceptStatus.RejectedRateLimited,
                sequencer.ReceiveInputPacket(2, 61u, in moveFrame, in moveFrame, in moveFrame, 10.5, LevelPhase.Playing, out _));
        }

        /// <summary>
        /// [기능]: 1인칭 FaceLook held 비트(0x10)가 시퀀서를 지나 ProcessedInputStep.HeldFlags까지 보존되고 Core 상수와 값이 같은지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void FaceLookHeldBit_IsPreservedToStep_AndMatchesCoreConstant()
        {
            Assert.AreEqual((byte)InputHeldFlags.FaceLook, LookRules.FaceLookBit);
            InputSequencer sequencer = new InputSequencer();
            sequencer.SetActors(1, 2, 3);
            InputFrame frame = new InputFrame(0, 0, 0, (byte)InputHeldFlags.FaceLook, 0, 0, 0);
            Assert.AreEqual(InputPacketAcceptStatus.Accepted, sequencer.ReceiveInputPacket(2, 1u, default, default, in frame, 1.00, LevelPhase.Playing, out _));
            ProcessedInputStep step = sequencer.DequeueOrGetCurrentStep(2, 1.00);
            Assert.AreEqual(0x10, step.HeldFlags);
        }
    }
}

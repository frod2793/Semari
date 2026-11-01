using System;
using NUnit.Framework;
using Semari.Adapters.P2P.Protocol;

namespace Semari.Tests.EditMode.P2P
{
    /// <summary>
    /// [기능]: SignalDeduper의 `(attempt, seq)` 고정 링 중복·역순·stale 판정,
    ///         원격 SDP 적용 전 최대 32개 Candidate 버퍼링 및 빈 버퍼 호출 시 보존 후 드레인,
    ///         u16 attempt 소진(overflow) 시 wrap 금지 정책을 검증하는 단위 테스트.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SignalDeduperTests
    {
        /// <summary>
        /// [기능]: 같은 attempt 내 역순 seq는 수락하고 중복 seq와 이전(stale) attempt는 폐기하며, 새 attempt 수신 시 링이 초기화되는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryAcceptSignal_OutOfOrderAndDuplicateAndStaleAttempt_HandledCorrectly()
        {
            SignalDeduper deduper = new SignalDeduper();

            // attempt 0은 무효
            Assert.AreEqual(SignalAcceptStatus.StaleAttempt, deduper.TryAcceptSignal(0, 1));

            // attempt=1 첫 수신 -> NewAttempt
            Assert.AreEqual(SignalAcceptStatus.NewAttempt, deduper.TryAcceptSignal(1, 5));
            Assert.AreEqual(1, deduper.CurrentAttempt);

            // 동일 attempt=1에서 역순(seq=2, 4)은 수락, 중복(seq=5, 2)은 Duplicate
            Assert.AreEqual(SignalAcceptStatus.Accepted, deduper.TryAcceptSignal(1, 2));
            Assert.AreEqual(SignalAcceptStatus.Accepted, deduper.TryAcceptSignal(1, 4));
            Assert.AreEqual(SignalAcceptStatus.Duplicate, deduper.TryAcceptSignal(1, 5));
            Assert.AreEqual(SignalAcceptStatus.Duplicate, deduper.TryAcceptSignal(1, 2));

            // 새 attempt=2 수신 -> NewAttempt, 이전 seq=5도 새 attempt에서는 허용, attempt=1은 StaleAttempt
            Assert.AreEqual(SignalAcceptStatus.NewAttempt, deduper.TryAcceptSignal(2, 5));
            Assert.AreEqual(2, deduper.CurrentAttempt);
            Assert.AreEqual(SignalAcceptStatus.StaleAttempt, deduper.TryAcceptSignal(1, 10));
        }

        /// <summary>
        /// [기능]: 원격 SDP 적용 전 도착한 Candidate가 최대 32개까지 버퍼링되고, 33번째는 RejectedOverflow,
        ///         빈 destination으로 드레인 호출 시 기존 후보가 손실 없이 보존된 뒤 충분한 버퍼로 호출 시 원본 순서/개수대로 드레인되는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CandidateBuffer_CapsAt32AndPreservesOnEmptyDrainBeforeFullDrain()
        {
            SignalDeduper deduper = new SignalDeduper();
            Assert.AreEqual(SignalAcceptStatus.NewAttempt, deduper.TryAcceptSignal(1, 1));

            // 다른 attempt(2)의 Candidate는 거절
            Assert.AreEqual(
                CandidateBufferStatus.RejectedStaleAttempt,
                deduper.TryBufferOrAcceptCandidate(2, "0", "candidate:stale"));

            // 최대 32개 버퍼 적재
            for (int i = 0; i < SignalDeduper.MaxBufferedCandidates; i++)
            {
                CandidateBufferStatus status = deduper.TryBufferOrAcceptCandidate(1, "0", $"cand-{i}");
                Assert.AreEqual(CandidateBufferStatus.Buffered, status);
            }

            Assert.AreEqual(32, deduper.BufferedCandidateCount);

            // 33번째는 상한 초과 거절
            Assert.AreEqual(
                CandidateBufferStatus.RejectedOverflow,
                deduper.TryBufferOrAcceptCandidate(1, "0", "cand-overflow"));

            // 빈 destination(Span.Empty)으로 먼저 호출해도 큐에 있던 32개 Candidate가 지워지지 않고 그대로 보존되어야 함
            int emptyDrainCount = deduper.MarkRemoteDescriptionSetAndDrainCandidates(Span<BufferedCandidate>.Empty);
            Assert.AreEqual(0, emptyDrainCount);
            Assert.AreEqual(32, deduper.BufferedCandidateCount);
            Assert.IsTrue(deduper.IsRemoteDescriptionSet);

            // 충분한 크기의 버퍼로 다시 드레인하면 32개가 원본 순서대로 모두 반환됨
            BufferedCandidate[] drained = new BufferedCandidate[SignalDeduper.MaxBufferedCandidates];
            int count = deduper.MarkRemoteDescriptionSetAndDrainCandidates(drained);
            Assert.AreEqual(32, count);
            Assert.AreEqual(0, deduper.BufferedCandidateCount);
            for (int i = 0; i < 32; i++)
            {
                Assert.AreEqual($"cand-{i}", drained[i].Candidate);
            }

            // 원격 SDP 적용 이후 도착한 동일 attempt Candidate는 즉시 적용
            Assert.AreEqual(
                CandidateBufferStatus.ApplyImmediately,
                deduper.TryBufferOrAcceptCandidate(1, "0", "cand-live"));
        }

        /// <summary>
        /// [기능]: attempt가 u16 최댓값(65535)에 도달한 뒤 추가 로컬 시도 시 wrap-around 없이 AttemptExhausted로 전환되는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryBeginNextLocalAttempt_WhenU16MaxReached_ForbidsWrapAndMarksExhausted()
        {
            SignalDeduper deduper = new SignalDeduper();
            Assert.IsTrue(deduper.TrySeedAttempt(65534));

            Assert.IsTrue(deduper.TryBeginNextLocalAttempt(out ushort attempt65535));
            Assert.AreEqual(65535, attempt65535);
            Assert.IsFalse(deduper.IsAttemptExhausted);

            // 65535 다음 시도 시 wrap(0/1) 금지
            Assert.IsFalse(deduper.TryBeginNextLocalAttempt(out ushort wrapped));
            Assert.AreEqual(0, wrapped);
            Assert.IsTrue(deduper.IsAttemptExhausted);
            Assert.AreEqual(SignalAcceptStatus.AttemptExhausted, deduper.TryAcceptSignal(65535, 1));
        }
    }
}

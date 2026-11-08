using System;

namespace Semari.Adapters.P2P.Protocol
{
    /// <summary>
    /// [기능]: 시그널 메시지 `(attempt, seq)` 중복·세대 판정 결과 열거형(설계 §3.4, 계획 §5.2).
    /// [작성자]: 윤승종
    /// </summary>
    public enum SignalAcceptStatus : byte
    {
        Accepted = 0,
        NewAttempt = 1,
        Duplicate = 2,
        StaleAttempt = 3,
        AttemptExhausted = 4
    }

    /// <summary>
    /// [기능]: 원격 SDP 적용 전 도착한 Trickle ICE Candidate 버퍼링 처리 결과 열거형(설계 §3.4).
    /// [작성자]: 윤승종
    /// </summary>
    public enum CandidateBufferStatus : byte
    {
        Buffered = 0,
        ApplyImmediately = 1,
        RejectedStaleAttempt = 2,
        RejectedOverflow = 3,
        RejectedInvalid = 4
    }

    /// <summary>
    /// [기능]: 원격 SDP 적용 전 대기열에 보관되는 단일 ICE Candidate 항목.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct BufferedCandidate : IEquatable<BufferedCandidate>
    {
        #region 필드 (Fields)
        public readonly ushort Attempt;
        public readonly string Mid;
        public readonly string Candidate;
        #endregion

        #region 생성자 (Constructors)
        /// <summary>
        /// [기능]: 대기 중인 Candidate 항목을 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public BufferedCandidate(ushort attempt, string mid, string candidate)
        {
            Attempt = attempt;
            Mid = mid ?? string.Empty;
            Candidate = candidate ?? string.Empty;
        }
        #endregion

        #region 비교 (Equality)
        /// <summary>
        /// [기능]: 다른 BufferedCandidate와 값 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Equals(BufferedCandidate other)
        {
            return Attempt == other.Attempt &&
                   string.Equals(Mid, other.Mid, StringComparison.Ordinal) &&
                   string.Equals(Candidate, other.Candidate, StringComparison.Ordinal);
        }

        /// <summary>
        /// [기능]: 객체와 값 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override bool Equals(object obj)
        {
            return obj is BufferedCandidate other && Equals(other);
        }

        /// <summary>
        /// [기능]: 해시코드를 계산한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override int GetHashCode()
        {
            return HashCode.Combine(Attempt, Mid, Candidate);
        }
        #endregion
    }

    /// <summary>
    /// [기능]: 피어별 Photon 시그널링의 `(attempt, seq)` 고정 크기 링 중복 제거, stale attempt 폐기,
    ///         원격 SDP 적용 전 도착한 ICE Candidate 버퍼(최대 32개), 그리고 attempt u16 소진(overflow) 정책을 관리한다(설계 §3.4, 계획 §5.2).
    ///         attempt overflow 정책:
    ///         - attempt 번호는 1..65535 범위의 단조 증가 값이며 wrap-around(65535 -> 0/1)를 허용하지 않는다.
    ///         - 로컬 attempt 발급이 65535에 도달한 뒤 추가 재시도가 요청되면 wrap하지 않고 AttemptExhausted로 거절하여 링크/세션 종료를 유도한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SignalDeduper
    {
        #region 상수 (Constants)
        public const int DedupeRingCapacity = 64;
        public const int MaxBufferedCandidates = 32;
        public const ushort MaxAttemptValue = ushort.MaxValue; // 65535
        #endregion

        #region 내부 필드 (Private Fields)
        private readonly ushort[] m_seenSequences = new ushort[DedupeRingCapacity];
        private readonly BufferedCandidate[] m_candidateBuffer = new BufferedCandidate[MaxBufferedCandidates];

        private ushort m_currentAttempt;
        private int m_seenCount;
        private int m_seenWriteIndex;
        private int m_candidateCount;
        private bool m_isRemoteDescriptionSet;
        private bool m_isAttemptExhausted;
        #endregion

        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 현재 활성 attempt 번호를 반환한다(아직 시그널이 없으면 0).
        /// [작성자]: 윤승종
        /// </summary>
        public ushort CurrentAttempt => m_currentAttempt;

        /// <summary>
        /// [기능]: 현재 attempt에서 원격 SDP(Offer/Answer)가 적용되었는지 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsRemoteDescriptionSet => m_isRemoteDescriptionSet;

        /// <summary>
        /// [기능]: 현재 버퍼에 대기 중인 원격 ICE Candidate 개수를 반환한다(최대 32).
        /// [작성자]: 윤승종
        /// </summary>
        public int BufferedCandidateCount => m_candidateCount;

        /// <summary>
        /// [기능]: u16 attempt 번호(65535) 소진 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsAttemptExhausted => m_isAttemptExhausted;
        #endregion

        #region Attempt 발급 및 시그널 중복 제거 (Attempt Management and Deduplication)
        /// <summary>
        /// [기능]: 로컬에서 새 PeerConnection 시도(attempt+1)를 시작한다.
        ///         현재 attempt가 이미 65535(ushort.MaxValue)에 도달한 경우 wrap-around를 금지하고 false(IsAttemptExhausted=true)를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryBeginNextLocalAttempt(out ushort nextAttempt)
        {
            nextAttempt = 0;
            if (m_isAttemptExhausted)
            {
                return false;
            }

            if (m_currentAttempt == MaxAttemptValue)
            {
                m_isAttemptExhausted = true;
                return false;
            }

            m_currentAttempt = (ushort)(m_currentAttempt + 1);
            ResetCurrentAttemptBuffers();
            nextAttempt = m_currentAttempt;
            return true;
        }

        /// <summary>
        /// [기능]: 테스트 또는 초기 상태 설정을 위해 현재 attempt 번호를 지정한다(0 또는 단조 감소 금지).
        /// [작성자]: 윤승종
        /// </summary>
        public bool TrySeedAttempt(ushort attempt)
        {
            if (attempt == 0 || attempt < m_currentAttempt || m_isAttemptExhausted)
            {
                return false;
            }

            if (attempt > m_currentAttempt)
            {
                m_currentAttempt = attempt;
                ResetCurrentAttemptBuffers();
            }

            return true;
        }

        /// <summary>
        /// [기능]: 수신한 시그널의 (attempt, seq)를 검사한다.
        ///         - attempt == 0 이거나 attempt < CurrentAttempt 이면 StaleAttempt로 폐기한다(wrap 비교 금지).
        ///         - attempt > CurrentAttempt 이면 이전 attempt의 중복 링과 candidate 버퍼를 모두 비우고 NewAttempt를 반환한다.
        ///         - attempt == CurrentAttempt 이면 고정 크기 링(64)에서 seq 중복을 검사해 중복이면 Duplicate, 처음 본 seq이면 역순이어도 수락(Accepted)한다.
        /// [작성자]: 윤승종
        /// </summary>
        public SignalAcceptStatus TryAcceptSignal(ushort attempt, ushort sequence)
        {
            if (m_isAttemptExhausted)
            {
                return SignalAcceptStatus.AttemptExhausted;
            }

            if (attempt == 0 || attempt < m_currentAttempt)
            {
                return SignalAcceptStatus.StaleAttempt;
            }

            if (attempt > m_currentAttempt)
            {
                m_currentAttempt = attempt;
                ResetCurrentAttemptBuffers();
                RecordSequence(sequence);
                return SignalAcceptStatus.NewAttempt;
            }

            if (ContainsSequence(sequence))
            {
                return SignalAcceptStatus.Duplicate;
            }

            RecordSequence(sequence);
            return SignalAcceptStatus.Accepted;
        }
        #endregion

        #region Candidate 버퍼링 및 드레인 (Candidate Buffering and Drain)
        /// <summary>
        /// [기능]: Trickle ICE Candidate 도착 시 원격 SDP 적용 여부에 따라 즉시 적용 또는 최대 32개 버퍼 보관을 결정한다.
        ///         - attempt가 현재 활성 attempt와 다르면 RejectedStaleAttempt를 반환한다.
        ///         - 원격 SDP가 이미 적용되었으면 ApplyImmediately를 반환한다.
        ///         - 원격 SDP 적용 전이면 버퍼에 추가하며, 32개를 초과하면 RejectedOverflow를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public CandidateBufferStatus TryBufferOrAcceptCandidate(
            ushort attempt,
            string mid,
            string candidate)
        {
            if (m_isAttemptExhausted || attempt == 0 || m_currentAttempt == 0 || attempt != m_currentAttempt)
            {
                return CandidateBufferStatus.RejectedStaleAttempt;
            }

            if (string.IsNullOrEmpty(candidate))
            {
                return CandidateBufferStatus.RejectedInvalid;
            }

            if (m_isRemoteDescriptionSet)
            {
                return CandidateBufferStatus.ApplyImmediately;
            }

            if (m_candidateCount >= MaxBufferedCandidates)
            {
                return CandidateBufferStatus.RejectedOverflow;
            }

            m_candidateBuffer[m_candidateCount] = new BufferedCandidate(attempt, mid, candidate);
            m_candidateCount++;
            return CandidateBufferStatus.Buffered;
        }

        /// <summary>
        /// [기능]: 현재 attempt의 원격 SDP(Offer/Answer) 적용 완료를 표시하고, 대기 중이던 Candidate들을 순서대로 destination으로 꺼낸다.
        ///         destination의 길이가 0이면 대기 중인 Candidate를 지우지 않고 그대로 보존한 채 0을 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public int MarkRemoteDescriptionSetAndDrainCandidates(Span<BufferedCandidate> destination)
        {
            if (m_currentAttempt == 0 || m_isAttemptExhausted)
            {
                return 0;
            }

            m_isRemoteDescriptionSet = true;
            if (destination.Length == 0 || m_candidateCount == 0)
            {
                return 0;
            }

            int countToCopy = m_candidateCount <= destination.Length ? m_candidateCount : destination.Length;
            for (int i = 0; i < countToCopy; i++)
            {
                destination[i] = m_candidateBuffer[i];
                m_candidateBuffer[i] = default;
            }

            int remaining = m_candidateCount - countToCopy;
            for (int i = 0; i < remaining; i++)
            {
                m_candidateBuffer[i] = m_candidateBuffer[countToCopy + i];
                m_candidateBuffer[countToCopy + i] = default;
            }

            m_candidateCount = remaining;
            return countToCopy;
        }
        #endregion

        #region 내부 헬퍼 (Private Helpers)
        /// <summary>
        /// [기능]: 현재 attempt 교체 시 시퀀스 링과 Candidate 버퍼, 원격 SDP 플래그를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ResetCurrentAttemptBuffers()
        {
            m_seenCount = 0;
            m_seenWriteIndex = 0;
            for (int i = 0; i < m_candidateCount; i++)
            {
                m_candidateBuffer[i] = default;
            }

            m_candidateCount = 0;
            m_isRemoteDescriptionSet = false;
        }

        /// <summary>
        /// [기능]: 현재 attempt의 고정 크기 링(64)에 지정 시퀀스가 이미 존재하는지 확인한다.
        /// [작성자]: 윤승종
        /// </summary>
        private bool ContainsSequence(ushort sequence)
        {
            for (int i = 0; i < m_seenCount; i++)
            {
                if (m_seenSequences[i] == sequence)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// [기능]: 현재 attempt의 고정 크기 링(64)에 시퀀스를 기록한다(가득 차면 가장 오래된 슬롯 덮어쓰기).
        /// [작성자]: 윤승종
        /// </summary>
        private void RecordSequence(ushort sequence)
        {
            m_seenSequences[m_seenWriteIndex] = sequence;
            m_seenWriteIndex = (m_seenWriteIndex + 1) % DedupeRingCapacity;
            if (m_seenCount < DedupeRingCapacity)
            {
                m_seenCount++;
            }
        }
        #endregion
    }
}

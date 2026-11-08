namespace Semari.Adapters.P2P.Wire
{
    /// <summary>
    /// [기능]: DataChannel 채널별 u16 시퀀스 번호의 RFC 1982 serial 산술 비교 및 송수신 카운터.
    ///         65535 -> 0 wrap-around를 안전하게 비교하며, state 채널의 latest-wins 판정과 ctrl 중복 감지를 담당한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SequenceNumber
    {
        #region 상수 (Constants)
        public const ushort HalfRing = 32768;
        #endregion

        #region 내부 필드 (Private Fields)
        private ushort m_nextCtrlSend;
        private ushort m_nextStateSend;
        private ushort m_lastReceivedCtrl;
        private ushort m_lastReceivedState;
        private bool m_hasReceivedCtrl;
        private bool m_hasReceivedState;
        #endregion

        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 다음에 발급될 ctrl 채널 송신 시퀀스 번호를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public ushort NextCtrlSend => m_nextCtrlSend;

        /// <summary>
        /// [기능]: 다음에 발급될 state 채널 송신 시퀀스 번호를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public ushort NextStateSend => m_nextStateSend;

        /// <summary>
        /// [기능]: 마지막으로 수락한 state 채널 수신 시퀀스 번호를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public ushort LastReceivedState => m_lastReceivedState;

        /// <summary>
        /// [기능]: 마지막으로 수락한 ctrl 채널 수신 시퀀스 번호를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public ushort LastReceivedCtrl => m_lastReceivedCtrl;
        #endregion

        #region 정적 비교 (Static Comparison)
        /// <summary>
        /// [기능]: candidate가 baseline보다 더 새로운 시퀀스인지 u16 serial 산술로 판정한다.
        ///         d = (ushort)(candidate - baseline)에 대해 d != 0 && d < 32768 일 때 true를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool IsNewer(ushort candidate, ushort baseline)
        {
            ushort diff = unchecked((ushort)(candidate - baseline));
            return diff != 0 && diff < HalfRing;
        }
        #endregion

        #region 카운터 제어 (Counter Operations)
        /// <summary>
        /// [기능]: 지정한 채널의 다음 송신 시퀀스 번호를 발급하고 1 증가시킨다(65535 -> 0 wrap).
        /// [작성자]: 윤승종
        /// </summary>
        public ushort NextSend(WireChannel channel)
        {
            if (channel == WireChannel.State)
            {
                ushort current = m_nextStateSend;
                m_nextStateSend = unchecked((ushort)(m_nextStateSend + 1));
                return current;
            }
            else
            {
                ushort current = m_nextCtrlSend;
                m_nextCtrlSend = unchecked((ushort)(m_nextCtrlSend + 1));
                return current;
            }
        }

        /// <summary>
        /// [기능]: state 채널에서 수신한 시퀀스가 마지막 수락값보다 최신인지 확인하고, 최신이면 갱신 후 true를 반환한다(latest-wins).
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryAcceptState(ushort incomingSeq)
        {
            if (!m_hasReceivedState)
            {
                m_hasReceivedState = true;
                m_lastReceivedState = incomingSeq;
                return true;
            }

            if (!IsNewer(incomingSeq, m_lastReceivedState))
            {
                return false;
            }

            m_lastReceivedState = incomingSeq;
            return true;
        }

        /// <summary>
        /// [기능]: ctrl 채널에서 수신한 시퀀스의 중복/역전을 검사하고, 새 시퀀스이면 갱신 후 true를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryAcceptControl(ushort incomingSeq)
        {
            if (!m_hasReceivedCtrl)
            {
                m_hasReceivedCtrl = true;
                m_lastReceivedCtrl = incomingSeq;
                return true;
            }

            if (!IsNewer(incomingSeq, m_lastReceivedCtrl))
            {
                return false;
            }

            m_lastReceivedCtrl = incomingSeq;
            return true;
        }

        /// <summary>
        /// [기능]: 모든 송수신 시퀀스 상태를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Reset()
        {
            m_nextCtrlSend = 0;
            m_nextStateSend = 0;
            m_lastReceivedCtrl = 0;
            m_lastReceivedState = 0;
            m_hasReceivedCtrl = false;
            m_hasReceivedState = false;
        }
        #endregion
    }
}

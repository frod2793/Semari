using System;

namespace Semari.Adapters.P2P.Rtc.Browser
{
    /// <summary>
    /// [기능]: 브라우저 탭 가시성(visibilitychange) 상태를 보관하고, SemariRtc.jslib가 폴링 큐를 통해
    ///         전달한 RtcEventKind.VisibilityChanged 이벤트를 해석·추적하는 어댑터 보조 클래스(설계 §6.3, 계획 §5.4).
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class BrowserVisibility
    {
        #region 내부 필드 (Private Fields)
        private bool m_isWatching;
        private bool m_isVisible = true;
        #endregion

        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 브라우저 가시성 감시가 활성화되어 있는지 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsWatching => m_isWatching;

        /// <summary>
        /// [기능]: 마지막으로 관측된 브라우저 탭 가시성 상태(true=표시 중, false=숨김/비활성)를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsVisible => m_isVisible;
        #endregion

        #region 이벤트 (Events)
        /// <summary>
        /// [기능]: 폴링 큐에서 RtcEventKind.VisibilityChanged 이벤트가 관측되어 가시성이 변경될 때 발생한다.
        ///         구독자는 BrowserRtcDriver/P2PLinkHub의 Dispose 수명과 짝을 맞춰 해제해야 한다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action<bool> VisibilityChanged;
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 가시성 감시 시작 상태를 표시하고 초기 가시성 값을 설정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void MarkWatchingStarted(bool initialVisible = true)
        {
            m_isWatching = true;
            m_isVisible = initialVisible;
        }

        /// <summary>
        /// [기능]: 가시성 감시 중지 상태를 표시하고 구독 참조를 정리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void StopAndClearSubscribers()
        {
            m_isWatching = false;
            VisibilityChanged = null;
        }

        /// <summary>
        /// [기능]: IRtcDriver.TryPollEvent에서 꺼낸 RtcEvent가 VisibilityChanged이면 내부 상태를 갱신하고
        ///         구독자에게 알린 뒤 true를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryProcessPolledEvent(in RtcEvent rtcEvent, out bool isVisible)
        {
            if (rtcEvent.Kind != RtcEventKind.VisibilityChanged)
            {
                isVisible = m_isVisible;
                return false;
            }

            bool previous = m_isVisible;
            m_isVisible = rtcEvent.IsVisible;
            isVisible = m_isVisible;

            if (previous != m_isVisible)
            {
                VisibilityChanged?.Invoke(m_isVisible);
            }

            return true;
        }
        #endregion
    }
}

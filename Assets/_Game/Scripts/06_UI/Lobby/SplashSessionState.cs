namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 애플리케이션 실행 세션의 스플래시 재생 여부를 관리합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SplashSessionState
    {
        private bool m_hasBegun;

        /// <summary>
        /// [기능]: 최초 호출에만 스플래시 재생 권한을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <returns>이번 호출이 최초 재생이면 true, 이미 소비했으면 false입니다.</returns>
        public bool TryBeginSplash()
        {
            if (m_hasBegun)
            {
                return false;
            }

            m_hasBegun = true;
            return true;
        }
    }
}

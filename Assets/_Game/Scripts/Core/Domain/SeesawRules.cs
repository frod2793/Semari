namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 시소 햄스터 발사 조건을 판정하는 순수 함수 모음(사양서 v0.1 6쪽).
    ///         고정핀 해제 + 햄스터 지정 위치 착석 + 반대쪽 하중 5.5 MU 이상이면 발사, 최고점 +2.30 m.
    /// [작성자]: 윤승종
    /// </summary>
    public static class SeesawRules
    {
        #region 상수 (Constants)
        /// <summary>발사 최고점(좌석 기준, m).</summary>
        public const float LaunchApex = 2.30f;
        /// <summary>반대쪽에 필요한 하중(MU).</summary>
        public const float LaunchLoad = 5.5f;
        #endregion

        /// <summary>
        /// [기능]: 세 조건이 모두 맞을 때만 발사를 허용한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanLaunch(bool isPinReleased, bool isHamsterOnSeat, float oppositeLoad)
        {
            return isPinReleased && isHamsterOnSeat && oppositeLoad >= LaunchLoad - 0.0001f;
        }
    }
}

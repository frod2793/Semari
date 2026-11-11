namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 무게 발판 작동과 유리 바닥 파손을 MU 하중으로 판정하는 순수 함수 모음(사양서 v0.1 5쪽).
    /// [작성자]: 윤승종
    /// </summary>
    public static class PressureRules
    {
        #region 상수 (Constants)
        /// <summary>일반 무게 발판 작동 하중(MU).</summary>
        public const float NormalPlateThreshold = 2.5f;
        /// <summary>무거운 발판 작동 하중(MU).</summary>
        public const float HeavyPlateThreshold = 5.5f;
        /// <summary>유리 바닥 파손 하중(MU).</summary>
        public const float GlassBreakThreshold = 5.5f;
        /// <summary>유리 바닥이 깨지기까지 파손 하중이 유지되어야 하는 시간(초).</summary>
        public const float GlassBreakSeconds = 0.15f;
        /// <summary>하중·시간 경계 비교의 부동소수 허용 오차.</summary>
        private const float Epsilon = 0.0001f;
        #endregion

        #region 판정 (Rule Evaluation)
        /// <summary>
        /// [기능]: 하중이 발판 임계값 이상이면 작동(누르는 동안만)으로 판정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool IsPlateActive(float load, float threshold)
        {
            return threshold > 0 && load >= threshold - Epsilon;
        }
        #endregion

        #region 유리 타이머 (Glass Timer)
        /// <summary>
        /// [기능]: 파손 하중이 연속으로 0.15초 유지되면 파손을 고정하는 고정 스텝 타이머. 하중이 빠지면 0부터 다시 잰다. 값 타입이라 할당이 없다.
        /// [작성자]: 윤승종
        /// </summary>
        public struct GlassTimer
        {
            private float m_heldSeconds;
            private bool m_isBroken;

            /// <summary>파손 여부. 한 번 깨지면 리트라이 재로드 전까지 유지된다.</summary>
            public bool IsBroken => m_isBroken;

            /// <summary>
            /// [기능]: 한 스텝을 진행하고 파손 여부를 반환한다.
            /// [작성자]: 윤승종
            /// </summary>
            public bool Tick(float load, float deltaTime)
            {
                if (m_isBroken) { return true; }
                m_heldSeconds = load >= GlassBreakThreshold - Epsilon ? m_heldSeconds + deltaTime : 0;
                m_isBroken = m_heldSeconds >= GlassBreakSeconds - Epsilon;
                return m_isBroken;
            }
        }
        #endregion
    }
}

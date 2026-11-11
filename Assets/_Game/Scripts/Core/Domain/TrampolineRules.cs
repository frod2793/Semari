namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 트램폴린 3인 동시 반동 판정과 동물별 반동 높이를 계산하는 순수 함수 모음(사양서 v0.1 6쪽).
    ///         첫 착지에서 0.30초 창을 열고, 창 안에 3슬롯이 모두 착지하면 즉시 팀 반동, 창이 끝나면 일반 반동.
    /// [작성자]: 윤승종
    /// </summary>
    public static class TrampolineRules
    {
        #region 상수 (Constants)
        /// <summary>첫 착지 후 다른 동물 착지를 기다리는 최대 보류 시간(초).</summary>
        public const float HoldSeconds = 0.30f;
        /// <summary>세 슬롯 모두 착지한 마스크.</summary>
        public const int FullMask = 0b111;
        /// <summary>시간 경계 비교의 부동소수 허용 오차(초).</summary>
        private const float TimeEpsilon = 0.0001f;
        #endregion

        #region 조회 (Query Methods)
        /// <summary>
        /// [기능]: 3인 팀 반동 최고점(m). 강아지 2.45 / 고양이 3.10 / 햄스터 2.35, 그 외 0.
        /// [작성자]: 윤승종
        /// </summary>
        public static float TeamBounce(Animal animal)
        {
            switch (animal)
            {
                case Animal.Dog: return 2.45f;
                case Animal.Cat: return 3.10f;
                case Animal.Hamster: return 2.35f;
                default: return 0;
            }
        }

        /// <summary>
        /// [기능]: 일반 반동 최고점(m). 강아지 1.25 / 고양이 1.65 / 햄스터 1.30, 그 외 0.
        /// [작성자]: 윤승종
        /// </summary>
        public static float NormalBounce(Animal animal)
        {
            switch (animal)
            {
                case Animal.Dog: return 1.25f;
                case Animal.Cat: return 1.65f;
                case Animal.Hamster: return 1.30f;
                default: return 0;
            }
        }
        #endregion

        #region 보류 창 상태 (Hold Window)
        /// <summary>
        /// [기능]: 착지 보류 창을 고정 스텝 단위로 추적한다. 값 타입이라 할당이 없다.
        /// [작성자]: 윤승종
        /// </summary>
        public struct TrampolineState
        {
            private bool m_isOpen;
            private float m_elapsed;
            private int m_landedMask;

            /// <summary>
            /// [기능]: 이번 스텝 착지 슬롯 비트를 반영하고 반동 시점이면 true와 팀 여부·반동 대상 슬롯 마스크를 돌려준다. 발사 후 창은 닫힌다.
            /// [작성자]: 윤승종
            /// </summary>
            public bool Tick(int landedMask, float deltaTime, out bool isTeam, out int firedMask)
            {
                isTeam = false; firedMask = 0;
                landedMask &= FullMask;
                if (!m_isOpen)
                {
                    if (landedMask == 0) { return false; }
                    m_isOpen = true; m_elapsed = 0; m_landedMask = landedMask;
                }
                else
                {
                    m_elapsed += deltaTime;
                    m_landedMask |= landedMask;
                }

                if (m_landedMask == FullMask) { isTeam = true; }
                else if (m_elapsed < HoldSeconds - TimeEpsilon) { return false; }

                firedMask = m_landedMask;
                m_isOpen = false; m_elapsed = 0; m_landedMask = 0;
                return true;
            }
        }
        #endregion
    }
}

using System;

namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 사양서 v0.1의 이동감 규칙(이륙 속도·축별 가감속·경사·턱·점프 버퍼/유예)을 엔진 없이 계산하는 순수 함수 모음.
    /// [작성자]: 윤승종
    /// </summary>
    public static class AnimalMotion
    {
        #region 상수 (Constants)
        /// <summary>공통 중력(m/s²). 전역 설정은 ProjectSettings/DynamicsManager에 같은 값으로 둔다.</summary>
        public const float Gravity = 18f;
        /// <summary>공통 최대 보행 경사(도).</summary>
        public const float MaxSlopeDegrees = 40f;
        /// <summary>점프 입력 버퍼(초).</summary>
        public const float JumpBufferSeconds = 0.12f;
        /// <summary>발판 이탈 후 점프 유예(초).</summary>
        public const float CoyoteSeconds = 0.10f;
        /// <summary>시간 경계 비교의 부동소수 허용 오차(초).</summary>
        private const float TimeEpsilon = 0.0001f;
        #endregion

        #region 계산 (Calculations)
        /// <summary>
        /// [기능]: √(2gh) + g·dt/2. 고정 스텝 반암시적 적분의 최고점 손실(약 v·dt/2)을 보정한 이륙 속도를 반환한다.
        ///         fixedDeltaTime이 0이면 사양 표의 연속식 속도와 같다.
        /// [작성자]: 윤승종
        /// </summary>
        public static float JumpVelocity(float gravity, float apexHeight, float fixedDeltaTime)
        {
            if (gravity <= 0 || apexHeight <= 0) { return 0; }
            return (float)(Math.Sqrt(2.0 * gravity * apexHeight) + gravity * Math.Max(0, fixedDeltaTime) * 0.5);
        }

        /// <summary>
        /// [기능]: current를 target 쪽으로 최대 maxDelta만큼 선형 접근시킨다(축별 가감속에 사용).
        /// [작성자]: 윤승종
        /// </summary>
        public static float Approach(float current, float target, float maxDelta)
        {
            if (Math.Abs(target - current) <= maxDelta) { return target; }
            return current + Math.Sign(target - current) * maxDelta;
        }

        /// <summary>
        /// [기능]: 접지 법선의 y 성분이 최대 보행 경사 이내인지 판정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool IsWalkable(float groundNormalY, float maxSlopeDegrees)
        {
            return groundNormalY >= (float)Math.Cos(maxSlopeDegrees * Math.PI / 180.0) - 1e-5f;
        }

        /// <summary>
        /// [기능]: 앞쪽 턱 상승량이 자동으로 오를 수 있는 높이(0 초과, maxStep 이하)인지 판정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanStepUp(float rise, float maxStep)
        {
            return rise > 0.005f && rise <= maxStep + 1e-4f;
        }
        #endregion

        #region 점프 타이머 (Jump Timers)
        /// <summary>
        /// [기능]: 점프 입력 버퍼와 발판 이탈 유예를 고정 스텝 단위로 추적한다. 값 타입이라 할당이 없다.
        /// [작성자]: 윤승종
        /// </summary>
        public struct JumpTimers
        {
            private float m_sincePress;
            private float m_sinceGrounded;
            private bool m_isStarted;

            /// <summary>
            /// [기능]: 한 스텝을 진행하고 버퍼(0.12초)와 유예(0.10초)가 모두 남아 있으면 true를 반환하며 둘 다 소모한다.
            /// [작성자]: 윤승종
            /// </summary>
            public bool Tick(bool jumpPressed, bool isGrounded, float deltaTime)
            {
                if (!m_isStarted) { m_sincePress = float.PositiveInfinity; m_sinceGrounded = float.PositiveInfinity; m_isStarted = true; }
                m_sincePress = jumpPressed ? 0 : m_sincePress + deltaTime;
                m_sinceGrounded = isGrounded ? 0 : m_sinceGrounded + deltaTime;
                if (m_sincePress > JumpBufferSeconds + TimeEpsilon || m_sinceGrounded > CoyoteSeconds + TimeEpsilon) { return false; }
                m_sincePress = float.PositiveInfinity; m_sinceGrounded = float.PositiveInfinity;
                return true;
            }

            /// <summary>
            /// [기능]: 리스폰·탑승·플레이 종료 등 상태 단절 시 버퍼와 유예를 비운다.
            /// [작성자]: 윤승종
            /// </summary>
            public void Reset() { m_isStarted = false; }
        }
        #endregion
    }
}

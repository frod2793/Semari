namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 중력 시스템이 적용되는 모든 오브젝트(캐릭터, 물리 객체)가 구현해야 하는 인터페이스입니다.
    /// 중력 계수, 고정 중력 여부 등을 조회하여 물리 상호작용에 활용합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public interface IGravityObject
    {
        float GravityScale { get; }
        bool UseFixedGravity { get; }
        float FixedGravityValue { get; }
        float CurrentGravity { get; } // 최종 적용되는 중력값

        /// <summary>
        /// [기능]: 중력 계수를 변경합니다. (1.0 = 100%, 0.5 = 50%, 0 = 무중력)
        /// </summary>
        void SetGravityScale(float scale);
    }
}

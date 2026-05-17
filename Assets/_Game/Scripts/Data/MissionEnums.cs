namespace GW_Devpirot.Data
{
    /// <summary>
    /// [기능]: 미션의 장소 조건을 정의합니다.
    /// </summary>
    public enum EMissionPlace
    {
        None = 0,
        Top,        // {0} 위에서
        From,       // {0} 에서
        Everyone,   // 다 같이 모여서
        Anywhere    // 아무 장소에서
    }

    /// <summary>
    /// [기능]: 미션의 대상 조건을 정의합니다.
    /// </summary>
    public enum EMissionTarget
    {
        None = 0,
        Object,     // {0} 을 (오브젝트)
        Player,     // {0} 을 (플레이어)
        Anyone,     // 아무에게나
        Everyone    // 다 같이
    }

    /// <summary>
    /// [기능]: 미션의 행동 조건을 정의합니다.
    /// </summary>
    public enum EMissionBehavior
    {
        None = 0,
        Kick,       // 발차기
        Jump,       // 점프
        Put,        // 놓기
        Gaze        // 응시하기
    }

    /// <summary>
    /// [기능]: 미션의 추가 제약 조건을 정의합니다.
    /// </summary>
    public enum EMissionConstraint
    {
        None = 0,
        Time,       // {0} 초 이후에
        Except      // 단, {0} 제외
    }
}

namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 세션 생명주기 4상태. 전이 규칙은 SessionCoordinator가 소유한다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum SessionPhase
    {
        Offline,
        Connecting,
        InRoom,
        InLevel
    }
}

namespace Semari.Core.UseCases
{
    /// <summary>
    /// [기능]: UseCase 실행 결과. Rejected는 게이트 거절(Port 미호출)을 뜻한다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum SessionOperationResult
    {
        Success,
        Failed,
        Cancelled,
        Rejected,
        RoomCodeCollision
    }
}

namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 피어 간 P2P 데이터 링크의 연결 상태 표시용 열거형. SDP·ICE 등 프로토콜 세부 정보를 포함하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum LinkStatus : byte
    {
        None = 0,
        Connecting = 1,
        Direct = 2,
        Relayed = 3,
        Unstable = 4,
        Failed = 5,
        HostPaused = 6,
        Connected = 7
    }
}

namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 세션(방)의 현재 상태 스냅샷. Fusion 타입 없이 UI까지 전달되는 DTO.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct RoomState
    {
        #region 프로퍼티 (Properties)
        public string RoomCode { get; }
        public int PlayerCount { get; }
        public int MaxPlayers { get; }
        public bool IsHost { get; }
        #endregion

        /// <summary>
        /// [기능]: 모든 필드를 지정해 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        public RoomState(string roomCode, int playerCount, int maxPlayers, bool isHost)
        {
            RoomCode = roomCode;
            PlayerCount = playerCount;
            MaxPlayers = maxPlayers;
            IsHost = isHost;
        }
    }
}

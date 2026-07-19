namespace GW_Devpirot.Network
{
    /// <summary>
    /// [기능]: 네트워크 씬 전환 완료 후 적용할 방, 플레이어 및 연결 상태를 전달합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct NetworkSceneCompletionState
    {
        /// <summary>
        /// [기능]: 씬 전환 완료 후 적용할 방 진행 상태를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public RoomPhase RoomPhase { get; }

        /// <summary>
        /// [기능]: 씬 전환 완료 후 적용할 플레이어 방 상태를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public PlayerRoomState PlayerRoomState { get; }

        /// <summary>
        /// [기능]: 씬 전환 완료 후 적용할 네트워크 연결 상태를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public NetworkConnectionState NetworkConnectionState { get; }

        /// <summary>
        /// [기능]: 네트워크 씬 전환 완료 상태를 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 방, 플레이어 및 연결 상태 조합을 추가했습니다.
        /// </summary>
        public NetworkSceneCompletionState(
            RoomPhase roomPhase,
            PlayerRoomState playerRoomState,
            NetworkConnectionState networkConnectionState)
        {
            RoomPhase = roomPhase;
            PlayerRoomState = playerRoomState;
            NetworkConnectionState = networkConnectionState;
        }
    }

    /// <summary>
    /// [기능]: 활성 씬 인덱스를 네트워크 씬 전환 완료 상태로 변환합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class NetworkSceneTransitionPolicy
    {
        /// <summary>
        /// [기능]: 활성 씬이 로비 또는 게임 씬인지 판정하고 대응하는 완료 상태를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중복 설정을 거부하고 로비 및 게임 씬의 완료 상태를 정의했습니다.
        /// </summary>
        public static bool TryResolveCompletion(
            int activeSceneIndex,
            int lobbySceneIndex,
            int gameSceneIndex,
            out NetworkSceneCompletionState state)
        {
            state = default;
            if (lobbySceneIndex == gameSceneIndex)
            {
                return false;
            }

            if (activeSceneIndex == gameSceneIndex)
            {
                state = new NetworkSceneCompletionState(
                    RoomPhase.InGame,
                    PlayerRoomState.SceneLoaded,
                    NetworkConnectionState.InGame);
                return true;
            }

            if (activeSceneIndex == lobbySceneIndex)
            {
                state = new NetworkSceneCompletionState(
                    RoomPhase.Waiting,
                    PlayerRoomState.ProfileReady,
                    NetworkConnectionState.RoomWaiting);
                return true;
            }

            return false;
        }
    }
}

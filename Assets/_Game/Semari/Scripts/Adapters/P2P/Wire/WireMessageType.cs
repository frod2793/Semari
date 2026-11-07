namespace Semari.Adapters.P2P.Wire
{
    /// <summary>
    /// [기능]: 공통 DataChannel wire 메시지 타입 번호(설계 §4 고정).
    /// [작성자]: 윤승종
    /// </summary>
    public enum WireMessageType : byte
    {
        None = 0,

        // 핸드셰이크 (ctrl)
        Hello = 1,
        Welcome = 2,
        Reject = 3,

        // 로비 (ctrl, 기존 LobbyWireCodec 바이트 재사용)
        LobbySelect = 10,
        LobbyReady = 11,
        LobbySnapshot = 12,
        Nickname = 13,
        SwapRequest = 14,
        SwapReply = 15,
        StageVote = 16,
        UiSnapshot = 17,
        LoadingReadyStatus = 18,

        // 레벨 전환 및 공유 상태 (ctrl)
        LevelLoad = 20,
        SceneReady = 21,
        SceneLoadFailed = 22,
        LevelBegin = 23,
        LevelState = 24,
        RequestRestart = 25,
        RequestReturnToRoom = 26,
        ReturnToRoom = 27,

        // 생존 신호 및 재동기화 (ctrl)
        Heartbeat = 30,
        ResyncRequest = 31,

        // 실시간 입력 및 물리 스냅숏 (state)
        Input = 40,
        Snapshot = 41,
        EmojiRequest = 42,
        EmojiEvent = 43
    }
}

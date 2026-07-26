namespace GW_Devpirot.Minimap
{
    /// <summary>
    /// [기능]: 미니맵에 표시할 플레이어의 월드 상태를 나타냅니다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct MinimapWorldPlayerState
    {
        public float WorldX { get; }
        public float WorldZ { get; }
        public float HeadingDegrees { get; }
        public bool IsLocalPlayer { get; }
        public bool IsActive { get; }

        /// <summary>
        /// [기능]: 플레이어의 월드 위치, 방향, 권한 및 활성 상태를 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 미니맵 월드 플레이어 상태 계약을 추가합니다.
        /// </summary>
        public MinimapWorldPlayerState(
            float worldX,
            float worldZ,
            float headingDegrees,
            bool isLocalPlayer,
            bool isActive)
        {
            WorldX = worldX;
            WorldZ = worldZ;
            HeadingDegrees = headingDegrees;
            IsLocalPlayer = isLocalPlayer;
            IsActive = isActive;
        }
    }

    /// <summary>
    /// [기능]: 미니맵에 필요한 플레이어 및 출구 월드 상태를 제공합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public interface IMinimapWorldStateSource
    {
        /// <summary>
        /// [기능]: 호출자가 제공한 버퍼에 플레이어 상태를 기록하고 로컬 플레이어 상태를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 플레이어 상태 캡처 계약을 추가합니다.
        /// </summary>
        int CapturePlayers(
            MinimapWorldPlayerState[] destination,
            out MinimapWorldPlayerState localPlayer);

        /// <summary>
        /// [기능]: 출구의 월드 X/Z 좌표를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 출구 월드 좌표 조회 계약을 추가합니다.
        /// </summary>
        bool TryGetExitWorldPosition(out float worldX, out float worldZ);
    }
}

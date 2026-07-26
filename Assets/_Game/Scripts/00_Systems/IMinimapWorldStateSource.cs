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
        /// <returns>
        /// <paramref name="destination"/>에 기록된 개수이며 버퍼 길이를 초과하지 않습니다.
        /// 버퍼가 가득 차도 <paramref name="localPlayer"/> 탐색 결과는 별도로 보존하며,
        /// 로컬 플레이어가 없으면 기본값을 반환합니다.
        /// </returns>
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
        /// <returns>
        /// <see langword="true"/>이면 반환 좌표가 유효하며,
        /// <see langword="false"/>이면 반환 좌표를 사용하지 않습니다.
        /// </returns>
        bool TryGetExitWorldPosition(out float worldX, out float worldZ);
    }
}

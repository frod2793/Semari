namespace GW_Devpirot.Data
{
    /// <summary>
    /// [기능]: 미니맵에 표시할 네트워크 객체의 월드 좌표를 전달합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public struct MinimapMarkerDTO
    {
        public float WorldX;
        public float WorldZ;
        public bool IsLocalPlayer;
        public bool IsActive;
    }

    /// <summary>
    /// [기능]: 플레이어 중심 미니맵이 사용하는 로컬 플레이어의 월드 위치와 방향을 전달합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public struct MinimapFrameDTO
    {
        public bool HasLocalPlayer;
        public float LocalWorldX;
        public float LocalWorldZ;
        public float LocalHeadingDegrees;
    }

    /// <summary>
    /// [기능]: 탈출 마커의 표시 여부와 월드 좌표를 전달합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public struct MinimapExitMarkerDTO
    {
        public bool IsVisible;
        public bool HasWorldPosition;
        public float WorldX;
        public float WorldZ;
    }

    /// <summary>
    /// [기능]: 핫바 슬롯 쿨다운 상태를 전달합니다.
    /// </summary>
    public struct HotbarCooldownDTO
    {
        public int SlotIndex;
        public float RemainingRatio;
    }
}

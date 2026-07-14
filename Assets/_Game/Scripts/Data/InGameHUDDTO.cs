namespace GW_Devpirot.Data
{
    /// <summary>
    /// [기능]: 미니맵에 표시할 네트워크 객체의 정규화 좌표를 전달합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public struct MinimapMarkerDTO
    {
        public float NormalizedX;
        public float NormalizedY;
        public bool IsLocalPlayer;
        public bool IsActive;
    }

}

namespace Semari.Adapters.P2P.Rtc
{
    /// <summary>
    /// [기능]: WebRTC PeerConnection 생성 설정 DTO.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct RtcPeerConfig
    {
        #region 필드 (Fields)
        public readonly RtcIceServer[] IceServers;
        public readonly bool ForceRelay;
        #endregion

        /// <summary>
        /// [기능]: ICE 서버 목록과 강제 relay(TURN 전용) 여부를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public RtcPeerConfig(RtcIceServer[] iceServers, bool forceRelay = false)
        {
            IceServers = iceServers;
            ForceRelay = forceRelay;
        }
    }
}

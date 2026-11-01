namespace Semari.Adapters.P2P.Rtc
{
    /// <summary>
    /// [기능]: SDP(Session Description Protocol) 설명 종류.
    /// [작성자]: 윤승종
    /// </summary>
    public enum RtcSdpKind : byte
    {
        Offer = 0,
        Answer = 1
    }

    /// <summary>
    /// [기능]: WebRTC PeerConnection 연결 상태.
    /// [작성자]: 윤승종
    /// </summary>
    public enum RtcPeerState : byte
    {
        New = 0,
        Connecting = 1,
        Connected = 2,
        Disconnected = 3,
        Failed = 4,
        Closed = 5
    }

    /// <summary>
    /// [기능]: 드라이버 폴링 큐에서 꺼내는 WebRTC 이벤트 종류.
    /// [작성자]: 윤승종
    /// </summary>
    public enum RtcEventKind : byte
    {
        None = 0,
        LocalOffer = 1,
        LocalAnswer = 2,
        LocalCandidate = 3,
        IceGatheringDone = 4,
        PeerState = 5,
        ChannelOpen = 6,
        ChannelClosed = 7,
        Message = 8,
        BufferedLow = 9,
        VisibilityChanged = 10
    }

    /// <summary>
    /// [기능]: IRtcDriver.TryPollEvent로 메인 스레드에서 폴링하는 단일 WebRTC 이벤트 DTO.
    ///         풀(pull) 모델 수명 규칙: Message 등 바이너리 페이로드는 호출자가 TryPollEvent에 전달한
    ///         caller-owned Span 버퍼의 [0..PayloadLength) 구간에 복사되며, 해당 폴링 처리 범위 밖으로
    ///         버퍼 참조나 슬라이스를 보관해서는 안 된다(다음 TryPollEvent 호출 시 덮어써짐).
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct RtcEvent
    {
        #region 필드 (Fields)
        public readonly RtcEventKind Kind;
        public readonly int Peer;
        public readonly byte Channel;
        public readonly RtcPeerState PeerState;
        public readonly int PayloadLength;
        public readonly string Sdp;
        public readonly string Candidate;
        public readonly string Mid;
        public readonly bool IsVisible;
        #endregion

        /// <summary>
        /// [기능]: 폴링된 WebRTC 이벤트 데이터를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public RtcEvent(
            RtcEventKind kind,
            int peer,
            byte channel = 0,
            RtcPeerState peerState = RtcPeerState.New,
            int payloadLength = 0,
            string sdp = null,
            string candidate = null,
            string mid = null,
            bool isVisible = true)
        {
            Kind = kind;
            Peer = peer;
            Channel = channel;
            PeerState = peerState;
            PayloadLength = payloadLength;
            Sdp = sdp;
            Candidate = candidate;
            Mid = mid;
            IsVisible = isVisible;
        }
    }
}

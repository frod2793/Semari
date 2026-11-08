using System;

namespace Semari.Adapters.P2P.Rtc
{
    /// <summary>
    /// [기능]: 네이티브(libdatachannel) 및 브라우저(.jslib) WebRTC DataChannel 백엔드 공통 드라이버 경계.
    ///         Adapters 계층 내부 전용이며 Core·Presentation에 노출하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public interface IRtcDriver : IDisposable
    {
        /// <summary>
        /// [기능]: 지정한 설정으로 로컬 PeerConnection과 negotiated 채널(0=ctrl, 1=state)을 생성한다.
        ///         성공 시 양수 로컬 peer handle(>0), 실패 시 -1을 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        int CreatePeer(in RtcPeerConfig config);

        /// <summary>
        /// [기능]: 원격 피어의 SDP(Offer 또는 Answer)를 적용한다.
        /// [작성자]: 윤승종
        /// </summary>
        void SetRemoteDescription(int peer, RtcSdpKind kind, string sdp);

        /// <summary>
        /// [기능]: 원격 피어의 Trickle ICE 후보를 추가한다.
        /// [작성자]: 윤승종
        /// </summary>
        void AddRemoteCandidate(int peer, string candidate, string mid);

        /// <summary>
        /// [기능]: 호스트(offerer)에서 로컬 SDP Offer 생성을 요청한다. 결과는 LocalOffer 이벤트로 폴링된다.
        /// [작성자]: 윤승종
        /// </summary>
        void CreateOffer(int peer);

        /// <summary>
        /// [기능]: 클라이언트(answerer)에서 원격 Offer 적용 후 로컬 SDP Answer 생성을 요청한다. 결과는 LocalAnswer 이벤트로 폴링된다.
        /// [작성자]: 윤승종
        /// </summary>
        void CreateAnswer(int peer);

        /// <summary>
        /// [기능]: 지정한 피어와 DataChannel(0=ctrl, 1=state)로 바이너리 페이로드를 전송한다.
        /// [작성자]: 윤승종
        /// </summary>
        bool Send(int peer, byte channel, ReadOnlySpan<byte> payload);

        /// <summary>
        /// [기능]: 지정한 피어·채널의 현재 송신 대기 버퍼 바이트 수(bufferedAmount)를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        int GetBufferedAmount(int peer, byte channel);

        /// <summary>
        /// [기능]: 실제 선택된 ICE 후보 쌍이 relay를 사용하는지 조회한다. 미관측·조회 실패는 false를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        bool TryGetSelectedPairIsRelay(int peer, out bool isRelay);

        /// <summary>
        /// [기능]: 지정한 로컬 peer handle의 연결을 닫고 자원을 정리한다.
        /// [작성자]: 윤승종
        /// </summary>
        void ClosePeer(int peer);

        /// <summary>
        /// [기능]: 메인 스레드 Update에서만 호출하여 고정 용량 큐의 다음 이벤트를 꺼낸다.
        ///         바이너리 페이로드는 호출자 소유 payloadBuffer의 [0..ev.PayloadLength) 구간에 복사되며,
        ///         호출자는 이번 폴링 처리 후 해당 버퍼 슬라이스를 보관하지 않아야 한다.
        /// [작성자]: 윤승종
        /// </summary>
        bool TryPollEvent(out RtcEvent ev, Span<byte> payloadBuffer);
    }
}

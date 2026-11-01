using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Semari.Adapters.P2P.Wire;
using UnityEngine;

namespace Semari.Adapters.P2P.Rtc.Browser
{
    /// <summary>
    /// [기능]: WebGL 브라우저 RTCPeerConnection + negotiated RTCDataChannel(0=ctrl, 1=state) 백엔드의
    ///         IRtcDriver 구현체(설계 §2.4·§4·§6.3, 계획 §5.4).
    ///         - JS→C# 직접 콜백(dynCall)을 전혀 사용하지 않고, SemariRtc.jslib 내부의 고정 상한 큐(1024개 이벤트 / 1 MiB 페이로드)를
    ///           메인 스레드 TryPollEvent에서 24바이트 고정 헤더 + 가변 본문 프레이밍으로 직접 Poll하여
    ///           C# 측 중복 RtcEventQueue 복사를 생략한다.
    ///         - 메인의 N3b/N4 통합 시퀀스 소유권 계약(msg_9a65438d040b)에 따라 WebGL에서는 JS가 피어·채널별
    ///           최종 송신 시퀀스 카운터(nextCtrlSeq, nextStateSeq)를 단독 소유하여, C# Send 시 피어별 사전 할당
    ///           송신 스크래치 복사본(호출자 ReadOnlySpan/HEAPU8 원본 불변)과 JS 백그라운드 Heartbeat 모두에
    ///           동일 카운터를 적용하며, JS Heartbeat는 첫 유효 C# Hello(1)/Welcome(2) 송신에서 비영 sessionEpoch를
    ///           확보한 뒤에만 시작된다(epoch=0 임의 Heartbeat 금지).
    ///         - 비-WebGL(Editor·Standalone) 환경에서는 브라우저 API 부재를 명시적으로 실패(-1/false) 처리하되
    ///           예외나 크래시 없이 활성 NativeRtcDriver 경로에 영향을 주지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class BrowserRtcDriver : IRtcDriver
    {
        #region 상수 (Constants)
        public const int PollFrameHeaderBytes = 24;
        public const int MaxPollVarPayloadBytes = 32 * 1024;
        public const int ScratchBufferCapacity = PollFrameHeaderBytes + MaxPollVarPayloadBytes;
        public const int DefaultJsHeartbeatIntervalMs = 1000;
        #endregion

        #region 내부 필드 (Private Fields)
        private readonly byte[] m_pollScratchBuffer = new byte[ScratchBufferCapacity];
        private readonly byte[] m_sendScratchBuffer = new byte[WireHeader.MaxControlMessageBytes];
        private readonly HashSet<int> m_activePeers = new HashSet<int>();
        private readonly BrowserVisibility m_visibility = new BrowserVisibility();
        private GCHandle m_pollScratchHandle;
        private GCHandle m_sendScratchHandle;
        private IntPtr m_pollScratchPtr;
        private IntPtr m_sendScratchPtr;
        private bool m_isDisposed;
        private bool m_loggedUnsupportedPlatformWarning;
        #endregion

        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 브라우저 가시성 상태 추적 및 이벤트 전달 객체를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public BrowserVisibility Visibility => m_visibility;

        /// <summary>
        /// [기능]: 현재 런타임이 WebGL 브라우저 브리지를 지원하는지 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsSupportedPlatform
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return true;
#else
                return false;
#endif
            }
        }
        #endregion

        #region 생성자 및 초기화 (Constructors and Initialization)
        /// <summary>
        /// [기능]: 고정 수신·송신 스크래치 버퍼를 고정(pin)하고 WebGL 환경이면 가시성 감시를 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        public BrowserRtcDriver()
        {
            m_pollScratchHandle = GCHandle.Alloc(m_pollScratchBuffer, GCHandleType.Pinned);
            m_sendScratchHandle = GCHandle.Alloc(m_sendScratchBuffer, GCHandleType.Pinned);
            m_pollScratchPtr = m_pollScratchHandle.AddrOfPinnedObject();
            m_sendScratchPtr = m_sendScratchHandle.AddrOfPinnedObject();

#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                SemariRtc_StartVisibilityWatch();
                m_visibility.MarkWatchingStarted(true);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BrowserRtcDriver] 브라우저 가시성 감시 시작 중 예외가 발생했습니다: {ex.Message}");
            }
#endif
        }
        #endregion

        #region IRtcDriver 구현 (IRtcDriver Implementation)
        /// <summary>
        /// [기능]: 지정한 설정으로 브라우저 RTCPeerConnection과 negotiated 채널(0=ctrl, 1=state)을 생성한다.
        ///         비-WebGL 환경이거나 생성 실패 시 -1을 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public int CreatePeer(in RtcPeerConfig config)
        {
            if (m_isDisposed)
            {
                return -1;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            string configJson = BuildConfigJson(in config);
            int byteCount = Encoding.UTF8.GetByteCount(configJson);
            if (byteCount <= 0 || byteCount > m_sendScratchBuffer.Length)
            {
                Debug.LogWarning("[BrowserRtcDriver] 피어 설정 JSON 길이가 허용 범위를 초과했습니다.");
                return -1;
            }

            int encodedLen = Encoding.UTF8.GetBytes(configJson, 0, configJson.Length, m_sendScratchBuffer, 0);
            try
            {
                int peerHandle = SemariRtc_CreatePeer(m_sendScratchPtr, encodedLen);
                if (peerHandle > 0)
                {
                    m_activePeers.Add(peerHandle);
                    return peerHandle;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BrowserRtcDriver] 브라우저 PeerConnection 생성에 실패했습니다: {ex.Message}");
            }
            finally
            {
                // 설정 JSON에 TURN credential이 포함될 수 있으므로 스크래치 버퍼 즉시 소거
                Array.Clear(m_sendScratchBuffer, 0, encodedLen);
            }

            return -1;
#else
            LogUnsupportedPlatformOnce();
            return -1;
#endif
        }

        /// <summary>
        /// [기능]: 원격 피어의 SDP(Offer 또는 Answer)를 브라우저 RTCPeerConnection에 적용한다.
        ///         SemariRtc.jslib는 피어별 remoteDescPromise를 보관하여 같은 프레임에 호출되는
        ///         CreateAnswer 및 AddRemoteCandidate가 반드시 setRemoteDescription 성공 완료 후에만 실행되도록 보장한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetRemoteDescription(int peer, RtcSdpKind kind, string sdp)
        {
            if (m_isDisposed || peer <= 0 || string.IsNullOrEmpty(sdp))
            {
                return;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            if (!m_activePeers.Contains(peer))
            {
                return;
            }

            int byteCount = Encoding.UTF8.GetByteCount(sdp);
            if (byteCount <= 0 || byteCount > m_sendScratchBuffer.Length)
            {
                Debug.LogWarning($"[BrowserRtcDriver] 원격 SDP 길이가 상한(16 KiB)을 초과하여 거절합니다: peer={peer}");
                return;
            }

            int encodedLen = Encoding.UTF8.GetBytes(sdp, 0, sdp.Length, m_sendScratchBuffer, 0);
            try
            {
                SemariRtc_SetRemote(peer, (int)kind, m_sendScratchPtr, encodedLen);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BrowserRtcDriver] 원격 SDP 설정 중 예외가 발생했습니다: peer={peer}, 오류={ex.Message}");
            }
#endif
        }

        /// <summary>
        /// [기능]: 원격 피어의 Trickle ICE 후보를 브라우저 RTCPeerConnection에 추가한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void AddRemoteCandidate(int peer, string candidate, string mid)
        {
            if (m_isDisposed || peer <= 0)
            {
                return;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            if (!m_activePeers.Contains(peer))
            {
                return;
            }

            if (string.IsNullOrEmpty(candidate))
            {
                try
                {
                    SemariRtc_AddCandidate(peer, IntPtr.Zero, 0, IntPtr.Zero, 0);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[BrowserRtcDriver] ICE 후보 종료 신호 전달 중 예외가 발생했습니다: peer={peer}, 오류={ex.Message}");
                }
                return;
            }

            string safeMid = string.IsNullOrEmpty(mid) ? "0" : mid;
            int candBytes = Encoding.UTF8.GetByteCount(candidate);
            int midBytes = Encoding.UTF8.GetByteCount(safeMid);
            if (candBytes <= 0 || candBytes + midBytes > m_sendScratchBuffer.Length || midBytes > 255)
            {
                Debug.LogWarning($"[BrowserRtcDriver] 원격 ICE 후보 길이가 허용 범위를 초과하여 거절합니다: peer={peer}");
                return;
            }

            int writtenCand = Encoding.UTF8.GetBytes(candidate, 0, candidate.Length, m_sendScratchBuffer, 0);
            int writtenMid = Encoding.UTF8.GetBytes(safeMid, 0, safeMid.Length, m_sendScratchBuffer, writtenCand);
            IntPtr midPtr = IntPtr.Add(m_sendScratchPtr, writtenCand);

            try
            {
                SemariRtc_AddCandidate(peer, m_sendScratchPtr, writtenCand, midPtr, writtenMid);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BrowserRtcDriver] 원격 ICE 후보 추가 중 예외가 발생했습니다: peer={peer}, 오류={ex.Message}");
            }
#endif
        }

        /// <summary>
        /// [기능]: 호스트(offerer)에서 로컬 SDP Offer 생성 및 setLocalDescription을 요청한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void CreateOffer(int peer)
        {
            if (m_isDisposed || peer <= 0)
            {
                return;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            if (!m_activePeers.Contains(peer))
            {
                return;
            }

            try
            {
                SemariRtc_CreateOffer(peer);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BrowserRtcDriver] 로컬 Offer 생성 요청 중 예외가 발생했습니다: peer={peer}, 오류={ex.Message}");
            }
#endif
        }

        /// <summary>
        /// [기능]: 클라이언트(answerer)에서 원격 Offer 적용 후 로컬 SDP Answer 생성 및 setLocalDescription을 요청한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void CreateAnswer(int peer)
        {
            if (m_isDisposed || peer <= 0)
            {
                return;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            if (!m_activePeers.Contains(peer))
            {
                return;
            }

            try
            {
                SemariRtc_CreateAnswer(peer);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BrowserRtcDriver] 로컬 Answer 생성 요청 중 예외가 발생했습니다: peer={peer}, 오류={ex.Message}");
            }
#endif
        }

        /// <summary>
        /// [기능]: 지정한 피어와 DataChannel(0=ctrl, 1=state)로 바이너리 페이로드를 전송한다.
        ///         - WebGL에서는 SemariRtc.jslib가 피어·채널별 최종 송신 시퀀스 카운터(nextCtrlSeq, nextStateSeq)를 단독 소유하여,
        ///           호출자의 ReadOnlySpan/HEAPU8 원본을 수정하지 않고 피어별 송신 스크래치 복사본의 시퀀스 번호를 정규화해 전송한다.
        ///         - 첫 유효 C# Hello(1)/Welcome(2) 송신에서 비영 sessionEpoch를 확보한 시점부터 JS 백그라운드 Heartbeat가 활성화된다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Send(int peer, byte channel, ReadOnlySpan<byte> payload)
        {
            if (m_isDisposed || peer <= 0 || payload.Length <= 0)
            {
                return false;
            }

            if (channel == (byte)WireChannel.Ctrl)
            {
                if (payload.Length > WireHeader.MaxControlMessageBytes)
                {
                    return false;
                }
            }
            else if (channel == (byte)WireChannel.State)
            {
                if (payload.Length > WireHeader.MaxStateMessageBytes)
                {
                    return false;
                }
            }
            else
            {
                return false;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            if (!m_activePeers.Contains(peer))
            {
                return false;
            }

            payload.CopyTo(m_sendScratchBuffer.AsSpan(0, payload.Length));
            try
            {
                int sent = SemariRtc_Send(peer, channel, m_sendScratchPtr, payload.Length);
                return sent != 0;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BrowserRtcDriver] 데이터 채널 송신 중 예외가 발생했습니다: peer={peer}, ch={channel}, 오류={ex.Message}");
                return false;
            }
#else
            return false;
#endif
        }

        /// <summary>
        /// [기능]: 지정한 피어·채널의 현재 송신 대기 버퍼 바이트 수(bufferedAmount)를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public int GetBufferedAmount(int peer, byte channel)
        {
            if (m_isDisposed || peer <= 0 || channel > (byte)WireChannel.State)
            {
                return 0;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            if (!m_activePeers.Contains(peer))
            {
                return 0;
            }

            try
            {
                int amount = SemariRtc_Buffered(peer, channel);
                return amount >= 0 ? amount : 0;
            }
            catch (Exception)
            {
                return 0;
            }
#else
            return 0;
#endif
        }

        /// <summary>
        /// [기능]: 브라우저 getStats가 관측한 실제 선택 후보 쌍의 캐시를 읽는다. 미관측은 false다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryGetSelectedPairIsRelay(int peer, out bool isRelay)
        {
            isRelay = false;
            if (m_isDisposed || !m_activePeers.Contains(peer))
            {
                return false;
            }
#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                int result = SemariRtc_SelectedPairIsRelay(peer);
                if (result != 0 && result != 1)
                {
                    return false;
                }
                isRelay = result == 1;
                return true;
            }
            catch
            {
                return false;
            }
#else
            return false;
#endif
        }

        /// <summary>
        /// [기능]: 지정한 로컬 peer handle의 연결과 JS 백그라운드 Heartbeat 타이머를 닫고 정리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ClosePeer(int peer)
        {
            if (peer <= 0)
            {
                return;
            }

            if (!m_activePeers.Remove(peer))
            {
                return;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                SemariRtc_Close(peer);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BrowserRtcDriver] 피어 종료 중 예외가 발생했습니다: peer={peer}, 오류={ex.Message}");
            }
#endif
        }

        /// <summary>
        /// [기능]: 메인 스레드 Update에서 SemariRtc.jslib의 고정 용량 큐로부터 다음 이벤트를 폴링한다.
        ///         - 호출자 payloadBuffer가 Message 이벤트의 바이너리 길이보다 작으면 false를 반환하며,
        ///           JS 측에서도 음수 반환 규약(-requiredBytes)으로 큐 헤드를 보존하여 잘린 버퍼로 인한 메시지 소실을 방지한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryPollEvent(out RtcEvent ev, Span<byte> payloadBuffer)
        {
            ev = default;
            if (m_isDisposed)
            {
                return false;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            int writtenBytes;
            try
            {
                writtenBytes = SemariRtc_Poll(m_pollScratchPtr, m_pollScratchBuffer.Length, payloadBuffer.Length);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BrowserRtcDriver] 이벤트 폴링 중 예외가 발생했습니다: {ex.Message}");
                return false;
            }

            if (writtenBytes <= 0)
            {
                return false;
            }

            if (!TryDecodePolledFrame(
                    m_pollScratchBuffer.AsSpan(0, writtenBytes),
                    payloadBuffer,
                    out ev))
            {
                return false;
            }

            if (ev.Kind == RtcEventKind.PeerState &&
                (ev.PeerState == RtcPeerState.Failed || ev.PeerState == RtcPeerState.Closed) &&
                ev.Peer > 0)
            {
                // JS 실패 컨텍스트도 제거해 Dispose 뒤 비동기 참조·피어 테이블을 남기지 않는다.
                ClosePeer(ev.Peer);
            }

            if (ev.Kind == RtcEventKind.VisibilityChanged)
            {
                m_visibility.TryProcessPolledEvent(in ev, out _);
            }

            return true;
#else
            return false;
#endif
        }
        #endregion

        #region 브라우저 전용 Heartbeat 설정 (Browser Heartbeat Configuration)
        /// <summary>
        /// [기능]: 지정한 피어의 JS 백그라운드 Heartbeat 송신 주기(intervalMs, 기본 1000ms)를 설정한다.
        ///         - 메인의 N3b/N4 통합 시퀀스 소유권 계약(msg_9a65438d040b)에 따라 WebGL에서는 JS가 피어·채널별
        ///           최종 송신 시퀀스(nextCtrlSeq, nextStateSeq)를 단독 소유하여 C# Send 복사본과 JS Heartbeat에
        ///           동일 카운터를 적용하며, JS Heartbeat는 첫 유효 C# Hello(1) 또는 Welcome(2) 송신에서
        ///           비영(non-zero) sessionEpoch를 확보한 뒤에만 시작된다(epoch=0 임의 Heartbeat 송신 금지).
        /// [작성자]: 윤승종
        /// </summary>
        public void SetJsHeartbeatInterval(int peer, int intervalMs = DefaultJsHeartbeatIntervalMs)
        {
            if (m_isDisposed || peer <= 0 || !m_activePeers.Contains(peer))
            {
                return;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                SemariRtc_StartJsHeartbeat(peer, intervalMs);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[BrowserRtcDriver] JS Heartbeat 주기 설정 중 예외가 발생했습니다: peer={peer}, 오류={ex.Message}");
            }
#endif
        }

        /// <summary>
        /// [기능]: 지정한 피어의 JS 백그라운드 Heartbeat 타이머를 중지한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void StopJsHeartbeat(int peer)
        {
            if (m_isDisposed || peer <= 0)
            {
                return;
            }

#if UNITY_WEBGL && !UNITY_EDITOR
            try
            {
                SemariRtc_StopJsHeartbeat(peer);
            }
            catch (Exception)
            {
            }
#endif
        }
        #endregion

        #region 프레이밍 디코더 및 JSON 빌더 (Framing Decoder and JSON Builder)
        /// <summary>
        /// [기능]: SemariRtc_Poll이 기록한 24바이트 고정 헤더 + 가변 본문 프레임을 RtcEvent와 payloadBuffer로 디코딩한다.
        ///         24B 레이아웃(LE):
        ///         [0] kind(u8), [1] channel(u8), [2] peerState(u8), [3] isVisible(u8),
        ///         [4..7] peer(i32), [8..11] payloadLen(i32), [12..15] sdpLen(i32),
        ///         [16..19] candidateLen(i32), [20..23] midLen(i32),
        ///         [24..] payloadBytes || sdpUtf8 || candidateUtf8 || midUtf8.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryDecodePolledFrame(
            ReadOnlySpan<byte> frameBytes,
            Span<byte> payloadBuffer,
            out RtcEvent rtcEvent)
        {
            rtcEvent = default;
            if (frameBytes.Length < PollFrameHeaderBytes)
            {
                return false;
            }

            byte kindByte = frameBytes[0];
            if (kindByte < (byte)RtcEventKind.LocalOffer || kindByte > (byte)RtcEventKind.VisibilityChanged)
            {
                return false;
            }

            RtcEventKind kind = (RtcEventKind)kindByte;
            byte channel = frameBytes[1];
            byte stateByte = frameBytes[2];
            RtcPeerState peerState = stateByte <= (byte)RtcPeerState.Closed
                ? (RtcPeerState)stateByte
                : RtcPeerState.Failed;
            bool isVisible = frameBytes[3] != 0;

            int peer = BinaryPrimitives.ReadInt32LittleEndian(frameBytes.Slice(4, 4));
            int payloadLen = BinaryPrimitives.ReadInt32LittleEndian(frameBytes.Slice(8, 4));
            int sdpLen = BinaryPrimitives.ReadInt32LittleEndian(frameBytes.Slice(12, 4));
            int candLen = BinaryPrimitives.ReadInt32LittleEndian(frameBytes.Slice(16, 4));
            int midLen = BinaryPrimitives.ReadInt32LittleEndian(frameBytes.Slice(20, 4));

            if (payloadLen < 0 || sdpLen < 0 || candLen < 0 || midLen < 0)
            {
                return false;
            }

            long expectedTotal = (long)PollFrameHeaderBytes + payloadLen + sdpLen + candLen + midLen;
            if (expectedTotal > frameBytes.Length)
            {
                return false;
            }

            int offset = PollFrameHeaderBytes;
            if (payloadLen > 0)
            {
                if (payloadBuffer.Length < payloadLen)
                {
                    return false;
                }

                frameBytes.Slice(offset, payloadLen).CopyTo(payloadBuffer.Slice(0, payloadLen));
                offset += payloadLen;
            }

            string sdp = null;
            if (sdpLen > 0)
            {
                sdp = Encoding.UTF8.GetString(frameBytes.Slice(offset, sdpLen));
                offset += sdpLen;
            }

            string candidate = null;
            if (candLen > 0)
            {
                candidate = Encoding.UTF8.GetString(frameBytes.Slice(offset, candLen));
                offset += candLen;
            }

            string mid = null;
            if (midLen > 0)
            {
                mid = Encoding.UTF8.GetString(frameBytes.Slice(offset, midLen));
            }

            rtcEvent = new RtcEvent(
                kind,
                peer,
                channel,
                peerState,
                payloadLen,
                sdp,
                candidate,
                mid,
                isVisible);
            return true;
        }

        /// <summary>
        /// [기능]: RtcPeerConfig를 브라우저 RTCPeerConnection 초기화용 JSON 문자열로 직렬화한다.
        ///         주의: TURN credential은 JS 브리지 전달 후 즉시 소거하며 로그에 절대 출력하지 않는다.
        /// [작성자]: 윤승종
        /// </summary>
        public static string BuildConfigJson(in RtcPeerConfig config)
        {
            StringBuilder sb = new StringBuilder(256);
            sb.Append("{\"forceRelay\":");
            sb.Append(config.ForceRelay ? "true" : "false");
            sb.Append(",\"iceServers\":[");

            RtcIceServer[] servers = config.IceServers;
            if (servers != null)
            {
                bool first = true;
                for (int i = 0; i < servers.Length; i++)
                {
                    RtcIceServer server = servers[i];
                    if (string.IsNullOrWhiteSpace(server.Url))
                    {
                        continue;
                    }

                    if (!first)
                    {
                        sb.Append(',');
                    }
                    first = false;

                    sb.Append("{\"urls\":\"");
                    AppendEscapedJsonString(sb, server.Url.Trim());
                    sb.Append('"');

                    if (!string.IsNullOrEmpty(server.Username))
                    {
                        sb.Append(",\"username\":\"");
                        AppendEscapedJsonString(sb, server.Username);
                        sb.Append('"');
                    }

                    if (!string.IsNullOrEmpty(server.Credential))
                    {
                        sb.Append(",\"credential\":\"");
                        AppendEscapedJsonString(sb, server.Credential);
                        sb.Append('"');
                    }

                    sb.Append('}');
                }
            }

            sb.Append("]}");
            return sb.ToString();
        }

        /// <summary>
        /// [기능]: JSON 문자열 이스케이프 처리를 수행한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void AppendEscapedJsonString(StringBuilder sb, string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '\\':
                        sb.Append("\\\\");
                        break;
                    case '"':
                        sb.Append("\\\"");
                        break;
                    case '\n':
                        sb.Append("\\n");
                        break;
                    case '\r':
                        sb.Append("\\r");
                        break;
                    case '\t':
                        sb.Append("\\t");
                        break;
                    default:
                        if (c < 0x20)
                        {
                            sb.AppendFormat("\\u{0:X4}", (int)c);
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }
        }

        /// <summary>
        /// [기능]: 비-WebGL 환경에서 CreatePeer 호출 시 1회만 안내 로그를 남긴다.
        /// [작성자]: 윤승종
        /// </summary>
        private void LogUnsupportedPlatformOnce()
        {
            if (m_loggedUnsupportedPlatformWarning)
            {
                return;
            }

            m_loggedUnsupportedPlatformWarning = true;
            Debug.LogWarning("[BrowserRtcDriver] 현재 플랫폼은 WebGL 브라우저 런타임이 아니므로 BrowserRtcDriver.CreatePeer가 명시적으로 실패(-1)를 반환합니다.");
        }
        #endregion

        #region 수명주기 정리 (IDisposable)
        /// <summary>
        /// [기능]: 모든 활성 브라우저 PeerConnection, JS Heartbeat 타이머, 가시성 리스너 및 고정(pinned) 버퍼 핸들을 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_isDisposed = true;

#if UNITY_WEBGL && !UNITY_EDITOR
            if (m_activePeers.Count > 0)
            {
                int[] peers = new int[m_activePeers.Count];
                m_activePeers.CopyTo(peers);
                for (int i = 0; i < peers.Length; i++)
                {
                    try
                    {
                        SemariRtc_Close(peers[i]);
                    }
                    catch (Exception)
                    {
                    }
                }
            }

            try
            {
                SemariRtc_StopVisibilityWatch();
            }
            catch (Exception)
            {
            }
#endif
            m_activePeers.Clear();
            m_visibility.StopAndClearSubscribers();

            if (m_pollScratchHandle.IsAllocated)
            {
                m_pollScratchHandle.Free();
            }

            if (m_sendScratchHandle.IsAllocated)
            {
                Array.Clear(m_sendScratchBuffer, 0, m_sendScratchBuffer.Length);
                m_sendScratchHandle.Free();
            }

            m_pollScratchPtr = IntPtr.Zero;
            m_sendScratchPtr = IntPtr.Zero;
        }
        #endregion

        #region WebGL P/Invoke 선언 (WebGL Native Imports)
#if UNITY_WEBGL && !UNITY_EDITOR
        /// <summary>
        /// [기능]: 설정 JSON으로 브라우저 PeerConnection을 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport("__Internal")]
        private static extern int SemariRtc_CreatePeer(IntPtr configJsonPtr, int configJsonLen);

        /// <summary>
        /// [기능]: 원격 SDP를 브라우저에 적용한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport("__Internal")]
        private static extern void SemariRtc_SetRemote(int peer, int sdpKind, IntPtr sdpPtr, int sdpLen);

        /// <summary>
        /// [기능]: 원격 ICE 후보를 브라우저에 추가한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport("__Internal")]
        private static extern void SemariRtc_AddCandidate(int peer, IntPtr candPtr, int candLen, IntPtr midPtr, int midLen);

        /// <summary>
        /// [기능]: 브라우저 Offer 생성을 요청한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport("__Internal")]
        private static extern void SemariRtc_CreateOffer(int peer);

        /// <summary>
        /// [기능]: 브라우저 Answer 생성을 요청한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport("__Internal")]
        private static extern void SemariRtc_CreateAnswer(int peer);

        /// <summary>
        /// [기능]: 브라우저 DataChannel로 바이트를 송신한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport("__Internal")]
        private static extern int SemariRtc_Send(int peer, byte ch, IntPtr ptr, int len);

        /// <summary>
        /// [기능]: 브라우저 선택 후보 쌍 캐시(-1 미관측, 0 direct, 1 relay)를 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport("__Internal")]
        private static extern int SemariRtc_SelectedPairIsRelay(int peer);

        /// <summary>
        /// [기능]: 브라우저 채널의 송신 대기 바이트를 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport("__Internal")]
        private static extern int SemariRtc_Buffered(int peer, byte ch);

        /// <summary>
        /// [기능]: 브라우저 피어와 타이머를 닫는다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport("__Internal")]
        private static extern void SemariRtc_Close(int peer);

        /// <summary>
        /// [기능]: JS 고정 큐의 다음 이벤트 프레임을 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport("__Internal")]
        private static extern int SemariRtc_Poll(IntPtr bufPtr, int cap, int maxMessagePayloadCap);

        /// <summary>
        /// [기능]: 브라우저 가시성 감시를 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport("__Internal")]
        private static extern void SemariRtc_StartVisibilityWatch();

        /// <summary>
        /// [기능]: 브라우저 가시성 감시를 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport("__Internal")]
        private static extern void SemariRtc_StopVisibilityWatch();

        /// <summary>
        /// [기능]: 피어의 JS heartbeat 주기를 설정한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport("__Internal")]
        private static extern void SemariRtc_StartJsHeartbeat(int peer, int intervalMs);

        /// <summary>
        /// [기능]: 피어의 JS heartbeat 타이머를 중지한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport("__Internal")]
        private static extern void SemariRtc_StopJsHeartbeat(int peer);
#endif
        #endregion
    }
}

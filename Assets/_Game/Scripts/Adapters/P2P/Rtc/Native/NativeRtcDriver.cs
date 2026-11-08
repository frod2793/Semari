using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using AOT;
using UnityEngine;

[assembly: InternalsVisibleTo("Semari.Tests.EditMode")]

namespace Semari.Adapters.P2P.Rtc.Native
{
    /// <summary>
    /// [기능]: libdatachannel v0.24.6 C API를 사용하는 Standalone(Windows x64 / macOS universal) IRtcDriver 구현.
    ///         네이티브 콜백은 [AOT.MonoPInvokeCallback] 정적 메서드로 고정 용량 큐(RtcEventQueue)에만 적재하며
    ///         콜백 스레드에서 Unity API를 호출하지 않고, 큐 락 보유 중 네이티브 API를 호출하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class NativeRtcDriver : IRtcDriver
    {
        #region 상수 (Constants)
        public const int BufferedAmountLowThresholdBytes = 64 * 1024; // 64 KiB (설계 §4)
        public const string LabelCtrl = "ctrl";
        public const string LabelState = "state";
        private const string SdpTypeOffer = "offer";
        private const string SdpTypeAnswer = "answer";
        #endregion

        #region 정적 AOT 콜백 루팅 (Static Readonly Delegate Rooting)
        private static readonly LibDataChannelApi.RtcDescriptionCallback s_onLocalDescriptionDelegate = OnNativeLocalDescription;
        private static readonly LibDataChannelApi.RtcCandidateCallback s_onLocalCandidateDelegate = OnNativeLocalCandidate;
        private static readonly LibDataChannelApi.RtcStateChangeCallback s_onStateChangeDelegate = OnNativeStateChange;
        private static readonly LibDataChannelApi.RtcGatheringStateCallback s_onGatheringStateChangeDelegate = OnNativeGatheringStateChange;
        private static readonly LibDataChannelApi.RtcOpenCallback s_onChannelOpenDelegate = OnNativeChannelOpen;
        private static readonly LibDataChannelApi.RtcClosedCallback s_onChannelClosedDelegate = OnNativeChannelClosed;
        private static readonly LibDataChannelApi.RtcErrorCallback s_onChannelErrorDelegate = OnNativeChannelError;
        private static readonly LibDataChannelApi.RtcMessageCallback s_onChannelMessageDelegate = OnNativeChannelMessage;
        private static readonly LibDataChannelApi.RtcBufferedAmountLowCallback s_onBufferedAmountLowDelegate = OnNativeBufferedAmountLow;
        #endregion

        #region 피어 컨텍스트 (Peer Context — GCHandle 대상)
        /// <summary>
        /// [기능]: 피어별 GCHandle(user_ptr)이 가리키는 관리 컨텍스트.
        ///         rtcDeletePeerConnection 반환 및 in-flight 콜백 카운터 0(quiescence) 확인 후 다음 메인 프레임에 GCHandle.Free한다.
        /// [작성자]: 윤승종
        /// </summary>
        internal sealed class NativePeerContext
        {
            public readonly int LocalPeerHandle;
            public readonly RtcEventQueue EventQueue;
            public GCHandle SelfHandle;
            public int NativePcId;
            public int NativeCtrlDcId;
            public int NativeStateDcId;

            private int m_isClosingOrClosed;
            private int m_isNativeDeleted;
            private int m_inFlightCallbackCount;
            private int m_hasPendingCtrlOverflowFailure;
            private int m_localOfferRequested;
            private int m_localAnswerRequested;
            private int m_remoteOfferApplied;

            /// <summary>
            /// [기능]: 피어별 컨텍스트를 초기화한다.
            /// [작성자]: 윤승종
            /// </summary>
            public NativePeerContext(int localPeerHandle, RtcEventQueue eventQueue)
            {
                LocalPeerHandle = localPeerHandle;
                EventQueue = eventQueue;
                NativePcId = -1;
                NativeCtrlDcId = -1;
                NativeStateDcId = -1;
            }

            public bool IsClosingOrClosed => Volatile.Read(ref m_isClosingOrClosed) != 0;

            public bool HasPendingCtrlOverflowFailure => Volatile.Read(ref m_hasPendingCtrlOverflowFailure) != 0;

            /// <summary>
            /// [기능]: 네이티브 콜백 진입 시 컨텍스트가 활성 상태이면 in-flight 카운터를 증가시킨다.
            /// [작성자]: 윤승종
            /// </summary>
            public bool TryEnterCallback()
            {
                Interlocked.Increment(ref m_inFlightCallbackCount);
                if (Volatile.Read(ref m_isClosingOrClosed) != 0)
                {
                    Interlocked.Decrement(ref m_inFlightCallbackCount);
                    return false;
                }

                return true;
            }

            /// <summary>
            /// [기능]: 네이티브 콜백 종료 시 in-flight 카운터를 감소시킨다.
            /// [작성자]: 윤승종
            /// </summary>
            public void ExitCallback()
            {
                Interlocked.Decrement(ref m_inFlightCallbackCount);
            }

            /// <summary>
            /// [기능]: 피어 닫기 시작 플래그를 원자적으로 설정한다(이미 닫히는 중이면 false).
            /// [작성자]: 윤승종
            /// </summary>
            public bool TryBeginClose()
            {
                return Interlocked.Exchange(ref m_isClosingOrClosed, 1) == 0;
            }

            /// <summary>
            /// [기능]: 네이티브 pc/dc 삭제 완료를 표시한다.
            /// [작성자]: 윤승종
            /// </summary>
            public void MarkNativeDeleted()
            {
                Interlocked.Exchange(ref m_isNativeDeleted, 1);
            }

            /// <summary>
            /// [기능]: ctrl 큐 오버플로로 인한 피어 실패 신호를 보존한다.
            /// [작성자]: 윤승종
            /// </summary>
            public void SignalCtrlOverflowFailure()
            {
                Interlocked.Exchange(ref m_hasPendingCtrlOverflowFailure, 1);
            }

            /// <summary>
            /// [기능]: 보존된 ctrl 오버플로 실패 신호를 원자적으로 소비한다.
            /// [작성자]: 윤승종
            /// </summary>
            public bool TryConsumeCtrlOverflowFailure()
            {
                return Interlocked.Exchange(ref m_hasPendingCtrlOverflowFailure, 0) != 0;
            }

            /// <summary>
            /// [기능]: 중복 협상 방지를 위해 Offer 생성을 1회만 허용한다.
            /// [작성자]: 윤승종
            /// </summary>
            public bool TryMarkOfferRequested()
            {
                return Interlocked.CompareExchange(ref m_localOfferRequested, 1, 0) == 0;
            }

            /// <summary>
            /// [기능]: 원격 Offer 적용 완료를 기록한다.
            /// [작성자]: 윤승종
            /// </summary>
            public void MarkRemoteOfferApplied()
            {
                Interlocked.Exchange(ref m_remoteOfferApplied, 1);
            }

            /// <summary>
            /// [기능]: 원격 Offer가 적용된 상태에서 중복 협상 방지를 위해 Answer 생성을 1회만 허용한다.
            /// [작성자]: 윤승종
            /// </summary>
            public bool TryMarkAnswerRequested()
            {
                if (Volatile.Read(ref m_remoteOfferApplied) == 0)
                {
                    return false;
                }

                return Interlocked.CompareExchange(ref m_localAnswerRequested, 1, 0) == 0;
            }

            /// <summary>
            /// [기능]: 네이티브 삭제가 끝났고 진행 중인 콜백이 0개(quiescent)인지 확인한다.
            /// [작성자]: 윤승종
            /// </summary>
            public bool IsQuiescentForFree()
            {
                return Volatile.Read(ref m_isNativeDeleted) != 0 &&
                       Volatile.Read(ref m_inFlightCallbackCount) <= 0;
            }

            /// <summary>
            /// [기능]: 네이티브 DataChannel id를 논리 채널 번호(0=ctrl, 1=state)로 매핑한다.
            /// [작성자]: 윤승종
            /// </summary>
            public bool TryResolveLogicalChannel(int nativeDcId, out byte channel)
            {
                if (nativeDcId == NativeCtrlDcId)
                {
                    channel = RtcEventQueue.ChannelCtrl;
                    return true;
                }

                if (nativeDcId == NativeStateDcId)
                {
                    channel = RtcEventQueue.ChannelState;
                    return true;
                }

                channel = 0;
                return false;
            }
        }

        private struct RetiredHandleEntry
        {
            public NativePeerContext Context;
            public int RetiredAtPollTick;
        }
        #endregion

        #region 내부 필드 (Private Fields)
        private readonly RtcEventQueue m_eventQueue;
        private readonly Dictionary<int, NativePeerContext> m_peers = new Dictionary<int, NativePeerContext>();
        private readonly List<RetiredHandleEntry> m_retiredHandles = new List<RetiredHandleEntry>();
        // shortcut: 1024바이트 초과 후보는 미관측, 실제 더 긴 선택 후보가 확인되면 버퍼를 상향한다.
        private readonly byte[] m_localCandidateScratch = new byte[1024];
        private readonly byte[] m_remoteCandidateScratch = new byte[1024];
        private readonly Func<int, byte[], byte[], int> m_selectedCandidatePairProvider;
        private readonly object m_sendBufferLock = new object();
        private readonly Func<int, int, int, bool> m_nativeDeleter;

        private byte[] m_sendScratchArray;
        private int m_nextPeerHandle;
        private int m_pollTickCounter;
        private bool m_hasCreatedAnyNativePeer;
        private bool m_isNativeUnavailableLogged;
        private bool m_isDisposed;
        #endregion

        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 드라이버가 사용하는 내부 고정 용량 이벤트 큐.
        /// [작성자]: 윤승종
        /// </summary>
        public RtcEventQueue EventQueue => m_eventQueue;

        /// <summary>
        /// [기능]: 현재 활성 상태인 로컬 피어 수.
        /// [작성자]: 윤승종
        /// </summary>
        public int ActivePeerCount => m_peers.Count;

        /// <summary>
        /// [기능]: quiescence 대기 중인 은퇴 GCHandle 수.
        /// [작성자]: 윤승종
        /// </summary>
        public int PendingRetiredHandleCount => m_retiredHandles.Count;
        #endregion

        #region 생성자 (Constructors)
        /// <summary>
        /// [기능]: 지정한 고정 이벤트 큐(생략 시 기본 1024 슬롯 / 1 MiB 페이로드 링)로 NativeRtcDriver를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public NativeRtcDriver(RtcEventQueue eventQueue = null)
            : this(eventQueue, DeleteNativeHandlesSafely)
        {
        }

        /// <summary>
        /// [기능]: 단위 테스트에서 네이티브 삭제·오버플로·선택 후보 쌍 조회를 주입하는 내부 생성자.
        /// [작성자]: 윤승종
        /// </summary>
        internal NativeRtcDriver(RtcEventQueue eventQueue, Func<int, int, int, bool> nativeDeleter,
            Func<int, byte[], byte[], int> selectedCandidatePairProvider = null)
        {
            m_eventQueue = eventQueue ?? new RtcEventQueue();
            m_nativeDeleter = nativeDeleter ?? DeleteNativeHandlesSafely;
            m_selectedCandidatePairProvider = selectedCandidatePairProvider ?? QueryNativeSelectedCandidatePair;
            m_sendScratchArray = new byte[BufferedAmountLowThresholdBytes];
        }
        #endregion

        #region IRtcDriver 구현 (IRtcDriver Implementation)
        /// <summary>
        /// [기능]: libdatachannel PeerConnection과 negotiated 채널 0(ctrl: reliable ordered) 및 1(state: unordered, maxRetransmits=0)을 생성한다.
        ///         네이티브 라이브러리(datachannel) 누락·진입점 오류 시 가짜 Connected 이벤트를 만들지 않고 정직하게 -1을 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public int CreatePeer(in RtcPeerConfig config)
        {
            if (m_isDisposed)
            {
                return -1;
            }

            ReclaimQuiescentHandles();

            int localPeerHandle = ++m_nextPeerHandle;
            if (localPeerHandle <= 0)
            {
                localPeerHandle = 1;
                m_nextPeerHandle = 1;
            }

            NativePeerContext context = new NativePeerContext(localPeerHandle, m_eventQueue);
            GCHandle gcHandle = GCHandle.Alloc(context, GCHandleType.Normal);
            context.SelfHandle = gcHandle;
            IntPtr userPtr = GCHandle.ToIntPtr(gcHandle);

            IntPtr[] nativeServerStringPtrs = null;
            IntPtr nativeServerArrayPtr = IntPtr.Zero;
            int pcId = -1;
            int ctrlDcId = -1;
            int stateDcId = -1;

            try
            {
                int serverCount = BuildNativeIceServerStrings(config.IceServers, out nativeServerStringPtrs, out nativeServerArrayPtr);
                LibDataChannelApi.RtcNativeConfiguration nativeConfig = LibDataChannelApi.CreatePeerConfiguration(
                    nativeServerArrayPtr,
                    serverCount,
                    config.ForceRelay);

                pcId = LibDataChannelApi.rtcCreatePeerConnection(ref nativeConfig);
                if (pcId <= 0)
                {
                    ReleaseEarlyContext(context);
                    Debug.LogWarning($"[NativeRtcDriver] PeerConnection 생성 실패: code={pcId}");
                    return -1;
                }

                m_hasCreatedAnyNativePeer = true;
                context.NativePcId = pcId;
                LibDataChannelApi.rtcSetUserPointer(pcId, userPtr);

                CheckNativeResult(LibDataChannelApi.rtcSetLocalDescriptionCallback(pcId, s_onLocalDescriptionDelegate), "rtcSetLocalDescriptionCallback");
                CheckNativeResult(LibDataChannelApi.rtcSetLocalCandidateCallback(pcId, s_onLocalCandidateDelegate), "rtcSetLocalCandidateCallback");
                CheckNativeResult(LibDataChannelApi.rtcSetStateChangeCallback(pcId, s_onStateChangeDelegate), "rtcSetStateChangeCallback");
                CheckNativeResult(LibDataChannelApi.rtcSetGatheringStateChangeCallback(pcId, s_onGatheringStateChangeDelegate), "rtcSetGatheringStateChangeCallback");

                LibDataChannelApi.RtcNativeDataChannelInit ctrlInit = LibDataChannelApi.CreateCtrlChannelInit();
                ctrlDcId = LibDataChannelApi.rtcCreateDataChannelEx(pcId, LabelCtrl, ref ctrlInit);
                if (ctrlDcId <= 0)
                {
                    throw new InvalidOperationException($"ctrl DataChannel(stream=0) 생성 실패: code={ctrlDcId}");
                }

                context.NativeCtrlDcId = ctrlDcId;
                ConfigureNativeDataChannelCallbacks(ctrlDcId, userPtr);

                LibDataChannelApi.RtcNativeDataChannelInit stateInit = LibDataChannelApi.CreateStateChannelInit();
                stateDcId = LibDataChannelApi.rtcCreateDataChannelEx(pcId, LabelState, ref stateInit);
                if (stateDcId <= 0)
                {
                    throw new InvalidOperationException($"state DataChannel(stream=1) 생성 실패: code={stateDcId}");
                }

                context.NativeStateDcId = stateDcId;
                ConfigureNativeDataChannelCallbacks(stateDcId, userPtr);

                m_peers[localPeerHandle] = context;
                return localPeerHandle;
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is BadImageFormatException)
            {
                CleanupPartialNativePeer(context, pcId, ctrlDcId, stateDcId);
                if (!m_isNativeUnavailableLogged)
                {
                    m_isNativeUnavailableLogged = true;
                    Debug.LogWarning($"[NativeRtcDriver] 네이티브 datachannel 플러그인을 로드할 수 없어 피어 생성에 실패했습니다: {ex.GetType().Name}");
                }

                return -1;
            }
            catch (Exception ex)
            {
                CleanupPartialNativePeer(context, pcId, ctrlDcId, stateDcId);
                Debug.LogWarning($"[NativeRtcDriver] Peer 생성 중 예외가 발생했습니다: {ex.Message}");
                return -1;
            }
            finally
            {
                FreeNativeIceServerStrings(nativeServerStringPtrs, nativeServerArrayPtr);
            }
        }

        /// <summary>
        /// [기능]: 원격 피어의 SDP(Offer 또는 Answer)를 네이티브 PeerConnection에 설정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetRemoteDescription(int peer, RtcSdpKind kind, string sdp)
        {
            if (m_isDisposed || string.IsNullOrEmpty(sdp))
            {
                return;
            }

            if (!m_peers.TryGetValue(peer, out NativePeerContext context) || context.IsClosingOrClosed)
            {
                return;
            }

            string typeStr = kind == RtcSdpKind.Offer ? SdpTypeOffer : SdpTypeAnswer;
            try
            {
                int res = LibDataChannelApi.rtcSetRemoteDescription(context.NativePcId, sdp, typeStr);
                if (res < 0)
                {
                    Debug.LogWarning($"[NativeRtcDriver] rtcSetRemoteDescription 실패: peer={peer}, kind={kind}, code={res}");
                    context.SignalCtrlOverflowFailure();
                    return;
                }

                if (kind == RtcSdpKind.Offer)
                {
                    context.MarkRemoteOfferApplied();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[NativeRtcDriver] rtcSetRemoteDescription 예외: peer={peer}, err={ex.Message}");
                context.SignalCtrlOverflowFailure();
            }
        }

        /// <summary>
        /// [기능]: 원격 피어의 Trickle ICE 후보를 네이티브 PeerConnection에 추가한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void AddRemoteCandidate(int peer, string candidate, string mid)
        {
            if (m_isDisposed || string.IsNullOrEmpty(candidate))
            {
                return;
            }

            if (!m_peers.TryGetValue(peer, out NativePeerContext context) || context.IsClosingOrClosed)
            {
                return;
            }

            try
            {
                int res = LibDataChannelApi.rtcAddRemoteCandidate(
                    context.NativePcId,
                    candidate,
                    string.IsNullOrEmpty(mid) ? "0" : mid);
                if (res < 0)
                {
                    Debug.LogWarning($"[NativeRtcDriver] rtcAddRemoteCandidate 실패: peer={peer}, code={res}");
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[NativeRtcDriver] rtcAddRemoteCandidate 예외: peer={peer}, err={ex.Message}");
            }
        }

        /// <summary>
        /// [기능]: 호스트(offerer)에서 명시적으로 로컬 SDP Offer 생성을 시작한다(rtcSetLocalDescription(pc, "offer")).
        ///         disableAutoNegotiation=true 상태에서 중복 협상을 방지하며 결과는 LocalOffer 이벤트로 폴링된다.
        /// [작성자]: 윤승종
        /// </summary>
        public void CreateOffer(int peer)
        {
            if (m_isDisposed)
            {
                return;
            }

            if (!m_peers.TryGetValue(peer, out NativePeerContext context) || context.IsClosingOrClosed)
            {
                return;
            }

            if (!context.TryMarkOfferRequested())
            {
                Debug.LogWarning($"[NativeRtcDriver] 중복 CreateOffer 호출이 무시되었습니다: peer={peer}");
                return;
            }

            try
            {
                int res = LibDataChannelApi.rtcSetLocalDescription(context.NativePcId, SdpTypeOffer);
                if (res < 0)
                {
                    Debug.LogWarning($"[NativeRtcDriver] CreateOffer(rtcSetLocalDescription 'offer') 실패: peer={peer}, code={res}");
                    context.SignalCtrlOverflowFailure();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[NativeRtcDriver] CreateOffer 예외: peer={peer}, err={ex.Message}");
                context.SignalCtrlOverflowFailure();
            }
        }

        /// <summary>
        /// [기능]: 클라이언트(answerer)에서 원격 Offer 적용 후 명시적으로 로컬 SDP Answer 생성을 시작한다(rtcSetLocalDescription(pc, "answer")).
        ///         원격 Offer 미적용 상태나 중복 호출을 거절하며 결과는 LocalAnswer 이벤트로 폴링된다.
        /// [작성자]: 윤승종
        /// </summary>
        public void CreateAnswer(int peer)
        {
            if (m_isDisposed)
            {
                return;
            }

            if (!m_peers.TryGetValue(peer, out NativePeerContext context) || context.IsClosingOrClosed)
            {
                return;
            }

            if (!context.TryMarkAnswerRequested())
            {
                Debug.LogWarning($"[NativeRtcDriver] 원격 Offer 미적용 또는 중복 CreateAnswer 호출이 무시되었습니다: peer={peer}");
                return;
            }

            try
            {
                int res = LibDataChannelApi.rtcSetLocalDescription(context.NativePcId, SdpTypeAnswer);
                if (res < 0)
                {
                    Debug.LogWarning($"[NativeRtcDriver] CreateAnswer(rtcSetLocalDescription 'answer') 실패: peer={peer}, code={res}");
                    context.SignalCtrlOverflowFailure();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[NativeRtcDriver] CreateAnswer 예외: peer={peer}, err={ex.Message}");
                context.SignalCtrlOverflowFailure();
            }
        }

        /// <summary>
        /// [기능]: 지정한 피어의 채널(0=ctrl, 1=state)로 바이너리 페이로드를 전송한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Send(int peer, byte channel, ReadOnlySpan<byte> payload)
        {
            if (m_isDisposed || payload.Length == 0)
            {
                return false;
            }

            if (!m_peers.TryGetValue(peer, out NativePeerContext context) || context.IsClosingOrClosed)
            {
                return false;
            }

            int dcId = channel == RtcEventQueue.ChannelCtrl
                ? context.NativeCtrlDcId
                : (channel == RtcEventQueue.ChannelState ? context.NativeStateDcId : -1);
            if (dcId <= 0)
            {
                return false;
            }

            try
            {
                lock (m_sendBufferLock)
                {
                    if (m_isDisposed || m_sendScratchArray == null)
                    {
                        return false;
                    }

                    if (payload.Length > m_sendScratchArray.Length)
                    {
                        m_sendScratchArray = new byte[payload.Length];
                    }

                    payload.CopyTo(m_sendScratchArray.AsSpan(0, payload.Length));
                    int res = LibDataChannelApi.rtcSendMessage(dcId, m_sendScratchArray, payload.Length);
                    return res >= 0;
                }
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// [기능]: 지정한 피어·채널의 송신 대기 버퍼 바이트 수(bufferedAmount)를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public int GetBufferedAmount(int peer, byte channel)
        {
            if (m_isDisposed)
            {
                return 0;
            }

            if (!m_peers.TryGetValue(peer, out NativePeerContext context) || context.IsClosingOrClosed)
            {
                return 0;
            }

            int dcId = channel == RtcEventQueue.ChannelCtrl
                ? context.NativeCtrlDcId
                : (channel == RtcEventQueue.ChannelState ? context.NativeStateDcId : -1);
            if (dcId <= 0)
            {
                return 0;
            }

            try
            {
                int buffered = LibDataChannelApi.rtcGetBufferedAmount(dcId);
                return buffered >= 0 ? buffered : 0;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// [기능]: 메인 스레드에서 실제 선택된 ICE 후보 쌍의 relay 여부를 조회하며 미관측이면 false를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryGetSelectedPairIsRelay(int peer, out bool isRelay)
        {
            isRelay = false;
            if (m_isDisposed || !m_peers.TryGetValue(peer, out NativePeerContext context) ||
                context.IsClosingOrClosed || context.NativePcId <= 0)
            {
                return false;
            }

            try
            {
                // 이전 조회의 NUL/후보가 실패하거나 잘린 조회를 유효하게 보이게 하지 않는다.
                m_localCandidateScratch.AsSpan().Fill(0xff);
                m_remoteCandidateScratch.AsSpan().Fill(0xff);
                int result = m_selectedCandidatePairProvider(context.NativePcId, m_localCandidateScratch, m_remoteCandidateScratch);
                if (result <= 0 || result > m_localCandidateScratch.Length || result > m_remoteCandidateScratch.Length ||
                    !TryParseSelectedCandidate(m_localCandidateScratch.AsSpan(0, result), out bool localRelay) ||
                    !TryParseSelectedCandidate(m_remoteCandidateScratch.AsSpan(0, result), out bool remoteRelay))
                {
                    return false;
                }

                isRelay = localRelay || remoteRelay;
                return true;
            }
            catch
            {
                // DLL 부재·미선택·API 실패는 Direct로 추정하지 않는다.
                return false;
            }
        }

        /// <summary>
        /// [기능]: 지정한 로컬 피어의 DataChannel과 PeerConnection을 닫고 삭제하며,
        ///         큐에 남아 있는 해당 피어의 미소비 이벤트를 제거한 뒤 PeerState=Closed 종단 이벤트를 적재한다.
        ///         피어 컨텍스트 GCHandle은 네이티브 삭제 성공 및 quiescence 이후 다음 메인 프레임 폴링에서 해제된다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ClosePeer(int peer)
        {
            if (!m_peers.TryGetValue(peer, out NativePeerContext context))
            {
                return;
            }

            m_peers.Remove(peer);
            CloseAndRetirePeerContext(context, enqueueTerminalState: !m_isDisposed, terminalState: RtcPeerState.Closed);
            ReclaimQuiescentHandles();
        }

        /// <summary>
        /// [기능]: 메인 스레드 Update에서 고정 큐의 다음 이벤트를 꺼낸다.
        ///         보존된 ctrl 오버플로 신호나 큐의 PeerState=Failed 관측 시 해당 피어를 즉시 종단 처리(닫기 + 오래된 큐 이벤트 purge)하여
        ///         포화 큐에 재적재하지 않고 Failed를 직접 1회 반환해 오래된 Connected/Open/Message의 부활을 막는다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryPollEvent(out RtcEvent ev, Span<byte> payloadBuffer)
        {
            m_pollTickCounter++;
            ReclaimQuiescentHandles();

            if (m_isDisposed)
            {
                ev = default;
                return false;
            }

            NativePeerContext pendingFailedContext = null;
            foreach (KeyValuePair<int, NativePeerContext> pair in m_peers)
            {
                if (pair.Value.TryConsumeCtrlOverflowFailure())
                {
                    pendingFailedContext = pair.Value;
                    break;
                }
            }

            if (pendingFailedContext != null)
            {
                m_peers.Remove(pendingFailedContext.LocalPeerHandle);
                // 포화 큐에 재적재하지 않고 피어당 한 번 직접 전달한다.
                CloseAndRetirePeerContext(pendingFailedContext, enqueueTerminalState: false, terminalState: RtcPeerState.Failed);
                ev = new RtcEvent(RtcEventKind.PeerState, pendingFailedContext.LocalPeerHandle, peerState: RtcPeerState.Failed);
                return true;
            }

            while (m_eventQueue.TryDequeue(out ev, payloadBuffer))
            {
                // close 전에 진입한 콜백이 purge 후 적재한 stale/중복 Failed는 소비만 한다.
                // 명시적 ClosePeer가 큐에 남기는 Closed 종단 이벤트는 기존 계약대로 전달한다.
                if (!m_peers.ContainsKey(ev.Peer) &&
                    !(ev.Kind == RtcEventKind.PeerState && ev.PeerState == RtcPeerState.Closed))
                {
                    continue;
                }

                if (ev.Kind == RtcEventKind.PeerState &&
                    ev.PeerState == RtcPeerState.Failed &&
                    m_peers.TryGetValue(ev.Peer, out NativePeerContext activeContext))
                {
                    m_peers.Remove(ev.Peer);
                    CloseAndRetirePeerContext(
                        activeContext,
                        enqueueTerminalState: false,
                        terminalState: RtcPeerState.Failed);
                }

                return true;
            }

            return false;
        }

        /// <summary>
        /// [기능]: 모든 활성 피어를 닫아 삭제하고, 생성된 네이티브 PeerConnection이 있었던 경우 rtcCleanup을 정확히 1회 호출한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_isDisposed = true;

            if (m_peers.Count > 0)
            {
                List<NativePeerContext> activeContexts = new List<NativePeerContext>(m_peers.Values);
                m_peers.Clear();
                for (int i = 0; i < activeContexts.Count; i++)
                {
                    CloseAndRetirePeerContext(activeContexts[i], enqueueTerminalState: false, terminalState: RtcPeerState.Closed);
                }
            }

            m_eventQueue.Close();

            if (m_hasCreatedAnyNativePeer)
            {
                m_hasCreatedAnyNativePeer = false;
                try
                {
                    LibDataChannelApi.rtcCleanup();
                }
                catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException || ex is BadImageFormatException)
                {
                    // 네이티브 라이브러리가 로드되지 않은 환경에서는 무시
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[NativeRtcDriver] rtcCleanup 중 예외가 발생했습니다: {ex.Message}");
                }
            }

            ForceReclaimAllQuiescentHandlesOnDispose();

            lock (m_sendBufferLock)
            {
                m_sendScratchArray = null;
            }
        }
        #endregion

        #region 네이티브 콜백 (Native Callbacks — [MonoPInvokeCallback], Unity API 호출 0, 큐 락 내 Native 호출 0)
        /// <summary>
        /// [기능]: 네이티브 로컬 SDP 생성 완료 콜백. 큐 적재만 수행한다.
        /// [작성자]: 윤승종
        /// </summary>
        [MonoPInvokeCallback(typeof(LibDataChannelApi.RtcDescriptionCallback))]
        private static void OnNativeLocalDescription(int pc, IntPtr sdpPtr, IntPtr typePtr, IntPtr userPtr)
        {
            if (!TryAcquireCallbackContext(userPtr, out NativePeerContext context))
            {
                return;
            }

            try
            {
                string sdp = PtrToUtf8String(sdpPtr);
                string type = PtrToUtf8String(typePtr);
                if (string.IsNullOrEmpty(sdp))
                {
                    return;
                }

                RtcEventKind kind = string.Equals(type, SdpTypeAnswer, StringComparison.OrdinalIgnoreCase)
                    ? RtcEventKind.LocalAnswer
                    : RtcEventKind.LocalOffer;

                RtcEvent ev = new RtcEvent(
                    kind: kind,
                    peer: context.LocalPeerHandle,
                    sdp: sdp);

                if (!context.EventQueue.TryEnqueue(in ev, ReadOnlySpan<byte>.Empty, out bool isCtrlOverflow) && isCtrlOverflow)
                {
                    context.SignalCtrlOverflowFailure();
                }
            }
            catch
            {
                context.SignalCtrlOverflowFailure();
            }
            finally
            {
                context.ExitCallback();
            }
        }

        /// <summary>
        /// [기능]: 네이티브 로컬 ICE 후보 생성 콜백. 큐 적재만 수행한다.
        /// [작성자]: 윤승종
        /// </summary>
        [MonoPInvokeCallback(typeof(LibDataChannelApi.RtcCandidateCallback))]
        private static void OnNativeLocalCandidate(int pc, IntPtr candPtr, IntPtr midPtr, IntPtr userPtr)
        {
            if (!TryAcquireCallbackContext(userPtr, out NativePeerContext context))
            {
                return;
            }

            try
            {
                string candidate = PtrToUtf8String(candPtr);
                if (string.IsNullOrEmpty(candidate))
                {
                    return;
                }

                string mid = PtrToUtf8String(midPtr) ?? "0";
                RtcEvent ev = new RtcEvent(
                    kind: RtcEventKind.LocalCandidate,
                    peer: context.LocalPeerHandle,
                    candidate: candidate,
                    mid: mid);

                if (!context.EventQueue.TryEnqueue(in ev, ReadOnlySpan<byte>.Empty, out bool isCtrlOverflow) && isCtrlOverflow)
                {
                    context.SignalCtrlOverflowFailure();
                }
            }
            catch
            {
                context.SignalCtrlOverflowFailure();
            }
            finally
            {
                context.ExitCallback();
            }
        }

        /// <summary>
        /// [기능]: 네이티브 PeerConnection 상태 변화 콜백. 큐 적재만 수행한다.
        /// [작성자]: 윤승종
        /// </summary>
        [MonoPInvokeCallback(typeof(LibDataChannelApi.RtcStateChangeCallback))]
        private static void OnNativeStateChange(int pc, LibDataChannelApi.RtcNativeState state, IntPtr userPtr)
        {
            if (!TryAcquireCallbackContext(userPtr, out NativePeerContext context))
            {
                return;
            }

            try
            {
                RtcPeerState mappedState = MapPeerState(state);
                RtcEvent ev = new RtcEvent(
                    kind: RtcEventKind.PeerState,
                    peer: context.LocalPeerHandle,
                    peerState: mappedState);

                if (!context.EventQueue.TryEnqueue(in ev, ReadOnlySpan<byte>.Empty, out bool isCtrlOverflow) && isCtrlOverflow)
                {
                    context.SignalCtrlOverflowFailure();
                }
            }
            catch
            {
                context.SignalCtrlOverflowFailure();
            }
            finally
            {
                context.ExitCallback();
            }
        }

        /// <summary>
        /// [기능]: 네이티브 ICE 후보 수집 완료(Complete) 콜백. 큐 적재만 수행한다.
        /// [작성자]: 윤승종
        /// </summary>
        [MonoPInvokeCallback(typeof(LibDataChannelApi.RtcGatheringStateCallback))]
        private static void OnNativeGatheringStateChange(int pc, LibDataChannelApi.RtcNativeGatheringState state, IntPtr userPtr)
        {
            if (state != LibDataChannelApi.RtcNativeGatheringState.Complete)
            {
                return;
            }

            if (!TryAcquireCallbackContext(userPtr, out NativePeerContext context))
            {
                return;
            }

            try
            {
                RtcEvent ev = new RtcEvent(
                    kind: RtcEventKind.IceGatheringDone,
                    peer: context.LocalPeerHandle);

                if (!context.EventQueue.TryEnqueue(in ev, ReadOnlySpan<byte>.Empty, out bool isCtrlOverflow) && isCtrlOverflow)
                {
                    context.SignalCtrlOverflowFailure();
                }
            }
            catch
            {
                context.SignalCtrlOverflowFailure();
            }
            finally
            {
                context.ExitCallback();
            }
        }

        /// <summary>
        /// [기능]: 네이티브 DataChannel 열림(open) 콜백. 큐 적재만 수행한다.
        /// [작성자]: 윤승종
        /// </summary>
        [MonoPInvokeCallback(typeof(LibDataChannelApi.RtcOpenCallback))]
        private static void OnNativeChannelOpen(int id, IntPtr userPtr)
        {
            if (!TryAcquireCallbackContext(userPtr, out NativePeerContext context))
            {
                return;
            }

            try
            {
                if (!context.TryResolveLogicalChannel(id, out byte channel))
                {
                    return;
                }

                RtcEvent ev = new RtcEvent(
                    kind: RtcEventKind.ChannelOpen,
                    peer: context.LocalPeerHandle,
                    channel: channel);

                if (!context.EventQueue.TryEnqueue(in ev, ReadOnlySpan<byte>.Empty, out bool isCtrlOverflow) && isCtrlOverflow)
                {
                    context.SignalCtrlOverflowFailure();
                }
            }
            catch
            {
                context.SignalCtrlOverflowFailure();
            }
            finally
            {
                context.ExitCallback();
            }
        }

        /// <summary>
        /// [기능]: 네이티브 DataChannel 닫힘(closed) 콜백. 큐 적재만 수행한다.
        /// [작성자]: 윤승종
        /// </summary>
        [MonoPInvokeCallback(typeof(LibDataChannelApi.RtcClosedCallback))]
        private static void OnNativeChannelClosed(int id, IntPtr userPtr)
        {
            if (!TryAcquireCallbackContext(userPtr, out NativePeerContext context))
            {
                return;
            }

            try
            {
                if (!context.TryResolveLogicalChannel(id, out byte channel))
                {
                    return;
                }

                RtcEvent ev = new RtcEvent(
                    kind: RtcEventKind.ChannelClosed,
                    peer: context.LocalPeerHandle,
                    channel: channel);

                if (!context.EventQueue.TryEnqueue(in ev, ReadOnlySpan<byte>.Empty, out bool isCtrlOverflow) && isCtrlOverflow)
                {
                    context.SignalCtrlOverflowFailure();
                }
            }
            catch
            {
                context.SignalCtrlOverflowFailure();
            }
            finally
            {
                context.ExitCallback();
            }
        }

        /// <summary>
        /// [기능]: 네이티브 DataChannel 오류 콜백. 피어 상태를 Failed로 큐에 적재하거나 오버플로 시 신호를 보존한다.
        /// [작성자]: 윤승종
        /// </summary>
        [MonoPInvokeCallback(typeof(LibDataChannelApi.RtcErrorCallback))]
        private static void OnNativeChannelError(int id, IntPtr errorPtr, IntPtr userPtr)
        {
            if (!TryAcquireCallbackContext(userPtr, out NativePeerContext context))
            {
                return;
            }

            try
            {
                RtcEvent ev = new RtcEvent(
                    kind: RtcEventKind.PeerState,
                    peer: context.LocalPeerHandle,
                    peerState: RtcPeerState.Failed);

                if (!context.EventQueue.TryEnqueue(in ev, ReadOnlySpan<byte>.Empty, out bool isCtrlOverflow) && isCtrlOverflow)
                {
                    context.SignalCtrlOverflowFailure();
                }
            }
            catch
            {
                context.SignalCtrlOverflowFailure();
            }
            finally
            {
                context.ExitCallback();
            }
        }

        /// <summary>
        /// [기능]: 네이티브 DataChannel 메시지 수신 콜백.
        ///         size >= 0인 바이너리 메시지만 IntPtr에서 고정 페이로드 링으로 직접 복사(메시지별 byte[] 할당 0)한다.
        ///         state(ch=1) 초과는 드롭하고, ctrl(ch=0) 초과는 컨텍스트에 Failed 신호를 보존한다.
        /// [작성자]: 윤승종
        /// </summary>
        [MonoPInvokeCallback(typeof(LibDataChannelApi.RtcMessageCallback))]
        private static void OnNativeChannelMessage(int id, IntPtr messagePtr, int size, IntPtr userPtr)
        {
            // libdatachannel 규약: size >= 0 은 바이너리, size < 0 은 null-terminated 텍스트 문자열
            if (size < 0)
            {
                return;
            }

            if (!TryAcquireCallbackContext(userPtr, out NativePeerContext context))
            {
                return;
            }

            try
            {
                if (!context.TryResolveLogicalChannel(id, out byte channel))
                {
                    return;
                }

                if (!context.EventQueue.TryEnqueueFromIntPtr(
                        context.LocalPeerHandle,
                        channel,
                        messagePtr,
                        size,
                        out bool isCtrlOverflow))
                {
                    if (isCtrlOverflow)
                    {
                        context.SignalCtrlOverflowFailure();
                    }
                }
            }
            catch
            {
                context.SignalCtrlOverflowFailure();
            }
            finally
            {
                context.ExitCallback();
            }
        }

        /// <summary>
        /// [기능]: 네이티브 DataChannel bufferedAmountLow 콜백. 큐 적재만 수행한다.
        /// [작성자]: 윤승종
        /// </summary>
        [MonoPInvokeCallback(typeof(LibDataChannelApi.RtcBufferedAmountLowCallback))]
        private static void OnNativeBufferedAmountLow(int id, IntPtr userPtr)
        {
            if (!TryAcquireCallbackContext(userPtr, out NativePeerContext context))
            {
                return;
            }

            try
            {
                if (!context.TryResolveLogicalChannel(id, out byte channel))
                {
                    return;
                }

                RtcEvent ev = new RtcEvent(
                    kind: RtcEventKind.BufferedLow,
                    peer: context.LocalPeerHandle,
                    channel: channel);

                if (!context.EventQueue.TryEnqueue(in ev, ReadOnlySpan<byte>.Empty, out bool isCtrlOverflow) && isCtrlOverflow)
                {
                    context.SignalCtrlOverflowFailure();
                }
            }
            catch
            {
                context.SignalCtrlOverflowFailure();
            }
            finally
            {
                context.ExitCallback();
            }
        }
        #endregion

        #region 내부 헬퍼 및 수명 관리 (Private Helpers & Lifecycle)
        /// <summary>
        /// [기능]: DataChannel에 사용자 포인터, 버퍼 하한 임계값 및 콜백들을 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void ConfigureNativeDataChannelCallbacks(int dcId, IntPtr userPtr)
        {
            LibDataChannelApi.rtcSetUserPointer(dcId, userPtr);
            CheckNativeResult(LibDataChannelApi.rtcSetBufferedAmountLowThreshold(dcId, BufferedAmountLowThresholdBytes), "rtcSetBufferedAmountLowThreshold");
            CheckNativeResult(LibDataChannelApi.rtcSetOpenCallback(dcId, s_onChannelOpenDelegate), "rtcSetOpenCallback");
            CheckNativeResult(LibDataChannelApi.rtcSetClosedCallback(dcId, s_onChannelClosedDelegate), "rtcSetClosedCallback");
            CheckNativeResult(LibDataChannelApi.rtcSetErrorCallback(dcId, s_onChannelErrorDelegate), "rtcSetErrorCallback");
            CheckNativeResult(LibDataChannelApi.rtcSetMessageCallback(dcId, s_onChannelMessageDelegate), "rtcSetMessageCallback");
            CheckNativeResult(LibDataChannelApi.rtcSetBufferedAmountLowCallback(dcId, s_onBufferedAmountLowDelegate), "rtcSetBufferedAmountLowCallback");
        }

        /// <summary>
        /// [기능]: 네이티브 API 반환 코드가 음수이면 예외를 발생시킨다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void CheckNativeResult(int result, string apiName)
        {
            if (result < 0)
            {
                throw new InvalidOperationException($"{apiName} 호출 실패: code={result}");
            }
        }

        /// <summary>
        /// [기능]: RtcIceServer 배열을 libdatachannel이 요구하는 RFC 3986 URI 문자열 포인터 배열로 변환한다.
        ///         credential은 절대 로그에 남기지 않는다.
        /// [작성자]: 윤승종
        /// </summary>
        internal static string FormatLibDataChannelIceServerUri(in RtcIceServer server)
        {
            if (string.IsNullOrWhiteSpace(server.Url))
            {
                return null;
            }

            string trimmedUrl = server.Url.Trim();
            if (string.IsNullOrEmpty(server.Username))
            {
                return trimmedUrl;
            }

            int colonIndex = trimmedUrl.IndexOf(':');
            if (colonIndex <= 0)
            {
                return trimmedUrl;
            }

            string scheme = trimmedUrl.Substring(0, colonIndex);
            string rest = trimmedUrl.Substring(colonIndex + 1);
            while (rest.StartsWith("/", StringComparison.Ordinal))
            {
                rest = rest.Substring(1);
            }

            // 이미 userinfo('@')가 포함되어 있으면 그대로 사용한다.
            int slashIndex = rest.IndexOf('/');
            int queryIndex = rest.IndexOf('?');
            int hostEnd = rest.Length;
            if (slashIndex >= 0 && slashIndex < hostEnd)
            {
                hostEnd = slashIndex;
            }

            if (queryIndex >= 0 && queryIndex < hostEnd)
            {
                hostEnd = queryIndex;
            }

            if (rest.IndexOf('@', 0, hostEnd) >= 0)
            {
                return $"{scheme}://{rest}";
            }

            string escapedUser = Uri.EscapeDataString(server.Username);
            string escapedPass = string.IsNullOrEmpty(server.Credential)
                ? string.Empty
                : Uri.EscapeDataString(server.Credential);

            return string.IsNullOrEmpty(escapedPass)
                ? $"{scheme}://{escapedUser}@{rest}"
                : $"{scheme}://{escapedUser}:{escapedPass}@{rest}";
        }

        /// <summary>
        /// [기능]: ICE 서버 URI 목록을 비관리 UTF-8 문자열 포인터 배열로 할당한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static int BuildNativeIceServerStrings(
            RtcIceServer[] servers,
            out IntPtr[] stringPtrs,
            out IntPtr arrayPtr)
        {
            stringPtrs = null;
            arrayPtr = IntPtr.Zero;

            if (servers == null || servers.Length == 0)
            {
                return 0;
            }

            List<string> formattedUris = new List<string>(servers.Length);
            for (int i = 0; i < servers.Length; i++)
            {
                string uri = FormatLibDataChannelIceServerUri(in servers[i]);
                if (!string.IsNullOrEmpty(uri))
                {
                    formattedUris.Add(uri);
                }
            }

            if (formattedUris.Count == 0)
            {
                return 0;
            }

            int count = formattedUris.Count;
            stringPtrs = new IntPtr[count];
            arrayPtr = Marshal.AllocHGlobal(IntPtr.Size * count);

            for (int i = 0; i < count; i++)
            {
                stringPtrs[i] = AllocUtf8NullTerminated(formattedUris[i]);
                Marshal.WriteIntPtr(arrayPtr, i * IntPtr.Size, stringPtrs[i]);
            }

            return count;
        }

        /// <summary>
        /// [기능]: 비관리 메모리에 할당된 ICE 서버 UTF-8 문자열과 배열 포인터를 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void FreeNativeIceServerStrings(IntPtr[] stringPtrs, IntPtr arrayPtr)
        {
            if (stringPtrs != null)
            {
                for (int i = 0; i < stringPtrs.Length; i++)
                {
                    if (stringPtrs[i] != IntPtr.Zero)
                    {
                        Marshal.FreeHGlobal(stringPtrs[i]);
                        stringPtrs[i] = IntPtr.Zero;
                    }
                }
            }

            if (arrayPtr != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(arrayPtr);
            }
        }

        /// <summary>
        /// [기능]: 관리 문자열을 null 종료 UTF-8 비관리 메모리 포인터로 할당한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static IntPtr AllocUtf8NullTerminated(string value)
        {
            byte[] utf8Bytes = Encoding.UTF8.GetBytes(value);
            IntPtr ptr = Marshal.AllocHGlobal(utf8Bytes.Length + 1);
            Marshal.Copy(utf8Bytes, 0, ptr, utf8Bytes.Length);
            Marshal.WriteByte(ptr, utf8Bytes.Length, 0);
            return ptr;
        }

        /// <summary>
        /// [기능]: 비관리 UTF-8 C 문자열 포인터를 관리 문자열로 변환한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static string PtrToUtf8String(IntPtr ptr)
        {
            if (ptr == IntPtr.Zero)
            {
                return null;
            }

            return Marshal.PtrToStringUTF8(ptr);
        }

        /// <summary>
        /// [기능]: 네이티브 콜백의 userPtr로부터 활성 NativePeerContext를 안전하게 획득한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool TryAcquireCallbackContext(IntPtr userPtr, out NativePeerContext context)
        {
            context = null;
            if (userPtr == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                GCHandle handle = GCHandle.FromIntPtr(userPtr);
                if (!handle.IsAllocated)
                {
                    return false;
                }

                context = handle.Target as NativePeerContext;
                if (context == null)
                {
                    return false;
                }

                return context.TryEnterCallback();
            }
            catch
            {
                context = null;
                return false;
            }
        }

        /// <summary>
        /// [기능]: libdatachannel rtcState를 도메인 RtcPeerState로 변환한다.
        /// [작성자]: 윤승종
        /// </summary>
        internal static RtcPeerState MapPeerState(LibDataChannelApi.RtcNativeState nativeState)
        {
            switch (nativeState)
            {
                case LibDataChannelApi.RtcNativeState.New:
                    return RtcPeerState.New;
                case LibDataChannelApi.RtcNativeState.Connecting:
                    return RtcPeerState.Connecting;
                case LibDataChannelApi.RtcNativeState.Connected:
                    return RtcPeerState.Connected;
                case LibDataChannelApi.RtcNativeState.Disconnected:
                    return RtcPeerState.Disconnected;
                case LibDataChannelApi.RtcNativeState.Failed:
                    return RtcPeerState.Failed;
                case LibDataChannelApi.RtcNativeState.Closed:
                default:
                    return RtcPeerState.Closed;
            }
        }

        /// <summary>
        /// [기능]: 네이티브 생성 전에 실패한 초기 컨텍스트의 GCHandle을 즉시 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void ReleaseEarlyContext(NativePeerContext context)
        {
            context.TryBeginClose();
            context.MarkNativeDeleted();
            if (context.SelfHandle.IsAllocated)
            {
                context.SelfHandle.Free();
            }
        }

        /// <summary>
        /// [기능]: 단위 테스트에서 네이티브 라이브러리 없이 활성 피어 컨텍스트를 등록해 오버플로·종단·quiescence 수명을 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        internal NativePeerContext RegisterSyntheticPeerForTest(int localPeerHandle, int pcId = 100, int ctrlDcId = 101, int stateDcId = 102)
        {
            NativePeerContext context = new NativePeerContext(localPeerHandle, m_eventQueue)
            {
                NativePcId = pcId,
                NativeCtrlDcId = ctrlDcId,
                NativeStateDcId = stateDcId
            };
            context.SelfHandle = GCHandle.Alloc(context, GCHandleType.Normal);
            m_peers[localPeerHandle] = context;
            return context;
        }

        /// <summary>
        /// [기능]: CreatePeer 도중 일부 네이티브 객체만 생성된 상태에서 실패했을 때 정리한다.
        ///         네이티브 삭제가 실제로 성공했을 때만 MarkNativeDeleted를 기록하며, 삭제 실패 시에는 GCHandle을 해제하지 않고 보존한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void CleanupPartialNativePeer(NativePeerContext context, int pcId, int ctrlDcId, int stateDcId)
        {
            context.TryBeginClose();
            bool deletedOk = m_nativeDeleter(pcId, ctrlDcId, stateDcId);
            if (deletedOk)
            {
                context.MarkNativeDeleted();
            }

            m_eventQueue.PurgePeer(context.LocalPeerHandle);

            if (pcId > 0 || !deletedOk)
            {
                m_retiredHandles.Add(new RetiredHandleEntry
                {
                    Context = context,
                    RetiredAtPollTick = m_pollTickCounter
                });
            }
            else if (context.SelfHandle.IsAllocated)
            {
                context.SelfHandle.Free();
            }
        }

        /// <summary>
        /// [기능]: 피어 컨텍스트를 닫힘 상태로 전환하고(큐 락 밖에서) 네이티브 채널·피어를 삭제한 뒤,
        ///         네이티브 삭제가 실제로 성공했을 때만 MarkNativeDeleted를 표시하여 다음 메인 스레드 폴링 프레임에 GCHandle을 회수한다.
        ///         만약 네이티브 삭제가 실패하면 MarkNativeDeleted를 호출하지 않아 GCHandle을 조기 해제(use-after-free)하지 않고 보존한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void CloseAndRetirePeerContext(
            NativePeerContext context,
            bool enqueueTerminalState,
            RtcPeerState terminalState)
        {
            if (context == null)
            {
                return;
            }

            context.TryBeginClose();

            int pcId = context.NativePcId;
            int ctrlDcId = context.NativeCtrlDcId;
            int stateDcId = context.NativeStateDcId;
            context.NativePcId = -1;
            context.NativeCtrlDcId = -1;
            context.NativeStateDcId = -1;

            // 큐 락을 보유하지 않은 상태에서 네이티브 콜백 해제 및 삭제를 수행한다(교착 방지).
            bool deletedOk = m_nativeDeleter(pcId, ctrlDcId, stateDcId);
            if (deletedOk)
            {
                context.MarkNativeDeleted();
            }

            // 닫힌/실패한 피어의 미소비 stale 이벤트(Connected/Open/Message 등)를 모두 제거하고, 요청된 종단 상태만 1회 남긴다.
            m_eventQueue.PurgePeer(context.LocalPeerHandle);
            if (enqueueTerminalState)
            {
                m_eventQueue.TryEnqueueTerminalPeerState(context.LocalPeerHandle, terminalState);
            }

            m_retiredHandles.Add(new RetiredHandleEntry
            {
                Context = context,
                RetiredAtPollTick = m_pollTickCounter
            });
        }

        /// <summary>
        /// [기능]: 네이티브 DataChannel 및 PeerConnection의 user_ptr과 콜백을 해제하고 삭제한다.
        ///         모든 유효 핸들의 삭제 반환 코드가 성공(>= 0)이고 예외가 없을 때만 true를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool DeleteNativeHandlesSafely(int pcId, int ctrlDcId, int stateDcId)
        {
            bool allSucceeded = true;

            if (ctrlDcId > 0)
            {
                try
                {
                    LibDataChannelApi.rtcSetUserPointer(ctrlDcId, IntPtr.Zero);
                    LibDataChannelApi.rtcSetOpenCallback(ctrlDcId, null);
                    LibDataChannelApi.rtcSetClosedCallback(ctrlDcId, null);
                    LibDataChannelApi.rtcSetErrorCallback(ctrlDcId, null);
                    LibDataChannelApi.rtcSetMessageCallback(ctrlDcId, null);
                    LibDataChannelApi.rtcSetBufferedAmountLowCallback(ctrlDcId, null);
                    if (LibDataChannelApi.rtcDeleteDataChannel(ctrlDcId) < 0)
                    {
                        allSucceeded = false;
                    }
                }
                catch
                {
                    allSucceeded = false;
                }
            }

            if (stateDcId > 0)
            {
                try
                {
                    LibDataChannelApi.rtcSetUserPointer(stateDcId, IntPtr.Zero);
                    LibDataChannelApi.rtcSetOpenCallback(stateDcId, null);
                    LibDataChannelApi.rtcSetClosedCallback(stateDcId, null);
                    LibDataChannelApi.rtcSetErrorCallback(stateDcId, null);
                    LibDataChannelApi.rtcSetMessageCallback(stateDcId, null);
                    LibDataChannelApi.rtcSetBufferedAmountLowCallback(stateDcId, null);
                    if (LibDataChannelApi.rtcDeleteDataChannel(stateDcId) < 0)
                    {
                        allSucceeded = false;
                    }
                }
                catch
                {
                    allSucceeded = false;
                }
            }

            if (pcId > 0)
            {
                try
                {
                    LibDataChannelApi.rtcSetUserPointer(pcId, IntPtr.Zero);
                    LibDataChannelApi.rtcSetLocalDescriptionCallback(pcId, null);
                    LibDataChannelApi.rtcSetLocalCandidateCallback(pcId, null);
                    LibDataChannelApi.rtcSetStateChangeCallback(pcId, null);
                    LibDataChannelApi.rtcSetGatheringStateChangeCallback(pcId, null);
                    if (LibDataChannelApi.rtcDeletePeerConnection(pcId) < 0)
                    {
                        allSucceeded = false;
                    }
                }
                catch
                {
                    allSucceeded = false;
                }
            }

            return allSucceeded;
        }

        /// <summary>
        /// [기능]: 설계 §2.4의 quiescence 규칙(rtcDeletePeerConnection 반환 → in-flight 콜백 0 → 다음 메인 프레임)에 따라 GCHandle을 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ReclaimQuiescentHandles()
        {
            for (int i = m_retiredHandles.Count - 1; i >= 0; i--)
            {
                RetiredHandleEntry entry = m_retiredHandles[i];
                if (m_pollTickCounter <= entry.RetiredAtPollTick)
                {
                    continue;
                }

                if (!entry.Context.IsQuiescentForFree())
                {
                    continue;
                }

                if (entry.Context.SelfHandle.IsAllocated)
                {
                    entry.Context.SelfHandle.Free();
                }

                m_retiredHandles.RemoveAt(i);
            }
        }

        /// <summary>
        /// [기능]: 드라이버 Dispose 시 rtcCleanup 이후 quiescent 상태인 모든 GCHandle을 즉시 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ForceReclaimAllQuiescentHandlesOnDispose()
        {
            for (int i = m_retiredHandles.Count - 1; i >= 0; i--)
            {
                RetiredHandleEntry entry = m_retiredHandles[i];
                if (entry.Context.IsQuiescentForFree())
                {
                    if (entry.Context.SelfHandle.IsAllocated)
                    {
                        entry.Context.SelfHandle.Free();
                    }

                    m_retiredHandles.RemoveAt(i);
                }
            }
        }
        /// <summary>
        /// [기능]: v0.24.6 C API의 양쪽 NUL 포함 길이 중 최댓값을 반환한다(음수는 실패).
        /// [작성자]: 윤승종
        /// </summary>
        private static int QueryNativeSelectedCandidatePair(int peer, byte[] local, byte[] remote)
        {
            return LibDataChannelApi.rtcGetSelectedCandidatePair(peer, local, local.Length, remote, remote.Length);
        }

        /// <summary>
        /// [기능]: 선택 후보의 필수 8토큰·수치 범위·확장 쌍·NUL 종료를 검사해 relay를 판정한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool TryParseSelectedCandidate(ReadOnlySpan<byte> buffer, out bool isRelay)
        {
            isRelay = false;
            int end = buffer.IndexOf((byte)0);
            if (end <= 0)
            {
                return false;
            }

            ReadOnlySpan<byte> remaining = buffer.Slice(0, end);
            if (remaining.Length > 2 && remaining[0] == 'a' && remaining[1] == '=')
            {
                remaining = remaining.Slice(2);
            }

            if (!TryReadCandidateToken(ref remaining, out ReadOnlySpan<byte> foundation) || foundation.Length <= 10 ||
                !AsciiEquals(foundation.Slice(0, 10), "candidate:") || foundation.Length > 42)
            {
                return false;
            }

            for (int i = 10; i < foundation.Length; i++)
            {
                byte c = foundation[i];
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') ||
                    (c >= '0' && c <= '9') || c == '+' || c == '/'))
                {
                    return false;
                }
            }

            if (!TryReadCandidateToken(ref remaining, out ReadOnlySpan<byte> component) || !IsCandidateNumber(component, 1, 256) ||
                !TryReadCandidateToken(ref remaining, out ReadOnlySpan<byte> transport) ||
                (!AsciiEquals(transport, "udp") && !AsciiEquals(transport, "tcp")) ||
                !TryReadCandidateToken(ref remaining, out ReadOnlySpan<byte> priority) || !IsCandidateNumber(priority, 0, uint.MaxValue) ||
                !TryReadCandidateToken(ref remaining, out _) ||
                !TryReadCandidateToken(ref remaining, out ReadOnlySpan<byte> port) || !IsCandidateNumber(port, 1, 65535) ||
                !TryReadCandidateToken(ref remaining, out ReadOnlySpan<byte> typ) || !AsciiEquals(typ, "typ") ||
                !TryReadCandidateToken(ref remaining, out ReadOnlySpan<byte> type))
            {
                return false;
            }

            bool relay = AsciiEquals(type, "relay");
            if (!relay && !AsciiEquals(type, "host") && !AsciiEquals(type, "srflx") && !AsciiEquals(type, "prflx"))
            {
                return false;
            }

            // related port는 진단/프라이버시용 0을 허용하며 실제 접속 port의 검증과 분리한다.
            while (!remaining.IsEmpty)
            {
                if (!TryReadCandidateToken(ref remaining, out ReadOnlySpan<byte> key) ||
                    !TryReadCandidateToken(ref remaining, out ReadOnlySpan<byte> value) || AsciiEquals(key, "typ") ||
                    (AsciiEquals(key, "rport") && !IsCandidateNumber(value, 0, 65535)))
                {
                    return false;
                }
            }

            isRelay = relay;
            return true;
        }

        /// <summary>
        /// [기능]: 다음 ASCII 공백 구분 토큰을 읽고 제어·비ASCII 문자를 거부한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool TryReadCandidateToken(ref ReadOnlySpan<byte> remaining, out ReadOnlySpan<byte> token)
        {
            int start = 0;
            while (start < remaining.Length && (remaining[start] == ' ' || remaining[start] == '\t'))
            {
                start++;
            }
            int end = start;
            while (end < remaining.Length && remaining[end] != ' ' && remaining[end] != '\t')
            {
                if (remaining[end] < 33 || remaining[end] > 126)
                {
                    token = default;
                    return false;
                }
                end++;
            }
            token = remaining.Slice(start, end - start);
            // 끝 공백은 허용하되, 뒤에 단독 확장 키가 남으면 다음 value 조회에서 실패한다.
            while (end < remaining.Length && (remaining[end] == ' ' || remaining[end] == '\t'))
            {
                end++;
            }
            remaining = remaining.Slice(end);
            return !token.IsEmpty;
        }

        /// <summary>
        /// [기능]: ASCII 토큰과 상수 문자열을 할당 없이 대소문자 무시 비교한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool AsciiEquals(ReadOnlySpan<byte> token, string value)
        {
            if (token.Length != value.Length)
            {
                return false;
            }
            for (int i = 0; i < token.Length; i++)
            {
                byte c = token[i];
                if (c >= 'A' && c <= 'Z')
                {
                    c += 32;
                }
                if (c != value[i])
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// [기능]: 부호 없는 ICE 수치 토큰을 오버플로 없이 지정 범위로 검사한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool IsCandidateNumber(ReadOnlySpan<byte> token, uint minimum, uint maximum)
        {
            if (token.IsEmpty)
            {
                return false;
            }
            uint value = 0;
            for (int i = 0; i < token.Length; i++)
            {
                uint digit = (uint)(token[i] - '0');
                if (digit > 9 || value > (maximum - digit) / 10)
                {
                    return false;
                }
                value = value * 10 + digit;
            }
            return value >= minimum && value <= maximum;
        }
        #endregion
    }
}

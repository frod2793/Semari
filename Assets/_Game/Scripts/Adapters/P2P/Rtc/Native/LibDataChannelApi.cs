using System;
using System.Runtime.InteropServices;

namespace Semari.Adapters.P2P.Rtc.Native
{
    /// <summary>
    /// [기능]: libdatachannel v0.24.6 공식 C 헤더(include/rtc/rtc.h) 기반 C# P/Invoke ABI 선언.
    ///         C bool은 MarshalAs(UnmanagedType.I1)(1바이트), 열거형은 C int(4바이트),
    ///         콜백은 CallingConvention.Cdecl 및 AOT 호환 시그니처로 고정한다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class LibDataChannelApi
    {
        #region 상수 (Constants)
        public const string LibraryName = "datachannel";

        public const int RtcErrSuccess = 0;
        public const int RtcErrInvalid = -1;
        public const int RtcErrFailure = -2;
        public const int RtcErrNotAvail = -3;
        public const int RtcErrTooSmall = -4;

        public const int ExpectedPointerSize64 = 8;
        public const int ExpectedConfigurationSize64 = 56;
        public const int ExpectedReliabilitySize = 12;
        public const int ExpectedDataChannelInitSize64 = 32;
        public const int ExpectedSctpSettingsSize = 48;
        #endregion

        #region 열거형 (Enums — C int 4바이트 ABI)
        /// <summary>
        /// [기능]: libdatachannel rtcState (PeerConnection 상태, C enum = 4바이트 int).
        /// [작성자]: 윤승종
        /// </summary>
        public enum RtcNativeState : int
        {
            New = 0,
            Connecting = 1,
            Connected = 2,
            Disconnected = 3,
            Failed = 4,
            Closed = 5
        }

        /// <summary>
        /// [기능]: libdatachannel rtcIceState (ICE 연결 상태, C enum = 4바이트 int).
        /// [작성자]: 윤승종
        /// </summary>
        public enum RtcNativeIceState : int
        {
            New = 0,
            Checking = 1,
            Connected = 2,
            Completed = 3,
            Failed = 4,
            Disconnected = 5,
            Closed = 6
        }

        /// <summary>
        /// [기능]: libdatachannel rtcGatheringState (ICE 후보 수집 상태, C enum = 4바이트 int).
        /// [작성자]: 윤승종
        /// </summary>
        public enum RtcNativeGatheringState : int
        {
            New = 0,
            InProgress = 1,
            Complete = 2
        }

        /// <summary>
        /// [기능]: libdatachannel rtcSignalingState (SDP 협상 상태, C enum = 4바이트 int).
        /// [작성자]: 윤승종
        /// </summary>
        public enum RtcNativeSignalingState : int
        {
            Stable = 0,
            HaveLocalOffer = 1,
            HaveRemoteOffer = 2,
            HaveLocalPranswer = 3,
            HaveRemotePranswer = 4
        }

        /// <summary>
        /// [기능]: libdatachannel rtcLogLevel (네이티브 로거 레벨, C enum = 4바이트 int).
        /// [작성자]: 윤승종
        /// </summary>
        public enum RtcNativeLogLevel : int
        {
            None = 0,
            Fatal = 1,
            Error = 2,
            Warning = 3,
            Info = 4,
            Debug = 5,
            Verbose = 6
        }

        /// <summary>
        /// [기능]: libdatachannel rtcCertificateType (인증서 종류, C enum = 4바이트 int).
        /// [작성자]: 윤승종
        /// </summary>
        public enum RtcNativeCertificateType : int
        {
            Default = 0,
            Ecdsa = 1,
            Rsa = 2
        }

        /// <summary>
        /// [기능]: libdatachannel rtcTransportPolicy (ICE 후보 전송 정책, C enum = 4바이트 int).
        /// [작성자]: 윤승종
        /// </summary>
        public enum RtcNativeTransportPolicy : int
        {
            All = 0,
            Relay = 1
        }
        #endregion

        #region 구조체 (Structs — 64-bit C ABI 레이아웃 일치)
        /// <summary>
        /// [기능]: libdatachannel rtcConfiguration 구조체 (64비트 기준 56바이트).
        ///         include/rtc/rtc.h lines 187~202 레이아웃과 정확히 일치한다.
        /// [작성자]: 윤승종
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct RtcNativeConfiguration
        {
            public IntPtr IceServers;
            public int IceServersCount;
            public IntPtr ProxyServer;
            public IntPtr BindAddress;
            public RtcNativeCertificateType CertificateType;
            public RtcNativeTransportPolicy IceTransportPolicy;

            [MarshalAs(UnmanagedType.I1)]
            public bool EnableIceTcp;

            [MarshalAs(UnmanagedType.I1)]
            public bool EnableIceUdpMux;

            [MarshalAs(UnmanagedType.I1)]
            public bool DisableAutoNegotiation;

            [MarshalAs(UnmanagedType.I1)]
            public bool ForceMediaTransport;

            public ushort PortRangeBegin;
            public ushort PortRangeEnd;
            public int Mtu;
            public int MaxMessageSize;
        }

        /// <summary>
        /// [기능]: libdatachannel rtcReliability 구조체 (12바이트).
        ///         include/rtc/rtc.h lines 265~270 레이아웃과 정확히 일치한다.
        /// [작성자]: 윤승종
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct RtcNativeReliability
        {
            [MarshalAs(UnmanagedType.I1)]
            public bool Unordered;

            [MarshalAs(UnmanagedType.I1)]
            public bool Unreliable;

            public uint MaxPacketLifeTime;
            public uint MaxRetransmits;
        }

        /// <summary>
        /// [기능]: libdatachannel rtcDataChannelInit 구조체 (64비트 기준 32바이트).
        ///         include/rtc/rtc.h lines 272~278 레이아웃과 정확히 일치한다.
        /// [작성자]: 윤승종
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct RtcNativeDataChannelInit
        {
            public RtcNativeReliability Reliability;
            public IntPtr Protocol;

            [MarshalAs(UnmanagedType.I1)]
            public bool Negotiated;

            [MarshalAs(UnmanagedType.I1)]
            public bool ManualStream;

            public ushort Stream;
        }

        /// <summary>
        /// [기능]: libdatachannel rtcSctpSettings 구조체 (48바이트).
        ///         include/rtc/rtc.h lines 521~534 레이아웃과 정확히 일치한다.
        /// [작성자]: 윤승종
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct RtcNativeSctpSettings
        {
            public int RecvBufferSize;
            public int SendBufferSize;
            public int MaxChunksOnQueue;
            public int InitialCongestionWindow;
            public int MaxBurst;
            public int CongestionControlModule;
            public int DelayedSackTimeMs;
            public int MinRetransmitTimeoutMs;
            public int MaxRetransmitTimeoutMs;
            public int InitialRetransmitTimeoutMs;
            public int MaxRetransmitAttempts;
            public int HeartbeatIntervalMs;
        }
        #endregion

        #region 콜백 델리게이트 (Callback Delegates — Cdecl, IL2CPP AOT 호환)
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void RtcLogCallback(RtcNativeLogLevel level, IntPtr message);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void RtcDescriptionCallback(int pc, IntPtr sdp, IntPtr type, IntPtr userPtr);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void RtcCandidateCallback(int pc, IntPtr cand, IntPtr mid, IntPtr userPtr);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void RtcStateChangeCallback(int pc, RtcNativeState state, IntPtr userPtr);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void RtcIceStateChangeCallback(int pc, RtcNativeIceState state, IntPtr userPtr);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void RtcGatheringStateCallback(int pc, RtcNativeGatheringState state, IntPtr userPtr);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void RtcSignalingStateCallback(int pc, RtcNativeSignalingState state, IntPtr userPtr);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void RtcDataChannelCallback(int pc, int dc, IntPtr userPtr);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void RtcOpenCallback(int id, IntPtr userPtr);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void RtcClosedCallback(int id, IntPtr userPtr);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void RtcErrorCallback(int id, IntPtr error, IntPtr userPtr);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void RtcMessageCallback(int id, IntPtr message, int size, IntPtr userPtr);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void RtcBufferedAmountLowCallback(int id, IntPtr userPtr);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        public delegate void RtcAvailableCallback(int id, IntPtr userPtr);
        #endregion

        #region P/Invoke 진입점 (P/Invoke Entry Points)
        /// <summary>
        /// [기능]: 네이티브 로거 레벨과 콜백을 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern void rtcInitLogger(RtcNativeLogLevel level, RtcLogCallback cb);

        /// <summary>
        /// [기능]: 지정한 pc/dc id에 사용자 포인터(user_ptr)를 연결한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern void rtcSetUserPointer(int id, IntPtr ptr);

        /// <summary>
        /// [기능]: 지정한 pc/dc id에 연결된 사용자 포인터(user_ptr)를 조회한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern IntPtr rtcGetUserPointer(int i);

        /// <summary>
        /// [기능]: 설정 구조체로 네이티브 PeerConnection을 생성하고 양수 pc id(실패 시 음수 오류 코드)를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcCreatePeerConnection(ref RtcNativeConfiguration config);

        /// <summary>
        /// [기능]: 지정한 PeerConnection을 닫는다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcClosePeerConnection(int pc);

        /// <summary>
        /// [기능]: 지정한 PeerConnection을 닫고 네이티브 맵에서 제거한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcDeletePeerConnection(int pc);

        /// <summary>
        /// [기능]: 로컬 SDP(Offer/Answer) 생성 완료 콜백을 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSetLocalDescriptionCallback(int pc, RtcDescriptionCallback cb);

        /// <summary>
        /// [기능]: 로컬 Trickle ICE 후보 생성 콜백을 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSetLocalCandidateCallback(int pc, RtcCandidateCallback cb);

        /// <summary>
        /// [기능]: PeerConnection 상태 변화 콜백을 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSetStateChangeCallback(int pc, RtcStateChangeCallback cb);

        /// <summary>
        /// [기능]: ICE 상태 변화 콜백을 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSetIceStateChangeCallback(int pc, RtcIceStateChangeCallback cb);

        /// <summary>
        /// [기능]: ICE 후보 수집(Gathering) 상태 변화 콜백을 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSetGatheringStateChangeCallback(int pc, RtcGatheringStateCallback cb);

        /// <summary>
        /// [기능]: 시그널링 상태 변화 콜백을 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSetSignalingStateChangeCallback(int pc, RtcSignalingStateCallback cb);

        /// <summary>
        /// [기능]: 지정한 타입("offer" 또는 "answer", NULL 시 자동 추론)으로 로컬 SDP 생성 및 ICE 수집을 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSetLocalDescription(int pc, [MarshalAs(UnmanagedType.LPUTF8Str)] string type);

        /// <summary>
        /// [기능]: 원격 피어의 SDP와 타입("offer" 또는 "answer")을 설정한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSetRemoteDescription(
            int pc,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string sdp,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string type);

        /// <summary>
        /// [기능]: 원격 피어의 Trickle ICE 후보와 mid를 추가한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcAddRemoteCandidate(
            int pc,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string cand,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string mid);

        /// <summary>
        /// [기능]: 로컬 SDP 문자열을 버퍼로 조회한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcGetLocalDescription(int pc, IntPtr buffer, int size);

        /// <summary>
        /// [기능]: 원격 SDP 문자열을 버퍼로 조회한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcGetRemoteDescription(int pc, IntPtr buffer, int size);

        /// <summary>
        /// [기능]: 로컬 SDP 타입 문자열을 버퍼로 조회한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcGetLocalDescriptionType(int pc, IntPtr buffer, int size);

        /// <summary>
        /// [기능]: 원격 SDP 타입 문자열을 버퍼로 조회한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcGetRemoteDescriptionType(int pc, IntPtr buffer, int size);

        /// <summary>
        /// [기능]: 상태 변경이나 후보 수집을 트리거하지 않고 SDP Offer 문자열만 생성한다(특수 목적용).
        ///         표준 협상에는 rtcSetLocalDescription(pc, "offer")를 사용한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcCreateOffer(int pc, IntPtr buffer, int size);

        /// <summary>
        /// [기능]: 상태 변경이나 후보 수집을 트리거하지 않고 SDP Answer 문자열만 생성한다(특수 목적용).
        ///         표준 협상에는 rtcSetLocalDescription(pc, "answer")를 사용한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcCreateAnswer(int pc, IntPtr buffer, int size);

        /// <summary>
        /// [기능]: 선택된 로컬/원격 후보 쌍 문자열을 조회한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcGetSelectedCandidatePair(
            int pc,
            [Out] byte[] local,
            int localSize,
            [Out] byte[] remote,
            int remoteSize);

        /// <summary>
        /// [기능]: PeerConnection에 재협상이 필요한지 여부를 반환한다(C bool 1바이트).
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.I1)]
        public static extern bool rtcIsNegotiationNeeded(int pc);

        /// <summary>
        /// [기능]: DataChannel 열림(open) 콜백을 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSetOpenCallback(int id, RtcOpenCallback cb);

        /// <summary>
        /// [기능]: DataChannel 닫힘(closed) 콜백을 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSetClosedCallback(int id, RtcClosedCallback cb);

        /// <summary>
        /// [기능]: DataChannel 오류 콜백을 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSetErrorCallback(int id, RtcErrorCallback cb);

        /// <summary>
        /// [기능]: DataChannel 메시지 수신 콜백을 등록한다(size >= 0 바이너리, size < 0 텍스트).
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSetMessageCallback(int id, RtcMessageCallback cb);

        /// <summary>
        /// [기능]: DataChannel로 메시지를 송신한다(size >= 0이면 바이너리 프레임 송신).
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSendMessage(int id, IntPtr data, int size);

        /// <summary>
        /// [기능]: 관리 바이트 배열 버퍼에서 지정한 길이만큼 DataChannel 바이너리 메시지를 송신한다(unsafe 불필요).
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSendMessage(int id, [In] byte[] data, int size);

        /// <summary>
        /// [기능]: DataChannel을 닫는다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcClose(int id);

        /// <summary>
        /// [기능]: DataChannel을 닫고 네이티브 맵에서 제거한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcDelete(int id);

        /// <summary>
        /// [기능]: DataChannel이 열려 있는지 반환한다(C bool 1바이트).
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.I1)]
        public static extern bool rtcIsOpen(int id);

        /// <summary>
        /// [기능]: DataChannel이 닫혀 있는지 반환한다(C bool 1바이트).
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.I1)]
        public static extern bool rtcIsClosed(int id);

        /// <summary>
        /// [기능]: DataChannel의 최대 메시지 바이트 크기를 조회한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcMaxMessageSize(int id);

        /// <summary>
        /// [기능]: DataChannel의 송신 대기 버퍼 바이트 수(bufferedAmount)를 조회한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcGetBufferedAmount(int id);

        /// <summary>
        /// [기능]: DataChannel의 bufferedAmountLow 임계값(바이트)을 설정한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSetBufferedAmountLowThreshold(int id, int amount);

        /// <summary>
        /// [기능]: DataChannel의 bufferedAmount가 임계값 이하로 내려갈 때 호출되는 콜백을 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSetBufferedAmountLowCallback(int id, RtcBufferedAmountLowCallback cb);

        /// <summary>
        /// [기능]: 원격에서 생성된 인밴드 DataChannel 수신 콜백을 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcSetDataChannelCallback(int pc, RtcDataChannelCallback cb);

        /// <summary>
        /// [기능]: 기본 설정으로 DataChannel을 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcCreateDataChannel(int pc, [MarshalAs(UnmanagedType.LPUTF8Str)] string label);

        /// <summary>
        /// [기능]: negotiated, manualStream, stream, reliability를 지정해 DataChannel을 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcCreateDataChannelEx(
            int pc,
            [MarshalAs(UnmanagedType.LPUTF8Str)] string label,
            ref RtcNativeDataChannelInit init);

        /// <summary>
        /// [기능]: 지정한 DataChannel을 닫고 네이티브 맵에서 삭제한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcDeleteDataChannel(int dc);

        /// <summary>
        /// [기능]: DataChannel의 SCTP stream id(0..65534)를 조회한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcGetDataChannelStream(int dc);

        /// <summary>
        /// [기능]: DataChannel의 reliability 설정을 조회한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern int rtcGetDataChannelReliability(int dc, out RtcNativeReliability reliability);

        /// <summary>
        /// [기능]: 전역 리소스를 사전 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern void rtcPreload();

        /// <summary>
        /// [기능]: 모든 네이티브 PeerConnection·DataChannel이 정리된 뒤 전역 스레드 풀과 전송 자원을 정리한다.
        /// [작성자]: 윤승종
        /// </summary>
        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl, ExactSpelling = true)]
        public static extern void rtcCleanup();
        #endregion

        #region 채널 초기화 프리셋 빌더 (Channel Init Builders)
        /// <summary>
        /// [기능]: 설계 §2.4·§4 기준 negotiated id=0(ctrl: reliable, ordered)용 rtcDataChannelInit 구조체를 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static RtcNativeDataChannelInit CreateCtrlChannelInit()
        {
            return new RtcNativeDataChannelInit
            {
                Reliability = new RtcNativeReliability
                {
                    Unordered = false,
                    Unreliable = false,
                    MaxPacketLifeTime = 0u,
                    MaxRetransmits = 0u
                },
                Protocol = IntPtr.Zero,
                Negotiated = true,
                ManualStream = true,
                Stream = RtcEventQueue.ChannelCtrl
            };
        }

        /// <summary>
        /// [기능]: 설계 §2.4·§4 기준 negotiated id=1(state: unordered, unreliable, maxRetransmits=0)용 rtcDataChannelInit 구조체를 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static RtcNativeDataChannelInit CreateStateChannelInit()
        {
            return new RtcNativeDataChannelInit
            {
                Reliability = new RtcNativeReliability
                {
                    Unordered = true,
                    Unreliable = true,
                    MaxPacketLifeTime = 0u,
                    MaxRetransmits = 0u
                },
                Protocol = IntPtr.Zero,
                Negotiated = true,
                ManualStream = true,
                Stream = RtcEventQueue.ChannelState
            };
        }

        /// <summary>
        /// [기능]: RtcPeerConfig로부터 disableAutoNegotiation=true가 설정된 rtcConfiguration 구조체를 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static RtcNativeConfiguration CreatePeerConfiguration(
            IntPtr iceServersArrayPtr,
            int iceServersCount,
            bool forceRelay)
        {
            return new RtcNativeConfiguration
            {
                IceServers = iceServersArrayPtr,
                IceServersCount = iceServersCount,
                ProxyServer = IntPtr.Zero,
                BindAddress = IntPtr.Zero,
                CertificateType = RtcNativeCertificateType.Default,
                IceTransportPolicy = forceRelay
                    ? RtcNativeTransportPolicy.Relay
                    : RtcNativeTransportPolicy.All,
                EnableIceTcp = false,
                EnableIceUdpMux = false,
                DisableAutoNegotiation = true,
                ForceMediaTransport = false,
                PortRangeBegin = 0,
                PortRangeEnd = 0,
                Mtu = 0,
                MaxMessageSize = 0
            };
        }
        #endregion
    }
}

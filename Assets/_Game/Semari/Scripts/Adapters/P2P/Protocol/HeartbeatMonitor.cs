using System;
using Semari.Adapters.P2P.Wire;

namespace Semari.Adapters.P2P.Protocol
{
    /// <summary>
    /// [기능]: Heartbeat(30) 송신 주체 구분(설계 §4: 0=C# 메인 루프, 1=브라우저 JS 타이머/visibilitychange).
    /// [작성자]: 윤승종
    /// </summary>
    public enum HeartbeatSource : byte
    {
        CSharp = 0,
        JavaScript = 1
    }

    /// <summary>
    /// [기능]: 피어별 Heartbeat 상태 판정 결과 열거형(설계 §6.3, 계획 §5.2).
    /// [작성자]: 윤승종
    /// </summary>
    public enum PeerHeartbeatStatus : byte
    {
        Healthy = 0,
        HostPaused = 1,
        Unstable = 2,
        Lost = 3
    }

    /// <summary>
    /// [기능]: Heartbeat(30) 제어 메시지의 10바이트 본문 DTO(설계 §4: sentMs u32 | visible u8 | source u8 | simTick u32).
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct HeartbeatPayload : IEquatable<HeartbeatPayload>
    {
        #region 상수 (Constants)
        public const int BodyByteSize = 10;
        public const int PacketByteSize = WireHeader.ByteSize + BodyByteSize; // 20 bytes
        #endregion

        #region 필드 (Fields)
        public readonly uint SentMilliseconds;
        public readonly bool IsVisible;
        public readonly HeartbeatSource Source;
        public readonly uint SimTick;
        #endregion

        #region 생성자 (Constructors)
        /// <summary>
        /// [기능]: Heartbeat 10바이트 본문 필드를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public HeartbeatPayload(
            uint sentMilliseconds,
            bool isVisible,
            HeartbeatSource source,
            uint simTick)
        {
            SentMilliseconds = sentMilliseconds;
            IsVisible = isVisible;
            Source = source;
            SimTick = simTick;
        }
        #endregion

        #region 직렬화 및 역직렬화 (Serialization)
        /// <summary>
        /// [기능]: Heartbeat 본문(10B)을 WireWriter에 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWriteBody(ref WireWriter writer)
        {
            if (Source > HeartbeatSource.JavaScript || writer.Remaining < BodyByteSize)
            {
                return false;
            }

            return writer.TryWriteUInt32(SentMilliseconds) &&
                   writer.TryWriteBoolean(IsVisible) &&
                   writer.TryWriteByte((byte)Source) &&
                   writer.TryWriteUInt32(SimTick);
        }

        /// <summary>
        /// [기능]: 공통 헤더(10B)와 Heartbeat 본문(10B)을 합쳐 20바이트 패킷을 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWritePacket(
            ref WireWriter writer,
            uint sessionEpoch,
            ushort levelGeneration,
            ushort sequence)
        {
            if (writer.Remaining < PacketByteSize)
            {
                return false;
            }

            WireHeader header = new WireHeader(WireMessageType.Heartbeat, sessionEpoch, levelGeneration, sequence);
            return header.TryWrite(ref writer) && TryWriteBody(ref writer);
        }

        /// <summary>
        /// [기능]: 공통 헤더 이후의 Heartbeat 본문(10B)을 읽고 source/visible 범위를 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryReadBody(ref WireReader reader, out HeartbeatPayload payload)
        {
            payload = default;
            if (reader.Remaining != BodyByteSize)
            {
                return false;
            }

            if (!reader.TryReadUInt32(out uint sentMs) ||
                !reader.TryReadBoolean(out bool isVisible) ||
                !reader.TryReadByte(out byte sourceByte) ||
                !reader.TryReadUInt32(out uint simTick))
            {
                return false;
            }

            if (sourceByte > (byte)HeartbeatSource.JavaScript)
            {
                return false;
            }

            HeartbeatSource source = (HeartbeatSource)sourceByte;
            // 설계 §4: 클라이언트·JS heartbeat의 simTick은 0이어야 함
            if (source == HeartbeatSource.JavaScript && simTick != 0u)
            {
                return false;
            }

            payload = new HeartbeatPayload(sentMs, isVisible, source, simTick);
            return true;
        }
        #endregion

        #region 비교 (Equality)
        /// <summary>
        /// [기능]: 다른 HeartbeatPayload와 모든 필드 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Equals(HeartbeatPayload other)
        {
            return SentMilliseconds == other.SentMilliseconds &&
                   IsVisible == other.IsVisible &&
                   Source == other.Source &&
                   SimTick == other.SimTick;
        }

        /// <summary>
        /// [기능]: 객체와 값 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override bool Equals(object obj)
        {
            return obj is HeartbeatPayload other && Equals(other);
        }

        /// <summary>
        /// [기능]: 해시코드를 계산한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override int GetHashCode()
        {
            return HashCode.Combine(SentMilliseconds, IsVisible, (byte)Source, SimTick);
        }
        #endregion
    }

    /// <summary>
    /// [기능]: 특정 시각에서 평가된 피어의 Heartbeat 세부 판정 스냅샷.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct PeerHeartbeatEvaluation : IEquatable<PeerHeartbeatEvaluation>
    {
        #region 필드 (Fields)
        public readonly PeerHeartbeatStatus Status;
        public readonly bool IsHostPaused;
        public readonly bool IsUnstable;
        public readonly bool IsLost;
        public readonly bool IsVisible;
        public readonly uint LastSimTick;
        #endregion

        #region 생성자 (Constructors)
        /// <summary>
        /// [기능]: 평가 결과 필드를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public PeerHeartbeatEvaluation(
            PeerHeartbeatStatus status,
            bool isHostPaused,
            bool isUnstable,
            bool isLost,
            bool isVisible,
            uint lastSimTick)
        {
            Status = status;
            IsHostPaused = isHostPaused;
            IsUnstable = isUnstable;
            IsLost = isLost;
            IsVisible = isVisible;
            LastSimTick = lastSimTick;
        }
        #endregion

        #region 비교 (Equality)
        /// <summary>
        /// [기능]: 다른 PeerHeartbeatEvaluation과 값 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Equals(PeerHeartbeatEvaluation other)
        {
            return Status == other.Status &&
                   IsHostPaused == other.IsHostPaused &&
                   IsUnstable == other.IsUnstable &&
                   IsLost == other.IsLost &&
                   IsVisible == other.IsVisible &&
                   LastSimTick == other.LastSimTick;
        }

        /// <summary>
        /// [기능]: 객체와 값 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override bool Equals(object obj)
        {
            return obj is PeerHeartbeatEvaluation other && Equals(other);
        }

        /// <summary>
        /// [기능]: 해시코드를 계산한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override int GetHashCode()
        {
            return HashCode.Combine((byte)Status, IsHostPaused, IsUnstable, IsLost, IsVisible, LastSimTick);
        }
        #endregion
    }

    /// <summary>
    /// [기능]: 피어별 C#/JS Heartbeat 수신 시각, 가시성(visible), 호스트 simTick 진행을 추적하여
    ///         HostPaused(visible=0 또는 호스트 simTick 2초 정체), Unstable(3초 미수신), Lost(C# heartbeat 60초 미수신)를
    ///         주입된 시계(nowSeconds) 기준으로 판정하는 모니터(설계 §6.3, 계획 §5.2).
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class HeartbeatMonitor
    {
        #region 상수 (Constants)
        public const int MaxTrackedPeers = 3;
        public const double DefaultHostSimStallSeconds = 2.0;
        public const double DefaultUnstableSeconds = 3.0;
        public const double DefaultLostSeconds = 60.0;
        #endregion

        #region 내부 타입 (Private Types)
        private struct PeerEntry
        {
            public int ActorNumber;
            public bool IsRemoteHost;
            public bool IsSimulatingLevel;
            public bool IsVisible;
            public bool HasReceivedCSharpTick;
            public uint LastSimTick;
            public double LastCSharpTimeSeconds;
            public double LastJsTimeSeconds;
            public double LastAnyTimeSeconds;
            public double LastSimTickAdvanceTimeSeconds;
        }
        #endregion

        #region 내부 필드 (Private Fields)
        private readonly PeerEntry[] m_peers = new PeerEntry[MaxTrackedPeers];
        private readonly double m_hostSimStallSeconds;
        private readonly double m_unstableSeconds;
        private readonly double m_lostSeconds;
        #endregion

        #region 생성자 (Constructors)
        /// <summary>
        /// [기능]: 지정한 임계 시간(기본 HostPaused=2초, Unstable=3초, Lost=60초)으로 HeartbeatMonitor를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public HeartbeatMonitor(
            double hostSimStallSeconds = DefaultHostSimStallSeconds,
            double unstableSeconds = DefaultUnstableSeconds,
            double lostSeconds = DefaultLostSeconds)
        {
            m_hostSimStallSeconds = hostSimStallSeconds > 0.0 ? hostSimStallSeconds : DefaultHostSimStallSeconds;
            m_unstableSeconds = unstableSeconds > 0.0 ? unstableSeconds : DefaultUnstableSeconds;
            m_lostSeconds = lostSeconds > 0.0 ? lostSeconds : DefaultLostSeconds;
        }
        #endregion

        #region 피어 등록 및 수신 처리 (Peer Registration and Heartbeat Handling)
        /// <summary>
        /// [기능]: 추적할 원격 피어(ActorNumber)를 등록하고 초기 기준 시각을 설정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool RegisterPeer(
            int actorNumber,
            bool isRemoteHost,
            double nowSeconds,
            bool isSimulatingLevel = true)
        {
            if (actorNumber <= 0)
            {
                return false;
            }

            int index = FindPeerIndex(actorNumber);
            if (index < 0)
            {
                index = FindEmptySlotIndex();
                if (index < 0)
                {
                    return false;
                }
            }

            m_peers[index] = new PeerEntry
            {
                ActorNumber = actorNumber,
                IsRemoteHost = isRemoteHost,
                IsSimulatingLevel = isSimulatingLevel,
                IsVisible = true,
                HasReceivedCSharpTick = false,
                LastSimTick = 0u,
                LastCSharpTimeSeconds = nowSeconds,
                LastJsTimeSeconds = nowSeconds,
                LastAnyTimeSeconds = nowSeconds,
                LastSimTickAdvanceTimeSeconds = nowSeconds
            };
            return true;
        }

        /// <summary>
        /// [기능]: 원격 피어 추적을 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool UnregisterPeer(int actorNumber)
        {
            int index = FindPeerIndex(actorNumber);
            if (index < 0)
            {
                return false;
            }

            m_peers[index] = default;
            return true;
        }

        /// <summary>
        /// [기능]: 원격 호스트의 인게임 레벨 시뮬레이션 진행 여부(Loading/Lobby=false, LevelBegin 후 Playing=true)를 전환한다.
        ///         - 동일 상태 재호출(예: true -> true, false -> false)은 멱등(no-op)으로 처리하여 실제 simTick 정체 타이머가 초기화되지 않게 보존한다.
        ///         - 상태가 실제로 전환(true <-> false)될 때만 마지막 C#/JS 생존 시각(Lost/Unstable 타이머)과 가시성을 유지한 채,
        ///           Scoped LevelNetSync가 새 레벨에서 hostTick=0부터 시작할 수 있도록 HasReceivedCSharpTick·LastSimTick·LastSimTickAdvanceTimeSeconds를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetRemoteHostSimulating(int actorNumber, bool isSimulatingLevel, double nowSeconds)
        {
            int index = FindPeerIndex(actorNumber);
            if (index < 0)
            {
                return;
            }

            ref PeerEntry entry = ref m_peers[index];
            if (entry.IsSimulatingLevel == isSimulatingLevel)
            {
                return;
            }

            entry.IsSimulatingLevel = isSimulatingLevel;
            entry.LastSimTickAdvanceTimeSeconds = nowSeconds;
            entry.HasReceivedCSharpTick = false;
            entry.LastSimTick = 0u;
        }

        /// <summary>
        /// [기능]: 원격 피어로부터 수신한 Heartbeat(C# 또는 JS)를 반영한다.
        ///         - JS Heartbeat는 링크 생존(LastAnyTime)과 가시성(IsVisible)만 갱신하며 C# 생존 타이머나 simTick은 전진시키지 않는다.
        ///         - C# Heartbeat는 C# 생존 타이머를 갱신하며, 호스트가 레벨 시뮬레이션 중(IsSimulatingLevel==true)일 때
        ///           첫 C# 틱 기준점 설정 또는 simTick 증가(> LastSimTick)가 확인되면 LastSimTickAdvanceTime을 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool RecordHeartbeat(
            int actorNumber,
            in HeartbeatPayload payload,
            double nowSeconds)
        {
            int index = FindPeerIndex(actorNumber);
            if (index < 0)
            {
                return false;
            }

            ref PeerEntry entry = ref m_peers[index];
            if (nowSeconds > entry.LastAnyTimeSeconds)
            {
                entry.LastAnyTimeSeconds = nowSeconds;
            }

            entry.IsVisible = payload.IsVisible;

            if (payload.Source == HeartbeatSource.CSharp)
            {
                if (nowSeconds > entry.LastCSharpTimeSeconds)
                {
                    entry.LastCSharpTimeSeconds = nowSeconds;
                }

                if (entry.IsRemoteHost && entry.IsSimulatingLevel)
                {
                    if (!entry.HasReceivedCSharpTick)
                    {
                        entry.HasReceivedCSharpTick = true;
                        entry.LastSimTick = payload.SimTick;
                        entry.LastSimTickAdvanceTimeSeconds = nowSeconds;
                    }
                    else if (payload.SimTick > entry.LastSimTick)
                    {
                        entry.LastSimTick = payload.SimTick;
                        entry.LastSimTickAdvanceTimeSeconds = nowSeconds;
                    }
                }
            }
            else
            {
                if (nowSeconds > entry.LastJsTimeSeconds)
                {
                    entry.LastJsTimeSeconds = nowSeconds;
                }
            }

            return true;
        }
        #endregion

        #region 상태 판정 (Evaluation)
        /// <summary>
        /// [기능]: 주입된 현재 시각(nowSeconds)을 기준으로 지정한 피어의 Heartbeat 상태를 판정한다.
        ///         - Lost: C# heartbeat가 60초 이상 수신되지 않음(JS heartbeat만 와도 60초 경과 시 Lost).
        ///         - HostPaused: 원격 호스트가 visible==false이거나, 레벨 시뮬 중 simTick이 2초 이상 증가하지 않음(C# heartbeat가 계속 와도 정체면 HostPaused).
        ///         - Unstable: 최근 어떤 heartbeat(C#/JS)도 3초 이상 수신되지 않음.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryEvaluate(
            int actorNumber,
            double nowSeconds,
            out PeerHeartbeatEvaluation evaluation)
        {
            int index = FindPeerIndex(actorNumber);
            if (index < 0)
            {
                evaluation = default;
                return false;
            }

            ref PeerEntry entry = ref m_peers[index];
            double elapsedSinceCSharp = nowSeconds - entry.LastCSharpTimeSeconds;
            double elapsedSinceAny = nowSeconds - entry.LastAnyTimeSeconds;
            double elapsedSinceSimAdvance = nowSeconds - entry.LastSimTickAdvanceTimeSeconds;

            bool isLost = elapsedSinceCSharp >= m_lostSeconds;
            bool isUnstable = !isLost && elapsedSinceAny >= m_unstableSeconds;

            bool isHostPaused = false;
            if (!isLost && entry.IsRemoteHost)
            {
                bool simStalled = entry.IsSimulatingLevel && elapsedSinceSimAdvance >= m_hostSimStallSeconds;
                if (!entry.IsVisible || simStalled)
                {
                    isHostPaused = true;
                }
            }

            PeerHeartbeatStatus primaryStatus;
            if (isLost)
            {
                primaryStatus = PeerHeartbeatStatus.Lost;
            }
            else if (isHostPaused)
            {
                primaryStatus = PeerHeartbeatStatus.HostPaused;
            }
            else if (isUnstable)
            {
                primaryStatus = PeerHeartbeatStatus.Unstable;
            }
            else
            {
                primaryStatus = PeerHeartbeatStatus.Healthy;
            }

            evaluation = new PeerHeartbeatEvaluation(
                primaryStatus,
                isHostPaused,
                isUnstable,
                isLost,
                entry.IsVisible,
                entry.LastSimTick);
            return true;
        }
        #endregion

        #region 내부 헬퍼 (Private Helpers)
        /// <summary>
        /// [기능]: 등록된 피어 배열에서 ActorNumber와 일치하는 인덱스를 찾는다.
        /// [작성자]: 윤승종
        /// </summary>
        private int FindPeerIndex(int actorNumber)
        {
            if (actorNumber <= 0)
            {
                return -1;
            }

            for (int i = 0; i < MaxTrackedPeers; i++)
            {
                if (m_peers[i].ActorNumber == actorNumber)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// [기능]: 비어 있는 피어 슬롯 인덱스를 찾는다.
        /// [작성자]: 윤승종
        /// </summary>
        private int FindEmptySlotIndex()
        {
            for (int i = 0; i < MaxTrackedPeers; i++)
            {
                if (m_peers[i].ActorNumber <= 0)
                {
                    return i;
                }
            }

            return -1;
        }
        #endregion
    }
}

using System;
using Semari.Adapters.P2P.Wire;

namespace Semari.Adapters.P2P.Protocol
{
    /// <summary>
    /// [기능]: P2P Hello 핸드셰이크 거절 사유(설계 §4·§6.2).
    /// [작성자]: 윤승종
    /// </summary>
    public enum HandshakeRejectReason : byte
    {
        None = 0,
        ActorMismatch = 1,
        TokenMismatch = 2,
        CompatMismatch = 3,
        RoomFull = 4,
        InvalidState = 5
    }

    /// <summary>
    /// [기능]: 호스트의 Hello 핸드셰이크 검증 결과 DTO(설계 §6.2, 계획 §5.2).
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct HandshakeResult : IEquatable<HandshakeResult>
    {
        #region 필드 (Fields)
        public readonly bool IsAccepted;
        public readonly HandshakeRejectReason RejectReason;
        #endregion

        #region 생성자 및 팩토리 (Constructors and Factories)
        /// <summary>
        /// [기능]: 핸드셰이크 수락 여부와 거절 사유를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public HandshakeResult(bool isAccepted, HandshakeRejectReason rejectReason)
        {
            IsAccepted = isAccepted;
            RejectReason = rejectReason;
        }

        /// <summary>
        /// [기능]: 수락(Accept) 결과를 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static HandshakeResult Accept()
        {
            return new HandshakeResult(true, HandshakeRejectReason.None);
        }

        /// <summary>
        /// [기능]: 지정한 사유로 거절(Reject) 결과를 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static HandshakeResult Reject(HandshakeRejectReason reason)
        {
            return new HandshakeResult(false, reason);
        }
        #endregion

        #region 비교 (Equality)
        /// <summary>
        /// [기능]: 다른 HandshakeResult와 값 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Equals(HandshakeResult other)
        {
            return IsAccepted == other.IsAccepted && RejectReason == other.RejectReason;
        }

        /// <summary>
        /// [기능]: 객체와 값 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override bool Equals(object obj)
        {
            return obj is HandshakeResult other && Equals(other);
        }

        /// <summary>
        /// [기능]: 해시코드를 계산한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override int GetHashCode()
        {
            return HashCode.Combine(IsAccepted, (byte)RejectReason);
        }
        #endregion
    }

    /// <summary>
    /// [기능]: 피어별 파싱 실패 메시지 횟수를 10초 슬라이딩 윈도(최대 10회 초과 시 링크 Failed)로 추적하는 고정 링 카운터(계획 §5.2).
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class PeerParseErrorWindow
    {
        #region 상수 (Constants)
        public const int MaxErrorsInWindow = 10;
        public const double WindowSeconds = 10.0;
        #endregion

        #region 내부 필드 (Private Fields)
        private readonly double[] m_errorTimestamps = new double[MaxErrorsInWindow];
        private int m_head;
        private int m_count;
        #endregion

        #region 메서드 (Methods)
        /// <summary>
        /// [기능]: 파싱 오류 발생 시각을 기록하고, 최근 10초 동안 10회를 초과(>10)했으면 true(링크 Failed 대상)를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool RecordParseErrorAndCheckExceeded(double nowSeconds)
        {
            while (m_count > 0 && (nowSeconds - m_errorTimestamps[m_head]) > WindowSeconds)
            {
                m_head = (m_head + 1) % MaxErrorsInWindow;
                m_count--;
            }

            if (m_count >= MaxErrorsInWindow)
            {
                return true;
            }

            int tail = (m_head + m_count) % MaxErrorsInWindow;
            m_errorTimestamps[tail] = nowSeconds;
            m_count++;
            return false;
        }

        /// <summary>
        /// [기능]: 오류 기록을 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Reset()
        {
            m_head = 0;
            m_count = 0;
        }
        #endregion
    }

    /// <summary>
    /// [기능]: P2P DataChannel 두 채널(ctrl/state) open 이후 수행하는 Hello/Welcome/Reject 핸드셰이크 검증 및 와이어 코덱(설계 §4·§6.2).
    /// [작성자]: 윤승종
    /// </summary>
    public static class PeerHandshake
    {
        #region 상수 (Constants)
        public const int HelloBodyBytes = 16; // actor(i32) + token(u64) + compat(u32)
        public const int HelloPacketBytes = WireHeader.ByteSize + HelloBodyBytes; // 26 bytes

        public const int WelcomeBodyBytes = 5; // slot(u8) + hostActor(i32)
        public const int WelcomePacketBytes = WireHeader.ByteSize + WelcomeBodyBytes; // 15 bytes

        public const int RejectBodyBytes = 1; // reason(u8)
        public const int RejectPacketBytes = WireHeader.ByteSize + RejectBodyBytes; // 11 bytes
        #endregion

        #region 검증 (Validation)
        /// <summary>
        /// [기능]: 클라이언트가 보낸 Hello의 actor, Offer 토큰, 호환 ID가 호스트 기대값과 일치하는지 검증한다(설계 §6.2, 계획 §5.2).
        /// [작성자]: 윤승종
        /// </summary>
        public static HandshakeResult Validate(
            int helloActor,
            int signalSender,
            ulong token,
            ulong expectedToken,
            uint compat,
            uint expectedCompat)
        {
            if (helloActor <= 0 || signalSender <= 0 || helloActor != signalSender)
            {
                return HandshakeResult.Reject(HandshakeRejectReason.ActorMismatch);
            }

            if (token == 0ul || expectedToken == 0ul || token != expectedToken)
            {
                return HandshakeResult.Reject(HandshakeRejectReason.TokenMismatch);
            }

            if (compat != expectedCompat)
            {
                return HandshakeResult.Reject(HandshakeRejectReason.CompatMismatch);
            }

            return HandshakeResult.Accept();
        }
        #endregion

        #region 와이어 직렬화 및 역직렬화 (Wire Serialization)
        /// <summary>
        /// [기능]: Hello(1) 패킷(공통 헤더 10B + actor i32 + token u64 + compat u32 = 26B)을 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryWriteHelloPacket(
            ref WireWriter writer,
            uint sessionEpoch,
            ushort sequence,
            int actor,
            ulong token,
            uint compat)
        {
            if (actor <= 0 || token == 0ul || writer.Remaining < HelloPacketBytes)
            {
                return false;
            }

            WireHeader header = new WireHeader(WireMessageType.Hello, sessionEpoch, 0, sequence);
            return header.TryWrite(ref writer) &&
                   writer.TryWriteInt32(actor) &&
                   writer.TryWriteUInt64(token) &&
                   writer.TryWriteUInt32(compat);
        }

        /// <summary>
        /// [기능]: 공통 헤더 이후의 Hello(1) 본문(16B: actor i32, token u64, compat u32)을 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryReadHelloBody(
            ref WireReader reader,
            out int actor,
            out ulong token,
            out uint compat)
        {
            actor = 0;
            token = 0ul;
            compat = 0u;

            if (reader.Remaining != HelloBodyBytes)
            {
                return false;
            }

            if (!reader.TryReadInt32(out actor) ||
                !reader.TryReadUInt64(out token) ||
                !reader.TryReadUInt32(out compat))
            {
                return false;
            }

            return actor > 0 && token != 0ul;
        }

        /// <summary>
        /// [기능]: Welcome(2) 패킷(공통 헤더 10B + slot u8 + hostActor i32 = 15B)을 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryWriteWelcomePacket(
            ref WireWriter writer,
            uint sessionEpoch,
            ushort sequence,
            byte slotIndex,
            int hostActor)
        {
            if (slotIndex > 2 || hostActor <= 0 || writer.Remaining < WelcomePacketBytes)
            {
                return false;
            }

            WireHeader header = new WireHeader(WireMessageType.Welcome, sessionEpoch, 0, sequence);
            return header.TryWrite(ref writer) &&
                   writer.TryWriteByte(slotIndex) &&
                   writer.TryWriteInt32(hostActor);
        }

        /// <summary>
        /// [기능]: 공통 헤더 이후의 Welcome(2) 본문(5B: slot u8, hostActor i32)을 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryReadWelcomeBody(
            ref WireReader reader,
            out byte slotIndex,
            out int hostActor)
        {
            slotIndex = 0;
            hostActor = 0;

            if (reader.Remaining != WelcomeBodyBytes)
            {
                return false;
            }

            if (!reader.TryReadByte(out slotIndex) ||
                !reader.TryReadInt32(out hostActor))
            {
                return false;
            }

            return slotIndex <= 2 && hostActor > 0;
        }

        /// <summary>
        /// [기능]: Reject(3) 패킷(공통 헤더 10B + reason u8 = 11B)을 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryWriteRejectPacket(
            ref WireWriter writer,
            uint sessionEpoch,
            ushort sequence,
            HandshakeRejectReason reason)
        {
            if (reason == HandshakeRejectReason.None ||
                reason > HandshakeRejectReason.InvalidState ||
                writer.Remaining < RejectPacketBytes)
            {
                return false;
            }

            WireHeader header = new WireHeader(WireMessageType.Reject, sessionEpoch, 0, sequence);
            return header.TryWrite(ref writer) &&
                   writer.TryWriteByte((byte)reason);
        }

        /// <summary>
        /// [기능]: 공통 헤더 이후의 Reject(3) 본문(1B: reason u8)을 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryReadRejectBody(
            ref WireReader reader,
            out HandshakeRejectReason reason)
        {
            reason = HandshakeRejectReason.None;
            if (reader.Remaining != RejectBodyBytes)
            {
                return false;
            }

            if (!reader.TryReadByte(out byte raw))
            {
                return false;
            }

            HandshakeRejectReason parsed = (HandshakeRejectReason)raw;
            if (parsed == HandshakeRejectReason.None || parsed > HandshakeRejectReason.InvalidState)
            {
                return false;
            }

            reason = parsed;
            return true;
        }
        #endregion
    }
}

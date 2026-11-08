using System;
using System.Text;

namespace Semari.Adapters.P2P.Wire
{
    /// <summary>
    /// [기능]: 매칭 후 Photon OpRaiseEvent allowlist에 허용된 시그널링 이벤트 코드(101~105, 설계 §3.4).
    /// [작성자]: 윤승종
    /// </summary>
    public enum SignalEventCode : byte
    {
        None = 0,
        Offer = 101,
        Answer = 102,
        Candidate = 103,
        CandidatesDone = 104,
        Abort = 105
    }

    /// <summary>
    /// [기능]: 시그널링 페이로드 역직렬화/직렬화용 불변 DTO(설계 §3.4).
    ///         주의: SDP/Candidate 문자열 복원은 연결/재연결 시점의 저빈도 제어 경로에서만 수행되며 틱 경로에서 호출하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct SignalMessage : IEquatable<SignalMessage>
    {
        #region 필드 (Fields)
        public readonly byte Version;
        public readonly SignalEventCode EventCode;
        public readonly uint SessionEpoch;
        public readonly ushort Attempt;
        public readonly ushort Sequence;
        public readonly ulong Token;
        public readonly string Mid;
        public readonly string Body;
        public readonly byte AbortReason;
        #endregion

        #region 생성자 및 팩토리 (Constructors and Factories)
        /// <summary>
        /// [기능]: 시그널 메시지의 모든 필드를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public SignalMessage(
            byte version,
            SignalEventCode eventCode,
            uint sessionEpoch,
            ushort attempt,
            ushort sequence,
            ulong token,
            string mid,
            string body,
            byte abortReason)
        {
            Version = version;
            EventCode = eventCode;
            SessionEpoch = sessionEpoch;
            Attempt = attempt;
            Sequence = sequence;
            Token = token;
            Mid = mid ?? string.Empty;
            Body = body ?? string.Empty;
            AbortReason = abortReason;
        }

        /// <summary>
        /// [기능]: 101 Offer 시그널 메시지를 생성한다(token 필수, mid 없음, SDP 본문 포함).
        /// [작성자]: 윤승종
        /// </summary>
        public static SignalMessage CreateOffer(
            uint sessionEpoch,
            ushort attempt,
            ushort sequence,
            ulong token,
            string sdp)
        {
            return new SignalMessage(
                SignalCodec.CurrentVersion,
                SignalEventCode.Offer,
                sessionEpoch,
                attempt,
                sequence,
                token,
                string.Empty,
                sdp,
                0);
        }

        /// <summary>
        /// [기능]: 102 Answer 시그널 메시지를 생성한다(token=0, mid 없음, SDP 본문 포함).
        /// [작성자]: 윤승종
        /// </summary>
        public static SignalMessage CreateAnswer(
            uint sessionEpoch,
            ushort attempt,
            ushort sequence,
            string sdp)
        {
            return new SignalMessage(
                SignalCodec.CurrentVersion,
                SignalEventCode.Answer,
                sessionEpoch,
                attempt,
                sequence,
                0ul,
                string.Empty,
                sdp,
                0);
        }

        /// <summary>
        /// [기능]: 103 Candidate 시그널 메시지를 생성한다(token=0, mid 포함, candidate 문자열 본문 포함).
        /// [작성자]: 윤승종
        /// </summary>
        public static SignalMessage CreateCandidate(
            uint sessionEpoch,
            ushort attempt,
            ushort sequence,
            string mid,
            string candidate)
        {
            return new SignalMessage(
                SignalCodec.CurrentVersion,
                SignalEventCode.Candidate,
                sessionEpoch,
                attempt,
                sequence,
                0ul,
                mid,
                candidate,
                0);
        }

        /// <summary>
        /// [기능]: 104 CandidatesDone 시그널 메시지를 생성한다(token=0, mid 없음, 본문 없음).
        /// [작성자]: 윤승종
        /// </summary>
        public static SignalMessage CreateCandidatesDone(
            uint sessionEpoch,
            ushort attempt,
            ushort sequence)
        {
            return new SignalMessage(
                SignalCodec.CurrentVersion,
                SignalEventCode.CandidatesDone,
                sessionEpoch,
                attempt,
                sequence,
                0ul,
                string.Empty,
                string.Empty,
                0);
        }

        /// <summary>
        /// [기능]: 105 Abort 시그널 메시지를 생성한다(token=0, mid 없음, 1바이트 사유 코드 본문).
        /// [작성자]: 윤승종
        /// </summary>
        public static SignalMessage CreateAbort(
            uint sessionEpoch,
            ushort attempt,
            ushort sequence,
            byte abortReason)
        {
            return new SignalMessage(
                SignalCodec.CurrentVersion,
                SignalEventCode.Abort,
                sessionEpoch,
                attempt,
                sequence,
                0ul,
                string.Empty,
                string.Empty,
                abortReason);
        }
        #endregion

        #region 비교 (Equality)
        /// <summary>
        /// [기능]: 다른 SignalMessage와 값 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Equals(SignalMessage other)
        {
            return Version == other.Version &&
                   EventCode == other.EventCode &&
                   SessionEpoch == other.SessionEpoch &&
                   Attempt == other.Attempt &&
                   Sequence == other.Sequence &&
                   Token == other.Token &&
                   string.Equals(Mid, other.Mid, StringComparison.Ordinal) &&
                   string.Equals(Body, other.Body, StringComparison.Ordinal) &&
                   AbortReason == other.AbortReason;
        }

        /// <summary>
        /// [기능]: 객체와 값 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override bool Equals(object obj)
        {
            return obj is SignalMessage other && Equals(other);
        }

        /// <summary>
        /// [기능]: 해시코드를 계산한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override int GetHashCode()
        {
            return HashCode.Combine(
                Version,
                (byte)EventCode,
                SessionEpoch,
                Attempt,
                Sequence,
                Token,
                Mid,
                HashCode.Combine(Body, AbortReason));
        }
        #endregion
    }

    /// <summary>
    /// [기능]: Photon OpRaiseEvent 시그널링 페이로드(101~105) 직렬화·역직렬화 코덱(설계 §3.4).
    ///         레이아웃(LE): ver(u8) | epoch(u32) | attempt(u16) | seq(u16) | token(u64) |
    ///                      midLen(u8) | mid(utf8) | len(u16) | body(utf8 또는 Abort 1B).
    ///         규칙:
    ///         - 이벤트 코드는 101~105만 허용한다.
    ///         - token은 Offer(101)에만 비영(non-zero) 값을 허용하며 102~105는 반드시 0이어야 한다.
    ///         - mid는 Candidate(103)에만 허용하며 101, 102, 104, 105는 반드시 midLen == 0이어야 한다.
    ///         - 본문 길이는 최대 16 KiB(16384B)로 제한하며, 잘림·여분 바이트·잘못된 UTF-8은 예외 없이 false를 반환한다.
    ///         - 문자열 할당은 연결 협상 시점의 저빈도 시그널링에서만 발생하며 틱 경로에서는 호출하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class SignalCodec
    {
        #region 상수 (Constants)
        public const byte CurrentVersion = 1;
        public const int FixedPrefixBytes = 1 + 4 + 2 + 2 + 8 + 1; // 18 bytes up to midLen
        public const int MinPayloadBytes = FixedPrefixBytes + 2; // 20 bytes when midLen=0 and bodyLen=0
        public const int MaxMidBytes = 255;
        public const int MaxBodyBytes = 16 * 1024; // 16384 bytes (16 KiB)
        #endregion

        #region 검증 헬퍼 (Validation Helpers)
        /// <summary>
        /// [기능]: 이벤트 코드가 allowlist 범위(101~105)인지 확인한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool IsDefinedEventCode(SignalEventCode eventCode)
        {
            return eventCode >= SignalEventCode.Offer && eventCode <= SignalEventCode.Abort;
        }

        /// <summary>
        /// [기능]: SignalMessage 구조체가 이벤트 코드별 계약(token, mid, body 길이)을 만족하는지 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool ValidateMessage(
            in SignalMessage message,
            out int midByteCount,
            out int bodyByteCount)
        {
            midByteCount = 0;
            bodyByteCount = 0;

            if (message.Version != CurrentVersion || !IsDefinedEventCode(message.EventCode))
            {
                return false;
            }

            if (message.Attempt == 0)
            {
                return false;
            }

            string mid = message.Mid ?? string.Empty;
            string body = message.Body ?? string.Empty;

            if (!IsWellFormedString(mid) || !IsWellFormedString(body))
            {
                return false;
            }

            if (message.EventCode == SignalEventCode.Offer)
            {
                if (message.Token == 0ul || mid.Length != 0 || body.Length == 0)
                {
                    return false;
                }

                bodyByteCount = Encoding.UTF8.GetByteCount(body);
                return bodyByteCount > 0 && bodyByteCount <= MaxBodyBytes;
            }

            if (message.Token != 0ul)
            {
                return false;
            }

            switch (message.EventCode)
            {
                case SignalEventCode.Answer:
                    if (mid.Length != 0 || body.Length == 0)
                    {
                        return false;
                    }

                    bodyByteCount = Encoding.UTF8.GetByteCount(body);
                    return bodyByteCount > 0 && bodyByteCount <= MaxBodyBytes;

                case SignalEventCode.Candidate:
                    if (body.Length == 0)
                    {
                        return false;
                    }

                    midByteCount = mid.Length > 0 ? Encoding.UTF8.GetByteCount(mid) : 0;
                    if (midByteCount > MaxMidBytes)
                    {
                        return false;
                    }

                    bodyByteCount = Encoding.UTF8.GetByteCount(body);
                    return bodyByteCount > 0 && bodyByteCount <= MaxBodyBytes;

                case SignalEventCode.CandidatesDone:
                    return mid.Length == 0 && body.Length == 0 && message.AbortReason == 0;

                case SignalEventCode.Abort:
                    if (mid.Length != 0 || body.Length != 0)
                    {
                        return false;
                    }

                    bodyByteCount = 1;
                    return true;

                default:
                    return false;
            }
        }
        #endregion

        #region 직렬화 및 역직렬화 (Serialization and Deserialization)
        /// <summary>
        /// [기능]: SignalMessage를 사전 할당된 WireWriter에 리틀 엔디안으로 직렬화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryWrite(in SignalMessage message, ref WireWriter writer)
        {
            if (!ValidateMessage(in message, out int midByteCount, out int bodyByteCount))
            {
                return false;
            }

            int totalBytes = FixedPrefixBytes + midByteCount + 2 + bodyByteCount;
            if (writer.Remaining < totalBytes || writer.Buffer == null)
            {
                return false;
            }

            if (!writer.TryWriteByte(message.Version) ||
                !writer.TryWriteUInt32(message.SessionEpoch) ||
                !writer.TryWriteUInt16(message.Attempt) ||
                !writer.TryWriteUInt16(message.Sequence) ||
                !writer.TryWriteUInt64(message.Token) ||
                !writer.TryWriteByte((byte)midByteCount))
            {
                return false;
            }

            if (midByteCount > 0)
            {
                int writtenMid = Encoding.UTF8.GetBytes(
                    message.Mid,
                    0,
                    message.Mid.Length,
                    writer.Buffer,
                    writer.Offset + writer.Position);
                if (writtenMid != midByteCount)
                {
                    return false;
                }

                // WireWriter 내부 위치를 전진시키기 위해 동일 길이 슬라이스로 갱신
                if (!writer.TryWriteBytes(new ReadOnlySpan<byte>(writer.Buffer, writer.Offset + writer.Position, writtenMid)))
                {
                    return false;
                }
            }

            if (!writer.TryWriteUInt16((ushort)bodyByteCount))
            {
                return false;
            }

            if (message.EventCode == SignalEventCode.Abort)
            {
                return writer.TryWriteByte(message.AbortReason);
            }

            if (bodyByteCount > 0)
            {
                int writtenBody = Encoding.UTF8.GetBytes(
                    message.Body,
                    0,
                    message.Body.Length,
                    writer.Buffer,
                    writer.Offset + writer.Position);
                if (writtenBody != bodyByteCount)
                {
                    return false;
                }

                if (!writer.TryWriteBytes(new ReadOnlySpan<byte>(writer.Buffer, writer.Offset + writer.Position, writtenBody)))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// [기능]: SignalMessage를 정확한 길이의 byte[] 배열로 직렬화한다(저빈도 Photon OpRaiseEvent 전송용).
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryEncode(in SignalMessage message, out byte[] payload)
        {
            payload = null;
            if (!ValidateMessage(in message, out int midByteCount, out int bodyByteCount))
            {
                return false;
            }

            int totalBytes = FixedPrefixBytes + midByteCount + 2 + bodyByteCount;
            byte[] buffer = new byte[totalBytes];
            WireWriter writer = new WireWriter(buffer);
            if (!TryWrite(in message, ref writer) || writer.Position != totalBytes)
            {
                return false;
            }

            payload = buffer;
            return true;
        }

        /// <summary>
        /// [기능]: WireReader에서 지정한 이벤트 코드(101~105)의 시그널 페이로드를 읽고 유효성을 검증한다.
        ///         잘림, 잔여 바이트, 잘못된 UTF-8, 이벤트별 필드 규칙 위반 시 예외 없이 false를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryRead(
            SignalEventCode eventCode,
            ref WireReader reader,
            out SignalMessage message)
        {
            message = default;
            if (!IsDefinedEventCode(eventCode) || reader.Remaining < MinPayloadBytes)
            {
                return false;
            }

            if (!reader.TryReadByte(out byte version) ||
                version != CurrentVersion ||
                !reader.TryReadUInt32(out uint epoch) ||
                !reader.TryReadUInt16(out ushort attempt) ||
                !reader.TryReadUInt16(out ushort seq) ||
                !reader.TryReadUInt64(out ulong token) ||
                !reader.TryReadByte(out byte midLen))
            {
                return false;
            }

            if (attempt == 0)
            {
                return false;
            }

            if (eventCode == SignalEventCode.Offer)
            {
                if (token == 0ul || midLen != 0)
                {
                    return false;
                }
            }
            else
            {
                if (token != 0ul)
                {
                    return false;
                }

                if (eventCode != SignalEventCode.Candidate && midLen != 0)
                {
                    return false;
                }
            }

            if (!reader.TryReadSpan(midLen, out ReadOnlySpan<byte> midBytes))
            {
                return false;
            }

            if (!reader.TryReadUInt16(out ushort bodyLen))
            {
                return false;
            }

            if (bodyLen > MaxBodyBytes || reader.Remaining != bodyLen)
            {
                return false;
            }

            if (!reader.TryReadSpan(bodyLen, out ReadOnlySpan<byte> bodyBytes))
            {
                return false;
            }

            string mid = string.Empty;
            if (midLen > 0)
            {
                if (!IsValidUtf8(midBytes))
                {
                    return false;
                }

                mid = Encoding.UTF8.GetString(midBytes);
            }

            switch (eventCode)
            {
                case SignalEventCode.Offer:
                case SignalEventCode.Answer:
                case SignalEventCode.Candidate:
                    if (bodyLen == 0 || !IsValidUtf8(bodyBytes))
                    {
                        return false;
                    }

                    string body = Encoding.UTF8.GetString(bodyBytes);
                    message = new SignalMessage(version, eventCode, epoch, attempt, seq, token, mid, body, 0);
                    return true;

                case SignalEventCode.CandidatesDone:
                    if (bodyLen != 0)
                    {
                        return false;
                    }

                    message = new SignalMessage(version, eventCode, epoch, attempt, seq, 0ul, string.Empty, string.Empty, 0);
                    return true;

                case SignalEventCode.Abort:
                    if (bodyLen != 1)
                    {
                        return false;
                    }

                    message = new SignalMessage(
                        version,
                        eventCode,
                        epoch,
                        attempt,
                        seq,
                        0ul,
                        string.Empty,
                        string.Empty,
                        bodyBytes[0]);
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>
        /// [기능]: byte[] 배열에서 지정한 이벤트 코드(101~105)의 시그널 페이로드를 역직렬화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryDecode(
            SignalEventCode eventCode,
            byte[] payload,
            out SignalMessage message)
        {
            if (payload == null)
            {
                message = default;
                return false;
            }

            WireReader reader = new WireReader(payload);
            return TryRead(eventCode, ref reader, out message);
        }
        #endregion

        #region UTF-8 무예외 검증 (Exception-Free UTF-8 Validation)
        /// <summary>
        /// [기능]: C# 문자열에 짝 없는 서로게이트(unpaired surrogate)가 없는지 확인한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool IsWellFormedString(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 >= text.Length || !char.IsLowSurrogate(text[i + 1]))
                    {
                        return false;
                    }

                    i++;
                }
                else if (char.IsLowSurrogate(c))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// [기능]: 바이트 슬라이스가 RFC 3629 표준에 부합하는 유효한 UTF-8 시퀀스인지 예외나 할당 없이 검사한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool IsValidUtf8(ReadOnlySpan<byte> bytes)
        {
            int i = 0;
            int length = bytes.Length;
            while (i < length)
            {
                byte b0 = bytes[i];
                if (b0 <= 0x7F)
                {
                    i += 1;
                    continue;
                }

                if (b0 >= 0xC2 && b0 <= 0xDF)
                {
                    if (i + 1 >= length)
                    {
                        return false;
                    }

                    byte b1 = bytes[i + 1];
                    if ((b1 & 0xC0) != 0x80)
                    {
                        return false;
                    }

                    i += 2;
                    continue;
                }

                if (b0 >= 0xE0 && b0 <= 0xEF)
                {
                    if (i + 2 >= length)
                    {
                        return false;
                    }

                    byte b1 = bytes[i + 1];
                    byte b2 = bytes[i + 2];
                    if ((b1 & 0xC0) != 0x80 || (b2 & 0xC0) != 0x80)
                    {
                        return false;
                    }

                    // Overlong 3-byte 및 UTF-16 Surrogate(U+D800..U+DFFF) 차단
                    if (b0 == 0xE0 && b1 < 0xA0)
                    {
                        return false;
                    }

                    if (b0 == 0xED && b1 >= 0xA0)
                    {
                        return false;
                    }

                    i += 3;
                    continue;
                }

                if (b0 >= 0xF0 && b0 <= 0xF4)
                {
                    if (i + 3 >= length)
                    {
                        return false;
                    }

                    byte b1 = bytes[i + 1];
                    byte b2 = bytes[i + 2];
                    byte b3 = bytes[i + 3];
                    if ((b1 & 0xC0) != 0x80 || (b2 & 0xC0) != 0x80 || (b3 & 0xC0) != 0x80)
                    {
                        return false;
                    }

                    // Overlong 4-byte 및 U+10FFFF 초과 차단
                    if (b0 == 0xF0 && b1 < 0x90)
                    {
                        return false;
                    }

                    if (b0 == 0xF4 && b1 > 0x8F)
                    {
                        return false;
                    }

                    i += 4;
                    continue;
                }

                return false;
            }

            return true;
        }
        #endregion
    }
}

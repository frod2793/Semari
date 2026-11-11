using System;
using System.Buffers.Binary;

namespace Semari.Adapters.P2P.Wire
{
    /// <summary>
    /// [기능]: 모든 DataChannel 메시지 앞에 붙는 10바이트 고정 리틀 엔디안(LE) 공통 헤더(설계 §4).
    ///         레이아웃: proto(u8, 1) | type(u8) | epoch(u32, sessionEpoch 전체) | gen(u16, levelGeneration) | seq(u16).
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct WireHeader : IEquatable<WireHeader>
    {
        #region 상수 (Constants)
        public const int ByteSize = 10;
        public const byte CurrentProtocolVersion = 2; // 2026-11-11: LevelState 본문 13→15B(deviceMask)
        public const int MaxStateMessageBytes = 1100;
        public const int MaxControlMessageBytes = 16 * 1024;
        #endregion

        #region 필드 (Fields)
        public readonly byte ProtocolVersion;
        public readonly WireMessageType MessageType;
        public readonly uint SessionEpoch;
        public readonly ushort LevelGeneration;
        public readonly ushort Sequence;
        #endregion

        #region 생성자 (Constructors)
        /// <summary>
        /// [기능]: 현재 프로토콜 버전(proto=1)으로 10바이트 공통 헤더를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public WireHeader(
            WireMessageType messageType,
            uint sessionEpoch,
            ushort levelGeneration,
            ushort sequence)
        {
            ProtocolVersion = CurrentProtocolVersion;
            MessageType = messageType;
            SessionEpoch = sessionEpoch;
            LevelGeneration = levelGeneration;
            Sequence = sequence;
        }

        /// <summary>
        /// [기능]: 명시된 프로토콜 버전과 모든 헤더 필드를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public WireHeader(
            byte protocolVersion,
            WireMessageType messageType,
            uint sessionEpoch,
            ushort levelGeneration,
            ushort sequence)
        {
            ProtocolVersion = protocolVersion;
            MessageType = messageType;
            SessionEpoch = sessionEpoch;
            LevelGeneration = levelGeneration;
            Sequence = sequence;
        }
        #endregion

        #region 검증 및 직렬화 (Validation and Serialization)
        /// <summary>
        /// [기능]: 지정한 메시지 타입 번호가 설계 §4 표에 정의된 유효한 타입인지 확인한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool IsDefinedMessageType(WireMessageType messageType)
        {
            switch (messageType)
            {
                case WireMessageType.Hello:
                case WireMessageType.Welcome:
                case WireMessageType.Reject:
                case WireMessageType.LobbySelect:
                case WireMessageType.LobbyReady:
                case WireMessageType.LobbySnapshot:
                case WireMessageType.Nickname:
                case WireMessageType.SwapRequest:
                case WireMessageType.SwapReply:
                case WireMessageType.StageVote:
                case WireMessageType.UiSnapshot:
                case WireMessageType.LoadingReadyStatus:
                case WireMessageType.LevelLoad:
                case WireMessageType.SceneReady:
                case WireMessageType.SceneLoadFailed:
                case WireMessageType.LevelBegin:
                case WireMessageType.LevelState:
                case WireMessageType.RequestRestart:
                case WireMessageType.RequestReturnToRoom:
                case WireMessageType.ReturnToRoom:
                case WireMessageType.Heartbeat:
                case WireMessageType.ResyncRequest:
                case WireMessageType.Input:
                case WireMessageType.Snapshot:
                case WireMessageType.EmojiRequest:
                case WireMessageType.EmojiEvent:
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>
        /// [기능]: WireWriter에 10바이트 공통 헤더를 리틀 엔디안으로 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWrite(ref WireWriter writer)
        {
            if (ProtocolVersion != CurrentProtocolVersion || !IsDefinedMessageType(MessageType))
            {
                return false;
            }

            if (writer.Remaining < ByteSize)
            {
                return false;
            }

            return writer.TryWriteByte(ProtocolVersion) &&
                   writer.TryWriteByte((byte)MessageType) &&
                   writer.TryWriteUInt32(SessionEpoch) &&
                   writer.TryWriteUInt16(LevelGeneration) &&
                   writer.TryWriteUInt16(Sequence);
        }

        /// <summary>
        /// [기능]: 대상 Span에 10바이트 공통 헤더를 리틀 엔디안으로 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWrite(Span<byte> destination)
        {
            if (ProtocolVersion != CurrentProtocolVersion || !IsDefinedMessageType(MessageType))
            {
                return false;
            }

            if (destination.Length < ByteSize)
            {
                return false;
            }

            destination[0] = ProtocolVersion;
            destination[1] = (byte)MessageType;
            BinaryPrimitives.WriteUInt32LittleEndian(destination.Slice(2, 4), SessionEpoch);
            BinaryPrimitives.WriteUInt16LittleEndian(destination.Slice(6, 2), LevelGeneration);
            BinaryPrimitives.WriteUInt16LittleEndian(destination.Slice(8, 2), Sequence);
            return true;
        }

        /// <summary>
        /// [기능]: WireReader에서 10바이트 공통 헤더를 읽고 프로토콜 버전(1)과 메시지 타입 유효성을 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryRead(ref WireReader reader, out WireHeader header)
        {
            header = default;
            if (reader.Remaining < ByteSize)
            {
                return false;
            }

            if (!reader.TryReadByte(out byte proto) ||
                !reader.TryReadByte(out byte typeByte) ||
                !reader.TryReadUInt32(out uint epoch) ||
                !reader.TryReadUInt16(out ushort gen) ||
                !reader.TryReadUInt16(out ushort seq))
            {
                return false;
            }

            WireMessageType messageType = (WireMessageType)typeByte;
            if (proto != CurrentProtocolVersion || !IsDefinedMessageType(messageType))
            {
                return false;
            }

            header = new WireHeader(proto, messageType, epoch, gen, seq);
            return true;
        }

        /// <summary>
        /// [기능]: ReadOnlySpan에서 10바이트 공통 헤더를 읽고 프로토콜 버전(1)과 메시지 타입 유효성을 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryRead(ReadOnlySpan<byte> source, out WireHeader header)
        {
            header = default;
            if (source.Length < ByteSize)
            {
                return false;
            }

            byte proto = source[0];
            WireMessageType messageType = (WireMessageType)source[1];
            if (proto != CurrentProtocolVersion || !IsDefinedMessageType(messageType))
            {
                return false;
            }

            uint epoch = BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(2, 4));
            ushort gen = BinaryPrimitives.ReadUInt16LittleEndian(source.Slice(6, 2));
            ushort seq = BinaryPrimitives.ReadUInt16LittleEndian(source.Slice(8, 2));

            header = new WireHeader(proto, messageType, epoch, gen, seq);
            return true;
        }

        /// <summary>
        /// [기능]: 본문이 없는 제어 메시지(RequestRestart=25, RequestReturnToRoom=26, ResyncRequest=31)를 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryWriteEmptyControlPacket(
            ref WireWriter writer,
            WireMessageType messageType,
            uint sessionEpoch,
            ushort levelGeneration,
            ushort sequence)
        {
            if (messageType != WireMessageType.RequestRestart &&
                messageType != WireMessageType.RequestReturnToRoom &&
                messageType != WireMessageType.ResyncRequest)
            {
                return false;
            }

            WireHeader header = new WireHeader(messageType, sessionEpoch, levelGeneration, sequence);
            return header.TryWrite(ref writer);
        }
        #endregion

        #region 비교 (Equality)
        /// <summary>
        /// [기능]: 다른 WireHeader와 모든 필드 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Equals(WireHeader other)
        {
            return ProtocolVersion == other.ProtocolVersion &&
                   MessageType == other.MessageType &&
                   SessionEpoch == other.SessionEpoch &&
                   LevelGeneration == other.LevelGeneration &&
                   Sequence == other.Sequence;
        }

        /// <summary>
        /// [기능]: 객체와 값 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override bool Equals(object obj)
        {
            return obj is WireHeader other && Equals(other);
        }

        /// <summary>
        /// [기능]: 해시코드를 계산한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override int GetHashCode()
        {
            return HashCode.Combine(ProtocolVersion, (byte)MessageType, SessionEpoch, LevelGeneration, Sequence);
        }
        #endregion
    }
}

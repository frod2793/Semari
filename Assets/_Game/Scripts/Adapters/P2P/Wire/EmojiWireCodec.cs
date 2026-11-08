using System;
using System.Buffers.Binary;
using Semari.Core.Domain;

namespace Semari.Adapters.P2P.Wire
{
    /// <summary>[기능]: 이모지 요청·승인 고정 패킷을 처리한다. [작성자]: 윤승종</summary>
    public static class EmojiWireCodec
    {
        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        public static byte[] EncodeRequest(uint epoch, ushort generation, uint sequence, EmojiKind kind)
        {
            byte[] packet = new byte[15];
            new WireHeader(WireMessageType.EmojiRequest, epoch, generation, 0).TryWrite(packet.AsSpan());
            BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(10), sequence);
            packet[14] = (byte)kind;
            return packet;
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        public static byte[] EncodeEvent(uint epoch, ushort generation, int actor, uint sequence, EmojiKind kind)
        {
            byte[] packet = new byte[19];
            new WireHeader(WireMessageType.EmojiEvent, epoch, generation, 0).TryWrite(packet.AsSpan());
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(10), actor);
            BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(14), sequence);
            packet[18] = (byte)kind;
            return packet;
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        public static bool TryReadRequest(ReadOnlySpan<byte> packet, out uint sequence, out EmojiKind kind)
        {
            sequence = 0;
            kind = default;
            if (packet.Length != 15 || !WireHeader.TryRead(packet, out WireHeader header) || header.MessageType != WireMessageType.EmojiRequest || header.LevelGeneration == 0 || packet[14] > 3)
            {
                return false;
            }

            sequence = BinaryPrimitives.ReadUInt32LittleEndian(packet.Slice(10));
            kind = (EmojiKind)packet[14];
            return sequence != 0;
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        public static bool TryReadEvent(ReadOnlySpan<byte> packet, out EmojiEvent value)
        {
            value = default;
            if (packet.Length != 19 || !WireHeader.TryRead(packet, out WireHeader header) || header.MessageType != WireMessageType.EmojiEvent || header.LevelGeneration == 0 || packet[18] > 3)
            {
                return false;
            }

            int actor = BinaryPrimitives.ReadInt32LittleEndian(packet.Slice(10));
            uint sequence = BinaryPrimitives.ReadUInt32LittleEndian(packet.Slice(14));
            if (actor <= 0 || sequence == 0)
            {
                return false;
            }

            value = new EmojiEvent(actor, (EmojiKind)packet[18], sequence);
            return true;
        }
    }
}

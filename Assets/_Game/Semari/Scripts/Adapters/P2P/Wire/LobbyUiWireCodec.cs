using System;
using System.Buffers.Binary;
using System.Text;
using Semari.Core.Domain;

namespace Semari.Adapters.P2P.Wire
{
    /// <summary>[기능]: UI 로비 메시지의 고정 형식과 유효성을 처리한다. [작성자]: 윤승종</summary>
    public static class LobbyUiWireCodec
    {
        private static readonly UTF8Encoding s_utf8 = new UTF8Encoding(false, true);
        private const int Header = WireHeader.ByteSize;
        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static byte[] EncodeNickname(uint epoch, uint commandId, string nickname)
        {
            if (!LobbyUiRules.TryNormalizeNickname(nickname, out string name) || commandId == 0)
            {
                return null;
            }

            byte[] packet = NewPacket(WireMessageType.Nickname, epoch, 79);
            BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(10), commandId);
            WriteName(packet.AsSpan(14, 65), name);
            return packet;
        }

        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static byte[] EncodeSwapRequest(uint epoch, uint commandId, int target, int revision)
        {
            byte[] packet = NewPacket(WireMessageType.SwapRequest, epoch, 22);
            BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(10), commandId);
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(14), target);
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(18), revision);
            return packet;
        }

        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static byte[] EncodeSwapReply(uint epoch, uint id, bool accept)
        {
            byte[] packet = NewPacket(WireMessageType.SwapReply, epoch, 15);
            BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(10), id);
            packet[14] = accept ? (byte)1 : (byte)0;
            return packet;
        }

        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static byte[] EncodeStageVote(uint epoch, uint commandId, ushort stageId)
        {
            byte[] packet = NewPacket(WireMessageType.StageVote, epoch, 16);
            BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(10), commandId);
            BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(14), stageId);
            return packet;
        }

        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static byte[] EncodeSnapshot(uint epoch, LobbySnapshot snapshot)
        {
            byte[] packet = NewPacket(WireMessageType.UiSnapshot, epoch, 262);
            packet[10] = 1;
            packet[11] = 3;
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(12), snapshot.Revision);
            packet[16] = (byte)snapshot.Stage;
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(17), snapshot.HostPlayerId);
            for (int i = 0; i < 3; i++)
            {
                LobbySlot slot = snapshot.GetSlot(i);
                int pos = 21 + i * 6;
                BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(pos), slot.PlayerId);
                packet[pos + 4] = (byte)slot.Animal;
                packet[pos + 5] = slot.IsReady ? (byte)1 : (byte)0;
                int extra = 39 + i * 67;
                if (slot.IsOccupied)
                {
                    WriteName(packet.AsSpan(extra, 65), slot.Nickname);
                }

                BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(extra + 65), slot.SelectedStageId);
            }

            BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(240), snapshot.SelectedStageId);
            BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(242), snapshot.PendingSwap.Id);
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(246), snapshot.PendingSwap.FromPlayerId);
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(250), snapshot.PendingSwap.ToPlayerId);
            BinaryPrimitives.WriteInt64LittleEndian(packet.AsSpan(254), snapshot.PendingSwap.ExpiresAtHostMilliseconds);
            return packet;
        }

        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryReadNickname(ReadOnlySpan<byte> packet, out uint commandId, out string nickname)
        {
            commandId = 0;
            nickname = null;
            if (packet.Length != 79 || !ReadName(packet.Slice(14, 65), out nickname))
            {
                return false;
            }

            commandId = BinaryPrimitives.ReadUInt32LittleEndian(packet.Slice(10));
            return commandId != 0;
        }

        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryReadSnapshot(ReadOnlySpan<byte> packet, out LobbySnapshot snapshot)
        {
            snapshot = default;
            if (packet.Length != 262 || packet[10] != 1 || packet[11] != 3 || packet[16] < 1 || packet[16] > 4)
            {
                return false;
            }

            int revision = BinaryPrimitives.ReadInt32LittleEndian(packet.Slice(12));
            int host = BinaryPrimitives.ReadInt32LittleEndian(packet.Slice(17));
            if (revision <= 0 || host <= 0)
            {
                return false;
            }

            LobbySlot[] slots = new LobbySlot[3];
            var catalog = new StageCatalog();
            for (int i = 0; i < 3; i++)
            {
                int p = 21 + i * 6, x = 39 + i * 67;
                int id = BinaryPrimitives.ReadInt32LittleEndian(packet.Slice(p));
                byte animal = packet[p + 4], ready = packet[p + 5];
                ushort vote = BinaryPrimitives.ReadUInt16LittleEndian(packet.Slice(x + 65));
                if (id < 0 || animal > 3 || ready > 1 || (vote != 0 && (!catalog.TryGet(vote, out StageDefinition stage) || !stage.IsPlayable)))
                {
                    return false;
                }

                string name = string.Empty;
                if (id == 0)
                {
                    if (animal != 0 || ready != 0 || vote != 0)
                    {
                        return false;
                    }

                    for (int j = 0; j < 65; j++)
                    {
                        if (packet[x + j] != 0)
                        {
                            return false;
                        }
                    }
                }
                else if (animal == 0 || !ReadName(packet.Slice(x, 65), out name))
                {
                    return false;
                }

                for (int j = 0; j < i; j++)
                {
                    if (id != 0 && (slots[j].PlayerId == id || slots[j].Animal == (Animal)animal))
                    {
                        return false;
                    }
                }

                slots[i] = new LobbySlot(id, (Animal)animal, ready == 1, name, vote);
            }

            ushort selected = BinaryPrimitives.ReadUInt16LittleEndian(packet.Slice(240));
            if (selected != 0 && (!catalog.TryGet(selected, out StageDefinition chosen) || !chosen.IsPlayable))
            {
                return false;
            }

            uint swapId = BinaryPrimitives.ReadUInt32LittleEndian(packet.Slice(242));
            int from = BinaryPrimitives.ReadInt32LittleEndian(packet.Slice(246)), to = BinaryPrimitives.ReadInt32LittleEndian(packet.Slice(250));
            long expires = BinaryPrimitives.ReadInt64LittleEndian(packet.Slice(254));
            var pending = new SwapRequest(swapId, from, to, expires);
            snapshot = new LobbySnapshot(revision, (LobbyStage)packet[16], host, slots[0], slots[1], slots[2], selected, pending);
            if (snapshot.FindSlot(host) < 0 || (swapId == 0 ? from != 0 || to != 0 || expires != 0 : from == to || snapshot.FindSlot(from) < 0 || snapshot.FindSlot(to) < 0 || expires <= 0 || snapshot.Stage != LobbyStage.Lobby))
            {
                snapshot = default;
                return false;
            }

            if ((snapshot.Stage == LobbyStage.Lobby && (selected != 0 || slots[0].SelectedStageId != 0 || slots[1].SelectedStageId != 0 || slots[2].SelectedStageId != 0)) || (snapshot.Stage == LobbyStage.StageSelection && selected != 0))
            {
                snapshot = default;
                return false;
            }

            if ((snapshot.Stage == LobbyStage.Starting || snapshot.Stage == LobbyStage.InLevel) && (selected == 0 || slots[0].SelectedStageId != selected || slots[1].SelectedStageId != selected || slots[2].SelectedStageId != selected))
            {
                snapshot = default;
                return false;
            }

            return true;
        }

        /// <summary>[기능]: 로딩 집계 패킷을 작성한다. [작성자]: 윤승종</summary>
        public static byte[] EncodeLoadingStatus(uint epoch, ushort generation, ushort stageId, byte readyMask, bool failed)
        {
            byte[] packet = new byte[16];
            new WireHeader(WireMessageType.LoadingReadyStatus, epoch, generation, 0).TryWrite(packet.AsSpan());
            BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(10), generation);
            BinaryPrimitives.WriteUInt16LittleEndian(packet.AsSpan(12), stageId);
            packet[14] = readyMask;
            packet[15] = failed ? (byte)1 : (byte)0;
            return packet;
        }

        /// <summary>[기능]: 로딩 집계 패킷의 길이와 본문을 검증한다. [작성자]: 윤승종</summary>
        public static bool TryReadLoadingStatus(ReadOnlySpan<byte> packet, out ushort generation, out ushort stageId, out byte readyMask, out bool failed)
        {
            generation = 0; stageId = 0; readyMask = 0; failed = false;
            if (packet.Length != 16 || !WireHeader.TryRead(packet, out WireHeader header) || header.MessageType != WireMessageType.LoadingReadyStatus) return false;
            generation = BinaryPrimitives.ReadUInt16LittleEndian(packet.Slice(10));
            stageId = BinaryPrimitives.ReadUInt16LittleEndian(packet.Slice(12));
            readyMask = packet[14];
            failed = packet[15] == 1;
            return generation != 0 && generation == header.LevelGeneration && stageId != 0 && (readyMask & 0xf8) == 0 && packet[15] <= 1;
        }

        private static byte[] NewPacket(WireMessageType type, uint epoch, int size)
        {
            byte[] packet = new byte[size];
            new WireHeader(type, epoch, 0, 0).TryWrite(packet.AsSpan());
            return packet;
        }

        private static void WriteName(Span<byte> target, string name)
        {
            byte[] data = s_utf8.GetBytes(name);
            target[0] = (byte)data.Length;
            data.AsSpan().CopyTo(target.Slice(1));
        }

        private static bool ReadName(ReadOnlySpan<byte> source, out string name)
        {
            name = null;
            int length = source[0];
            if (length == 0 || length > 64)
            {
                return false;
            }

            for (int i = length + 1; i < 65; i++)
            {
                if (source[i] != 0)
                {
                    return false;
                }
            }

            try
            {
                name = s_utf8.GetString(source.Slice(1, length));
            }
            catch (DecoderFallbackException)
            {
                return false;
            }

            return LobbyUiRules.TryNormalizeNickname(name, out string normalized) && name == normalized;
        }
    }
}

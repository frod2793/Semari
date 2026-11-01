using System;
using Fusion.Sockets;
using Semari.Core.Domain;

namespace Semari.Adapters.Network
{
    /// <summary>
    /// [기능]: 로비 네트워크 메시지(선택·준비 요청 및 28B 고정 스냅샷)의 바이트 직렬화/역직렬화 static 코덱.
    ///         Core 도메인 구조체와 Fusion 전송 바이트 간의 경계를 캡슐화한다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class LobbyWireCodec
    {
        #region 상수 (Constants)
        public const int LobbyChannel = 0x53454D41; // "SEMA"
        public const byte KindSelect = 1;
        public const byte KindReady = 2;
        public const byte KindSnapshot = 3;
        public const int RequestByteLength = 2;
        public const int SnapshotByteLength = 28;
        #endregion

        #region 키 생성 및 판별 (Key Generation)
        /// <summary>
        /// [기능]: 단조 증가 sequence를 포함해 동시 전송 충돌을 방지하는 ReliableKey를 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static ReliableKey CreateKey(byte kind, int sequence)
        {
            return ReliableKey.FromInts(LobbyChannel, kind, sequence, 0);
        }

        /// <summary>
        /// [기능]: 수신된 ReliableKey가 로비 채널 데이터인지 확인한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool IsLobbyKey(ReliableKey key, out byte kind)
        {
            key.GetInts(out int channel, out int kindInt, out _, out _);
            if (channel != LobbyChannel)
            {
                kind = 0;
                return false;
            }
            kind = (byte)kindInt;
            return true;
        }
        #endregion

        #region 요청 직렬화 (Request Serialization)
        /// <summary>
        /// [기능]: 동물 선택 요청 바이트(2B)를 생성한다: [KindSelect, (byte)Animal].
        /// [작성자]: 윤승종
        /// </summary>
        public static byte[] EncodeSelectRequest(Animal animal)
        {
            return new byte[] { KindSelect, (byte)animal };
        }

        /// <summary>
        /// [기능]: 준비 토글 요청 바이트(2B)를 생성한다: [KindReady, 0|1].
        /// [작성자]: 윤승종
        /// </summary>
        public static byte[] EncodeReadyRequest(bool isReady)
        {
            return new byte[] { KindReady, isReady ? (byte)1 : (byte)0 };
        }

        /// <summary>
        /// [기능]: 클라이언트 요청 바이트(2B)를 역직렬화하고 범위를 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryReadRequest(ArraySegment<byte> data, out byte kind, out byte value)
        {
            kind = 0;
            value = 0;
            if (data.Array == null || data.Count != RequestByteLength)
            {
                return false;
            }

            int offset = data.Offset;
            byte parsedKind = data.Array[offset];
            byte parsedValue = data.Array[offset + 1];

            if (parsedKind == KindSelect)
            {
                if (parsedValue > (byte)Animal.Hamster)
                {
                    return false;
                }
            }
            else if (parsedKind == KindReady)
            {
                if (parsedValue > 1)
                {
                    return false;
                }
            }
            else
            {
                return false;
            }

            kind = parsedKind;
            value = parsedValue;
            return true;
        }
        #endregion

        #region 스냅샷 직렬화 (Snapshot Serialization)
        /// <summary>
        /// [기능]: 28바이트 고정 로비 스냅샷 바이트를 생성한다.
        ///         Kind(1) + Revision(4) + Stage(1) + HostPlayerId(4) + 슬롯×3 {PlayerId(4), Animal(1), Ready(1)}(18) = 28바이트.
        /// [작성자]: 윤승종
        /// </summary>
        public static byte[] EncodeSnapshot(in LobbySnapshot snapshot)
        {
            byte[] bytes = new byte[SnapshotByteLength];
            bytes[0] = KindSnapshot;

            WriteInt32(bytes, 1, snapshot.Revision);
            bytes[5] = (byte)snapshot.Stage;
            WriteInt32(bytes, 6, snapshot.HostPlayerId);

            WriteSlot(bytes, 10, snapshot.Slot0);
            WriteSlot(bytes, 16, snapshot.Slot1);
            WriteSlot(bytes, 22, snapshot.Slot2);

            return bytes;
        }

        /// <summary>
        /// [기능]: 수신된 28바이트 데이터로부터 LobbySnapshot을 복원한다. 유효하지 않은 포맷이면 false 반환.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryReadSnapshot(ArraySegment<byte> data, out LobbySnapshot snapshot)
        {
            snapshot = LobbySnapshot.Empty;
            if (data.Array == null || data.Count != SnapshotByteLength)
            {
                return false;
            }

            int offset = data.Offset;
            byte[] buffer = data.Array;

            if (buffer[offset] != KindSnapshot)
            {
                return false;
            }

            int revision = ReadInt32(buffer, offset + 1);
            byte stageByte = buffer[offset + 5];
            if (stageByte > (byte)LobbyStage.InLevel)
            {
                return false;
            }
            LobbyStage stage = (LobbyStage)stageByte;
            int hostPlayerId = ReadInt32(buffer, offset + 6);

            if (!TryReadSlot(buffer, offset + 10, out LobbySlot slot0))
            {
                return false;
            }
            if (!TryReadSlot(buffer, offset + 16, out LobbySlot slot1))
            {
                return false;
            }
            if (!TryReadSlot(buffer, offset + 22, out LobbySlot slot2))
            {
                return false;
            }

            snapshot = new LobbySnapshot(revision, stage, hostPlayerId, slot0, slot1, slot2);
            return true;
        }
        #endregion

        #region 내부 헬퍼 (Private Helpers)
        /// <summary>
        /// [기능]: 버퍼의 지정 오프셋에 리틀 엔디안으로 32비트 정수를 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void WriteInt32(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
            buffer[offset + 2] = (byte)(value >> 16);
            buffer[offset + 3] = (byte)(value >> 24);
        }

        /// <summary>
        /// [기능]: 버퍼의 지정 오프셋에서 리틀 엔디안으로 32비트 정수를 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        private static int ReadInt32(byte[] buffer, int offset)
        {
            return buffer[offset] |
                   (buffer[offset + 1] << 8) |
                   (buffer[offset + 2] << 16) |
                   (buffer[offset + 3] << 24);
        }

        /// <summary>
        /// [기능]: 버퍼의 지정 오프셋에 6바이트 슬롯 데이터를 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void WriteSlot(byte[] buffer, int offset, in LobbySlot slot)
        {
            WriteInt32(buffer, offset, slot.PlayerId);
            buffer[offset + 4] = (byte)slot.Animal;
            buffer[offset + 5] = slot.IsReady ? (byte)1 : (byte)0;
        }

        /// <summary>
        /// [기능]: 버퍼의 지정 오프셋에서 6바이트 슬롯 데이터를 파싱 및 유효성 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool TryReadSlot(byte[] buffer, int offset, out LobbySlot slot)
        {
            slot = default;
            int playerId = ReadInt32(buffer, offset);
            byte animalByte = buffer[offset + 4];
            if (animalByte > (byte)Animal.Hamster)
            {
                return false;
            }
            byte readyByte = buffer[offset + 5];
            if (readyByte > 1)
            {
                return false;
            }
            slot = new LobbySlot(playerId, (Animal)animalByte, readyByte == 1);
            return true;
        }
        #endregion
    }
}

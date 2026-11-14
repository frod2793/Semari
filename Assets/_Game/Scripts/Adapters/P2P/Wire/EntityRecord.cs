using System;

namespace Semari.Adapters.P2P.Wire
{
    /// <summary>
    /// [기능]: EntityRecord의 flags(u8) 필드에 사용되는 엔티티 상태 플래그(설계 §4·§5.4).
    /// [작성자]: 윤승종
    /// </summary>
    [Flags]
    public enum EntityRecordFlags : byte
    {
        None = 0,
        Teleport = 1 << 0,
        Grounded = 1 << 1,
        Kinematic = 1 << 2
    }

    /// <summary>
    /// [기능]: Snapshot(41) 메시지에 담기는 단일 동적 엔티티의 29바이트 고정 와이어 레코드(설계 §4).
    ///         레이아웃: id(u16, 2B) | flags(u8, 1B) | pos(3×f32, 12B) | rot(4×i16, 8B) | vel(3×i16, 6B) = 29B.
    ///         회전은 각 성분을 [-1, 1] -> i16(×32767)로, 속도는 m/s -> cm/s(×100, i16)로 양자화한다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct EntityRecord : IEquatable<EntityRecord>
    {
        #region 상수 (Constants)
        public const int ByteSize = 29;
        public const int MaxEntitiesPerSnapshot = 24;
        public const int SnapshotHeaderAfterWireBytes = 5; // hostTick(u32) + count(u8)
        public const int MaxSnapshotMessageBytes =
            WireHeader.ByteSize + SnapshotHeaderAfterWireBytes + (MaxEntitiesPerSnapshot * ByteSize); // 711 bytes

        public const float RotationQuantizationScale = 32767f;
        public const float VelocityCentimetersPerMeter = 100f;
        #endregion

        #region 필드 (Fields)
        public readonly ushort EntityId;
        // Bits 3..4: AnimalActionKind, bits 5..7: action sequence mod 8. Record remains 29B.
        public readonly byte Flags;
        public readonly float PosX;
        public readonly float PosY;
        public readonly float PosZ;
        public readonly short RotX;
        public readonly short RotY;
        public readonly short RotZ;
        public readonly short RotW;
        public readonly short VelX;
        public readonly short VelY;
        public readonly short VelZ;
        #endregion

        #region 생성자 및 팩토리 (Constructors and Factories)
        /// <summary>
        /// [기능]: 양자화된 회전/속도 성분을 포함한 29바이트 엔티티 레코드를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public EntityRecord(
            ushort entityId,
            byte flags,
            float posX,
            float posY,
            float posZ,
            short rotX,
            short rotY,
            short rotZ,
            short rotW,
            short velX,
            short velY,
            short velZ)
        {
            EntityId = entityId;
            Flags = flags;
            PosX = posX;
            PosY = posY;
            PosZ = posZ;
            RotX = rotX;
            RotY = rotY;
            RotZ = rotZ;
            RotW = rotW;
            VelX = velX;
            VelY = velY;
            VelZ = velZ;
        }

        /// <summary>
        /// [기능]: 부동소수점 위치·사원수 회전·선속도(m/s)로부터 양자화된 EntityRecord를 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static EntityRecord CreateFromFloats(
            ushort entityId,
            byte flags,
            float posX,
            float posY,
            float posZ,
            float rotX,
            float rotY,
            float rotZ,
            float rotW,
            float velXMetersPerSec,
            float velYMetersPerSec,
            float velZMetersPerSec)
        {
            return new EntityRecord(
                entityId,
                flags,
                posX,
                posY,
                posZ,
                QuantizeRotationComponent(rotX),
                QuantizeRotationComponent(rotY),
                QuantizeRotationComponent(rotZ),
                QuantizeRotationComponent(rotW),
                QuantizeVelocityComponent(velXMetersPerSec),
                QuantizeVelocityComponent(velYMetersPerSec),
                QuantizeVelocityComponent(velZMetersPerSec));
        }
        #endregion

        #region 양자화 및 복원 (Quantization and Dequantization)
        /// <summary>
        /// [기능]: 사원수 회전 성분 [-1.0, 1.0]을 i16 [-32767, 32767]로 양자화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static short QuantizeRotationComponent(float component)
        {
            if (float.IsNaN(component) || float.IsInfinity(component))
            {
                return 0;
            }

            if (component > 1f)
            {
                component = 1f;
            }
            else if (component < -1f)
            {
                component = -1f;
            }

            int scaled = (int)MathF.Round(component * RotationQuantizationScale);
            if (scaled > 32767)
            {
                scaled = 32767;
            }
            else if (scaled < -32767)
            {
                scaled = -32767;
            }

            return (short)scaled;
        }

        /// <summary>
        /// [기능]: 양자화된 i16 사원수 성분을 [-1.0, 1.0] 부동소수점 값으로 복원한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static float DequantizeRotationComponent(short quantized)
        {
            if (quantized <= -32767)
            {
                return -1f;
            }

            if (quantized >= 32767)
            {
                return 1f;
            }

            return quantized / RotationQuantizationScale;
        }

        /// <summary>
        /// [기능]: 속도 성분(m/s)을 cm/s 단위 i16 [-32767, 32767]로 양자화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static short QuantizeVelocityComponent(float metersPerSecond)
        {
            if (float.IsNaN(metersPerSecond) || float.IsInfinity(metersPerSecond))
            {
                return 0;
            }

            float cmPerSec = metersPerSecond * VelocityCentimetersPerMeter;
            if (cmPerSec > 32767f)
            {
                cmPerSec = 32767f;
            }
            else if (cmPerSec < -32767f)
            {
                cmPerSec = -32767f;
            }

            return (short)MathF.Round(cmPerSec);
        }

        /// <summary>
        /// [기능]: cm/s 단위로 양자화된 i16 속도 성분을 m/s 단위 부동소수점 값으로 복원한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static float DequantizeVelocityComponent(short centimetersPerSecond)
        {
            return centimetersPerSecond / VelocityCentimetersPerMeter;
        }

        /// <summary>
        /// [기능]: 양자화된 회전 성분을 부동소수점 사원수로 복원한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void GetDequantizedRotation(out float rotX, out float rotY, out float rotZ, out float rotW)
        {
            rotX = DequantizeRotationComponent(RotX);
            rotY = DequantizeRotationComponent(RotY);
            rotZ = DequantizeRotationComponent(RotZ);
            rotW = DequantizeRotationComponent(RotW);
        }

        /// <summary>
        /// [기능]: 양자화된 속도 성분을 m/s 단위 부동소수점 벡터로 복원한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void GetDequantizedVelocity(out float velX, out float velY, out float velZ)
        {
            velX = DequantizeVelocityComponent(VelX);
            velY = DequantizeVelocityComponent(VelY);
            velZ = DequantizeVelocityComponent(VelZ);
        }
        #endregion

        #region 직렬화 및 역직렬화 (Serialization)
        /// <summary>
        /// [기능]: 레코드의 부동소수점 위치 유한성 및 양자화 회전/속도 범위(-32767..32767, short.MinValue 제외)가 유효한지 검사한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsValid()
        {
            if (!IsFinite(PosX) || !IsFinite(PosY) || !IsFinite(PosZ))
            {
                return false;
            }

            return RotX != short.MinValue &&
                   RotY != short.MinValue &&
                   RotZ != short.MinValue &&
                   RotW != short.MinValue &&
                   VelX != short.MinValue &&
                   VelY != short.MinValue &&
                   VelZ != short.MinValue;
        }

        /// <summary>
        /// [기능]: 단일 EntityRecord(29B)를 WireWriter에 리틀 엔디안으로 기록한다.
        ///         위치 성분에 NaN/Infinity가 포함되었거나 회전/속도에 무효값(short.MinValue)이 포함된 경우 기록 없이 false를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWrite(ref WireWriter writer)
        {
            if (writer.Remaining < ByteSize || !IsValid())
            {
                return false;
            }

            return writer.TryWriteUInt16(EntityId) &&
                   writer.TryWriteByte(Flags) &&
                   writer.TryWriteSingle(PosX) &&
                   writer.TryWriteSingle(PosY) &&
                   writer.TryWriteSingle(PosZ) &&
                   writer.TryWriteInt16(RotX) &&
                   writer.TryWriteInt16(RotY) &&
                   writer.TryWriteInt16(RotZ) &&
                   writer.TryWriteInt16(RotW) &&
                   writer.TryWriteInt16(VelX) &&
                   writer.TryWriteInt16(VelY) &&
                   writer.TryWriteInt16(VelZ);
        }

        /// <summary>
        /// [기능]: WireReader에서 단일 EntityRecord(29B)를 읽고 부동소수점 유한성 및 양자화 범위를 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryRead(ref WireReader reader, out EntityRecord record)
        {
            record = default;
            if (reader.Remaining < ByteSize)
            {
                return false;
            }

            if (!reader.TryReadUInt16(out ushort id) ||
                !reader.TryReadByte(out byte flags) ||
                !reader.TryReadSingle(out float posX) ||
                !reader.TryReadSingle(out float posY) ||
                !reader.TryReadSingle(out float posZ) ||
                !reader.TryReadInt16(out short rotX) ||
                !reader.TryReadInt16(out short rotY) ||
                !reader.TryReadInt16(out short rotZ) ||
                !reader.TryReadInt16(out short rotW) ||
                !reader.TryReadInt16(out short velX) ||
                !reader.TryReadInt16(out short velY) ||
                !reader.TryReadInt16(out short velZ))
            {
                return false;
            }

            EntityRecord candidate = new EntityRecord(id, flags, posX, posY, posZ, rotX, rotY, rotZ, rotW, velX, velY, velZ);
            if (!candidate.IsValid())
            {
                return false;
            }

            record = candidate;
            return true;
        }

        /// <summary>
        /// [기능]: 공통 헤더(10B) + hostTick(u32) + count(u8) + count×EntityRecord(29B)로 구성된 Snapshot 패킷을 기록한다.
        ///         레벨당 최대 24개(총 711B 상한)를 초과하거나 무효 레코드가 포함된 경우 기록 없이 false를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryWriteSnapshotPacket(
            ref WireWriter writer,
            uint sessionEpoch,
            ushort levelGeneration,
            ushort sequence,
            uint hostTick,
            ReadOnlySpan<EntityRecord> entities)
        {
            if (entities.Length > MaxEntitiesPerSnapshot)
            {
                return false;
            }

            int requiredBytes = WireHeader.ByteSize + SnapshotHeaderAfterWireBytes + (entities.Length * ByteSize);
            if (writer.Remaining < requiredBytes)
            {
                return false;
            }

            for (int i = 0; i < entities.Length; i++)
            {
                if (!entities[i].IsValid())
                {
                    return false;
                }
            }

            WireHeader header = new WireHeader(WireMessageType.Snapshot, sessionEpoch, levelGeneration, sequence);
            if (!header.TryWrite(ref writer) ||
                !writer.TryWriteUInt32(hostTick) ||
                !writer.TryWriteByte((byte)entities.Length))
            {
                return false;
            }

            for (int i = 0; i < entities.Length; i++)
            {
                if (!entities[i].TryWrite(ref writer))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// [기능]: 공통 헤더 이후의 Snapshot 본문(hostTick u32 + count u8 + count×29B)을 읽어 destination에 채운다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryReadSnapshotBody(
            ref WireReader reader,
            Span<EntityRecord> destination,
            out uint hostTick,
            out byte count)
        {
            hostTick = 0u;
            count = 0;

            if (reader.Remaining < SnapshotHeaderAfterWireBytes)
            {
                return false;
            }

            if (!reader.TryReadUInt32(out hostTick) ||
                !reader.TryReadByte(out count))
            {
                return false;
            }

            if (count > MaxEntitiesPerSnapshot || count > destination.Length)
            {
                return false;
            }

            int expectedRecordBytes = count * ByteSize;
            if (reader.Remaining != expectedRecordBytes)
            {
                return false;
            }

            for (int i = 0; i < count; i++)
            {
                if (!TryRead(ref reader, out EntityRecord record))
                {
                    return false;
                }

                destination[i] = record;
            }

            return true;
        }

        /// <summary>
        /// [기능]: 부동소수점 값이 NaN이나 무한대가 아닌 유한한 값인지 확인한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
        #endregion

        #region 비교 (Equality)
        /// <summary>
        /// [기능]: 다른 EntityRecord와 모든 필드 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Equals(EntityRecord other)
        {
            return EntityId == other.EntityId &&
                   Flags == other.Flags &&
                   PosX.Equals(other.PosX) &&
                   PosY.Equals(other.PosY) &&
                   PosZ.Equals(other.PosZ) &&
                   RotX == other.RotX &&
                   RotY == other.RotY &&
                   RotZ == other.RotZ &&
                   RotW == other.RotW &&
                   VelX == other.VelX &&
                   VelY == other.VelY &&
                   VelZ == other.VelZ;
        }

        /// <summary>
        /// [기능]: 객체와 값 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override bool Equals(object obj)
        {
            return obj is EntityRecord other && Equals(other);
        }

        /// <summary>
        /// [기능]: 해시코드를 계산한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override int GetHashCode()
        {
            HashCode hash = new HashCode();
            hash.Add(EntityId);
            hash.Add(Flags);
            hash.Add(PosX);
            hash.Add(PosY);
            hash.Add(PosZ);
            hash.Add(RotX);
            hash.Add(RotY);
            hash.Add(RotZ);
            hash.Add(RotW);
            hash.Add(VelX);
            hash.Add(VelY);
            hash.Add(VelZ);
            return hash.ToHashCode();
        }
        #endregion
    }
}

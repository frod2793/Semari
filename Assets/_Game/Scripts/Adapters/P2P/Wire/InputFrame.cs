using System;

namespace Semari.Adapters.P2P.Wire
{
    /// <summary>
    /// [기능]: InputFrame의 held(u8) 필드에 비트마스크로 인코딩되는 홀드 버튼 플래그.
    /// [작성자]: 윤승종
    /// </summary>
    [Flags]
    public enum InputHeldFlags : byte
    {
        None = 0,
        Jump = 1 << 0,
        Interact = 1 << 1,
        Dismount = 1 << 2,
        Push = 1 << 3,
        /// <summary>1인칭: 호스트가 몸을 시선 yaw로 돌린다(Core LookRules.FaceLookBit와 같은 값, 바이트 배치 불변·프로토콜 2 유지).</summary>
        FaceLook = 1 << 4,
        Kick = 1 << 5,
        Punch = 1 << 6,
        Crawl = 1 << 7
    }

    /// <summary>
    /// [기능]: 단일 입력 프레임의 8바이트 고정 와이어 레코드(설계 §4).
    ///         레이아웃: moveX(i8) | moveY(i8) | yaw(u16 LE) | held(u8) | jumpCnt(u8) | interactCnt(u8) | dismountCnt(u8) = 8B.
    ///         Input(40) 패킷 본문은 inputSeq(u32 LE, 4B) + 최근 3프레임(3×8B) = 28B(헤더 포함 38B)로 구성된다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct InputFrame : IEquatable<InputFrame>
    {
        #region 상수 및 정적 (Constants and Statics)
        public const int ByteSize = 8;
        public const int RecentFrameCount = 3;
        public const int PacketBodyByteSize = 4 + (RecentFrameCount * ByteSize); // 28 bytes
        public const int PacketTotalByteSize = WireHeader.ByteSize + PacketBodyByteSize; // 38 bytes
        public const float AxisScale = 127f;

        public static readonly InputFrame Zero = default;
        #endregion

        #region 필드 (Fields)
        public readonly sbyte MoveX;
        public readonly sbyte MoveY;
        public readonly ushort Yaw;
        public readonly byte Held;
        public readonly byte JumpCount;
        public readonly byte InteractCount;
        public readonly byte DismountCount;
        #endregion

        #region 생성자 (Constructors)
        /// <summary>
        /// [기능]: 양자화된 8바이트 입력 프레임 필드를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public InputFrame(
            sbyte moveX,
            sbyte moveY,
            ushort yaw,
            byte held,
            byte jumpCount,
            byte interactCount,
            byte dismountCount)
        {
            MoveX = moveX;
            MoveY = moveY;
            Yaw = yaw;
            Held = held;
            JumpCount = jumpCount;
            InteractCount = interactCount;
            DismountCount = dismountCount;
        }
        #endregion

        #region 양자화 및 복원 헬퍼 (Quantization Helpers)
        /// <summary>
        /// [기능]: [-1.0, 1.0] 이동 축 값을 [-127, 127] sbyte로 양자화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static sbyte QuantizeAxis(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return 0;
            }

            if (value > 1f)
            {
                value = 1f;
            }
            else if (value < -1f)
            {
                value = -1f;
            }

            int scaled = (int)MathF.Round(value * AxisScale);
            if (scaled > 127)
            {
                scaled = 127;
            }
            else if (scaled < -127)
            {
                scaled = -127;
            }

            return (sbyte)scaled;
        }

        /// <summary>
        /// [기능]: 양자화된 sbyte 값을 [-1.0, 1.0] 부동소수점 축 값으로 복원한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static float DequantizeAxis(sbyte raw)
        {
            if (raw <= -127)
            {
                return -1f;
            }

            if (raw >= 127)
            {
                return 1f;
            }

            return raw / AxisScale;
        }

        /// <summary>
        /// [기능]: MoveX/MoveY를 복원하고 벡터 길이가 1 이하가 되도록 클램프한다(설계 §5.3).
        /// [작성자]: 윤승종
        /// </summary>
        public void GetClampedMove(out float moveX, out float moveY)
        {
            moveX = DequantizeAxis(MoveX);
            moveY = DequantizeAxis(MoveY);
            float sqrMag = (moveX * moveX) + (moveY * moveY);
            if (sqrMag > 1f)
            {
                float invMag = 1f / MathF.Sqrt(sqrMag);
                moveX *= invMag;
                moveY *= invMag;
            }
        }

        /// <summary>
        /// [기능]: 각도(0..360도)를 u16(0..65535)로 양자화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static ushort QuantizeYaw(float degrees)
        {
            if (float.IsNaN(degrees) || float.IsInfinity(degrees))
            {
                return 0;
            }

            float normalized = degrees % 360f;
            if (normalized < 0f)
            {
                normalized += 360f;
            }

            int raw = (int)MathF.Round((normalized / 360f) * 65535f);
            if (raw < 0)
            {
                raw = 0;
            }
            else if (raw > 65535)
            {
                raw = 65535;
            }

            return (ushort)raw;
        }

        /// <summary>
        /// [기능]: 양자화된 u16 Yaw를 [0, 360] 도 단위로 복원한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static float DequantizeYaw(ushort raw)
        {
            return (raw / 65535f) * 360f;
        }
        #endregion

        #region 직렬화 및 역직렬화 (Serialization)
        /// <summary>
        /// [기능]: 단일 InputFrame(8B)을 WireWriter에 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWrite(ref WireWriter writer)
        {
            if (writer.Remaining < ByteSize)
            {
                return false;
            }

            return writer.TryWriteSByte(MoveX) &&
                   writer.TryWriteSByte(MoveY) &&
                   writer.TryWriteUInt16(Yaw) &&
                   writer.TryWriteByte(Held) &&
                   writer.TryWriteByte(JumpCount) &&
                   writer.TryWriteByte(InteractCount) &&
                   writer.TryWriteByte(DismountCount);
        }

        /// <summary>
        /// [기능]: WireReader에서 단일 InputFrame(8B)을 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryRead(ref WireReader reader, out InputFrame frame)
        {
            frame = default;
            if (reader.Remaining < ByteSize)
            {
                return false;
            }

            if (!reader.TryReadSByte(out sbyte moveX) ||
                !reader.TryReadSByte(out sbyte moveY) ||
                !reader.TryReadUInt16(out ushort yaw) ||
                !reader.TryReadByte(out byte held) ||
                !reader.TryReadByte(out byte jumpCnt) ||
                !reader.TryReadByte(out byte interactCnt) ||
                !reader.TryReadByte(out byte dismountCnt))
            {
                return false;
            }

            frame = new InputFrame(moveX, moveY, yaw, held, jumpCnt, interactCnt, dismountCnt);
            return true;
        }

        /// <summary>
        /// [기능]: 공통 헤더(10B)와 Input 본문(inputSeq u32 + 최근 3프레임 24B = 28B, 총 38B)을 기록한다.
        ///         frame0은 seq-2(가장 오래된 프레임), frame1은 seq-1, frame2는 seq(최신 프레임) 순서이다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryWritePacket(
            ref WireWriter writer,
            uint sessionEpoch,
            ushort levelGeneration,
            ushort sequence,
            uint inputSequence,
            in InputFrame frame0,
            in InputFrame frame1,
            in InputFrame frame2)
        {
            if (writer.Remaining < PacketTotalByteSize)
            {
                return false;
            }

            WireHeader header = new WireHeader(WireMessageType.Input, sessionEpoch, levelGeneration, sequence);
            return header.TryWrite(ref writer) &&
                   writer.TryWriteUInt32(inputSequence) &&
                   frame0.TryWrite(ref writer) &&
                   frame1.TryWrite(ref writer) &&
                   frame2.TryWrite(ref writer);
        }

        /// <summary>
        /// [기능]: 공통 헤더 이후의 Input 본문(28B: inputSeq u32 + 최근 3프레임)을 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryReadPacketBody(
            ref WireReader reader,
            out uint inputSequence,
            out InputFrame frame0,
            out InputFrame frame1,
            out InputFrame frame2)
        {
            inputSequence = 0u;
            frame0 = default;
            frame1 = default;
            frame2 = default;

            if (reader.Remaining != PacketBodyByteSize)
            {
                return false;
            }

            return reader.TryReadUInt32(out inputSequence) &&
                   TryRead(ref reader, out frame0) &&
                   TryRead(ref reader, out frame1) &&
                   TryRead(ref reader, out frame2);
        }
        #endregion

        #region 비교 (Equality)
        /// <summary>
        /// [기능]: 다른 InputFrame과 모든 필드 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Equals(InputFrame other)
        {
            return MoveX == other.MoveX &&
                   MoveY == other.MoveY &&
                   Yaw == other.Yaw &&
                   Held == other.Held &&
                   JumpCount == other.JumpCount &&
                   InteractCount == other.InteractCount &&
                   DismountCount == other.DismountCount;
        }

        /// <summary>
        /// [기능]: 객체와 값 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override bool Equals(object obj)
        {
            return obj is InputFrame other && Equals(other);
        }

        /// <summary>
        /// [기능]: 해시코드를 계산한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override int GetHashCode()
        {
            return HashCode.Combine(MoveX, MoveY, Yaw, Held, JumpCount, InteractCount, DismountCount);
        }
        #endregion
    }
}

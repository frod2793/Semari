using System;
using Semari.Core.Domain;

namespace Semari.Adapters.P2P.Wire
{
    /// <summary>
    /// [기능]: LevelState(24) 제어 메시지의 15바이트 고정 본문 레코드.
    ///         레이아웃: phase(u8, 1B) | door(u8, 1B) | keyHolder(i32 LE, 4B) | exitMask(u8, 1B) |
    ///                  retry(u16 LE, 2B) | abort(u8, 1B) | riderOf[3](3×u8, 3B) | deviceMask(u16 LE, 2B) = 15B (공통 헤더 10B 포함 총 25B).
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 사양서 v0.1 5쪽 장치 상태 deviceMask 추가(13→15B, 프로토콜 2)
    /// </summary>
    public readonly struct LevelStateRecord : IEquatable<LevelStateRecord>
    {
        #region 상수 (Constants)
        public const int BodyByteSize = 15;
        public const int PacketByteSize = WireHeader.ByteSize + BodyByteSize; // 25 bytes
        public const byte NoRiderSlot = 255;
        public const byte ValidExitMaskBits = 0x07;
        #endregion

        #region 필드 (Fields)
        public readonly LevelPhase Phase;
        public readonly bool IsDoorOpen;
        public readonly int KeyHolderPlayerId;
        public readonly byte ExitMask;
        public readonly ushort RetryCount;
        public readonly AbortReason AbortReason;
        public readonly byte RiderOfSlot0;
        public readonly byte RiderOfSlot1;
        public readonly byte RiderOfSlot2;
        public readonly ushort DeviceMask;
        #endregion

        #region 생성자 및 변환 (Constructors and Conversions)
        /// <summary>
        /// [기능]: LevelState 15바이트 레코드의 모든 필드를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public LevelStateRecord(
            LevelPhase phase,
            bool isDoorOpen,
            int keyHolderPlayerId,
            byte exitMask,
            ushort retryCount,
            AbortReason abortReason,
            byte riderOfSlot0 = NoRiderSlot,
            byte riderOfSlot1 = NoRiderSlot,
            byte riderOfSlot2 = NoRiderSlot,
            ushort deviceMask = 0)
        {
            Phase = phase;
            IsDoorOpen = isDoorOpen;
            KeyHolderPlayerId = keyHolderPlayerId;
            ExitMask = exitMask;
            RetryCount = retryCount;
            AbortReason = abortReason;
            RiderOfSlot0 = riderOfSlot0;
            RiderOfSlot1 = riderOfSlot1;
            RiderOfSlot2 = riderOfSlot2;
            DeviceMask = deviceMask;
        }

        /// <summary>
        /// [기능]: Core LevelSnapshot과 슬롯별 탑승 상태로부터 LevelStateRecord를 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static LevelStateRecord FromSnapshot(
            in LevelSnapshot snapshot,
            byte riderOfSlot0 = NoRiderSlot,
            byte riderOfSlot1 = NoRiderSlot,
            byte riderOfSlot2 = NoRiderSlot)
        {
            ushort clampedRetry = snapshot.RetryCount <= 0
                ? (ushort)0
                : (snapshot.RetryCount >= ushort.MaxValue ? ushort.MaxValue : (ushort)snapshot.RetryCount);

            return new LevelStateRecord(
                snapshot.Phase,
                snapshot.IsDoorOpen,
                snapshot.KeyHolderPlayerId,
                snapshot.ExitMask,
                clampedRetry,
                snapshot.AbortReason,
                riderOfSlot0,
                riderOfSlot1,
                riderOfSlot2,
                snapshot.DeviceMask);
        }

        /// <summary>
        /// [기능]: 본 와이어 레코드를 Core 도메인의 LevelSnapshot DTO로 변환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public LevelSnapshot ToLevelSnapshot()
        {
            return new LevelSnapshot(
                Phase,
                IsDoorOpen,
                KeyHolderPlayerId,
                ExitMask,
                RetryCount,
                AbortReason,
                DeviceMask);
        }

        /// <summary>
        /// [기능]: 지정한 슬롯 인덱스(0..2)의 탑승 대상 슬롯 번호를 반환한다(없으면 NoRiderSlot=255).
        /// [작성자]: 윤승종
        /// </summary>
        public byte GetRiderOf(int slotIndex)
        {
            switch (slotIndex)
            {
                case 0:
                    return RiderOfSlot0;
                case 1:
                    return RiderOfSlot1;
                case 2:
                    return RiderOfSlot2;
                default:
                    return NoRiderSlot;
            }
        }
        #endregion

        #region 직렬화 및 역직렬화 (Serialization)
        /// <summary>
        /// [기능]: LevelStateRecord 본문(15B)을 WireWriter에 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryWrite(ref WireWriter writer)
        {
            if (writer.Remaining < BodyByteSize)
            {
                return false;
            }

            if (!IsValidPhase(Phase) ||
                !IsValidAbortReason(AbortReason) ||
                (ExitMask & ~ValidExitMaskBits) != 0 ||
                !IsValidRiderSlot(RiderOfSlot0) ||
                !IsValidRiderSlot(RiderOfSlot1) ||
                !IsValidRiderSlot(RiderOfSlot2))
            {
                return false;
            }

            return writer.TryWriteByte((byte)Phase) &&
                   writer.TryWriteBoolean(IsDoorOpen) &&
                   writer.TryWriteInt32(KeyHolderPlayerId) &&
                   writer.TryWriteByte(ExitMask) &&
                   writer.TryWriteUInt16(RetryCount) &&
                   writer.TryWriteByte((byte)AbortReason) &&
                   writer.TryWriteByte(RiderOfSlot0) &&
                   writer.TryWriteByte(RiderOfSlot1) &&
                   writer.TryWriteByte(RiderOfSlot2) &&
                   writer.TryWriteUInt16(DeviceMask);
        }

        /// <summary>
        /// [기능]: WireReader에서 LevelStateRecord 본문(15B)을 읽고 각 열거형·마스크 범위를 검증한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryRead(ref WireReader reader, out LevelStateRecord record)
        {
            record = default;
            if (reader.Remaining < BodyByteSize)
            {
                return false;
            }

            if (!reader.TryReadByte(out byte phaseByte) ||
                !reader.TryReadBoolean(out bool isDoorOpen) ||
                !reader.TryReadInt32(out int keyHolder) ||
                !reader.TryReadByte(out byte exitMask) ||
                !reader.TryReadUInt16(out ushort retry) ||
                !reader.TryReadByte(out byte abortByte) ||
                !reader.TryReadByte(out byte rider0) ||
                !reader.TryReadByte(out byte rider1) ||
                !reader.TryReadByte(out byte rider2) ||
                !reader.TryReadUInt16(out ushort deviceMask))
            {
                return false;
            }

            LevelPhase phase = (LevelPhase)phaseByte;
            AbortReason abort = (AbortReason)abortByte;

            if (!IsValidPhase(phase) ||
                !IsValidAbortReason(abort) ||
                (exitMask & ~ValidExitMaskBits) != 0 ||
                !IsValidRiderSlot(rider0) ||
                !IsValidRiderSlot(rider1) ||
                !IsValidRiderSlot(rider2))
            {
                return false;
            }

            record = new LevelStateRecord(
                phase,
                isDoorOpen,
                keyHolder,
                exitMask,
                retry,
                abort,
                rider0,
                rider1,
                rider2,
                deviceMask);
            return true;
        }

        /// <summary>
        /// [기능]: 공통 헤더(10B)와 LevelStateRecord 본문(15B)을 합쳐 25바이트 전체 패킷을 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryWritePacket(
            ref WireWriter writer,
            uint sessionEpoch,
            ushort levelGeneration,
            ushort sequence,
            in LevelStateRecord record)
        {
            if (writer.Remaining < PacketByteSize)
            {
                return false;
            }

            WireHeader header = new WireHeader(WireMessageType.LevelState, sessionEpoch, levelGeneration, sequence);
            return header.TryWrite(ref writer) && record.TryWrite(ref writer);
        }

        /// <summary>
        /// [기능]: 25바이트 LevelState 전체 패킷에서 헤더와 본문을 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryReadPacket(
            ref WireReader reader,
            out WireHeader header,
            out LevelStateRecord record)
        {
            header = default;
            record = default;

            if (reader.Remaining != PacketByteSize)
            {
                return false;
            }

            if (!WireHeader.TryRead(ref reader, out header) ||
                header.MessageType != WireMessageType.LevelState)
            {
                return false;
            }

            return TryRead(ref reader, out record);
        }

        /// <summary>
        /// [기능]: LevelPhase 열거형 값이 정의된 범위(0..5)인지 확인한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool IsValidPhase(LevelPhase phase)
        {
            return (byte)phase <= (byte)LevelPhase.Restarting;
        }

        /// <summary>
        /// [기능]: AbortReason 열거형 값이 정의된 범위(0..2)인지 확인한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool IsValidAbortReason(AbortReason reason)
        {
            return (byte)reason <= (byte)AbortReason.LoadFailed;
        }

        /// <summary>
        /// [기능]: 탑승 슬롯 값이 0..2 또는 NoRiderSlot(255)인지 확인한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool IsValidRiderSlot(byte riderSlot)
        {
            return riderSlot <= 2 || riderSlot == NoRiderSlot;
        }
        #endregion

        #region 비교 (Equality)
        /// <summary>
        /// [기능]: 다른 LevelStateRecord와 모든 필드 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Equals(LevelStateRecord other)
        {
            return Phase == other.Phase &&
                   IsDoorOpen == other.IsDoorOpen &&
                   KeyHolderPlayerId == other.KeyHolderPlayerId &&
                   ExitMask == other.ExitMask &&
                   RetryCount == other.RetryCount &&
                   AbortReason == other.AbortReason &&
                   RiderOfSlot0 == other.RiderOfSlot0 &&
                   RiderOfSlot1 == other.RiderOfSlot1 &&
                   RiderOfSlot2 == other.RiderOfSlot2 &&
                   DeviceMask == other.DeviceMask;
        }

        /// <summary>
        /// [기능]: 객체와 값 일치 여부를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override bool Equals(object obj)
        {
            return obj is LevelStateRecord other && Equals(other);
        }

        /// <summary>
        /// [기능]: 해시코드를 계산한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override int GetHashCode()
        {
            return HashCode.Combine(
                (byte)Phase,
                IsDoorOpen,
                KeyHolderPlayerId,
                ExitMask,
                RetryCount,
                (byte)AbortReason,
                RiderOfSlot0,
                HashCode.Combine(RiderOfSlot1, RiderOfSlot2, DeviceMask));
        }
        #endregion
    }
}

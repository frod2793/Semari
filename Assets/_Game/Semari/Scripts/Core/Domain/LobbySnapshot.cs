using System;

namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 방 내부 진행 단계.
    /// [작성자]: 윤승종
    /// </summary>
    public enum LobbyStage : byte
    {
        None = 0,
        Lobby = 1,
        Starting = 2,
        InLevel = 3
    }

    /// <summary>
    /// [기능]: 단일 슬롯 상태 DTO. 불변 struct.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct LobbySlot : IEquatable<LobbySlot>
    {
        #region 상수 (Constants)
        public const int EmptyPlayerId = 0;
        #endregion

        #region 프로퍼티 (Properties)
        public int PlayerId { get; }
        public Animal Animal { get; }
        public bool IsReady { get; }
        public bool IsOccupied => PlayerId > EmptyPlayerId;
        #endregion

        /// <summary>
        /// [기능]: 슬롯 상태를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public LobbySlot(int playerId, Animal animal, bool isReady)
        {
            PlayerId = playerId;
            Animal = animal;
            IsReady = isReady;
        }

        #region 비교 (Equality)
        /// <summary>
        /// [기능]: 다른 LobbySlot과 값 일치 여부를 비교한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Equals(LobbySlot other)
        {
            return PlayerId == other.PlayerId && Animal == other.Animal && IsReady == other.IsReady;
        }

        /// <summary>
        /// [기능]: 객체와 값 일치 여부를 비교한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override bool Equals(object obj)
        {
            return obj is LobbySlot other && Equals(other);
        }

        /// <summary>
        /// [기능]: 슬롯 해시코드를 계산한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override int GetHashCode()
        {
            return HashCode.Combine(PlayerId, (byte)Animal, IsReady);
        }

        /// <summary>
        /// [기능]: 동등 비교 연산자.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool operator ==(LobbySlot left, LobbySlot right)
        {
            return left.Equals(right);
        }

        /// <summary>
        /// [기능]: 부등 비교 연산자.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool operator !=(LobbySlot left, LobbySlot right)
        {
            return !left.Equals(right);
        }
        #endregion
    }

    /// <summary>
    /// [기능]: 3인 로비 전체 스냅샷 DTO. 불변 struct.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct LobbySnapshot : IEquatable<LobbySnapshot>
    {
        #region 상수 및 정적 (Constants and Statics)
        public static readonly LobbySnapshot Empty = default;
        #endregion

        #region 프로퍼티 (Properties)
        public int Revision { get; }
        public LobbyStage Stage { get; }
        public int HostPlayerId { get; }
        public LobbySlot Slot0 { get; }
        public LobbySlot Slot1 { get; }
        public LobbySlot Slot2 { get; }
        #endregion

        /// <summary>
        /// [기능]: 스냅샷 전체를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public LobbySnapshot(int revision, LobbyStage stage, int hostPlayerId, LobbySlot slot0, LobbySlot slot1, LobbySlot slot2)
        {
            Revision = revision;
            Stage = stage;
            HostPlayerId = hostPlayerId;
            Slot0 = slot0;
            Slot1 = slot1;
            Slot2 = slot2;
        }

        #region 조회 (Query Methods)
        /// <summary>
        /// [기능]: 인덱스(0..2)에 해당하는 슬롯을 반환한다. 범위 밖은 default(LobbySlot).
        /// [작성자]: 윤승종
        /// </summary>
        public LobbySlot GetSlot(int index)
        {
            switch (index)
            {
                case 0:
                    return Slot0;
                case 1:
                    return Slot1;
                case 2:
                    return Slot2;
                default:
                    return default;
            }
        }

        /// <summary>
        /// [기능]: playerId가 점유한 슬롯 인덱스(0..2)를 반환한다. 미점유 시 -1.
        /// [작성자]: 윤승종
        /// </summary>
        public int FindSlot(int playerId)
        {
            if (playerId <= LobbySlot.EmptyPlayerId)
            {
                return -1;
            }
            if (Slot0.PlayerId == playerId)
            {
                return 0;
            }
            if (Slot1.PlayerId == playerId)
            {
                return 1;
            }
            if (Slot2.PlayerId == playerId)
            {
                return 2;
            }
            return -1;
        }
        #endregion

        #region 비교 (Equality)
        /// <summary>
        /// [기능]: 다른 LobbySnapshot과 값 일치 여부를 비교한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Equals(LobbySnapshot other)
        {
            return Revision == other.Revision &&
                   Stage == other.Stage &&
                   HostPlayerId == other.HostPlayerId &&
                   Slot0.Equals(other.Slot0) &&
                   Slot1.Equals(other.Slot1) &&
                   Slot2.Equals(other.Slot2);
        }

        /// <summary>
        /// [기능]: 객체와 값 일치 여부를 비교한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override bool Equals(object obj)
        {
            return obj is LobbySnapshot other && Equals(other);
        }

        /// <summary>
        /// [기능]: 스냅샷 해시코드를 계산한다.
        /// [작성자]: 윤승종
        /// </summary>
        public override int GetHashCode()
        {
            return HashCode.Combine(Revision, (byte)Stage, HostPlayerId, Slot0, Slot1, Slot2);
        }

        /// <summary>
        /// [기능]: 동등 비교 연산자.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool operator ==(LobbySnapshot left, LobbySnapshot right)
        {
            return left.Equals(right);
        }

        /// <summary>
        /// [기능]: 부등 비교 연산자.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool operator !=(LobbySnapshot left, LobbySnapshot right)
        {
            return !left.Equals(right);
        }
        #endregion
    }
}

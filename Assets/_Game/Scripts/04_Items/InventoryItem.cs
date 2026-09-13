using System;
using Fusion;

namespace GW_Devpirot.Items
{
    /// <summary>
    /// [기능]: 네트워크 상에서 동기화될 아이템 인스턴스 정보입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public struct InventoryItem : INetworkStruct
    {
        public const int RecoveryCapacity = 9;

        public int ItemID;
        public int Amount;
        // 기존 투척·회수 호출자가 읽는 FIFO 선두입니다. Amount가 유효 수명 개수입니다.
        public int RecoveryCount;
        private int m_recoveryCount1;
        private int m_recoveryCount2;
        private int m_recoveryCount3;
        private int m_recoveryCount4;
        private int m_recoveryCount5;
        private int m_recoveryCount6;
        private int m_recoveryCount7;
        private int m_recoveryCount8;

        public static InventoryItem Empty => default;
        public bool IsEmpty => ItemID == 0;

        /// <summary>
        /// [기능]: 획득 순서에 해당하는 카드의 개별 부착 수명을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public int GetRecoveryCount(int index)
        {
            if (index < 0 || index >= Amount || index >= RecoveryCapacity)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return index switch
            {
                0 => RecoveryCount,
                1 => m_recoveryCount1,
                2 => m_recoveryCount2,
                3 => m_recoveryCount3,
                4 => m_recoveryCount4,
                5 => m_recoveryCount5,
                6 => m_recoveryCount6,
                7 => m_recoveryCount7,
                _ => m_recoveryCount8
            };
        }

        /// <summary>
        /// [기능]: 같은 종류의 카드 전체 수량과 수명을 FIFO 뒤에 원자적으로 추가합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryAppend(int itemId, int amount, int recoveryCount, int maxStack)
        {
            int limit = Math.Min(maxStack, RecoveryCapacity);
            if (itemId <= 0 || amount <= 0 || recoveryCount < 0 || Amount < 0
                || Amount > limit || amount > limit - Amount
                || (IsEmpty ? Amount != 0 : ItemID != itemId || Amount == 0))
            {
                return false;
            }

            for (int index = Amount; index < Amount + amount; index++)
            {
                SetRecoveryCount(index, recoveryCount);
            }

            ItemID = itemId;
            Amount += amount;
            return true;
        }

        /// <summary>
        /// [기능]: FIFO 선두부터 소비하고 남은 개별 수명을 이동하며 빈 슬롯은 완전히 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryConsume(int amount)
        {
            if (IsEmpty || amount <= 0 || Amount < amount || Amount > RecoveryCapacity)
            {
                return false;
            }

            int remaining = Amount - amount;
            for (int index = 0; index < remaining; index++)
            {
                SetRecoveryCount(index, GetRecoveryCount(index + amount));
            }

            for (int index = remaining; index < RecoveryCapacity; index++)
            {
                SetRecoveryCount(index, 0);
            }

            Amount = remaining;
            if (remaining == 0)
            {
                this = Empty;
            }

            return true;
        }

        /// <summary>
        /// [기능]: 고정 용량 수명 필드를 갱신합니다. 호출자는 0~8 범위를 보장합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void SetRecoveryCount(int index, int value)
        {
            switch (index)
            {
                case 0: RecoveryCount = value; break;
                case 1: m_recoveryCount1 = value; break;
                case 2: m_recoveryCount2 = value; break;
                case 3: m_recoveryCount3 = value; break;
                case 4: m_recoveryCount4 = value; break;
                case 5: m_recoveryCount5 = value; break;
                case 6: m_recoveryCount6 = value; break;
                case 7: m_recoveryCount7 = value; break;
                case 8: m_recoveryCount8 = value; break;
            }
        }
    }
}

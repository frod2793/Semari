using System.Collections.Generic;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 가방 아이템 저장 규칙을 계산하고 원자적 계획(BagStoragePlan)을 반환하는 static pure C# 도메인 로직 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class BagStorageRules
    {
        /// <summary>
        /// [기능]: 순수 슬롯 상태와 아이템 속성, 현재 무게/부피/재화를 바탕으로 원자적 BagStoragePlan 생성을 시도합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryCreate(
            IReadOnlyList<BagSlotState> slots,
            float currentWeight,
            float maxWeight,
            float currentVolume,
            float maxVolume,
            int currentStageCurrency,
            int itemId,
            int amount,
            float unitWeight,
            float unitVolume,
            int unitPrice,
            out BagStoragePlan plan)
        {
            if (slots == null
                || itemId <= 0
                || amount <= 0
                || unitWeight < 0f
                || unitVolume < 0f
                || unitPrice < 0)
            {
                plan = default;
                return false;
            }

            double finalWeightD = (double)currentWeight + (double)unitWeight * amount;
            if (finalWeightD > maxWeight || finalWeightD > float.MaxValue)
            {
                plan = default;
                return false;
            }

            double finalVolumeD = (double)currentVolume + (double)unitVolume * amount;
            if (finalVolumeD > maxVolume || finalVolumeD > float.MaxValue)
            {
                plan = default;
                return false;
            }

            long finalCurrencyL = (long)currentStageCurrency + (long)unitPrice * amount;
            if (finalCurrencyL > int.MaxValue || finalCurrencyL < 0)
            {
                plan = default;
                return false;
            }

            int targetIndex = -1;
            BagSlotState beforeSlot = default;

            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].ItemId == itemId)
                {
                    targetIndex = i;
                    beforeSlot = slots[i];
                    break;
                }
            }

            if (targetIndex < 0)
            {
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i].IsEmpty)
                    {
                        targetIndex = i;
                        beforeSlot = slots[i];
                        break;
                    }
                }
            }

            if (targetIndex < 0)
            {
                plan = default;
                return false;
            }

            BagSlotState afterSlot = new BagSlotState(itemId, beforeSlot.Amount + amount);

            plan = new BagStoragePlan(
                targetIndex,
                beforeSlot,
                afterSlot,
                currentWeight,
                (float)finalWeightD,
                currentVolume,
                (float)finalVolumeD,
                currentStageCurrency,
                (int)finalCurrencyL);

            return true;
        }
    }
}

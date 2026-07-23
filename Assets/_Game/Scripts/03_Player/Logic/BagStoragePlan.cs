namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 가방 아이템 슬롯의 식별자와 수량을 담는 순수 도메인 불변 구조체입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct BagSlotState
    {
        public int ItemId { get; }
        public int Amount { get; }
        public bool IsEmpty => ItemId <= 0 || Amount <= 0;

        public BagSlotState(int itemId, int amount)
        {
            ItemId = itemId;
            Amount = amount;
        }
    }

    /// <summary>
    /// [기능]: 가방 저장 요청의 도메인 계산 결과 및 순수 원자적 변경 계획 구조체입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct BagStoragePlan
    {
        public int TargetIndex { get; }
        public BagSlotState Before { get; }
        public BagSlotState After { get; }
        public float PreviousWeight { get; }
        public float FinalWeight { get; }
        public float PreviousVolume { get; }
        public float FinalVolume { get; }
        public int PreviousStageCurrency { get; }
        public int FinalStageCurrency { get; }

        public BagStoragePlan(
            int targetIndex,
            BagSlotState before,
            BagSlotState after,
            float previousWeight,
            float finalWeight,
            float previousVolume,
            float finalVolume,
            int previousStageCurrency,
            int finalStageCurrency)
        {
            TargetIndex = targetIndex;
            Before = before;
            After = after;
            PreviousWeight = previousWeight;
            FinalWeight = finalWeight;
            PreviousVolume = previousVolume;
            FinalVolume = finalVolume;
            PreviousStageCurrency = previousStageCurrency;
            FinalStageCurrency = finalStageCurrency;
        }
    }
}

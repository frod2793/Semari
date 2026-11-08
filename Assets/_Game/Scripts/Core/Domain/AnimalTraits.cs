namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 동물별 상대 능력 등급 DTO. 미터·질량 등 엔진 물리 수치는 포함하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct AnimalTraits
    {
        #region 필드 (Fields)
        public readonly Animal Animal;
        public readonly int WeightTier;
        public readonly int PushTier;
        public readonly bool CanEnterNarrowGap;
        public readonly bool CanCarryRider;
        public readonly bool CanRide;
        #endregion

        /// <summary>
        /// [기능]: 동물의 상대 능력 등급을 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public AnimalTraits(
            Animal animal,
            int weightTier,
            int pushTier,
            bool canEnterNarrowGap,
            bool canCarryRider,
            bool canRide)
        {
            Animal = animal;
            WeightTier = weightTier;
            PushTier = pushTier;
            CanEnterNarrowGap = canEnterNarrowGap;
            CanCarryRider = canCarryRider;
            CanRide = canRide;
        }
    }
}

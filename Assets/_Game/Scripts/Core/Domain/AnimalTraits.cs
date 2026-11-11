namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 동물별 상대 능력 등급 DTO와 퍼즐 판정용 질량(MU)·밀기 상한(MU). Rigidbody 질량 등 엔진 물리 수치는 포함하지 않는다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 사양서 v0.1 2·5쪽 — PuzzleMass·PushLimit 추가(판정 전용, 적용 기본값 Q10)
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
        /// <summary>퍼즐 판정용 질량(MU).</summary>
        public readonly float PuzzleMass;
        /// <summary>혼자 밀 수 있는 상자 질량 상한(MU).</summary>
        public readonly float PushLimit;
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
            bool canRide,
            float puzzleMass = 0,
            float pushLimit = 0)
        {
            Animal = animal;
            WeightTier = weightTier;
            PushTier = pushTier;
            CanEnterNarrowGap = canEnterNarrowGap;
            CanCarryRider = canCarryRider;
            CanRide = canRide;
            PuzzleMass = puzzleMass;
            PushLimit = pushLimit;
        }
    }
}

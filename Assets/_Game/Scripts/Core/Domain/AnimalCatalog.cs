namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 동물별 상대 능력 등급(무게·밀기·좁은 통로·탑승)과 퍼즐 판정용 MU 질량·밀기 상한 정적 카탈로그(사양서 v0.1 2·5·7쪽).
    ///         Rigidbody 질량·속도·반경 같은 엔진 물리 튜닝 값은 포함하지 않는다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 사양서 v0.1 7쪽 — 강아지도 햄스터를 태울 수 있다(운반자 = 강아지·고양이). MU 6.0/3.0/0.8, 밀기 상한 8.0/4.0/1.5 추가
    /// </summary>
    public static class AnimalCatalog
    {
        #region 상수 (Constants)
        public const int HamsterTier = 1;
        public const int CatTier = 2;
        public const int DogTier = 3;
        #endregion

        #region 조회 (Query Methods)
        /// <summary>
        /// [기능]: 지정한 동물 열거형에 대응하는 상대 능력 등급 DTO를 반환한다.
        ///         유효하지 않은 동물(None 또는 미정의 값)은 default(AnimalTraits)를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static AnimalTraits Get(Animal animal)
        {
            TryGet(animal, out AnimalTraits traits);
            return traits;
        }

        /// <summary>
        /// [기능]: 지정한 동물이 유효한 플레이 가능 3종(Dog, Cat, Hamster)인지 판정하고 상대 능력 등급을 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryGet(Animal animal, out AnimalTraits traits)
        {
            switch (animal)
            {
                case Animal.Dog:
                    traits = new AnimalTraits(
                        animal: Animal.Dog,
                        weightTier: DogTier,
                        pushTier: DogTier,
                        canEnterNarrowGap: false,
                        canCarryRider: true,
                        canRide: false,
                        puzzleMass: 6.0f,
                        pushLimit: 8.0f);
                    return true;

                case Animal.Cat:
                    traits = new AnimalTraits(
                        animal: Animal.Cat,
                        weightTier: CatTier,
                        pushTier: CatTier,
                        canEnterNarrowGap: false,
                        canCarryRider: true,
                        canRide: false,
                        puzzleMass: 3.0f,
                        pushLimit: 4.0f);
                    return true;

                case Animal.Hamster:
                    traits = new AnimalTraits(
                        animal: Animal.Hamster,
                        weightTier: HamsterTier,
                        pushTier: HamsterTier,
                        canEnterNarrowGap: true,
                        canCarryRider: false,
                        canRide: true,
                        puzzleMass: 0.8f,
                        pushLimit: 1.5f);
                    return true;

                default:
                    traits = default;
                    return false;
            }
        }
        #endregion
    }
}

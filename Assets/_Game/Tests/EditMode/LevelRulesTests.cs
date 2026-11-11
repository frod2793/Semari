using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: LevelRules 인게임 순수 규칙(상자 밀기, 좁은 통로, 탑승, 열쇠 획득, 문 개방, 클리어 조건) 단위 테스트.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LevelRulesTests
    {
        /// <summary>
        /// [기능]: 상자 크기별 밀기 권한(Small: 전원, Medium: 고양이·강아지, Large: 강아지 전용) 및 잘못된 열거형 거절 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanPush_ByBoxSizeAndAnimal_MatchesTierRules_AndRejectsInvalidEnums()
        {
            AnimalTraits hamster = AnimalCatalog.Get(Animal.Hamster);
            AnimalTraits cat = AnimalCatalog.Get(Animal.Cat);
            AnimalTraits dog = AnimalCatalog.Get(Animal.Dog);

            // Small: 전원 가능
            Assert.IsTrue(LevelRules.CanPush(hamster, BoxSize.Small));
            Assert.IsTrue(LevelRules.CanPush(cat, BoxSize.Small));
            Assert.IsTrue(LevelRules.CanPush(dog, BoxSize.Small));

            // Medium: 고양이·강아지만 가능
            Assert.IsFalse(LevelRules.CanPush(hamster, BoxSize.Medium));
            Assert.IsTrue(LevelRules.CanPush(cat, BoxSize.Medium));
            Assert.IsTrue(LevelRules.CanPush(dog, BoxSize.Medium));

            // Large: 강아지만 가능 (G-16)
            Assert.IsFalse(LevelRules.CanPush(hamster, BoxSize.Large));
            Assert.IsFalse(LevelRules.CanPush(cat, BoxSize.Large));
            Assert.IsTrue(LevelRules.CanPush(dog, BoxSize.Large));

            // 미정의 동물 또는 미정의 BoxSize 거절
            Assert.IsFalse(LevelRules.CanPush(default, BoxSize.Small));
            Assert.IsFalse(LevelRules.CanPush(new AnimalTraits((Animal)99, 3, 3, false, false, false), BoxSize.Small));
            Assert.IsFalse(LevelRules.CanPush(dog, (BoxSize)99));
        }

        /// <summary>
        /// [기능]: 좁은 통로 진입 가능 여부가 햄스터만 true이고 나머지 및 미정의 동물은 false인지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanEnterNarrowGap_OnlyHamsterReturnsTrue()
        {
            Assert.IsTrue(LevelRules.CanEnterNarrowGap(AnimalCatalog.Get(Animal.Hamster)));
            Assert.IsFalse(LevelRules.CanEnterNarrowGap(AnimalCatalog.Get(Animal.Cat)));
            Assert.IsFalse(LevelRules.CanEnterNarrowGap(AnimalCatalog.Get(Animal.Dog)));
            Assert.IsFalse(LevelRules.CanEnterNarrowGap(default));
            Assert.IsFalse(LevelRules.CanEnterNarrowGap(new AnimalTraits((Animal)99, 1, 1, true, false, true)));
        }

        /// <summary>
        /// [기능]: 강아지·고양이(운반자) + 햄스터 조합만 탑승 가능하고, 타 동물 조합·중첩 탑승·이미 점유된 상태는 거절되는지 검증(사양서 v0.1 7쪽).
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanBoard_DogOrCatCarriesHamster_AndBlocksStackingOrOccupied()
        {
            AnimalTraits hamster = AnimalCatalog.Get(Animal.Hamster);
            AnimalTraits cat = AnimalCatalog.Get(Animal.Cat);
            AnimalTraits dog = AnimalCatalog.Get(Animal.Dog);

            // 정상: 강아지·고양이(carrier) + 햄스터(rider), 둘 다 미점유
            Assert.IsTrue(LevelRules.CanBoard(cat, hamster, riderHasRider: false, carrierHasRider: false));
            Assert.IsTrue(LevelRules.CanBoard(dog, hamster, riderHasRider: false, carrierHasRider: false));

            // 이미 탑승자 보유 중이거나 중첩 상태이면 차단
            Assert.IsFalse(LevelRules.CanBoard(cat, hamster, riderHasRider: true, carrierHasRider: false));
            Assert.IsFalse(LevelRules.CanBoard(cat, hamster, riderHasRider: false, carrierHasRider: true));
            Assert.IsFalse(LevelRules.CanBoard(dog, hamster, riderHasRider: false, carrierHasRider: true));
            Assert.IsFalse(LevelRules.CanBoard(cat, hamster, riderHasRider: true, carrierHasRider: true));

            // 허용되지 않는 동물 조합 차단
            Assert.IsFalse(LevelRules.CanBoard(cat, dog, riderHasRider: false, carrierHasRider: false));
            Assert.IsFalse(LevelRules.CanBoard(dog, cat, riderHasRider: false, carrierHasRider: false));
            Assert.IsFalse(LevelRules.CanBoard(cat, cat, riderHasRider: false, carrierHasRider: false));
            Assert.IsFalse(LevelRules.CanBoard(hamster, cat, riderHasRider: false, carrierHasRider: false));
            Assert.IsFalse(LevelRules.CanBoard(hamster, hamster, riderHasRider: false, carrierHasRider: false));

            // 위조된 특성(태우면서 타기도 하는 운반자) 또는 미정의 열거형 차단
            AnimalTraits forgedCarrier = new AnimalTraits(Animal.Dog, 3, 3, false, canCarryRider: true, canRide: true);
            Assert.IsFalse(LevelRules.CanBoard(forgedCarrier, hamster, riderHasRider: false, carrierHasRider: false));
            Assert.IsFalse(LevelRules.CanBoard(default, hamster, riderHasRider: false, carrierHasRider: false));
        }

        /// <summary>
        /// [기능]: 점프 착지 자동 탑승이 하강·운반자 접지·발 높이 차 0.30 m·수평 거리 조건을 모두 요구하는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(-1f, true, 0.30f, 0.5f, true)]
        [TestCase(-1f, true, 0.29f, 0.5f, false)]
        [TestCase(1f, true, 0.40f, 0.5f, false)]
        [TestCase(-1f, false, 0.40f, 0.5f, false)]
        [TestCase(-1f, true, 0.40f, 0.71f, false)]
        public void CanAutoMount_RequiresDescendGroundedHeightAndReach(float vy, bool carrierGrounded, float footDiff, float distance, bool expected)
        {
            AnimalTraits hamster = AnimalCatalog.Get(Animal.Hamster);
            AnimalTraits cat = AnimalCatalog.Get(Animal.Cat);
            Assert.AreEqual(expected, LevelRules.CanAutoMount(cat, hamster, false, carrierGrounded, vy, footDiff, distance, 0.7f));
        }

        /// <summary>
        /// [기능]: 이미 탑승자가 있는 운반자와 강아지 위 강아지 같은 조합은 자동 탑승도 거절하는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanAutoMount_RejectsOccupiedCarrierAndInvalidPair()
        {
            AnimalTraits hamster = AnimalCatalog.Get(Animal.Hamster);
            AnimalTraits dog = AnimalCatalog.Get(Animal.Dog);
            Assert.IsTrue(LevelRules.CanAutoMount(dog, hamster, false, true, -1f, 0.5f, 0.5f, 0.7f));
            Assert.IsFalse(LevelRules.CanAutoMount(dog, hamster, true, true, -1f, 0.5f, 0.5f, 0.7f));
            Assert.IsFalse(LevelRules.CanAutoMount(dog, dog, false, true, -1f, 0.5f, 0.5f, 0.7f));
        }

        /// <summary>
        /// [기능]: 햄스터를 태운 고양이는 점프 1.15 m·속도 3.10 m/s로 보정되고 강아지는 원값을 유지하는지 검증(적용 기본값 Q3).
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Loaded_CatIsAdjusted_DogKeepsBase()
        {
            Assert.AreEqual(1.15f, LevelRules.LoadedJumpHeight(Animal.Cat, 1.35f));
            Assert.AreEqual(3.10f, LevelRules.LoadedMaxSpeed(Animal.Cat, 4.40f));
            Assert.AreEqual(0.52f, LevelRules.LoadedJumpHeight(Animal.Dog, 0.52f));
            Assert.AreEqual(3.60f, LevelRules.LoadedMaxSpeed(Animal.Dog, 3.60f));
        }

        /// <summary>
        /// [기능]: 열쇠 놓기는 Playing 단계의 현재 보유자만 가능한지 검증(사양서 v0.1 7쪽).
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanDropKey_OnlyHolderWhilePlaying()
        {
            var playing = new LevelSnapshot(LevelPhase.Playing, false, 3, 0, 0, AbortReason.None);
            Assert.IsTrue(LevelRules.CanDropKey(playing, 3));
            Assert.IsFalse(LevelRules.CanDropKey(playing, 2));
            Assert.IsFalse(LevelRules.CanDropKey(playing, 0));
            var cleared = new LevelSnapshot(LevelPhase.Cleared, false, 3, 0, 0, AbortReason.None);
            Assert.IsFalse(LevelRules.CanDropKey(cleared, 3));
        }

        /// <summary>
        /// [기능]: 유효한 3종 동물 모두 미보유 상태에서 열쇠 1개를 주울 수 있고, 이미 보유 중이거나 무효 동물이면 거절되는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanPickUpKey_AnyValidAnimalWhenNotHolding_ReturnsTrue_OtherwiseFalse()
        {
            AnimalTraits hamster = AnimalCatalog.Get(Animal.Hamster);
            AnimalTraits cat = AnimalCatalog.Get(Animal.Cat);
            AnimalTraits dog = AnimalCatalog.Get(Animal.Dog);

            Assert.IsTrue(LevelRules.CanPickUpKey(hamster, alreadyHolding: false));
            Assert.IsTrue(LevelRules.CanPickUpKey(cat, alreadyHolding: false));
            Assert.IsTrue(LevelRules.CanPickUpKey(dog, alreadyHolding: false));

            Assert.IsFalse(LevelRules.CanPickUpKey(hamster, alreadyHolding: true));
            Assert.IsFalse(LevelRules.CanPickUpKey(cat, alreadyHolding: true));
            Assert.IsFalse(LevelRules.CanPickUpKey(dog, alreadyHolding: true));

            Assert.IsFalse(LevelRules.CanPickUpKey(default, alreadyHolding: false));
            Assert.IsFalse(LevelRules.CanPickUpKey(new AnimalTraits((Animal)99, 1, 1, false, false, false), alreadyHolding: false));
        }

        /// <summary>
        /// [기능]: Playing 단계에서 문이 닫혀 있고 요청자가 열쇠 보유자일 때만 문을 열 수 있는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanOpenDoor_RequiresPlayingPhase_ClosedDoor_AndValidKeyHolder()
        {
            LevelSnapshot closedWithHolder = new LevelSnapshot(
                phase: LevelPhase.Playing,
                isDoorOpen: false,
                keyHolderPlayerId: 30,
                exitMask: 0,
                retryCount: 0,
                abortReason: AbortReason.None);

            // 열쇠 보유자(30)만 개방 가능
            Assert.IsTrue(LevelRules.CanOpenDoor(closedWithHolder, requesterPlayerId: 30));
            Assert.IsFalse(LevelRules.CanOpenDoor(closedWithHolder, requesterPlayerId: 10));
            Assert.IsFalse(LevelRules.CanOpenDoor(closedWithHolder, requesterPlayerId: 0));
            Assert.IsFalse(LevelRules.CanOpenDoor(closedWithHolder, requesterPlayerId: -1));

            // 이미 열린 문이면 거절
            LevelSnapshot alreadyOpen = new LevelSnapshot(
                phase: LevelPhase.Playing,
                isDoorOpen: true,
                keyHolderPlayerId: 30,
                exitMask: 0,
                retryCount: 0,
                abortReason: AbortReason.None);
            Assert.IsFalse(LevelRules.CanOpenDoor(alreadyOpen, requesterPlayerId: 30));

            // 열쇠가 이미 소모(-1)되었거나 바닥(0)에 있으면 거절
            LevelSnapshot consumedKey = new LevelSnapshot(
                phase: LevelPhase.Playing,
                isDoorOpen: false,
                keyHolderPlayerId: -1,
                exitMask: 0,
                retryCount: 0,
                abortReason: AbortReason.None);
            Assert.IsFalse(LevelRules.CanOpenDoor(consumedKey, requesterPlayerId: -1));
            Assert.IsFalse(LevelRules.CanOpenDoor(consumedKey, requesterPlayerId: 30));

            // Aborted 등 비-Playing 단계에서는 거절
            LevelSnapshot aborted = new LevelSnapshot(
                phase: LevelPhase.Aborted,
                isDoorOpen: false,
                keyHolderPlayerId: 30,
                exitMask: 0,
                retryCount: 0,
                abortReason: AbortReason.PlayerLeft);
            Assert.IsFalse(LevelRules.CanOpenDoor(aborted, requesterPlayerId: 30));
        }

        /// <summary>
        /// [기능]: 문 열림 + Playing + 점유 3명 전원 출구 진입(0b111)일 때만 클리어되고, 2인 잔류나 Aborted 상태에서는 클리어가 거부되는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void IsCleared_RequiresDoorOpen_Playing_AndAllThreeOccupiedInExit()
        {
            // 1. 문 닫힘 ∧ 3명 출구 -> false
            LevelSnapshot doorClosedAllExit = new LevelSnapshot(
                phase: LevelPhase.Playing,
                isDoorOpen: false,
                keyHolderPlayerId: 30,
                exitMask: 0b111,
                retryCount: 0,
                abortReason: AbortReason.None);
            Assert.IsFalse(LevelRules.IsCleared(doorClosedAllExit, occupiedSlotMask: 0b111));

            // 2. 문 열림 ∧ 2명 출구 -> false
            LevelSnapshot doorOpenTwoExit = new LevelSnapshot(
                phase: LevelPhase.Playing,
                isDoorOpen: true,
                keyHolderPlayerId: -1,
                exitMask: 0b011,
                retryCount: 0,
                abortReason: AbortReason.None);
            Assert.IsFalse(LevelRules.IsCleared(doorOpenTwoExit, occupiedSlotMask: 0b111));

            // 3. 문 열림 ∧ Playing ∧ 3명 점유 ∧ 3명 전원 출구 -> true
            LevelSnapshot doorOpenAllThreeExit = new LevelSnapshot(
                phase: LevelPhase.Playing,
                isDoorOpen: true,
                keyHolderPlayerId: -1,
                exitMask: 0b111,
                retryCount: 0,
                abortReason: AbortReason.None);
            Assert.IsTrue(LevelRules.IsCleared(doorOpenAllThreeExit, occupiedSlotMask: 0b111));

            // 4. 이탈 후 2명만 점유(0b011)한 상태에서 남은 2명이 모두 출구에 있어도 클리어 불가
            LevelSnapshot twoRemainingExit = new LevelSnapshot(
                phase: LevelPhase.Playing,
                isDoorOpen: true,
                keyHolderPlayerId: -1,
                exitMask: 0b011,
                retryCount: 0,
                abortReason: AbortReason.None);
            Assert.IsFalse(LevelRules.IsCleared(twoRemainingExit, occupiedSlotMask: 0b011));
            Assert.IsFalse(LevelRules.IsCleared(doorOpenAllThreeExit, occupiedSlotMask: 0b011));

            // 5. Aborted 단계이거나 AbortReason이 있으면 3명 출구여도 클리어 불가
            LevelSnapshot abortedAllExit = new LevelSnapshot(
                phase: LevelPhase.Aborted,
                isDoorOpen: true,
                keyHolderPlayerId: -1,
                exitMask: 0b111,
                retryCount: 0,
                abortReason: AbortReason.PlayerLeft);
            Assert.IsFalse(LevelRules.IsCleared(abortedAllExit, occupiedSlotMask: 0b111));

            LevelSnapshot playingWithAbortReason = new LevelSnapshot(
                phase: LevelPhase.Playing,
                isDoorOpen: true,
                keyHolderPlayerId: -1,
                exitMask: 0b111,
                retryCount: 0,
                abortReason: AbortReason.PlayerLeft);
            Assert.IsFalse(LevelRules.IsCleared(playingWithAbortReason, occupiedSlotMask: 0b111));

            // 6. 미정의 Phase 열거형 또는 범위 밖 ExitMask 비트 차단
            LevelSnapshot unknownPhase = new LevelSnapshot(
                phase: (LevelPhase)99,
                isDoorOpen: true,
                keyHolderPlayerId: -1,
                exitMask: 0b111,
                retryCount: 0,
                abortReason: AbortReason.None);
            Assert.IsFalse(LevelRules.IsCleared(unknownPhase, occupiedSlotMask: 0b111));

            LevelSnapshot invalidExitBits = new LevelSnapshot(
                phase: LevelPhase.Playing,
                isDoorOpen: true,
                keyHolderPlayerId: -1,
                exitMask: 0b1111,
                retryCount: 0,
                abortReason: AbortReason.None);
            Assert.IsFalse(LevelRules.IsCleared(invalidExitBits, occupiedSlotMask: 0b111));
        }
    }
}

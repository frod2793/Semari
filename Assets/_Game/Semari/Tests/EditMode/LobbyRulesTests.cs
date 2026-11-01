using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: LobbyRules 순수 판정 로직에 대한 EditMode 단위 테스트 6건.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LobbyRulesTests
    {
        /// <summary>
        /// [기능]: 이미 다른 슬롯이 선택한 동물 중복 선택 시도 거절 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanSelect_DuplicateAnimal_IsRejected()
        {
            // 준비: 슬롯 0이 이미 Dog를 선택함
            LobbySnapshot snapshot = new LobbySnapshot(
                1,
                LobbyStage.Lobby,
                1,
                new LobbySlot(1, Animal.Dog, false),
                new LobbySlot(2, Animal.None, false),
                default
            );

            // 슬롯 1에서 Dog 선택 시도 → 거절
            bool canSelect = LobbyRules.CanSelect(snapshot, 1, Animal.Dog);
            Assert.IsFalse(canSelect);
        }

        /// <summary>
        /// [기능]: 준비 완료 상태에서 동물 변경 시도 거절 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanSelect_WhileReady_IsRejected()
        {
            // 준비: 슬롯 0이 준비 완료 상태
            LobbySnapshot snapshot = new LobbySnapshot(
                1,
                LobbyStage.Lobby,
                1,
                new LobbySlot(1, Animal.Dog, true),
                default,
                default
            );

            // 준비 완료 상태에서 동물 변경 시도 → 거절
            bool canSelect = LobbyRules.CanSelect(snapshot, 0, Animal.Cat);
            Assert.IsFalse(canSelect);
        }

        /// <summary>
        /// [기능]: 동물을 선택하지 않은 채 준비 켜기 시도 거절 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanSetReady_WithoutAnimal_IsRejected()
        {
            // 준비: 슬롯 0에 동물 미선택
            LobbySnapshot snapshot = new LobbySnapshot(
                1,
                LobbyStage.Lobby,
                1,
                new LobbySlot(1, Animal.None, false),
                default,
                default
            );

            // 동물 없이 준비 켜기 시도 → 거절
            bool canReady = LobbyRules.CanSetReady(snapshot, 0, true);
            Assert.IsFalse(canReady);
        }

        /// <summary>
        /// [기능]: 2명만 참가한 상태에서 전원 준비되어도 시작 불가 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanStart_TwoPlayers_ReturnsFalse()
        {
            // 준비: 2명만 참가하고 전원 준비 완료
            LobbySnapshot snapshot = new LobbySnapshot(
                1,
                LobbyStage.Lobby,
                1,
                new LobbySlot(1, Animal.Dog, true),
                new LobbySlot(2, Animal.Cat, true),
                default
            );

            bool canStart = LobbyRules.CanStart(snapshot);
            Assert.IsFalse(canStart);
        }

        /// <summary>
        /// [기능]: 3명 참가했으나 동물 중복 시 시작 불가 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanStart_DuplicateAnimals_ReturnsFalse()
        {
            // 준비: 3명 참가했으나 동물 중복
            LobbySnapshot snapshot = new LobbySnapshot(
                1,
                LobbyStage.Lobby,
                1,
                new LobbySlot(1, Animal.Dog, true),
                new LobbySlot(2, Animal.Dog, true),
                new LobbySlot(3, Animal.Hamster, true)
            );

            bool canStart = LobbyRules.CanStart(snapshot);
            Assert.IsFalse(canStart);
        }

        /// <summary>
        /// [기능]: 3명 참가, 서로 다른 3종 동물, 전원 준비 완료 시 시작 가능 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanStart_ThreePlayersDifferentAnimalsAllReady_ReturnsTrue()
        {
            // 준비: 3명 참가, 서로 다른 3종 동물, 전원 준비 완료
            LobbySnapshot snapshot = new LobbySnapshot(
                1,
                LobbyStage.Lobby,
                1,
                new LobbySlot(1, Animal.Dog, true),
                new LobbySlot(2, Animal.Cat, true),
                new LobbySlot(3, Animal.Hamster, true)
            );

            bool canStart = LobbyRules.CanStart(snapshot);
            Assert.IsTrue(canStart);
        }

        /// <summary>
        /// [기능]: 동물 범위(Dog..Hamster)를 벗어난 미선택/유효하지 않은 값 선택 시도 시 거절 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanSelect_InvalidAnimalRange_IsRejected()
        {
            LobbySnapshot snapshot = new LobbySnapshot(
                1,
                LobbyStage.Lobby,
                1,
                new LobbySlot(1, Animal.None, false),
                default,
                default
            );

            Assert.IsFalse(LobbyRules.CanSelect(snapshot, 0, Animal.None));
            Assert.IsFalse(LobbyRules.CanSelect(snapshot, 0, (Animal)99));
        }

        /// <summary>
        /// [기능]: 유효 범위를 벗어난 동물 값을 가진 슬롯의 준비 켜기 시도 시 거절 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanSetReady_InvalidAnimalRange_IsRejected()
        {
            LobbySnapshot snapshot = new LobbySnapshot(
                1,
                LobbyStage.Lobby,
                1,
                new LobbySlot(1, (Animal)99, false),
                default,
                default
            );

            Assert.IsFalse(LobbyRules.CanSetReady(snapshot, 0, true));
        }

        /// <summary>
        /// [기능]: Starting 스테이지에서는 CanStart가 false를 반환하여 중복 시작 진입을 방지하는지 검증 (공통 판정은 HasReadyPlayers로 분리).
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanStart_WhenStartingStage_ReturnsFalse()
        {
            LobbySnapshot snapshot = new LobbySnapshot(
                2,
                LobbyStage.Starting,
                1,
                new LobbySlot(1, Animal.Dog, true),
                new LobbySlot(2, Animal.Cat, true),
                new LobbySlot(3, Animal.Hamster, true)
            );

            Assert.IsFalse(LobbyRules.CanStart(snapshot));
            Assert.IsTrue(LobbyRules.HasReadyPlayers(snapshot));
        }
    }
}

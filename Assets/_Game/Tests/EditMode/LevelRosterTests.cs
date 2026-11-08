using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: LevelRoster의 InLevel 3슬롯 로드, 플레이어별 동물·슬롯 배정, 중복 스폰 차단 및 비-InLevel 무시 단위 테스트.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LevelRosterTests
    {
        /// <summary>
        /// [기능]: 유효한 InLevel 3슬롯 스냅샷 로드 시 각 플레이어가 1회만 배정되고 두 번째 TryAssign은 false를 반환하는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Load_ValidInLevelSnapshot_AssignsEachPlayerOnce_AndPreventsDuplicateSpawn()
        {
            LevelRoster roster = new LevelRoster();
            LobbySnapshot snapshot = new LobbySnapshot(
                revision: 5,
                stage: LobbyStage.InLevel,
                hostPlayerId: 10,
                slot0: new LobbySlot(10, Animal.Dog, true),
                slot1: new LobbySlot(20, Animal.Cat, true),
                slot2: new LobbySlot(30, Animal.Hamster, true));

            roster.Load(snapshot);

            Assert.AreEqual(0b111, roster.OccupiedSlotMask);

            // 각 플레이어 최초 배정 성공
            Assert.IsTrue(roster.TryAssign(10, out Animal animal0, out int slot0));
            Assert.AreEqual(Animal.Dog, animal0);
            Assert.AreEqual(0, slot0);

            Assert.IsTrue(roster.TryAssign(20, out Animal animal1, out int slot1));
            Assert.AreEqual(Animal.Cat, animal1);
            Assert.AreEqual(1, slot1);

            Assert.IsTrue(roster.TryAssign(30, out Animal animal2, out int slot2));
            Assert.AreEqual(Animal.Hamster, animal2);
            Assert.AreEqual(2, slot2);

            // 동일 플레이어 2회차 호출 시 중복 스폰 차단
            Assert.IsFalse(roster.TryAssign(10, out Animal dupAnimal, out int dupSlot));
            Assert.AreEqual(Animal.None, dupAnimal);
            Assert.AreEqual(-1, dupSlot);
        }

        /// <summary>
        /// [기능]: Stage가 InLevel이 아닌 스냅샷(None, Lobby, Starting, 미정의 값)은 무시되는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Load_NonInLevelStage_IsIgnored()
        {
            LevelRoster roster = new LevelRoster();
            LobbySlot s0 = new LobbySlot(10, Animal.Dog, true);
            LobbySlot s1 = new LobbySlot(20, Animal.Cat, true);
            LobbySlot s2 = new LobbySlot(30, Animal.Hamster, true);

            roster.Load(new LobbySnapshot(1, LobbyStage.None, 10, s0, s1, s2));
            roster.Load(new LobbySnapshot(2, LobbyStage.Lobby, 10, s0, s1, s2));
            roster.Load(new LobbySnapshot(3, LobbyStage.Starting, 10, s0, s1, s2));
            roster.Load(new LobbySnapshot(4, (LobbyStage)99, 10, s0, s1, s2));

            Assert.AreEqual(0, roster.OccupiedSlotMask);
            Assert.IsFalse(roster.TryAssign(10, out _, out _));
        }

        /// <summary>
        /// [기능]: 빈 플레이어 슬롯, 미정의 동물, 중복 플레이어 또는 중복 동물이 포함된 스냅샷과 빈 PlayerId 조회를 거절하는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Load_InvalidSlots_OrTryAssignEmptyPlayer_IsRejected()
        {
            LevelRoster roster = new LevelRoster();

            // 1. 빈 슬롯 포함
            roster.Load(new LobbySnapshot(
                1,
                LobbyStage.InLevel,
                10,
                new LobbySlot(10, Animal.Dog, true),
                new LobbySlot(20, Animal.Cat, true),
                default));
            Assert.AreEqual(0, roster.OccupiedSlotMask);

            // 2. 미정의 동물 열거형 포함
            roster.Load(new LobbySnapshot(
                2,
                LobbyStage.InLevel,
                10,
                new LobbySlot(10, Animal.Dog, true),
                new LobbySlot(20, Animal.Cat, true),
                new LobbySlot(30, (Animal)99, true)));
            Assert.AreEqual(0, roster.OccupiedSlotMask);

            // 3. 중복 플레이어 ID 포함
            roster.Load(new LobbySnapshot(
                3,
                LobbyStage.InLevel,
                10,
                new LobbySlot(10, Animal.Dog, true),
                new LobbySlot(10, Animal.Cat, true),
                new LobbySlot(30, Animal.Hamster, true)));
            Assert.AreEqual(0, roster.OccupiedSlotMask);

            // 4. 중복 동물 포함
            roster.Load(new LobbySnapshot(
                4,
                LobbyStage.InLevel,
                10,
                new LobbySlot(10, Animal.Dog, true),
                new LobbySlot(20, Animal.Dog, true),
                new LobbySlot(30, Animal.Hamster, true)));
            Assert.AreEqual(0, roster.OccupiedSlotMask);

            // 유효 스냅샷 로드 후 빈/미등록 플레이어 조회 거절 확인
            roster.Load(new LobbySnapshot(
                5,
                LobbyStage.InLevel,
                10,
                new LobbySlot(10, Animal.Dog, true),
                new LobbySlot(20, Animal.Cat, true),
                new LobbySlot(30, Animal.Hamster, true)));
            Assert.AreEqual(0b111, roster.OccupiedSlotMask);
            Assert.IsFalse(roster.TryAssign(0, out _, out _));
            Assert.IsFalse(roster.TryAssign(-1, out _, out _));
            Assert.IsFalse(roster.TryAssign(999, out _, out _));
        }
    }
}

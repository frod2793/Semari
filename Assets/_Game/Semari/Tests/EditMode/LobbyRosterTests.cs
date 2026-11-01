using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: 호스트 권위 상태 LobbyRoster에 대한 EditMode 단위 테스트 4건.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LobbyRosterTests
    {
        /// <summary>
        /// [기능]: 플레이어 입장/퇴장에 따른 첫 빈 슬롯 배정 및 이탈 시 초기화 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void SyncPlayers_AssignsFirstEmptySlot_AndClearsOnLeave()
        {
            LobbyRoster roster = new LobbyRoster();
            roster.Reset(hostPlayerId: 10);

            // 초기: 호스트 10이 슬롯 0에 배정
            Assert.AreEqual(10, roster.Snapshot.Slot0.PlayerId);
            Assert.IsFalse(roster.Snapshot.Slot1.IsOccupied);

            // 20이 참가
            int[] activePlayers = new int[] { 10, 20 };
            bool changed = roster.SyncPlayers(activePlayers, 2);
            Assert.IsTrue(changed);
            Assert.AreEqual(20, roster.Snapshot.Slot1.PlayerId);

            // 20이 동물 선택 및 준비 후 이탈
            roster.TryApplySelect(20, Animal.Cat);
            roster.TryApplyReady(20, true);
            Assert.AreEqual(Animal.Cat, roster.Snapshot.Slot1.Animal);
            Assert.IsTrue(roster.Snapshot.Slot1.IsReady);

            // 20 이탈 동기화
            int[] activeAfterLeave = new int[] { 10 };
            changed = roster.SyncPlayers(activeAfterLeave, 1);
            Assert.IsTrue(changed);
            Assert.IsFalse(roster.Snapshot.Slot1.IsOccupied);
            Assert.AreEqual(Animal.None, roster.Snapshot.Slot1.Animal);
            Assert.IsFalse(roster.Snapshot.Slot1.IsReady);
        }

        /// <summary>
        /// [기능]: 동물 선택 거절 시 Revision이 증가하지 않는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryApplySelect_WhenRejected_RevisionDoesNotChange()
        {
            LobbyRoster roster = new LobbyRoster();
            roster.Reset(hostPlayerId: 10);
            int initialRevision = roster.Snapshot.Revision;

            // 없는 플레이어(99)의 선택 시도 → 거절 및 Revision 불변
            bool success = roster.TryApplySelect(99, Animal.Dog);
            Assert.IsFalse(success);
            Assert.AreEqual(initialRevision, roster.Snapshot.Revision);
        }

        /// <summary>
        /// [기능]: 시작 4대 조건 미충족 시 TryBeginStart 실패 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryBeginStart_WhenConditionsNotMet_ReturnsFalse()
        {
            LobbyRoster roster = new LobbyRoster();
            roster.Reset(hostPlayerId: 10);

            // 1명만 있으므로 시작 불가
            bool success = roster.TryBeginStart();
            Assert.IsFalse(success);
            Assert.AreEqual(LobbyStage.Lobby, roster.Snapshot.Stage);
        }

        /// <summary>
        /// [기능]: 시작 중단 시 Starting에서 다시 Lobby 단계로 복구되는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void AbortStart_RestoresLobbyStage()
        {
            LobbyRoster roster = new LobbyRoster();
            roster.Reset(hostPlayerId: 10);
            roster.SyncPlayers(new int[] { 10, 20, 30 }, 3);

            roster.TryApplySelect(10, Animal.Dog);
            roster.TryApplySelect(20, Animal.Cat);
            roster.TryApplySelect(30, Animal.Hamster);
            roster.TryApplyReady(10, true);
            roster.TryApplyReady(20, true);
            roster.TryApplyReady(30, true);

            bool started = roster.TryBeginStart();
            Assert.IsTrue(started);
            Assert.AreEqual(LobbyStage.Starting, roster.Snapshot.Stage);

            roster.AbortStart();
            Assert.AreEqual(LobbyStage.Lobby, roster.Snapshot.Stage);
        }

        /// <summary>
        /// [기능]: 이미 Starting 단계인 상태에서 TryBeginStart를 다시 호출하면 false를 반환하고 Revision이 증가하지 않는지 검증 (R2-1 회귀 방지).
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryBeginStart_WhenAlreadyStarting_ReturnsFalseAndRevisionUnchanged()
        {
            LobbyRoster roster = new LobbyRoster();
            roster.Reset(hostPlayerId: 10);
            roster.SyncPlayers(new int[] { 10, 20, 30 }, 3);

            roster.TryApplySelect(10, Animal.Dog);
            roster.TryApplySelect(20, Animal.Cat);
            roster.TryApplySelect(30, Animal.Hamster);
            roster.TryApplyReady(10, true);
            roster.TryApplyReady(20, true);
            roster.TryApplyReady(30, true);

            bool firstStart = roster.TryBeginStart();
            Assert.IsTrue(firstStart);
            Assert.AreEqual(LobbyStage.Starting, roster.Snapshot.Stage);
            int revisionAfterFirstStart = roster.Snapshot.Revision;

            // 이미 Starting 상태에서 중복 호출
            bool secondStart = roster.TryBeginStart();
            Assert.IsFalse(secondStart);
            Assert.AreEqual(LobbyStage.Starting, roster.Snapshot.Stage);
            Assert.AreEqual(revisionAfterFirstStart, roster.Snapshot.Revision);
        }
        [Test]
        public void ReturnToLobby_OnlyInLevelClearsReadyPreservesSlotsAndIncrementsOnce()
        {
            var roster = new LobbyRoster();
            roster.Reset(1);
            Assert.IsFalse(roster.ReturnToLobby());
            roster.SyncPlayers(new[] { 1, 2, 3 }, 3);
            roster.TryApplySelect(1, Animal.Dog);
            roster.TryApplySelect(2, Animal.Cat);
            roster.TryApplySelect(3, Animal.Hamster);
            roster.TryApplyReady(1, true);
            roster.TryApplyReady(2, true);
            roster.TryApplyReady(3, true);
            Assert.IsTrue(roster.TryBeginStart());
            Assert.IsFalse(roster.ReturnToLobby());
            roster.CompleteStart();
            var before = roster.Snapshot;
            Assert.IsTrue(roster.ReturnToLobby());
            var after = roster.Snapshot;
            Assert.AreEqual(LobbyStage.Lobby, after.Stage);
            Assert.AreEqual(before.Revision + 1, after.Revision);
            Assert.AreEqual(before.Slot0.PlayerId, after.Slot0.PlayerId);
            Assert.AreEqual(before.Slot1.Animal, after.Slot1.Animal);
            Assert.AreEqual(before.Slot2.Animal, after.Slot2.Animal);
            Assert.IsFalse(after.Slot0.IsReady || after.Slot1.IsReady || after.Slot2.IsReady);
            Assert.IsFalse(roster.ReturnToLobby());
            Assert.AreEqual(after.Revision, roster.Snapshot.Revision);
        }
    }
}

using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    public class LobbyUiRulesTests
    {
        [Test]
        public void Nickname_NormalizesAndRejectsMarkupAndControls()
        {
            Assert.IsTrue(LobbyUiRules.TryNormalizeNickname("  가  ", out var name));
            Assert.AreEqual("가", name);
            Assert.IsFalse(LobbyUiRules.TryNormalizeNickname("<b>name</b>", out _));
            Assert.IsFalse(LobbyUiRules.TryNormalizeNickname("a\nb", out _));
            Assert.IsFalse(LobbyUiRules.TryNormalizeNickname(new string('a', 17), out _));
        }

        [Test]
        public void Swap_RejectsInvalidTimeAndLegacyOptIn()
        {
            var roster = new LobbyRoster();
            roster.Reset(10);
            roster.SyncPlayers(new[] { 10, 20, 30 }, 3);
            Assert.IsFalse(roster.TryRequestSwap(10, 20, roster.Snapshot.Revision, 0));
            roster.EnsureUiDefaults(7);
            Assert.IsTrue(roster.TryRequestSwap(10, 20, roster.Snapshot.Revision, 0));
            Assert.IsFalse(roster.ExpireSwap(double.PositiveInfinity));
            Assert.IsFalse(roster.ExpireSwap(-1));
            Assert.IsTrue(roster.ExpireSwap(15));
        }

        [Test]
        public void SwapAndVotes_RequireHostConfirmedState()
        {
            var roster = new LobbyRoster();
            roster.Reset(10);
            roster.SyncPlayers(new[] { 10, 20, 30 }, 3);
            roster.EnsureUiDefaults(7);
            Assert.IsTrue(roster.TryApplyReady(10, true));
            Assert.IsTrue(roster.TryApplyReady(20, true));
            Assert.IsTrue(roster.TryApplyReady(30, true));
            Assert.IsTrue(roster.TryRequestSwap(10, 20, roster.Snapshot.Revision, 0));
            Assert.IsFalse(roster.TryEnterStageSelection());
            Assert.IsFalse(roster.TryApplyReady(10, false));
            Assert.IsTrue(roster.TryReplySwap(20, roster.Snapshot.PendingSwap.Id, true, 1));
            Assert.AreEqual(Animal.Cat, roster.Snapshot.Slot0.Animal);
            Assert.AreEqual(Animal.Dog, roster.Snapshot.Slot1.Animal);
            Assert.IsFalse(roster.Snapshot.Slot0.IsReady);
            Assert.IsTrue(roster.TryApplyReady(10, true));
            Assert.IsTrue(roster.TryApplyReady(20, true));
            Assert.IsTrue(roster.TryEnterStageSelection());
            Assert.IsTrue(roster.TryApplyStageVote(10, 1));
            Assert.IsTrue(roster.TryApplyStageVote(20, 1));
            Assert.IsFalse(roster.TryBeginSelectedStage());
            Assert.IsTrue(roster.TryApplyStageVote(30, 1));
            Assert.IsTrue(roster.TryBeginSelectedStage());
            Assert.AreEqual(LobbyStage.Starting, roster.Snapshot.Stage);
            Assert.AreEqual(1, roster.Snapshot.SelectedStageId);
            roster.CompleteStart();
            Assert.IsTrue(roster.ReturnToLobby());
            Assert.AreEqual(0, roster.Snapshot.SelectedStageId);
            Assert.AreEqual(0, roster.Snapshot.Slot0.SelectedStageId);
            Assert.AreEqual(0, roster.Snapshot.PendingSwap.Id);
            Assert.IsFalse(roster.ReturnToLobby());
        }
    }
}

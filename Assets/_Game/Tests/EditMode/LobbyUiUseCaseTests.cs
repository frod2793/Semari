using NUnit.Framework;
using Semari.Core.Domain;
using Semari.Core.Ports;
using Semari.Core.UseCases;

namespace Semari.Tests.EditMode
{
    public sealed class LobbyUiUseCaseTests
    {
        private sealed class UiPort : ILobbyUiPort
        {
            public int Calls;
            public void RequestNickname(string nickname) { Calls++; }
            public void RequestSwap(int targetPlayerId, int expectedRevision) { Calls++; }
            public void ReplySwap(uint requestId, bool accept) { Calls++; }
            public void RequestStageVote(ushort stageId) { Calls++; }
        }

        [Test]
        public void Offline_DoesNotSendUiCommands()
        {
            var coordinator = new SessionCoordinator();
            var lobby = new FakeLobbyPort();
            var ui = new UiPort();
            var useCase = new LobbyUiUseCase(coordinator, lobby, ui);
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.RequestNickname("이름"));
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.RequestSwap(20, 1));
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.ReplySwap(1, true));
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.RequestStageVote(1));
            Assert.AreEqual(0, ui.Calls);
        }
    }
}

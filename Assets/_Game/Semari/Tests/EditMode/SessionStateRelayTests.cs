using NUnit.Framework;
using Semari.Core.Domain;
using Semari.Core.UseCases;

namespace Semari.Tests.EditMode
{
    public sealed class SessionStateRelayTests
    {
        [Test]
        public void LobbySnapshot_AfterLevel_ReturnsToRoomAndDisposeUnsubscribes()
        {
            var coordinator = new SessionCoordinator();
            coordinator.CompleteConnect(true);
            var session = new FakeSessionPort();
            var lobby = new FakeLobbyPort();
            var relay = new SessionStateRelay(coordinator, session, lobby);
            lobby.PublishSnapshot(new LobbySnapshot(1, LobbyStage.InLevel, 1, default, default, default));
            Assert.AreEqual(SessionPhase.InLevel, coordinator.Phase);
            lobby.PublishSnapshot(new LobbySnapshot(2, LobbyStage.Lobby, 1, default, default, default));
            Assert.AreEqual(SessionPhase.InRoom, coordinator.Phase);
            relay.Dispose();
            lobby.PublishSnapshot(new LobbySnapshot(3, LobbyStage.InLevel, 1, default, default, default));
            Assert.AreEqual(SessionPhase.InRoom, coordinator.Phase);
            session.RaiseSessionEnded();
            Assert.AreEqual(SessionPhase.InRoom, coordinator.Phase);
        }
    }
}

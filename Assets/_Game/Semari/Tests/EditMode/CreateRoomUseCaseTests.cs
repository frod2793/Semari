using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Semari.Core.Ports;
using Semari.Core.UseCases;

namespace Semari.Tests.EditMode
{
    public sealed class CreateRoomUseCaseTests
    {
        [Test]
        public async Task CollisionIsPreservedForRetry()
        {
            var coordinator = new SessionCoordinator();
            var port = new FakeSessionPort { NextResult = SessionResult.RoomCodeCollision };
            var useCase = new CreateRoomUseCase(coordinator, port);
            Assert.AreEqual(SessionOperationResult.RoomCodeCollision, await useCase.ExecuteAsync("ABC123", CancellationToken.None));
            Assert.AreEqual(1, port.HostStartCount);
        }
    }
}

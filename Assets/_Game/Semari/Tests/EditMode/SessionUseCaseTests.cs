using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Semari.Core.Domain;
using Semari.Core.Ports;
using Semari.Core.UseCases;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: 세션 UseCase 3개가 게이트·Port·상태 반영을 올바른 순서로 수행하는지 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SessionUseCaseTests
    {
        /// <summary>
        /// [기능]: 성공 경로 — 호스트 Port가 1회 호출되고 InRoom이 된다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CreateRoom_Success_CallsHostPortOnce_EntersInRoom()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            FakeSessionPort port = new FakeSessionPort();
            CreateRoomUseCase useCase = new CreateRoomUseCase(coordinator, port);

            SessionOperationResult result = useCase.ExecuteAsync("ABC123", CancellationToken.None).GetAwaiter().GetResult();

            Assert.AreEqual(SessionOperationResult.Success, result);
            Assert.AreEqual(1, port.HostStartCount);
            Assert.AreEqual(SessionPhase.InRoom, coordinator.Phase);
        }

        /// <summary>
        /// [기능]: 접속 진행 중 두 번째 요청은 Port를 호출하지 않고 Rejected를 돌려준다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void JoinRoom_WhileConnecting_IsRejectedWithoutPortCall()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            FakeSessionPort port = new FakeSessionPort { PendingStart = new UniTaskCompletionSource<SessionResult>() };
            JoinRoomUseCase useCase = new JoinRoomUseCase(coordinator, port);

            UniTask<SessionOperationResult> first = useCase.ExecuteAsync("ABC123", CancellationToken.None);
            SessionOperationResult second = useCase.ExecuteAsync("ABC123", CancellationToken.None).GetAwaiter().GetResult();

            Assert.AreEqual(SessionOperationResult.Rejected, second);
            Assert.AreEqual(1, port.ClientStartCount);

            port.PendingStart.TrySetResult(SessionResult.Success);
            Assert.AreEqual(SessionOperationResult.Success, first.GetAwaiter().GetResult());
            Assert.AreEqual(SessionPhase.InRoom, coordinator.Phase);
        }

        /// <summary>
        /// [기능]: Port가 Failed·Cancelled를 돌려주면 Offline으로 복귀하고 결과를 그대로 매핑한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CreateRoom_FailedOrCancelled_ReturnsOffline()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            FakeSessionPort port = new FakeSessionPort { NextResult = SessionResult.Cancelled };
            CreateRoomUseCase useCase = new CreateRoomUseCase(coordinator, port);

            SessionOperationResult result = useCase.ExecuteAsync("ABC123", CancellationToken.None).GetAwaiter().GetResult();

            Assert.AreEqual(SessionOperationResult.Cancelled, result);
            Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
            Assert.IsFalse(coordinator.IsTransitioning);

            port.NextResult = SessionResult.Failed;
            result = useCase.ExecuteAsync("ABC123", CancellationToken.None).GetAwaiter().GetResult();

            Assert.AreEqual(SessionOperationResult.Failed, result);
            Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
            Assert.IsFalse(coordinator.IsTransitioning);
        }

        /// <summary>
        /// [기능]: InRoom에서 나가기는 Shutdown을 1회 호출하고 Offline이 되며, Offline에서는 Rejected다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void LeaveSession_InRoom_ShutsDown_OfflineIsRejected()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            FakeSessionPort port = new FakeSessionPort();
            LeaveSessionUseCase useCase = new LeaveSessionUseCase(coordinator, port);

            Assert.AreEqual(SessionOperationResult.Rejected, useCase.ExecuteAsync().GetAwaiter().GetResult());

            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true);
            SessionOperationResult result = useCase.ExecuteAsync().GetAwaiter().GetResult();

            Assert.AreEqual(SessionOperationResult.Success, result);
            Assert.AreEqual(1, port.ShutdownCount);
            Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
        }

        /// <summary>
        /// [기능]: 빈·공백·최대 6자 초과 방 코드는 Port를 호출하지 않고 상태 변경 없이 Rejected다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CreateAndJoin_InvalidRoomCode_IsRejectedWithoutPortCall()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            FakeSessionPort port = new FakeSessionPort();
            CreateRoomUseCase createRoom = new CreateRoomUseCase(coordinator, port);
            JoinRoomUseCase joinRoom = new JoinRoomUseCase(coordinator, port);

            Assert.AreEqual(SessionOperationResult.Rejected, createRoom.ExecuteAsync(string.Empty, CancellationToken.None).GetAwaiter().GetResult());
            Assert.AreEqual(SessionOperationResult.Rejected, createRoom.ExecuteAsync("   ", CancellationToken.None).GetAwaiter().GetResult());
            Assert.AreEqual(SessionOperationResult.Rejected, joinRoom.ExecuteAsync(null, CancellationToken.None).GetAwaiter().GetResult());
            Assert.AreEqual(SessionOperationResult.Rejected, joinRoom.ExecuteAsync("ABCDEFG", CancellationToken.None).GetAwaiter().GetResult());

            Assert.AreEqual(0, port.HostStartCount);
            Assert.AreEqual(0, port.ClientStartCount);
            Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
            Assert.IsFalse(coordinator.IsTransitioning);
        }

        /// <summary>
        /// [기능]: Port가 예외를 던져도 게이트가 닫혀 Offline·비전환으로 돌아가고 예외는 호출자에게 전달된다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CreateRoom_PortThrows_ClosesGateAndRethrows()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            FakeSessionPort port = new FakeSessionPort { StartException = new InvalidOperationException("test") };
            CreateRoomUseCase useCase = new CreateRoomUseCase(coordinator, port);

            Assert.Throws<InvalidOperationException>(() => useCase.ExecuteAsync("ABC123", CancellationToken.None).GetAwaiter().GetResult());

            Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
            Assert.IsFalse(coordinator.IsTransitioning);
        }
    }
}

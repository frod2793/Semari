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
    /// [기능]: LevelSessionUseCase의 SessionCoordinator.Phase==InLevel 게이트, 다시하기·방 복귀 요청 위임 및 LeaveSessionUseCase·CancellationToken 수명 연동 단위 테스트.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LevelSessionUseCaseTests
    {
        /// <summary>
        /// [기능]: ShutdownAsync 지연을 시뮬레이션하기 위한 내부 ISessionPort 더블.
        /// [작성자]: 윤승종
        /// </summary>
        private sealed class PendingShutdownSessionPort : ISessionPort
        {
            public readonly UniTaskCompletionSource PendingShutdown = new UniTaskCompletionSource();
            public int ShutdownCallCount { get; private set; }

            public event Action<RoomState> RoomChanged;
            public event Action SessionEnded;

            public UniTask<SessionResult> StartHostAsync(string roomCode, CancellationToken cancellationToken)
            {
                return UniTask.FromResult(SessionResult.Success);
            }

            public UniTask<SessionResult> StartClientAsync(string roomCode, CancellationToken cancellationToken)
            {
                return UniTask.FromResult(SessionResult.Success);
            }

            public UniTask ShutdownAsync()
            {
                ShutdownCallCount++;
                return PendingShutdown.Task;
            }

            public void RaiseRoomChanged(RoomState state)
            {
                RoomChanged?.Invoke(state);
            }

            public void RaiseSessionEnded()
            {
                SessionEnded?.Invoke();
            }
        }

        /// <summary>
        /// [기능]: 생성자에 null 의존성을 전달하면 ArgumentNullException을 던지는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Constructor_NullArguments_ThrowsArgumentNullException()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            FakeLevelStatePort levelStatePort = new FakeLevelStatePort();
            FakeSessionPort sessionPort = new FakeSessionPort();
            LeaveSessionUseCase leaveUseCase = new LeaveSessionUseCase(coordinator, sessionPort);

            Assert.Throws<ArgumentNullException>(() => new LevelSessionUseCase(null, levelStatePort, leaveUseCase));
            Assert.Throws<ArgumentNullException>(() => new LevelSessionUseCase(coordinator, null, leaveUseCase));
            Assert.Throws<ArgumentNullException>(() => new LevelSessionUseCase(coordinator, levelStatePort, null));
        }

        /// <summary>
        /// [기능]: InLevel 유휴 상태에서 Restart와 ReturnToRoom 호출 시 ILevelStatePort로 각각 요청이 전달되는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void RestartAndReturnToRoom_WhenInLevelIdle_ForwardsToLevelStatePort()
        {
            SessionCoordinator coordinator = CreateInLevelCoordinator();
            FakeLevelStatePort levelStatePort = new FakeLevelStatePort();
            FakeSessionPort sessionPort = new FakeSessionPort();
            LeaveSessionUseCase leaveUseCase = new LeaveSessionUseCase(coordinator, sessionPort);
            LevelSessionUseCase useCase = new LevelSessionUseCase(coordinator, levelStatePort, leaveUseCase);

            Assert.IsTrue(useCase.IsInLevelIdle);
            Assert.AreEqual(SessionOperationResult.Success, useCase.Restart());
            Assert.AreEqual(1, levelStatePort.RestartCallCount);

            Assert.AreEqual(SessionOperationResult.Success, useCase.ReturnToRoom());
            Assert.AreEqual(1, levelStatePort.ReturnToRoomCallCount);
        }

        /// <summary>
        /// [기능]: Phase가 InLevel이 아니거나(Offline, Connecting, InRoom) 전환 중일 때 Restart·ReturnToRoom·Leave가 모두 Rejected되고 Port를 호출하지 않는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Commands_WhenNotInLevelOrTransitioning_AreRejectedWithoutPortCalls()
        {
            SessionCoordinator coordinator = new SessionCoordinator(); // Offline
            FakeLevelStatePort levelStatePort = new FakeLevelStatePort();
            FakeSessionPort sessionPort = new FakeSessionPort();
            LeaveSessionUseCase leaveUseCase = new LeaveSessionUseCase(coordinator, sessionPort);
            LevelSessionUseCase useCase = new LevelSessionUseCase(coordinator, levelStatePort, leaveUseCase);

            // 1. Offline
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.Restart());
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.ReturnToRoom());
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.LeaveAsync().GetAwaiter().GetResult());

            // 2. Connecting (전환 중)
            coordinator.TryBeginConnect();
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.Restart());
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.ReturnToRoom());
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.LeaveAsync().GetAwaiter().GetResult());

            // 3. InRoom (아직 InLevel 아님)
            coordinator.CompleteConnect(true);
            Assert.AreEqual(SessionPhase.InRoom, coordinator.Phase);
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.Restart());
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.ReturnToRoom());
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.LeaveAsync().GetAwaiter().GetResult());

            // 4. InLevel이지만 Leave 전환 진행 중(IsTransitioning == true)
            coordinator.EnterLevel();
            Assert.AreEqual(SessionPhase.InLevel, coordinator.Phase);
            coordinator.TryBeginLeave();
            Assert.IsTrue(coordinator.IsTransitioning);
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.Restart());
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.ReturnToRoom());
            Assert.AreEqual(SessionOperationResult.Rejected, useCase.LeaveAsync().GetAwaiter().GetResult());

            Assert.AreEqual(0, levelStatePort.RestartCallCount);
            Assert.AreEqual(0, levelStatePort.ReturnToRoomCallCount);
            Assert.AreEqual(0, sessionPort.ShutdownCount);
        }

        /// <summary>
        /// [기능]: InLevel 유휴 상태에서 Leave 호출 시 LeaveSessionUseCase에 위임하여 세션을 종료하고 Offline으로 전이하는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Leave_WhenInLevelIdle_DelegatesToLeaveSessionUseCase_AndEntersOffline()
        {
            SessionCoordinator coordinator = CreateInLevelCoordinator();
            FakeLevelStatePort levelStatePort = new FakeLevelStatePort();
            FakeSessionPort sessionPort = new FakeSessionPort();
            LeaveSessionUseCase leaveUseCase = new LeaveSessionUseCase(coordinator, sessionPort);
            LevelSessionUseCase useCase = new LevelSessionUseCase(coordinator, levelStatePort, leaveUseCase);

            SessionOperationResult result = useCase.Leave().GetAwaiter().GetResult();

            Assert.AreEqual(SessionOperationResult.Success, result);
            Assert.AreEqual(1, sessionPort.ShutdownCount);
            Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
            Assert.IsFalse(coordinator.IsTransitioning);
        }

        /// <summary>
        /// [기능]: LeaveAsync 호출 시 사전 취소된 CancellationToken은 Port를 호출하지 않고 Cancelled를 반환하며,
        ///         진행 중 취소된 경우 호출자 대기는 Cancelled로 끝나고 기저 종료 작업은 완료 시 Offline으로 닫히는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void LeaveAsync_RespectsCancellationToken_WhileAllowingUnderlyingLeaveToComplete()
        {
            SessionCoordinator coordinator = CreateInLevelCoordinator();
            FakeLevelStatePort levelStatePort = new FakeLevelStatePort();
            PendingShutdownSessionPort pendingPort = new PendingShutdownSessionPort();
            LeaveSessionUseCase leaveUseCase = new LeaveSessionUseCase(coordinator, pendingPort);
            LevelSessionUseCase useCase = new LevelSessionUseCase(coordinator, levelStatePort, leaveUseCase);

            // 1. 사전 취소된 토큰 -> Port 호출 없이 Cancelled
            using (CancellationTokenSource preCancelledCts = new CancellationTokenSource())
            {
                preCancelledCts.Cancel();
                SessionOperationResult preCancelledResult = useCase.LeaveAsync(preCancelledCts.Token).GetAwaiter().GetResult();
                Assert.AreEqual(SessionOperationResult.Cancelled, preCancelledResult);
                Assert.AreEqual(0, pendingPort.ShutdownCallCount);
                Assert.AreEqual(SessionPhase.InLevel, coordinator.Phase);
            }

            // 2. Shutdown 대기 중 토큰 취소 -> 호출자는 즉시 Cancelled, 기저 Shutdown 완료 후 Offline 전이
            using (CancellationTokenSource inFlightCts = new CancellationTokenSource())
            {
                UniTask<SessionOperationResult> leaveTask = useCase.LeaveAsync(inFlightCts.Token);
                Assert.AreEqual(1, pendingPort.ShutdownCallCount);
                Assert.IsTrue(coordinator.IsTransitioning);

                inFlightCts.Cancel();
                SessionOperationResult cancelledResult = leaveTask.GetAwaiter().GetResult();
                Assert.AreEqual(SessionOperationResult.Cancelled, cancelledResult);

                // 기저 Shutdown이 완료되면 Coordinator 게이트가 정상적으로 닫히고 Offline이 됨
                pendingPort.PendingShutdown.TrySetResult();
                Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
                Assert.IsFalse(coordinator.IsTransitioning);
            }
        }

        /// <summary>
        /// [기능]: 테스트용 InLevel 상태의 SessionCoordinator를 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static SessionCoordinator CreateInLevelCoordinator()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true);
            coordinator.EnterLevel();
            return coordinator;
        }
    }
}

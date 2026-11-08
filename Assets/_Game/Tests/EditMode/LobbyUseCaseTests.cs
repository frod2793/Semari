using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Semari.Core.Domain;
using Semari.Core.Ports;
using Semari.Core.UseCases;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: LobbyUseCase 및 SessionStateRelay에 대한 EditMode 단위 테스트 6건.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LobbyUseCaseTests
    {
        /// <summary>
        /// [기능]: Offline 상태에서 동물 선택 시도 시 거절되고 Port 호출이 없는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void SelectAnimal_WhenOffline_IsRejectedWithoutPortCall()
        {
            SessionCoordinator coordinator = new SessionCoordinator(); // Offline
            FakeLobbyPort port = new FakeLobbyPort();
            LobbyUseCase useCase = new LobbyUseCase(coordinator, port);

            SessionOperationResult result = useCase.SelectAnimal(Animal.Dog);

            Assert.AreEqual(SessionOperationResult.Rejected, result);
            Assert.AreEqual(Animal.None, port.LastRequestedAnimal);
        }

        /// <summary>
        /// [기능]: 비호스트 플레이어가 시작 시도 시 거절 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void StartLevelAsync_WhenNonHost_IsRejected()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true); // InRoom
            FakeLobbyPort port = new FakeLobbyPort
            {
                LocalPlayerId = 2 // Host는 1
            };
            port.PublishSnapshot(new LobbySnapshot(
                1,
                LobbyStage.Lobby,
                hostPlayerId: 1,
                new LobbySlot(1, Animal.Dog, true),
                new LobbySlot(2, Animal.Cat, true),
                new LobbySlot(3, Animal.Hamster, true)
            ));
            LobbyUseCase useCase = new LobbyUseCase(coordinator, port);

            UniTask<SessionOperationResult> task = useCase.StartLevelAsync();
            SessionOperationResult result = task.GetAwaiter().GetResult();

            Assert.AreEqual(SessionOperationResult.Rejected, result);
            Assert.AreEqual(0, port.StartLevelCallCount);
        }

        /// <summary>
        /// [기능]: 호스트가 시작 성공 시 InLevel 상태로 전이 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void StartLevelAsync_WhenSuccess_EntersInLevel()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true); // InRoom
            FakeLobbyPort port = new FakeLobbyPort
            {
                LocalPlayerId = 1,
                StartLevelResult = SessionResult.Success
            };
            port.PublishSnapshot(new LobbySnapshot(
                1,
                LobbyStage.Lobby,
                hostPlayerId: 1,
                new LobbySlot(1, Animal.Dog, true),
                new LobbySlot(2, Animal.Cat, true),
                new LobbySlot(3, Animal.Hamster, true)
            ));
            LobbyUseCase useCase = new LobbyUseCase(coordinator, port);

            UniTask<SessionOperationResult> task = useCase.StartLevelAsync();
            SessionOperationResult result = task.GetAwaiter().GetResult();

            Assert.AreEqual(SessionOperationResult.Success, result);
            Assert.AreEqual(SessionPhase.InLevel, coordinator.Phase);
            Assert.IsFalse(coordinator.IsTransitioning);
        }

        /// <summary>
        /// [기능]: 시작 실패 시 InRoom 유지 및 게이트 복귀 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void StartLevelAsync_WhenFailed_RemainsInRoomAndGateOpens()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true); // InRoom
            FakeLobbyPort port = new FakeLobbyPort
            {
                LocalPlayerId = 1,
                StartLevelResult = SessionResult.Failed
            };
            port.PublishSnapshot(new LobbySnapshot(
                1,
                LobbyStage.Lobby,
                hostPlayerId: 1,
                new LobbySlot(1, Animal.Dog, true),
                new LobbySlot(2, Animal.Cat, true),
                new LobbySlot(3, Animal.Hamster, true)
            ));
            LobbyUseCase useCase = new LobbyUseCase(coordinator, port);

            UniTask<SessionOperationResult> task = useCase.StartLevelAsync();
            SessionOperationResult result = task.GetAwaiter().GetResult();

            Assert.AreEqual(SessionOperationResult.Failed, result);
            Assert.AreEqual(SessionPhase.InRoom, coordinator.Phase);
            Assert.IsFalse(coordinator.IsTransitioning);
        }

        /// <summary>
        /// [기능]: SessionStateRelay가 SessionEnded 수신 시 Coordinator를 즉시 Offline으로 강제하는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void SessionStateRelay_OnSessionEnded_ForcesCoordinatorOffline()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true); // InRoom
            FakeSessionPort sessionPort = new FakeSessionPort();
            FakeLobbyPort lobbyPort = new FakeLobbyPort();

            using (SessionStateRelay relay = new SessionStateRelay(coordinator, sessionPort, lobbyPort))
            {
                sessionPort.RaiseSessionEnded();
                Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
            }
        }

        /// <summary>
        /// [기능]: SessionStateRelay가 InLevel 스냅샷 수신 시 Coordinator를 InLevel로 전이시키는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void SessionStateRelay_OnInLevelSnapshot_EntersInLevel()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true); // InRoom
            FakeSessionPort sessionPort = new FakeSessionPort();
            FakeLobbyPort lobbyPort = new FakeLobbyPort();

            using (SessionStateRelay relay = new SessionStateRelay(coordinator, sessionPort, lobbyPort))
            {
                lobbyPort.PublishSnapshot(new LobbySnapshot(2, LobbyStage.InLevel, 1, default, default, default));
                Assert.AreEqual(SessionPhase.InLevel, coordinator.Phase);
            }
        }

        /// <summary>
        /// [기능]: 시작 비동기 처리 중 세션이 끊겨 Offline이 된 경우 CompleteStartLevel이 Offline 상태를 덮어쓰지 않고 실패를 반환하는지 검증 (R1-1).
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void StartLevelAsync_WhenSessionEndedDuringStart_DoesNotReviveInRoomOrInLevel()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true); // InRoom

            FakeLobbyPort port = new FakeLobbyPort
            {
                LocalPlayerId = 1,
                PendingStartLevel = new UniTaskCompletionSource<SessionResult>()
            };
            port.PublishSnapshot(new LobbySnapshot(
                1,
                LobbyStage.Lobby,
                hostPlayerId: 1,
                new LobbySlot(1, Animal.Dog, true),
                new LobbySlot(2, Animal.Cat, true),
                new LobbySlot(3, Animal.Hamster, true)
            ));
            LobbyUseCase useCase = new LobbyUseCase(coordinator, port);

            UniTask<SessionOperationResult> task = useCase.StartLevelAsync();
            Assert.IsTrue(coordinator.IsTransitioning);

            // 비동기 대기 중 세션 종료 발생 -> Offline 강제 전이
            coordinator.ForceOffline();
            Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
            Assert.IsFalse(coordinator.IsTransitioning);

            // 늦게 완료 결과 도달
            port.PendingStartLevel.TrySetResult(SessionResult.Success);
            SessionOperationResult result = task.GetAwaiter().GetResult();

            Assert.AreEqual(SessionOperationResult.Failed, result);
            Assert.AreEqual(SessionPhase.Offline, coordinator.Phase);
            Assert.IsFalse(coordinator.IsTransitioning);
        }

        /// <summary>
        /// [기능]: 이전 시작 대기 중 세션이 종료된 뒤 새 방에 접속하여 새 작업(예: Leave) 전환 중일 때, 이전 작업의 지연 완료가 새 세션의 전환 게이트를 해제하거나 InLevel로 오염시키지 않는지 검증 (세대 토큰 가드).
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void StartLevelAsync_WhenReconnectedToNewSession_LateCompletionDoesNotDisruptNewTransition()
        {
            SessionCoordinator coordinator = new SessionCoordinator();
            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true); // InRoom (세션 1)

            FakeLobbyPort port = new FakeLobbyPort
            {
                LocalPlayerId = 1,
                PendingStartLevel = new UniTaskCompletionSource<SessionResult>()
            };
            port.PublishSnapshot(new LobbySnapshot(
                1,
                LobbyStage.Lobby,
                hostPlayerId: 1,
                new LobbySlot(1, Animal.Dog, true),
                new LobbySlot(2, Animal.Cat, true),
                new LobbySlot(3, Animal.Hamster, true)
            ));
            LobbyUseCase useCase = new LobbyUseCase(coordinator, port);

            // 이전 시작 작업 기동 (작업 세대 토큰 발급)
            UniTask<SessionOperationResult> oldTask = useCase.StartLevelAsync();
            Assert.IsTrue(coordinator.IsTransitioning);

            // 세션 1 끊김 -> Offline 강제 전이
            coordinator.ForceOffline();

            // 세션 2 새로 접속 성공 -> InRoom 진입
            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true);
            Assert.AreEqual(SessionPhase.InRoom, coordinator.Phase);

            // 새 세션에서 다른 작업(예: Leave) 시작 -> IsTransitioning=true
            bool leaveStarted = coordinator.TryBeginLeave();
            Assert.IsTrue(leaveStarted);
            Assert.IsTrue(coordinator.IsTransitioning);
            Assert.AreEqual(SessionPhase.InRoom, coordinator.Phase);

            // 이전 지연 작업 완료 도달
            port.PendingStartLevel.TrySetResult(SessionResult.Success);
            SessionOperationResult oldResult = oldTask.GetAwaiter().GetResult();

            // 이전 작업은 거절(Failed)되고, 새 세션의 Leave 전환 상태(IsTransitioning=true, InRoom)가 보존되어야 함
            Assert.AreEqual(SessionOperationResult.Failed, oldResult);
            Assert.IsTrue(coordinator.IsTransitioning);
            Assert.AreEqual(SessionPhase.InRoom, coordinator.Phase);
        }
    }
}

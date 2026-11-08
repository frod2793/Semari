using NUnit.Framework;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Semari.Core.Ports;
using Semari.Core.Domain;
using Semari.Core.UseCases;
using Semari.Presentation.Lobby;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: 로비 복귀 순서와 기존 슬롯·준비·동물·시작 명령을 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LobbyViewModelTests
    {
        [TestCase(SessionResult.RoomCodeCollision, 3)]
        [TestCase(SessionResult.Failed, 1)]
        public async Task AutoCreateRetriesOnlyCollision(SessionResult result, int attempts)
        {
            RoomEntryRequest.TryParse(null, null, out var request);
            var entry = new FakeRoomEntryPort { Current = request };
            var coordinator = new SessionCoordinator();
            var session = new FakeSessionPort { NextResult = result };
            var lobby = new FakeLobbyPort();
            using (var vm = new LobbyViewModel(coordinator, session, new LobbyUseCase(coordinator, lobby), lobby,
                new CreateRoomUseCase(coordinator, session), new JoinRoomUseCase(coordinator, session),
                new LeaveSessionUseCase(coordinator, session), new FakeLevelFlowPort(), entry))
            {
                await vm.EnterAsync(CancellationToken.None);
                Assert.AreEqual(attempts, session.HostStartCount);
            }
        }

        [Test]
        public void EachReadyCardDisplaysReadyMarker()
        {
            var coordinator = new SessionCoordinator();
            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true);
            var session = new FakeSessionPort();
            var lobby = new FakeLobbyPort();
            lobby.PublishSnapshot(Snapshot(LobbyStage.Lobby));
            using (var vm = new LobbyViewModel(coordinator, session, new LobbyUseCase(coordinator, lobby), lobby,
                new CreateRoomUseCase(coordinator, session), new JoinRoomUseCase(coordinator, session),
                new LeaveSessionUseCase(coordinator, session), new FakeLevelFlowPort()))
            {
                string[] labels = new string[3];
                vm.SlotTextChanged += (slot, text) => labels[slot] = text;
                vm.PublishCurrent();
                for (int slot = 0; slot < 3; slot++)
                {
                    StringAssert.Contains("READY!", labels[slot]);
                }
            }
        }

        [Test]
        public async Task InitialEntryRunsOnceAndDisposeStopsLateCopy()
        {
            RoomEntryRequest.TryParse(null, null, out var request);
            var entry = new FakeRoomEntryPort { Current = request, Pending = new UniTaskCompletionSource<InviteCopyResult>() };
            var coordinator = new SessionCoordinator();
            var session = new FakeSessionPort();
            var lobby = new FakeLobbyPort();
            var vm = new LobbyViewModel(coordinator, session, new LobbyUseCase(coordinator, lobby), lobby,
                new CreateRoomUseCase(coordinator, session), new JoinRoomUseCase(coordinator, session),
                new LeaveSessionUseCase(coordinator, session), new FakeLevelFlowPort(), entry);
            await vm.EnterAsync(CancellationToken.None);
            await vm.EnterAsync(CancellationToken.None);
            Assert.AreEqual(1, session.HostStartCount);
            int updates = 0;
            vm.InviteStatusChanged += _ => updates++;
            UniTask copy = vm.CopyInviteAsync(true, CancellationToken.None);
            vm.Dispose();
            entry.Pending.TrySetResult(InviteCopyResult.Denied);
            await copy;
            Assert.AreEqual(0, updates);
        }

        [Test]
        public void InLevelSnapshotBeforeLobbyStage_ShowsReturningWithoutRoomPanel()
        {
            var coordinator = new SessionCoordinator();
            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true);
            var session = new FakeSessionPort();
            var lobby = new FakeLobbyPort();
            var leave = new LeaveSessionUseCase(coordinator, session);
            using (var vm = new LobbyViewModel(coordinator, session, new LobbyUseCase(coordinator, lobby), lobby,
                new CreateRoomUseCase(coordinator, session), new JoinRoomUseCase(coordinator, session), leave,
                new FakeLevelFlowPort()))
            {
                string status = null;
                bool isVisible = true;
                vm.StatusTextChanged += value => status = value;
                vm.RoomPanelVisibleChanged += value => isVisible = value;
                lobby.PublishSnapshot(Snapshot(LobbyStage.InLevel));
                Assert.IsFalse(isVisible, "InLevel 스냅샷으로 방 패널을 먼저 열면 안 된다.");
                StringAssert.Contains("방으로 돌아가는 중", status);
                lobby.PublishSnapshot(Snapshot(LobbyStage.Lobby));
                Assert.IsTrue(isVisible);
            }
        }

        [TestCase(LinkStatus.Direct, "직접 연결")]
        [TestCase(LinkStatus.Relayed, "릴레이")]
        [TestCase(LinkStatus.HostPaused, "호스트 일시정지")]
        [TestCase(LinkStatus.Unstable, "연결 불안정")]
        [TestCase(LinkStatus.Connected, "연결됨 (경로 미확인)")]
        public void LinksChange_UpdatesOccupiedSlot_AndDisposeStopsUpdates(LinkStatus link, string expected)
        {
            var coordinator = new SessionCoordinator();
            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true);
            var session = new FakeSessionPort();
            var lobby = new FakeLobbyPort { LocalPlayerId = 2 };
            lobby.PublishSnapshot(Snapshot(LobbyStage.Lobby));
            var flow = new FakeLevelFlowPort();
            var vm = new LobbyViewModel(coordinator, session, new LobbyUseCase(coordinator, lobby), lobby,
                new CreateRoomUseCase(coordinator, session), new JoinRoomUseCase(coordinator, session),
                new LeaveSessionUseCase(coordinator, session), flow);
            string text = null;
            int calls = 0;
            vm.SlotLinkTextChanged += (slot, value) => { calls++; if (slot == 0) { text = value; } };
            flow.Links[1] = link;
            flow.RaiseLinkStatusChanged();
            Assert.AreEqual(expected, text);
            vm.Dispose();
            int before = calls;
            flow.RaiseLinkStatusChanged();
            lobby.PublishSnapshot(Snapshot(LobbyStage.Lobby));
            coordinator.ForceOffline();
            vm.PublishCurrent();
            Assert.AreEqual(before, calls);
        }

        [Test]
        public void ExistingSlotsAnimalReadyAndHostStart_ArePreserved()
        {
            var coordinator = new SessionCoordinator();
            coordinator.TryBeginConnect();
            coordinator.CompleteConnect(true);
            var session = new FakeSessionPort();
            var lobby = new FakeLobbyPort();
            lobby.PublishSnapshot(Snapshot(LobbyStage.Lobby));
            using (var vm = new LobbyViewModel(coordinator, session, new LobbyUseCase(coordinator, lobby), lobby,
                new CreateRoomUseCase(coordinator, session), new JoinRoomUseCase(coordinator, session),
                new LeaveSessionUseCase(coordinator, session), new FakeLevelFlowPort()))
            {
                int slots = 0;
                bool canStart = false;
                vm.SlotTextChanged += (slot, text) => slots++;
                vm.StartButtonChanged += (isHost, can) => canStart = isHost && can;
                vm.PublishCurrent();
                Assert.AreEqual(3, slots);
                Assert.IsTrue(canStart);
                lobby.PublishSnapshot(new LobbySnapshot(2, LobbyStage.Lobby, 1,
                    new LobbySlot(1, Animal.Dog, false), new LobbySlot(2, Animal.Cat, true),
                    new LobbySlot(3, Animal.Hamster, true)));
                vm.SelectAnimal(0);
                Assert.AreEqual(Animal.Dog, lobby.LastRequestedAnimal);
                vm.ToggleReady();
                Assert.AreEqual(true, lobby.LastRequestedReady);
                lobby.PublishSnapshot(Snapshot(LobbyStage.Lobby));
                vm.StartLevelAsync().GetAwaiter().GetResult();
                Assert.AreEqual(1, lobby.StartLevelCallCount);
                Assert.AreEqual(SessionPhase.InLevel, coordinator.Phase);
            }
        }

        internal static LobbySnapshot Snapshot(LobbyStage stage) => new LobbySnapshot(1, stage, 1,
            new LobbySlot(1, Animal.Dog, true), new LobbySlot(2, Animal.Cat, true),
            new LobbySlot(3, Animal.Hamster, true));
    }
}

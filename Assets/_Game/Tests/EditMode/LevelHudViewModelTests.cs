using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using Semari.Core.Domain;
using Semari.Core.Ports;
using Semari.Core.UseCases;
using Semari.Presentation.Level;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: 실제 HUD ViewModel을 fake 포트로 구동하는 순수 상태·권한·수명 회귀.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LevelHudViewModelTests
    {
        [TestCase(LevelInteraction.OpenDoor, Animal.Dog, "E 문 열기")]
        [TestCase(LevelInteraction.Dismount, Animal.Hamster, "E 내리기")]
        [TestCase(LevelInteraction.PickUpKey, Animal.Hamster, "E 열쇠 볼에 넣기")]
        [TestCase(LevelInteraction.DropKey, Animal.Cat, "E 열쇠 놓기")]
        [TestCase(LevelInteraction.SetSign, Animal.Cat, "E 표지판 바꾸기")]
        public void InteractionPrompt_ShowsChosenActionAndUpdatesOnlyOnChange(LevelInteraction action, Animal animal, string expected)
        {
            using (var f = new Fixture())
            {
                string prompt = null; int calls = 0;
                f.Vm.InteractionTextChanged += text => { prompt = text; calls++; };
                f.Vm.SetInteraction(action, animal); f.Vm.SetInteraction(action, animal);
                StringAssert.StartsWith(expected, prompt); StringAssert.Contains("Space", prompt); StringAssert.Contains("V", prompt);
                Assert.AreEqual(1, calls);
            }
        }

        [Test]
        public void ClearedStageIsLocalAndEmojiRemainsReusable()
        {
            var coordinator = new SessionCoordinator();
            var lobby = new FakeLobbyPort { LocalPlayerId = 1 };
            lobby.PublishSnapshot(new LobbySnapshot(1, LobbyStage.InLevel, 1,
                new LobbySlot(1, Animal.Dog, true), new LobbySlot(2, Animal.Cat, true),
                new LobbySlot(3, Animal.Hamster, true), 1, default));
            var state = new FakeHudLevelStatePort();
            var flow = new FakeLevelFlowPort { CurrentLevelLoad = new LevelLoadContext(7, 0) };
            var session = new HudSessionPort();
            var emoji = new FakeEmojiPort();
            var local = new FakeLocalUiStatePort();
            using (var vm = new LevelHudViewModel(state, lobby,
                new LevelSessionUseCase(coordinator, state, new LeaveSessionUseCase(coordinator, session)),
                coordinator, flow, emoji, local))
            {
                state.Publish(Snapshot(LevelPhase.Cleared));
                Assert.AreEqual(1, local.ClearedStage);
                for (int i = 0; i < 100; i++) vm.UseEmoji(EmojiKind.Question);
                Assert.AreEqual(100, emoji.Count);
                vm.SelectCameraMode(CameraMode.FirstPerson);
                Assert.AreEqual(CameraMode.FirstPerson, local.CameraMode);
            }
        }

        [TestCase(LevelPhase.Playing, false, false)]
        [TestCase(LevelPhase.Cleared, true, false)]
        [TestCase(LevelPhase.Aborted, false, true)]
        public void CurrentAndChanged_PublishLevelPanels(LevelPhase phase, bool cleared, bool aborted)
        {
            using (var f = new Fixture())
            {
                bool isCleared = false, isAborted = false;
                string reason = null;
                f.Vm.ClearedPanelVisibleChanged += value => isCleared = value;
                f.Vm.AbortedPanelVisibleChanged += (visible, value) => { isAborted = visible; reason = value; };
                f.State.Publish(Snapshot(phase));
                Assert.AreEqual(cleared, isCleared);
                Assert.AreEqual(aborted, isAborted);
                if (aborted) { StringAssert.Contains("인원 부족", reason); }
                f.Vm.PublishCurrent();
                Assert.AreEqual(cleared, isCleared);
            }
        }

        [Test]
        public void PublishCurrent_FormatsAnimalKeyDoorExitRetryAndObjective()
        {
            using (var f = new Fixture(2))
            {
                string animal = null, key = null, door = null, exit = null, objective = null;
                int retry = -1;
                f.Vm.MyAnimalChanged += value => animal = value;
                f.Vm.KeyStatusChanged += value => key = value;
                f.Vm.DoorStatusChanged += value => door = value;
                f.Vm.ExitCountChanged += value => exit = value;
                f.Vm.ObjectiveTextChanged += value => objective = value;
                f.Vm.RetryCountChanged += value => retry = value;
                f.State.Publish(new LevelSnapshot(LevelPhase.Playing, true, 3, 5, 4, AbortReason.None));
                f.Vm.PublishCurrent();
                Assert.AreEqual("고양이", animal);
                StringAssert.Contains("햄스터", key);
                StringAssert.Contains("열림", door);
                Assert.AreEqual("2/3", exit);
                Assert.AreEqual(4, retry);
                Assert.AreEqual("상자 → 고양이 → 햄스터 → 열쇠 → 출구", objective);
            }
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Restart_AnyPlayerUsesUseCaseRequestOnce(int playerId)
        {
            using (var f = new Fixture(playerId))
            {
                f.Vm.Restart();
                Assert.AreEqual(1, f.State.RestartCount);
                Assert.AreEqual(0, f.Flow.RestartCount, "HUD는 Bridge 경로를 우회하지 않는다.");
            }
        }

        [TestCase(1, 1)]
        [TestCase(2, 0)]
        public void ReturnToRoom_OnlyHostCanRequest(int playerId, int expected)
        {
            using (var f = new Fixture(playerId))
            {
                bool canReturn = false;
                f.Vm.CanReturnToRoomChanged += value => canReturn = value;
                f.Vm.PublishCurrent();
                Assert.AreEqual(playerId == 1, canReturn);
                f.Vm.ReturnToRoom();
                Assert.AreEqual(expected, f.State.ReturnCount);
                Assert.AreEqual(0, f.Flow.ReturnCount);
            }
        }

        [TestCase(LevelPhase.Loading)]
        [TestCase(LevelPhase.Restarting)]
        [TestCase(LevelPhase.None)]
        public void InactiveOrTransitionSnapshot_DisablesAllCommands(LevelPhase phase)
        {
            using (var f = new Fixture())
            {
                f.State.Publish(Snapshot(phase));
                f.Vm.Restart();
                f.Vm.ReturnToRoom();
                f.Vm.LeaveAsync().GetAwaiter().GetResult();
                Assert.AreEqual(0, f.State.RestartCount);
                Assert.AreEqual(0, f.State.ReturnCount);
                Assert.AreEqual(0, f.Session.ShutdownCount);
            }
        }

        [Test]
        public void CoordinatorTransition_DisablesRequests()
        {
            using (var f = new Fixture())
            {
                f.Coordinator.TryBeginLeave();
                f.Vm.Restart();
                f.Vm.ReturnToRoom();
                Assert.AreEqual(0, f.State.RestartCount + f.State.ReturnCount);
            }
        }

        [Test]
        public void LoadFailedSnapshot_ShowsGeneralFailure()
        {
            using (var f = new Fixture())
            {
                string reason = null;
                f.Vm.AbortedPanelVisibleChanged += (visible, value) => reason = value;
                f.State.Publish(new LevelSnapshot(LevelPhase.Aborted, false, 0, 0, 0, AbortReason.LoadFailed));
                StringAssert.Contains("완료하지 못했습니다", reason);
                StringAssert.DoesNotContain("LoadFailed", reason);
            }
        }

        [Test]
        public void SessionEnded_RequestsOfflineLobbyOnce()
        {
            using (var f = new Fixture())
            {
                int returns = 0;
                f.Vm.ReturnToLobbyRequested += () => returns++;
                f.Session.RaiseEnded();
                f.Vm.PublishCurrent();
                f.Session.RaiseEnded();
                Assert.AreEqual(SessionPhase.Offline, f.Coordinator.Phase);
                Assert.AreEqual(1, returns);
            }
        }

        [TestCase(LinkStatus.Direct)]
        [TestCase(LinkStatus.Relayed)]
        [TestCase(LinkStatus.Connected)]
        public void HostPausedThenPriorPath_ClearsOverlay(LinkStatus prior)
        {
            using (var f = new Fixture(2))
            {
                string overlay = null;
                f.Vm.ConnectionOverlayTextChanged += value => overlay = value;
                f.Flow.Links[1] = prior;
                f.Flow.RaiseLinkStatusChanged();
                Assert.AreEqual(string.Empty, overlay);
                f.Flow.Links[1] = LinkStatus.HostPaused;
                f.Flow.RaiseLinkStatusChanged();
                Assert.AreEqual("호스트 일시정지", overlay);
                f.Flow.Links[1] = prior;
                f.Flow.RaiseLinkStatusChanged();
                Assert.AreEqual(string.Empty, overlay);
            }
        }

        [Test]
        public void UnstableRemote_ShowsOverlay()
        {
            using (var f = new Fixture())
            {
                string overlay = null;
                f.Vm.ConnectionOverlayTextChanged += value => overlay = value;
                f.Flow.Links[2] = LinkStatus.Unstable;
                f.Flow.RaiseLinkStatusChanged();
                Assert.AreEqual("연결 불안정", overlay);
            }
        }

        [Test]
        public void CancelledLeave_ShowsGeneralMessageWithoutShutdown()
        {
            using (var f = new Fixture())
            using (var cancellation = new CancellationTokenSource())
            {
                string status = null;
                f.Vm.StatusTextChanged += value => status = value;
                cancellation.Cancel();
                f.Vm.LeaveAsync(cancellation.Token).GetAwaiter().GetResult();
                Assert.AreEqual(0, f.Session.ShutdownCount);
                StringAssert.Contains("취소", status);
            }
        }

        [Test]
        public void FailedLeave_ShowsGeneralMessageWithoutExceptionDetails()
        {
            using (var f = new Fixture())
            {
                string status = null;
                f.Vm.StatusTextChanged += value => status = value;
                f.Session.Failure = new InvalidOperationException("private-sdk-detail");
                f.Vm.LeaveAsync().GetAwaiter().GetResult();
                StringAssert.Contains("완료하지 못했습니다", status);
                StringAssert.DoesNotContain("private-sdk-detail", status);
            }
        }

        [Test]
        public async Task PendingLeave_BlocksDuplicates_AndDisposeStopsLatePublication()
        {
            using (var f = new Fixture())
            {
                f.Session.Pending = new UniTaskCompletionSource();
                Task pending = f.Vm.LeaveAsync().AsTask();
                f.Vm.Restart();
                f.Vm.ReturnToRoom();
                await f.Vm.LeaveAsync().AsTask();
                Assert.AreEqual(1, f.Session.ShutdownCount);
                Assert.AreEqual(0, f.State.RestartCount + f.State.ReturnCount);
                int calls = 0;
                f.Vm.StatusTextChanged += value => calls++;
                f.Vm.Dispose();
                f.State.Publish(Snapshot(LevelPhase.Cleared));
                f.Flow.RaiseLinkStatusChanged();
                f.Lobby.PublishSnapshot(LobbyViewModelTests.Snapshot(LobbyStage.Lobby));
                f.Session.Pending.TrySetResult();
                await pending;
                f.Vm.PublishCurrent();
                Assert.AreEqual(0, calls);
            }
        }

        /// <summary>
        /// [기능]: 커서 잠금 요청은 같은 값도 매번 발행하고(브라우저 재잠금), Dispose 뒤에는 발행하지 않는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void RequestLookCapture_RepeatsAndStopsAfterDispose()
        {
            using (var f = new Fixture())
            {
                int calls = 0; bool last = false;
                f.Vm.LookCaptureRequested += value => { calls++; last = value; };
                f.Vm.RequestLookCapture(true);
                f.Vm.RequestLookCapture(true);
                Assert.AreEqual(2, calls); Assert.IsTrue(last);
                f.Vm.RequestLookCapture(false);
                Assert.AreEqual(3, calls); Assert.IsFalse(last);
                f.Vm.Dispose();
                f.Vm.RequestLookCapture(true);
                Assert.AreEqual(3, calls);
            }
        }

        private static LevelSnapshot Snapshot(LevelPhase phase) => new LevelSnapshot(phase, false, 0, 0, 0,
            phase == LevelPhase.Aborted ? AbortReason.PlayerLeft : AbortReason.None);

        private sealed class Fixture : IDisposable
        {
            public readonly SessionCoordinator Coordinator = new SessionCoordinator();
            public readonly FakeLobbyPort Lobby = new FakeLobbyPort();
            public readonly FakeHudLevelStatePort State = new FakeHudLevelStatePort();
            public readonly FakeLevelFlowPort Flow = new FakeLevelFlowPort();
            public readonly HudSessionPort Session = new HudSessionPort();
            public readonly LevelHudViewModel Vm;
            private readonly SessionStateRelay m_relay;

            public Fixture(int playerId = 1)
            {
                Coordinator.TryBeginConnect();
                Coordinator.CompleteConnect(true);
                Coordinator.EnterLevel();
                Lobby.LocalPlayerId = playerId;
                Lobby.PublishSnapshot(LobbyViewModelTests.Snapshot(LobbyStage.InLevel));
                State.Publish(Snapshot(LevelPhase.Playing));
                m_relay = new SessionStateRelay(Coordinator, Session, Lobby);
                Vm = new LevelHudViewModel(State, Lobby,
                    new LevelSessionUseCase(Coordinator, State, new LeaveSessionUseCase(Coordinator, Session)),
                    Coordinator, Flow);
            }

            public void Dispose() { Vm.Dispose(); m_relay.Dispose(); }
        }

        private sealed class HudSessionPort : ISessionPort
        {
            public event Action<RoomState> RoomChanged { add { } remove { } }
            public event Action SessionEnded;
            public int ShutdownCount;
            public Exception Failure;
            public UniTaskCompletionSource Pending;
            public UniTask<SessionResult> StartHostAsync(string code, CancellationToken token) => UniTask.FromResult(SessionResult.Success);
            public UniTask<SessionResult> StartClientAsync(string code, CancellationToken token) => UniTask.FromResult(SessionResult.Success);
            public UniTask ShutdownAsync()
            {
                ShutdownCount++;
                if (Failure != null) { throw Failure; }
                return Pending != null ? Pending.Task : UniTask.CompletedTask;
            }
            public void RaiseEnded() => SessionEnded?.Invoke();
        }
    }
}

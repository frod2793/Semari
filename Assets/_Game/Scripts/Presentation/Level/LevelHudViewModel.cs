using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;
using Semari.Core.Ports;
using Semari.Core.UseCases;
using Semari.Presentation.Lobby;

namespace Semari.Presentation.Level
{
    /// <summary>
    /// [기능]: 레벨 상태·명령 권한·연결 오버레이를 표시하는 순수 HUD ViewModel.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LevelHudViewModel : IDisposable
    {
        #region 내부 필드 (Private Fields)
        private readonly ILevelStatePort m_levelStatePort;
        private readonly ILobbyPort m_lobbyPort;
        private readonly LevelSessionUseCase m_levelSession;
        private readonly SessionCoordinator m_coordinator;
        private readonly ILevelFlowPort m_levelFlowPort;
        private readonly IEmojiPort m_emoji;
        private readonly ILocalUiStatePort m_localUi;
        private readonly StageCatalog m_catalog = new StageCatalog();
        private CancellationTokenSource m_emojiDisplay;
        private int m_emojiGeneration;
        private bool m_isDisposed;
        private bool m_isLeaving;
        private bool m_isRequesting;
        private bool m_hasRequestedReturn;
        private string m_lastError = string.Empty;
        #endregion

        #region 이벤트 (Events)
        public event Action<string> ObjectiveTextChanged;
        public event Action<string> MyAnimalChanged;
        public event Action<string> KeyStatusChanged;
        public event Action<string> DoorStatusChanged;
        public event Action<string> ExitCountChanged;
        public event Action<int> RetryCountChanged;
        public event Action<bool> ClearedPanelVisibleChanged;
        public event Action<bool, string> AbortedPanelVisibleChanged;
        public event Action<bool> CanRestartChanged;
        public event Action<bool> CanReturnToRoomChanged;
        public event Action<bool> CanLeaveChanged;
        public event Action<string> StatusTextChanged;
        public event Action<string> ConnectionOverlayTextChanged;
        public event Action ReturnToLobbyRequested;
        public event Action<CameraMode> CameraModeChanged;
        public event Action<string> InteractionTextChanged;
        private LevelInteraction m_lastInteraction = (LevelInteraction)(-1);
        private Animal m_lastPromptAnimal = Animal.None;

        /// <summary>[기능]: 호스트와 같은 정책의 로컬 후보를 사용자 안내로 바꾼다. [작성자]: 윤승종</summary>
        public void SetInteraction(LevelInteraction action, Animal animal)
        {
            if (m_isDisposed || (action == m_lastInteraction && animal == m_lastPromptAnimal)) { return; }
            m_lastInteraction = action; m_lastPromptAnimal = animal;
            string prompt = action == LevelInteraction.OpenDoor ? "E 문 열기" : action == LevelInteraction.Dismount ? "E 내리기" :
                action == LevelInteraction.PickUpKey ? (animal == Animal.Hamster ? "E 열쇠 볼에 넣기" : "E 열쇠 줍기") :
                action == LevelInteraction.DropKey ? "E 열쇠 놓기" : action == LevelInteraction.SetSign ? "E 표지판 바꾸기" : "상호작용 대상 없음";
            InteractionTextChanged?.Invoke(prompt + "\nF 발차기 / 좌클릭 펀치(커서 잠금 후) / C 누르기 기어가기\nSpace 점프 / 햄스터: 등으로 점프해 탑승   V 시점 전환");
        }

        /// <summary>시점 커서 잠금 요청(true = 잠금, false = 해제). 같은 값도 매번 발행한다.</summary>
        public event Action<bool> LookCaptureRequested;
        public event Action<string> EmojiTextChanged;
        public event Action<int> EmojiSelectionChanged;
        #endregion

        /// <summary>
        /// [기능]: 현재 상태 조회 포트와 명령 UseCase를 주입하고 수명 이벤트를 구독한다.
        /// [작성자]: 윤승종
        /// </summary>
        public LevelHudViewModel(ILevelStatePort levelStatePort, ILobbyPort lobbyPort,
            LevelSessionUseCase levelSession, SessionCoordinator coordinator, ILevelFlowPort levelFlowPort, IEmojiPort emoji = null, ILocalUiStatePort localUi = null)
        {
            m_levelStatePort = levelStatePort ?? throw new ArgumentNullException(nameof(levelStatePort));
            m_lobbyPort = lobbyPort ?? throw new ArgumentNullException(nameof(lobbyPort));
            m_levelSession = levelSession ?? throw new ArgumentNullException(nameof(levelSession));
            m_coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
            m_levelFlowPort = levelFlowPort ?? throw new ArgumentNullException(nameof(levelFlowPort));
            m_emoji = emoji;
            m_localUi = localUi;
            if (m_emoji != null) m_emoji.Received += HandleEmoji;
            m_levelStatePort.Changed += HandleLevelChanged;
            m_lobbyPort.LobbyChanged += HandleLobbyChanged;
            m_coordinator.PhaseChanged += HandlePhaseChanged;
            m_levelFlowPort.LinkStatusChanged += HandleLinkStatusChanged;
        }

        #region 명령 (Commands)
        /// <summary>
        /// [기능]: 호스트·클라이언트 모두 UseCase를 통해 다시하기를 요청한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Restart()
        {
            Request(false);
        }

        /// <summary>
        /// [기능]: 호스트만 UseCase를 통해 전원의 방 복귀를 요청한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ReturnToRoom()
        {
            Request(true);
        }

        /// <summary>
        /// [기능]: 진행 중 명령과 중복되지 않게 세션을 떠나며 취소·예외는 일반 문구로 표시한다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask LeaveAsync(CancellationToken cancellationToken = default)
        {
            if (!CanRequest())
            {
                return;
            }
            m_isLeaving = true;
            PublishCurrent();
            try
            {
                RecordResult(await m_levelSession.LeaveAsync(cancellationToken));
            }
            catch (OperationCanceledException)
            {
                RecordResult(SessionOperationResult.Cancelled);
            }
            catch (Exception)
            {
                RecordResult(SessionOperationResult.Failed);
            }
            finally
            {
                m_isLeaving = false;
                PublishCurrent();
            }
        }

        /// <summary>
        /// [기능]: 현재 레벨·로비·연결 상태를 View 이벤트로 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void PublishCurrent()
        {
            if (m_isDisposed)
            {
                return;
            }
            LevelSnapshot level = m_levelStatePort.Current;
            LobbySnapshot lobby = m_lobbyPort.Current;
            int localSlot = lobby.FindSlot(m_lobbyPort.LocalPlayerId);
            int keySlot = lobby.FindSlot(level.KeyHolderPlayerId);
            ushort stageId = lobby.SelectedStageId;
            ObjectiveTextChanged?.Invoke(m_catalog.TryGet(stageId, out StageDefinition stage) && stage.IsPlayable ? stage.Title + "\n" + stage.Hint : "상자 → 고양이 → 햄스터 → 열쇠 → 출구");
            CameraModeChanged?.Invoke(m_localUi?.CameraMode ?? CameraMode.ThirdPerson);
            if (level.Phase == LevelPhase.Cleared && stageId != 0 && m_levelFlowPort.CurrentLevelLoad.Generation > 0 && lobby.Stage == LobbyStage.InLevel && m_catalog.TryGet(stageId, out StageDefinition cleared) && cleared.IsPlayable && m_localUi != null && !m_localUi.HasCleared(stageId)) m_localUi.MarkCleared(stageId);
            MyAnimalChanged?.Invoke(localSlot >= 0 ? FormatAnimal(lobby.GetSlot(localSlot).Animal) : "미배정");
            KeyStatusChanged?.Invoke(keySlot >= 0 ? $"열쇠: {FormatAnimal(lobby.GetSlot(keySlot).Animal)}" : "열쇠 없음");
            DoorStatusChanged?.Invoke(level.IsDoorOpen ? "문 열림" : "문 닫힘");
            int exitCount = (level.ExitMask & 1) + ((level.ExitMask >> 1) & 1) + ((level.ExitMask >> 2) & 1);
            ExitCountChanged?.Invoke($"{exitCount}/3");
            RetryCountChanged?.Invoke(level.RetryCount);
            ClearedPanelVisibleChanged?.Invoke(level.Phase == LevelPhase.Cleared);
            string reason = level.AbortReason == AbortReason.PlayerLeft ? "인원 부족"
                : "작업을 완료하지 못했습니다. 다시 시도해 주세요.";
            AbortedPanelVisibleChanged?.Invoke(level.Phase == LevelPhase.Aborted, reason);
            bool canRequest = CanRequest();
            CanRestartChanged?.Invoke(canRequest);
            CanReturnToRoomChanged?.Invoke(canRequest && IsLocalHost());
            CanLeaveChanged?.Invoke(canRequest);
            string status;
            switch (level.Phase)
            {
                case LevelPhase.Playing: status = "플레이 중"; break;
                case LevelPhase.Cleared: status = "클리어"; break;
                case LevelPhase.Aborted: status = reason; break;
                case LevelPhase.Restarting: status = "다시 시작하는 중"; break;
                default: status = "레벨 준비 중"; break;
            }
            StatusTextChanged?.Invoke(m_lastError.Length > 0 ? m_lastError : status);
            ConnectionOverlayTextChanged?.Invoke(GetConnectionOverlay(lobby));
            if (m_coordinator.Phase == SessionPhase.Offline && !m_hasRequestedReturn)
            {
                m_hasRequestedReturn = true;
                ReturnToLobbyRequested?.Invoke();
            }
        }
        #endregion

        /// <summary>[기능]: Esc(해제)·화면 클릭(잠금) 요청을 입력 수집기로 전달한다. 브라우저 재잠금을 위해 같은 값도 다시 발행한다. [작성자]: 윤승종</summary>
        public void RequestLookCapture(bool isCaptured)
        {
            if (m_isDisposed) { return; }
            LookCaptureRequested?.Invoke(isCaptured);
        }

        /// <summary>[기능]: 로컬 시점 설정을 저장하고 뷰에 전달한다. [작성자]: 윤승종</summary>
        public void SelectCameraMode(CameraMode mode)
        {
            if (m_isDisposed)
            {
                return;
            }

            if (m_localUi != null)
            {
                m_localUi.CameraMode = mode;
            }

            CameraModeChanged?.Invoke(mode);
        }
        /// <summary>[기능]: 네 종류 중 하나를 반복 사용 요청한다. [작성자]: 윤승종</summary>
        public void UseEmoji(EmojiKind kind)
        {
            if (m_isDisposed || (byte)kind > 3)
            {
                return;
            }

            EmojiSelectionChanged?.Invoke((int)kind);
            m_emoji?.RequestEmoji(kind);
        }
        /// <summary>[기능]: 로컬 HUD 상태를 처리한다. [작성자]: 윤승종</summary>
        private void HandleEmoji(EmojiEvent value)
        {
            if (m_isDisposed)
            {
                return;
            }

            int slot = m_lobbyPort.Current.FindSlot(value.PlayerId);
            if (slot < 0)
            {
                return;
            }

            m_emojiDisplay?.Cancel();
            m_emojiDisplay?.Dispose();
            m_emojiDisplay = new CancellationTokenSource();
            m_emojiGeneration = m_levelFlowPort.CurrentLevelLoad.Generation;
            string label = value.Kind == EmojiKind.ThumbsUp ? "따봉" : value.Kind == EmojiKind.Cross ? "엑스" : value.Kind == EmojiKind.UpArrow ? "위쪽" : "물음표";
            EmojiTextChanged?.Invoke(FormatAnimal(m_lobbyPort.Current.GetSlot(slot).Animal) + ": " + label);
            HideEmojiAsync(m_emojiGeneration, m_emojiDisplay.Token).Forget();
        }
        /// <summary>[기능]: 로컬 HUD 상태를 처리한다. [작성자]: 윤승종</summary>
        private async UniTask HideEmojiAsync(int generation, CancellationToken token)
        {
            try
            {
                await UniTask.Delay(TimeSpan.FromSeconds(2), ignoreTimeScale: true, cancellationToken: token);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (!m_isDisposed && generation == m_levelFlowPort.CurrentLevelLoad.Generation)
            {
                EmojiTextChanged?.Invoke(string.Empty);
            }
        }

        #region 수명 (Lifetime)
        /// <summary>
        /// [기능]: 모든 포트 구독을 해제하고 미완료 비동기 작업의 UI 발행을 막는다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }
            m_isDisposed = true;
            m_emojiDisplay?.Cancel();
            m_emojiDisplay?.Dispose();
            if (m_emoji != null) m_emoji.Received -= HandleEmoji;
            CameraModeChanged = null; EmojiTextChanged = null; EmojiSelectionChanged = null; LookCaptureRequested = null;
            m_levelStatePort.Changed -= HandleLevelChanged;
            m_lobbyPort.LobbyChanged -= HandleLobbyChanged;
            m_coordinator.PhaseChanged -= HandlePhaseChanged;
            m_levelFlowPort.LinkStatusChanged -= HandleLinkStatusChanged;
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: 현재 세션·레벨 단계 및 로컬 명령 수명에 따라 요청 가능 여부를 구한다.
        /// [작성자]: 윤승종
        /// </summary>
        private bool CanRequest()
        {
            LevelPhase phase = m_levelStatePort.Current.Phase;
            return !m_isDisposed && !m_isLeaving && !m_isRequesting && m_levelSession.IsInLevelIdle
                && (phase == LevelPhase.Playing || phase == LevelPhase.Cleared || phase == LevelPhase.Aborted);
        }

        /// <summary>
        /// [기능]: 현재 로컬 플레이어의 호스트 권한을 조회한다.
        /// [작성자]: 윤승종
        /// </summary>
        private bool IsLocalHost()
        {
            int localPlayerId = m_lobbyPort.LocalPlayerId;
            return localPlayerId > LobbySlot.EmptyPlayerId && localPlayerId == m_lobbyPort.Current.HostPlayerId;
        }

        /// <summary>
        /// [기능]: 승인된 void 요청 경계를 유지하며 재진입·비호스트 방 복귀를 거절한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Request(bool isReturnToRoom)
        {
            if (!CanRequest() || (isReturnToRoom && !IsLocalHost()))
            {
                return;
            }
            m_isRequesting = true;
            try
            {
                // 최종 중복 scene 작업 거절은 Root가 소유하며 void 요청을 완료로 간주하지 않는다.
                RecordResult(isReturnToRoom ? m_levelSession.ReturnToRoom() : m_levelSession.Restart());
            }
            catch (OperationCanceledException)
            {
                RecordResult(SessionOperationResult.Cancelled);
            }
            catch (Exception)
            {
                RecordResult(SessionOperationResult.Failed);
            }
            finally
            {
                m_isRequesting = false;
                PublishCurrent();
            }
        }

        /// <summary>
        /// [기능]: 내부 오류 상세를 노출하지 않는 공통 명령 결과 문구를 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void RecordResult(SessionOperationResult result)
        {
            m_lastError = result == SessionOperationResult.Success ? string.Empty
                : result == SessionOperationResult.Cancelled ? "요청이 취소되었습니다."
                : "작업을 완료하지 못했습니다. 다시 시도해 주세요.";
        }

        /// <summary>
        /// [기능]: 호스트 일시정지를 우선하고 나머지 원격 피어의 불안정 상태를 표시한다.
        /// [작성자]: 윤승종
        /// </summary>
        private string GetConnectionOverlay(in LobbySnapshot lobby)
        {
            int localPlayerId = m_lobbyPort.LocalPlayerId;
            if (lobby.HostPlayerId > LobbySlot.EmptyPlayerId && lobby.HostPlayerId != localPlayerId
                && m_levelFlowPort.GetLinkStatus(lobby.HostPlayerId) == LinkStatus.HostPaused)
            {
                return LobbyViewModel.FormatLinkStatus(LinkStatus.HostPaused);
            }
            for (int i = 0; i < LobbyRules.SlotCount; i++)
            {
                LobbySlot slot = lobby.GetSlot(i);
                if (slot.IsOccupied && slot.PlayerId != localPlayerId
                    && m_levelFlowPort.GetLinkStatus(slot.PlayerId) == LinkStatus.Unstable)
                {
                    return LobbyViewModel.FormatLinkStatus(LinkStatus.Unstable);
                }
            }
            return string.Empty;
        }

        /// <summary>
        /// [기능]: 동물 enum을 HUD 표시명으로 바꾼다.
        /// [작성자]: 윤승종
        /// </summary>
        private static string FormatAnimal(Animal animal)
        {
            switch (animal)
            {
                case Animal.Dog: return "강아지";
                case Animal.Cat: return "고양이";
                case Animal.Hamster: return "햄스터";
                default: return "미배정";
            }
        }

        /// <summary>
        /// [기능]: 새 레벨 스냅샷을 반영하고 이전 명령 오류 문구를 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleLevelChanged(LevelSnapshot snapshot)
        {
            m_lastError = string.Empty;
            if (m_emojiDisplay != null && (snapshot.Phase != LevelPhase.Playing || m_emojiGeneration != m_levelFlowPort.CurrentLevelLoad.Generation))
            {
                m_emojiDisplay.Cancel();
                m_emojiDisplay.Dispose();
                m_emojiDisplay = null;
                EmojiTextChanged?.Invoke(string.Empty);
            }

            PublishCurrent();
        }

        /// <summary>
        /// [기능]: 로스터 변경에 따른 동물·열쇠·권한 표시를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleLobbyChanged(LobbySnapshot snapshot)
        {
            PublishCurrent();
        }

        /// <summary>
        /// [기능]: 세션 종료를 포함한 단계 변경을 HUD에 전파한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandlePhaseChanged(SessionPhase phase)
        {
            PublishCurrent();
        }

        /// <summary>
        /// [기능]: 연결 상태 변경 시 오버레이를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleLinkStatusChanged()
        {
            PublishCurrent();
        }
        #endregion
    }
}

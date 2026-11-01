using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;
using Semari.Core.Ports;
using Semari.Core.UseCases;

namespace Semari.Presentation.Lobby
{
    /// <summary>
    /// [기능]: 로비 화면 상태 ViewModel. UseCase와 Port 이벤트만 보며 Fusion 타입을 알지 못한다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-10-29
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 3인 슬롯, 동물 선택, 준비 토글, 호스트 시작 이벤트 및 명령 추가. SessionEnded 구독은 SessionStateRelay로 이동.
    /// </summary>
    public sealed class LobbyViewModel : IDisposable
    {
        #region 내부 필드 (Private Fields)
        private readonly SessionCoordinator m_coordinator;
        private readonly ISessionPort m_sessionPort;
        private readonly LobbyUseCase m_lobbyUseCase;
        private readonly ILobbyPort m_lobbyPort;
        private readonly CreateRoomUseCase m_createRoom;
        private readonly JoinRoomUseCase m_joinRoom;
        private readonly LeaveSessionUseCase m_leaveSession;
        private readonly ILevelFlowPort m_levelFlowPort;
        private bool m_isDisposed;
        private RoomState m_lastRoom;
        private string m_lastError = string.Empty;
        #endregion

        #region 이벤트 (Events)
        public event Action<string> StatusTextChanged;
        public event Action<bool> CanConnectChanged;
        public event Action<bool> CanLeaveChanged;

        public event Action<int, string> SlotTextChanged;
        public event Action<int, string> SlotLinkTextChanged;
        public event Action<int, bool> AnimalButtonChanged;
        public event Action<bool, string> ReadyButtonChanged;
        public event Action<bool, bool> StartButtonChanged;
        public event Action<bool> RoomPanelVisibleChanged;
        #endregion

        /// <summary>
        /// [기능]: 의존성을 주입받고 Port·Coordinator 이벤트를 구독한다. 해제는 Dispose.
        /// [작성자]: 윤승종
        /// </summary>
        public LobbyViewModel(
            SessionCoordinator coordinator,
            ISessionPort sessionPort,
            LobbyUseCase lobbyUseCase,
            ILobbyPort lobbyPort,
            CreateRoomUseCase createRoom,
            JoinRoomUseCase joinRoom,
            LeaveSessionUseCase leaveSession,
            ILevelFlowPort levelFlowPort)
        {
            m_coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
            m_sessionPort = sessionPort ?? throw new ArgumentNullException(nameof(sessionPort));
            m_lobbyUseCase = lobbyUseCase ?? throw new ArgumentNullException(nameof(lobbyUseCase));
            m_lobbyPort = lobbyPort ?? throw new ArgumentNullException(nameof(lobbyPort));
            m_createRoom = createRoom ?? throw new ArgumentNullException(nameof(createRoom));
            m_joinRoom = joinRoom ?? throw new ArgumentNullException(nameof(joinRoom));
            m_leaveSession = leaveSession ?? throw new ArgumentNullException(nameof(leaveSession));
            m_levelFlowPort = levelFlowPort ?? throw new ArgumentNullException(nameof(levelFlowPort));

            m_coordinator.PhaseChanged += HandlePhaseChanged;
            m_sessionPort.RoomChanged += HandleRoomChanged;
            m_lobbyPort.LobbyChanged += HandleLobbyChanged;
            m_levelFlowPort.LinkStatusChanged += HandleLinkStatusChanged;
        }

        #region 명령 (Commands)
        /// <summary>
        /// [기능]: 호스트로 방을 만든다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask CreateRoomAsync(string roomCode, CancellationToken cancellationToken)
        {
            SessionOperationResult result = await m_createRoom.ExecuteAsync(NormalizeCode(roomCode), cancellationToken);
            RecordResult(result);
        }

        /// <summary>
        /// [기능]: 방 코드로 참가한다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask JoinRoomAsync(string roomCode, CancellationToken cancellationToken)
        {
            SessionOperationResult result = await m_joinRoom.ExecuteAsync(NormalizeCode(roomCode), cancellationToken);
            RecordResult(result);
        }

        /// <summary>
        /// [기능]: 세션을 떠난다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask LeaveAsync()
        {
            UniTask<SessionOperationResult> leaveTask = m_leaveSession.ExecuteAsync();
            Publish();
            SessionOperationResult result = await leaveTask;
            RecordResult(result);
        }

        /// <summary>
        /// [기능]: 동물을 선택한다 (0: Dog, 1: Cat, 2: Hamster).
        /// [작성자]: 윤승종
        /// </summary>
        public void SelectAnimal(int animalIndex)
        {
            Animal animal = (Animal)(animalIndex + 1);
            SessionOperationResult result = m_lobbyUseCase.SelectAnimal(animal);
            RecordResult(result);
        }

        /// <summary>
        /// [기능]: 준비 상태를 토글한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ToggleReady()
        {
            LobbySnapshot current = m_lobbyPort.Current;
            int localSlot = current.FindSlot(m_lobbyPort.LocalPlayerId);
            bool nextReady = localSlot >= 0 ? !current.GetSlot(localSlot).IsReady : true;
            SessionOperationResult result = m_lobbyUseCase.SetReady(nextReady);
            RecordResult(result);
        }

        /// <summary>
        /// [기능]: 호스트가 레벨 진입을 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask StartLevelAsync()
        {
            SessionOperationResult result = await m_lobbyUseCase.StartLevelAsync();
            RecordResult(result);
        }

        /// <summary>
        /// [기능]: View가 활성화될 때 현재 상태를 한 번 밀어 준다.
        /// [작성자]: 윤승종
        /// </summary>
        public void PublishCurrent()
        {
            Publish();
        }
        #endregion

        #region 수명 (Lifetime)
        /// <summary>
        /// [기능]: Lobby 스코프 파괴 시 구독을 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }
            m_isDisposed = true;
            m_coordinator.PhaseChanged -= HandlePhaseChanged;
            m_sessionPort.RoomChanged -= HandleRoomChanged;
            m_lobbyPort.LobbyChanged -= HandleLobbyChanged;
            m_levelFlowPort.LinkStatusChanged -= HandleLinkStatusChanged;
        }
        #endregion

        #region 서식화 헬퍼 (Formatting Helpers)
        /// <summary>
        /// [기능]: 단일 슬롯 상태 문자열을 포맷팅한다 (진입 씬과 공유).
        /// [작성자]: 윤승종
        /// </summary>
        internal static string FormatSlot(in LobbySnapshot snapshot, int slotIndex, int localPlayerId)
        {
            LobbySlot slot = snapshot.GetSlot(slotIndex);
            if (!slot.IsOccupied)
            {
                return "빈 자리";
            }

            string animalName;
            switch (slot.Animal)
            {
                case Animal.Dog:
                    animalName = "강아지";
                    break;
                case Animal.Cat:
                    animalName = "고양이";
                    break;
                case Animal.Hamster:
                    animalName = "햄스터";
                    break;
                default:
                    animalName = "미선택";
                    break;
            }

            string readyMarker = slot.IsReady ? " [준비]" : " [대기]";
            bool isHost = snapshot.HostPlayerId == slot.PlayerId && slot.PlayerId > LobbySlot.EmptyPlayerId;
            bool isMe = slot.PlayerId == localPlayerId && localPlayerId > LobbySlot.EmptyPlayerId;

            string tag = string.Empty;
            if (isHost && isMe)
            {
                tag = " (호스트)(나)";
            }
            else if (isHost)
            {
                tag = " (호스트)";
            }
            else if (isMe)
            {
                tag = " (나)";
            }

            return $"{animalName}{readyMarker}{tag}";
        }

        /// <summary>
        /// [기능]: 관측된 링크 경로만 표시하며 미확인 연결을 직접 연결로 추정하지 않는다.
        /// [작성자]: 윤승종
        /// </summary>
        internal static string FormatLinkStatus(LinkStatus status)
        {
            switch (status)
            {
                case LinkStatus.Connecting: return "연결 중";
                case LinkStatus.Direct: return "직접 연결";
                case LinkStatus.Relayed: return "릴레이";
                case LinkStatus.Unstable: return "연결 불안정";
                case LinkStatus.Failed: return "연결 실패";
                case LinkStatus.HostPaused: return "호스트 일시정지";
                case LinkStatus.Connected: return "연결됨 (경로 미확인)";
                default: return "연결 대기";
            }
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: 입력받은 방 코드를 트림 및 대문자로 정규화한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static string NormalizeCode(string roomCode)
        {
            return (roomCode ?? string.Empty).Trim().ToUpperInvariant();
        }

        /// <summary>
        /// [기능]: 비동기 세션 작업 결과를 에러 상태로 기록하고 UI를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void RecordResult(SessionOperationResult result)
        {
            m_lastError = result == SessionOperationResult.Success ? string.Empty : result.ToString();
            Publish();
        }

        /// <summary>
        /// [기능]: SessionCoordinator의 세션 Phase 변경 이벤트를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandlePhaseChanged(SessionPhase phase)
        {
            Publish();
        }

        /// <summary>
        /// [기능]: SessionPort의 RoomState 변경 이벤트를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleRoomChanged(RoomState state)
        {
            m_lastRoom = state;
            Publish();
        }

        /// <summary>
        /// [기능]: LobbyPort의 LobbySnapshot 변경 이벤트를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleLobbyChanged(LobbySnapshot snapshot)
        {
            Publish();
        }

        /// <summary>
        /// [기능]: 링크 변경 시 현재 슬롯 표시를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleLinkStatusChanged()
        {
            Publish();
        }

        /// <summary>
        /// [기능]: 현재 Phase, RoomState, LobbySnapshot을 기반으로 모든 UI 이벤트를 일괄 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Publish()
        {
            if (m_isDisposed)
            {
                return;
            }
            SessionPhase phase = m_coordinator.Phase;
            bool isBusy = m_coordinator.IsTransitioning;
            bool isReturning = (phase == SessionPhase.InRoom || phase == SessionPhase.InLevel)
                && m_lobbyPort.Current.Stage == LobbyStage.InLevel;
            string text = isReturning ? "방으로 돌아가는 중" : phase == SessionPhase.InRoom
                ? $"{phase} {m_lastRoom.RoomCode} {m_lastRoom.PlayerCount}/{m_lastRoom.MaxPlayers}{(m_lastRoom.IsHost ? " (호스트)" : string.Empty)}"
                : phase.ToString();
            if (m_lastError.Length > 0)
            {
                text += $" — {m_lastError}";
            }
            StatusTextChanged?.Invoke(text);
            CanConnectChanged?.Invoke(phase == SessionPhase.Offline && !isBusy);
            CanLeaveChanged?.Invoke(phase != SessionPhase.Offline && !isBusy);

            bool inRoom = phase == SessionPhase.InRoom && !isReturning;
            RoomPanelVisibleChanged?.Invoke(inRoom);

            if (inRoom)
            {
                LobbySnapshot current = m_lobbyPort.Current;
                int localPlayerId = m_lobbyPort.LocalPlayerId;
                int localSlot = current.FindSlot(localPlayerId);

                for (int i = 0; i < LobbyRules.SlotCount; i++)
                {
                    SlotTextChanged?.Invoke(i, FormatSlot(current, i, localPlayerId));
                    LobbySlot slot = current.GetSlot(i);
                    SlotLinkTextChanged?.Invoke(i, !slot.IsOccupied ? string.Empty
                        : slot.PlayerId == localPlayerId ? "나"
                        : FormatLinkStatus(m_levelFlowPort.GetLinkStatus(slot.PlayerId)));
                }

                for (int i = 0; i < 3; i++)
                {
                    Animal animal = (Animal)(i + 1);
                    bool canSelect = localSlot >= 0 && LobbyRules.CanSelect(current, localSlot, animal);
                    AnimalButtonChanged?.Invoke(i, canSelect);
                }

                bool isReady = localSlot >= 0 && current.GetSlot(localSlot).IsReady;
                bool canToggleReady = localSlot >= 0 && LobbyRules.CanSetReady(current, localSlot, !isReady);
                string readyLabel = isReady ? "준비 취소" : "준비";
                ReadyButtonChanged?.Invoke(canToggleReady, readyLabel);

                bool isHost = m_lobbyUseCase.IsLocalHost;
                bool canStart = m_lobbyUseCase.CanStart;
                StartButtonChanged?.Invoke(isHost, canStart);
            }
        }
        #endregion
    }
}

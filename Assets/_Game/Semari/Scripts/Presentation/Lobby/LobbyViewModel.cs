using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;
using Semari.Core.Ports;
using Semari.Core.UseCases;

namespace Semari.Presentation.Lobby
{
    /// <summary>
    /// [기능]: 로비 화면 상태. UseCase와 Port 이벤트만 보며 Fusion 타입을 알지 못한다 (Semari.Presentation asmdef가 Fusion을 참조하지 않음).
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LobbyViewModel : IDisposable
    {
        #region 내부 필드 (Private Fields)
        private readonly SessionCoordinator m_coordinator;
        private readonly ISessionPort m_sessionPort;
        private readonly CreateRoomUseCase m_createRoom;
        private readonly JoinRoomUseCase m_joinRoom;
        private readonly LeaveSessionUseCase m_leaveSession;
        private RoomState m_lastRoom;
        private string m_lastError = string.Empty;
        #endregion

        #region 이벤트 (Events)
        public event Action<string> StatusTextChanged;
        public event Action<bool> CanConnectChanged;
        public event Action<bool> CanLeaveChanged;
        #endregion

        /// <summary>
        /// [기능]: 의존성을 주입받고 Port·Coordinator 이벤트를 구독한다. 해제는 Dispose.
        /// [작성자]: 윤승종
        /// </summary>
        public LobbyViewModel(SessionCoordinator coordinator, ISessionPort sessionPort,
            CreateRoomUseCase createRoom, JoinRoomUseCase joinRoom, LeaveSessionUseCase leaveSession)
        {
            m_coordinator = coordinator;
            m_sessionPort = sessionPort;
            m_createRoom = createRoom;
            m_joinRoom = joinRoom;
            m_leaveSession = leaveSession;
            m_coordinator.PhaseChanged += HandlePhaseChanged;
            m_sessionPort.RoomChanged += HandleRoomChanged;
            m_sessionPort.SessionEnded += HandleSessionEnded;
        }

        #region 명령 (Commands)
        /// <summary>
        /// [기능]: 호스트로 방을 만든다. 결과는 상태 문자열로만 알린다.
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
        /// [기능]: 세션을 떠난다. 나가기 게이트는 Phase를 바꾸지 않으므로 시작 직후 한 번 갱신해 버튼을 잠근다.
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
        /// [기능]: Lobby 스코프 파괴 시 구독을 해제한다 (Root 수명 객체가 Scoped VM을 붙들지 않도록).
        /// [작성자]: 윤승종
        /// </summary>
        public void Dispose()
        {
            m_coordinator.PhaseChanged -= HandlePhaseChanged;
            m_sessionPort.RoomChanged -= HandleRoomChanged;
            m_sessionPort.SessionEnded -= HandleSessionEnded;
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: 코드 공백 제거·대문자화.
        /// [작성자]: 윤승종
        /// </summary>
        private static string NormalizeCode(string roomCode)
        {
            return (roomCode ?? string.Empty).Trim().ToUpperInvariant();
        }

        /// <summary>
        /// [기능]: 실패·거절 결과를 오류 문자열로 남긴다.
        /// [작성자]: 윤승종
        /// </summary>
        private void RecordResult(SessionOperationResult result)
        {
            m_lastError = result == SessionOperationResult.Success ? string.Empty : result.ToString();
            Publish();
        }

        /// <summary>
        /// [기능]: Phase 변화 → 갱신.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandlePhaseChanged(SessionPhase phase)
        {
            Publish();
        }

        /// <summary>
        /// [기능]: 인원 변화 → 갱신.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleRoomChanged(RoomState state)
        {
            m_lastRoom = state;
            Publish();
        }

        /// <summary>
        /// [기능]: 성립된 세션의 외부 종료 → Coordinator를 Offline으로 강제한다 (Port가 자발적 종료·시작 중 종료는 발행하지 않음).
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleSessionEnded()
        {
            m_coordinator.ForceOffline();
        }

        /// <summary>
        /// [기능]: 상태 문자열과 버튼 가능 여부를 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Publish()
        {
            SessionPhase phase = m_coordinator.Phase;
            bool isBusy = m_coordinator.IsTransitioning;
            string text = phase == SessionPhase.InRoom
                ? $"{phase} {m_lastRoom.RoomCode} {m_lastRoom.PlayerCount}/{m_lastRoom.MaxPlayers}{(m_lastRoom.IsHost ? " (호스트)" : string.Empty)}"
                : phase.ToString();
            if (m_lastError.Length > 0)
            {
                text += $" — {m_lastError}";
            }
            StatusTextChanged?.Invoke(text);
            CanConnectChanged?.Invoke(phase == SessionPhase.Offline && !isBusy);
            CanLeaveChanged?.Invoke(phase != SessionPhase.Offline && !isBusy);
        }
        #endregion
    }
}

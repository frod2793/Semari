using System;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;
using Semari.Core.Ports;
using Semari.Core.UseCases;
using Semari.Presentation.Lobby;

namespace Semari.Presentation.LevelEntry
{
    /// <summary>
    /// [기능]: 레벨 진입 씬 ViewModel.
    ///         진입 시점의 동물 배정 상태와 게임플레이 미구현 상태를 표시하고,
    ///         세션 이탈 또는 외부 종료 시 로비 씬 복귀 이벤트를 발생시킨다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LevelEntryViewModel : IDisposable
    {
        #region 내부 필드 (Private Fields)
        private readonly SessionCoordinator m_coordinator;
        private readonly ILobbyPort m_lobbyPort;
        private readonly LeaveSessionUseCase m_leaveSession;
        private bool m_hasRequestedReturn;
        private bool m_isDisposed;
        #endregion

        #region 이벤트 (Events)
        public event Action<int, string> SlotTextChanged;
        public event Action<string> StatusTextChanged;
        public event Action ReturnToLobbyRequested;
        #endregion

        /// <summary>
        /// [기능]: 의존성을 주입받고 이벤트를 구독한다.
        /// [작성자]: 윤승종
        /// </summary>
        public LevelEntryViewModel(
            SessionCoordinator coordinator,
            ILobbyPort lobbyPort,
            LeaveSessionUseCase leaveSession)
        {
            m_coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
            m_lobbyPort = lobbyPort ?? throw new ArgumentNullException(nameof(lobbyPort));
            m_leaveSession = leaveSession ?? throw new ArgumentNullException(nameof(leaveSession));

            m_coordinator.PhaseChanged += HandlePhaseChanged;
            m_lobbyPort.LobbyChanged += HandleLobbyChanged;
        }

        #region 명령 (Commands)
        /// <summary>
        /// [기능]: 세션을 종료하고 로비로 나간다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask LeaveAsync()
        {
            await m_leaveSession.ExecuteAsync();
        }

        /// <summary>
        /// [기능]: 현재 슬롯 및 상태 문구를 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void PublishCurrent()
        {
            Publish();
        }
        #endregion

        #region 수명 (Lifetime)
        /// <summary>
        /// [기능]: ViewModel 수명 종료 시 이벤트 구독을 해제한다.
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
            m_lobbyPort.LobbyChanged -= HandleLobbyChanged;
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: SessionCoordinator의 Phase 변경 이벤트를 수신하여 UI 상태를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandlePhaseChanged(SessionPhase phase)
        {
            Publish();
        }

        /// <summary>
        /// [기능]: LobbyPort의 스냅샷 변경 이벤트를 수신하여 슬롯 및 상태를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleLobbyChanged(LobbySnapshot snapshot)
        {
            Publish();
        }

        /// <summary>
        /// [기능]: 현재 스냅샷 및 세션 Phase를 기반으로 슬롯 텍스트와 상태 문구를 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Publish()
        {
            LobbySnapshot current = m_lobbyPort.Current;
            int localPlayerId = m_lobbyPort.LocalPlayerId;

            for (int i = 0; i < LobbyRules.SlotCount; i++)
            {
                SlotTextChanged?.Invoke(i, LobbyViewModel.FormatSlot(current, i, localPlayerId));
            }

            bool allOccupied = current.Slot0.IsOccupied && current.Slot1.IsOccupied && current.Slot2.IsOccupied;
            string status = allOccupied
                ? "레벨 진입 — 게임플레이 미구현"
                : "레벨 진입 — 인원 부족 (빈 자리 발생, 게임플레이 미구현)";

            StatusTextChanged?.Invoke(status);

            if (m_coordinator.Phase == SessionPhase.Offline)
            {
                TriggerReturnToLobby();
            }
        }

        /// <summary>
        /// [기능]: 세션 오프라인 감지 시 로비 씬 복귀 이벤트를 1회 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void TriggerReturnToLobby()
        {
            if (m_hasRequestedReturn)
            {
                return;
            }
            m_hasRequestedReturn = true;
            ReturnToLobbyRequested?.Invoke();
        }
        #endregion
    }
}

using System;
using Semari.Core.Domain;
using Semari.Core.Ports;

namespace Semari.Core.UseCases
{
    /// <summary>[기능]: 로비 UI 명령을 세션과 현재 상태로 검증한다. [작성자]: 윤승종</summary>
    public sealed class LobbyUiUseCase
    {
        private readonly SessionCoordinator m_coordinator;
        private readonly ILobbyPort m_lobby;
        private readonly ILobbyUiPort m_ui;
        private readonly StageCatalog m_catalog;
        public LobbyUiUseCase(SessionCoordinator coordinator, ILobbyPort lobby, ILobbyUiPort ui, StageCatalog catalog = null)
        {
            m_coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
            m_lobby = lobby ?? throw new ArgumentNullException(nameof(lobby));
            m_ui = ui ?? throw new ArgumentNullException(nameof(ui));
            m_catalog = catalog ?? new StageCatalog();
        }

        private bool CanAct => m_coordinator.Phase == SessionPhase.InRoom && !m_coordinator.IsTransitioning && m_lobby.Current.FindSlot(m_lobby.LocalPlayerId) >= 0;

        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public SessionOperationResult RequestNickname(string nickname)
        {
            if (!CanAct || m_lobby.Current.Stage != LobbyStage.Lobby || !LobbyUiRules.TryNormalizeNickname(nickname, out string normalized))
            {
                return SessionOperationResult.Rejected;
            }

            m_ui.RequestNickname(normalized);
            return SessionOperationResult.Success;
        }

        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public SessionOperationResult RequestSwap(int targetPlayerId, int expectedRevision)
        {
            LobbySnapshot current = m_lobby.Current;
            if (!CanAct || current.Stage != LobbyStage.Lobby || current.PendingSwap.Id != 0 || current.Revision != expectedRevision || targetPlayerId == m_lobby.LocalPlayerId || current.FindSlot(targetPlayerId) < 0)
            {
                return SessionOperationResult.Rejected;
            }

            m_ui.RequestSwap(targetPlayerId, expectedRevision);
            return SessionOperationResult.Success;
        }

        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public SessionOperationResult ReplySwap(uint requestId, bool accept)
        {
            LobbySnapshot current = m_lobby.Current;
            if (!CanAct || current.Stage != LobbyStage.Lobby || requestId == 0 || current.PendingSwap.Id != requestId || current.PendingSwap.ToPlayerId != m_lobby.LocalPlayerId)
            {
                return SessionOperationResult.Rejected;
            }

            m_ui.ReplySwap(requestId, accept);
            return SessionOperationResult.Success;
        }

        /// <summary>
        /// [기능]: UI 로비 요청 또는 상태를 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public SessionOperationResult RequestStageVote(ushort stageId)
        {
            if (!CanAct || m_lobby.Current.Stage != LobbyStage.StageSelection || !m_catalog.TryGet(stageId, out StageDefinition stage) || !stage.IsPlayable)
            {
                return SessionOperationResult.Rejected;
            }

            m_ui.RequestStageVote(stageId);
            return SessionOperationResult.Success;
        }
    }
}

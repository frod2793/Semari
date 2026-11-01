using System;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;
using Semari.Core.Ports;

namespace Semari.Core.UseCases
{
    /// <summary>
    /// [기능]: 동물 선택, 준비 토글, 호스트 레벨 시작을 중재하는 유즈케이스.
    ///         SessionCoordinator 게이트와 LobbyRules를 검사한 뒤 Port에 요청을 위임한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LobbyUseCase
    {
        #region 내부 필드 (Private Fields)
        private readonly SessionCoordinator m_coordinator;
        private readonly ILobbyPort m_lobbyPort;
        #endregion

        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 방 내부이고 전환 중이 아닐 때만 명령을 수행할 수 있다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsInRoomIdle => m_coordinator.Phase == SessionPhase.InRoom && !m_coordinator.IsTransitioning;

        /// <summary>
        /// [기능]: 현재 로컬 플레이어가 유효한 호스트인지 확인한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsLocalHost => m_lobbyPort.LocalPlayerId != LobbySlot.EmptyPlayerId &&
                                  m_lobbyPort.Current.HostPlayerId == m_lobbyPort.LocalPlayerId;

        /// <summary>
        /// [기능]: 현재 상태에서 호스트 시작 버튼이 활성화될 수 있는지 판정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool CanStart => IsInRoomIdle && IsLocalHost && LobbyRules.CanStart(m_lobbyPort.Current);
        #endregion

        /// <summary>
        /// [기능]: 의존성을 주입받는다.
        /// [작성자]: 윤승종
        /// </summary>
        public LobbyUseCase(SessionCoordinator coordinator, ILobbyPort lobbyPort)
        {
            m_coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
            m_lobbyPort = lobbyPort ?? throw new ArgumentNullException(nameof(lobbyPort));
        }

        #region 실행 (Execute)
        /// <summary>
        /// [기능]: 동물 선택을 요청한다. 방 내부가 아니거나 규칙에 맞지 않으면 거절한다.
        /// [작성자]: 윤승종
        /// </summary>
        public SessionOperationResult SelectAnimal(Animal animal)
        {
            if (!IsInRoomIdle)
            {
                return SessionOperationResult.Rejected;
            }

            int localSlot = m_lobbyPort.Current.FindSlot(m_lobbyPort.LocalPlayerId);
            if (localSlot < 0 || !LobbyRules.CanSelect(m_lobbyPort.Current, localSlot, animal))
            {
                return SessionOperationResult.Rejected;
            }

            m_lobbyPort.RequestSelectAnimal(animal);
            return SessionOperationResult.Success;
        }

        /// <summary>
        /// [기능]: 준비 토글을 요청한다. 방 내부가 아니거나 규칙에 맞지 않으면 거절한다.
        /// [작성자]: 윤승종
        /// </summary>
        public SessionOperationResult SetReady(bool isReady)
        {
            if (!IsInRoomIdle)
            {
                return SessionOperationResult.Rejected;
            }

            int localSlot = m_lobbyPort.Current.FindSlot(m_lobbyPort.LocalPlayerId);
            if (localSlot < 0 || !LobbyRules.CanSetReady(m_lobbyPort.Current, localSlot, isReady))
            {
                return SessionOperationResult.Rejected;
            }

            m_lobbyPort.RequestSetReady(isReady);
            return SessionOperationResult.Success;
        }

        /// <summary>
        /// [기능]: 호스트가 레벨 진입 씬으로의 전환을 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask<SessionOperationResult> StartLevelAsync()
        {
            if (!CanStart || !m_coordinator.TryBeginStartLevel(out int token))
            {
                return SessionOperationResult.Rejected;
            }

            SessionResult result = SessionResult.Failed;
            try
            {
                result = await m_lobbyPort.StartLevelAsync();
            }
            finally
            {
                m_coordinator.CompleteStartLevel(token, result == SessionResult.Success);
            }

            if (m_coordinator.Phase != SessionPhase.InLevel)
            {
                return SessionOperationResult.Failed;
            }

            return result == SessionResult.Success ? SessionOperationResult.Success : SessionOperationResult.Failed;
        }
        #endregion
    }
}

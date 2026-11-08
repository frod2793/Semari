using System;
using Semari.Core.Domain;
using Semari.Core.Ports;

namespace Semari.Core.UseCases
{
    /// <summary>
    /// [기능]: 앱 전역 세션 수명 중계기 (Root Singleton).
    ///         어느 씬에서든 ISessionPort.SessionEnded 시 ForceOffline을 걸고,
    ///         ILobbyPort.LobbyChanged의 Stage==InLevel 시 Coordinator.EnterLevel을 걸어
    ///         씬 스코프 VM에 종속되지 않고 세션 상태를 일치시킨다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SessionStateRelay : IDisposable
    {
        #region 내부 필드 (Private Fields)
        private readonly SessionCoordinator m_coordinator;
        private readonly ISessionPort m_sessionPort;
        private readonly ILobbyPort m_lobbyPort;
        private bool m_isDisposed;
        #endregion

        /// <summary>
        /// [기능]: 의존성을 주입받고 Port 이벤트를 구독한다. 해제는 Dispose.
        /// [작성자]: 윤승종
        /// </summary>
        public SessionStateRelay(SessionCoordinator coordinator, ISessionPort sessionPort, ILobbyPort lobbyPort)
        {
            m_coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
            m_sessionPort = sessionPort ?? throw new ArgumentNullException(nameof(sessionPort));
            m_lobbyPort = lobbyPort ?? throw new ArgumentNullException(nameof(lobbyPort));

            m_sessionPort.SessionEnded += HandleSessionEnded;
            m_lobbyPort.LobbyChanged += HandleLobbyChanged;
        }

        #region 이벤트 핸들러 (Event Handlers)
        /// <summary>
        /// [기능]: 외부 요인으로 세션이 종료되었을 때 세션 Coordinator를 즉시 Offline으로 강제한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleSessionEnded()
        {
            m_coordinator.ForceOffline();
        }

        /// <summary>
        /// [기능]: 로비 스냅샷이 InLevel로 진입했을 때(호스트 씬 로드 전파 등) Coordinator 상태를 InLevel로 진입시킨다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleLobbyChanged(LobbySnapshot snapshot)
        {
            if (snapshot.Stage == LobbyStage.InLevel)
            {
                m_coordinator.EnterLevel();
            }
            else if (snapshot.Stage == LobbyStage.Lobby)
            {
                m_coordinator.ReturnToRoom();
            }
        }
        #endregion

        #region 수명 (Lifetime)
        /// <summary>
        /// [기능]: Root 스코프 파괴 시 이벤트 구독을 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }
            m_isDisposed = true;
            m_sessionPort.SessionEnded -= HandleSessionEnded;
            m_lobbyPort.LobbyChanged -= HandleLobbyChanged;
        }
        #endregion
    }
}

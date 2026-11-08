using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Ports;

namespace Semari.Core.UseCases
{
    /// <summary>
    /// [기능]: 방 코드로 클라이언트 참가한다. CreateRoomUseCase와 같은 게이트를 지난다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class JoinRoomUseCase
    {
        #region 내부 필드 (Private Fields)
        private readonly SessionCoordinator m_coordinator;
        private readonly ISessionPort m_sessionPort;
        #endregion

        /// <summary>
        /// [기능]: 의존성을 주입받는다.
        /// [작성자]: 윤승종
        /// </summary>
        public JoinRoomUseCase(SessionCoordinator coordinator, ISessionPort sessionPort)
        {
            m_coordinator = coordinator;
            m_sessionPort = sessionPort;
        }

        /// <summary>
        /// [기능]: 방 코드로 클라이언트 세션을 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask<SessionOperationResult> ExecuteAsync(string roomCode, CancellationToken cancellationToken)
        {
            return SessionConnectFlow.RunAsync(m_coordinator, m_sessionPort.StartClientAsync, roomCode, cancellationToken);
        }
    }
}

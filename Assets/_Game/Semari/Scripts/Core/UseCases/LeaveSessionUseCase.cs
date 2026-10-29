using Cysharp.Threading.Tasks;
using Semari.Core.Ports;

namespace Semari.Core.UseCases
{
    /// <summary>
    /// [기능]: 현재 세션을 떠난다. Offline이거나 전환 중이면 거절한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LeaveSessionUseCase
    {
        #region 내부 필드 (Private Fields)
        private readonly SessionCoordinator m_coordinator;
        private readonly ISessionPort m_sessionPort;
        #endregion

        /// <summary>
        /// [기능]: 의존성을 주입받는다.
        /// [작성자]: 윤승종
        /// </summary>
        public LeaveSessionUseCase(SessionCoordinator coordinator, ISessionPort sessionPort)
        {
            m_coordinator = coordinator;
            m_sessionPort = sessionPort;
        }

        /// <summary>
        /// [기능]: Port Shutdown 후 Offline으로 돌아간다. 취소 토큰을 받지 않는다 — 나가기는 중단하지 않는다.
        ///         Port 예외가 나도 게이트를 닫고 Offline으로 돌아간다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask<SessionOperationResult> ExecuteAsync()
        {
            if (!m_coordinator.TryBeginLeave())
            {
                return SessionOperationResult.Rejected;
            }
            try
            {
                await m_sessionPort.ShutdownAsync();
            }
            finally
            {
                m_coordinator.CompleteLeave();
            }
            return SessionOperationResult.Success;
        }
    }
}

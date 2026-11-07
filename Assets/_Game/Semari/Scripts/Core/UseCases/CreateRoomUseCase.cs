using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Ports;

namespace Semari.Core.UseCases
{
    /// <summary>
    /// [기능]: 호스트로 방을 만든다. 게이트 통과 → Port 호출 → 상태 반영 순서를 지킨다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class CreateRoomUseCase
    {
        #region 내부 필드 (Private Fields)
        private readonly SessionCoordinator m_coordinator;
        private readonly ISessionPort m_sessionPort;
        #endregion

        /// <summary>
        /// [기능]: 의존성을 주입받는다.
        /// [작성자]: 윤승종
        /// </summary>
        public CreateRoomUseCase(SessionCoordinator coordinator, ISessionPort sessionPort)
        {
            m_coordinator = coordinator;
            m_sessionPort = sessionPort;
        }

        /// <summary>
        /// [기능]: 방 코드로 호스트 세션을 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask<SessionOperationResult> ExecuteAsync(string roomCode, CancellationToken cancellationToken)
        {
            return SessionConnectFlow.RunAsync(m_coordinator, m_sessionPort.StartHostAsync, roomCode, cancellationToken);
        }
    }

    /// <summary>
    /// [기능]: Create/Join 공용 접속 흐름. 게이트 → Port → 상태 반영을 수행하며, Port 예외에도 게이트를 반드시 닫는다.
    /// [작성자]: 윤승종
    /// </summary>
    internal static class SessionConnectFlow
    {
        #region 상수 (Constants)
        /// <summary>방 코드 최대 길이 (승인 A8).</summary>
        public const int MaxRoomCodeLength = 6;
        #endregion

        /// <summary>
        /// [기능]: 방 코드가 유효하고 게이트를 통과하면 Port 시작 함수를 호출하고 결과를 Coordinator와 UseCase 결과에 반영한다.
        ///         빈·공백 코드(Photon이 자동 이름 세션을 만들 수 있음)와 최대 길이 초과는 Port 호출·상태 변경 없이 Rejected.
        /// [작성자]: 윤승종
        /// </summary>
        public static async UniTask<SessionOperationResult> RunAsync(SessionCoordinator coordinator,
            Func<string, CancellationToken, UniTask<SessionResult>> startAsync, string roomCode, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(roomCode) || roomCode.Length > MaxRoomCodeLength)
            {
                return SessionOperationResult.Rejected;
            }
            if (!coordinator.TryBeginConnect())
            {
                return SessionOperationResult.Rejected;
            }

            SessionResult result;
            try
            {
                result = await startAsync(roomCode, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                result = SessionResult.Cancelled;
            }
            catch
            {
                coordinator.CompleteConnect(false);
                throw;
            }

            coordinator.CompleteConnect(result == SessionResult.Success);
            return ToOperationResult(result);
        }

        /// <summary>
        /// [기능]: SessionResult → SessionOperationResult 1:1 매핑.
        /// [작성자]: 윤승종
        /// </summary>
        private static SessionOperationResult ToOperationResult(SessionResult result)
        {
            switch (result)
            {
                case SessionResult.Success: return SessionOperationResult.Success;
                case SessionResult.Cancelled: return SessionOperationResult.Cancelled;
                case SessionResult.RoomCodeCollision: return SessionOperationResult.RoomCodeCollision;
                default: return SessionOperationResult.Failed;
            }
        }
    }
}

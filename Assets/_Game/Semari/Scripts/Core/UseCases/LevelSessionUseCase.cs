using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;
using Semari.Core.Ports;

namespace Semari.Core.UseCases
{
    /// <summary>
    /// [기능]: 인게임 레벨 화면의 다시하기·방 복귀·세션 나가기 명령을 중재하는 유즈케이스.
    ///         SessionCoordinator의 InLevel 게이트를 확인한 뒤 ILevelStatePort 또는 LeaveSessionUseCase에 위임한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LevelSessionUseCase
    {
        #region 내부 필드 (Private Fields)
        private readonly SessionCoordinator m_coordinator;
        private readonly ILevelStatePort m_levelStatePort;
        private readonly LeaveSessionUseCase m_leaveSession;
        #endregion

        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 세션이 InLevel 단계이고 전환 중이 아닐 때만 레벨 명령을 수행할 수 있다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsInLevelIdle => m_coordinator.Phase == SessionPhase.InLevel && !m_coordinator.IsTransitioning;
        #endregion

        /// <summary>
        /// [기능]: 의존성을 주입받는다.
        /// [작성자]: 윤승종
        /// </summary>
        public LevelSessionUseCase(
            SessionCoordinator coordinator,
            ILevelStatePort levelStatePort,
            LeaveSessionUseCase leaveSession)
        {
            m_coordinator = coordinator ?? throw new ArgumentNullException(nameof(coordinator));
            m_levelStatePort = levelStatePort ?? throw new ArgumentNullException(nameof(levelStatePort));
            m_leaveSession = leaveSession ?? throw new ArgumentNullException(nameof(leaveSession));
        }

        #region 실행 (Execute)
        /// <summary>
        /// [기능]: 레벨 다시하기를 요청한다. InLevel 유휴 상태가 아니면 거절한다.
        /// [작성자]: 윤승종
        /// </summary>
        public SessionOperationResult Restart()
        {
            if (!IsInLevelIdle)
            {
                return SessionOperationResult.Rejected;
            }

            m_levelStatePort.RequestRestart();
            return SessionOperationResult.Success;
        }

        /// <summary>
        /// [기능]: 로비 방으로의 복귀를 요청한다. InLevel 유휴 상태가 아니면 거절한다.
        /// [작성자]: 윤승종
        /// </summary>
        public SessionOperationResult ReturnToRoom()
        {
            if (!IsInLevelIdle)
            {
                return SessionOperationResult.Rejected;
            }

            m_levelStatePort.RequestReturnToRoom();
            return SessionOperationResult.Success;
        }

        /// <summary>
        /// [기능]: 현재 레벨에서 세션을 떠난다. InLevel 유휴 상태를 확인한 뒤 LeaveSessionUseCase에 위임하며,
        ///         호출자의 CancellationToken이 취소되면 대기만 취소(Cancelled)하고 진행 중인 종료 작업은 완주한다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask<SessionOperationResult> LeaveAsync(CancellationToken cancellationToken = default)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return SessionOperationResult.Cancelled;
            }
            if (!IsInLevelIdle)
            {
                return SessionOperationResult.Rejected;
            }

            UniTask<SessionOperationResult> leaveTask = m_leaveSession.ExecuteAsync();
            if (!cancellationToken.CanBeCanceled)
            {
                return await leaveTask;
            }

            try
            {
                return await leaveTask.AttachExternalCancellation(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // AttachExternalCancellationSource가 내부 RunTask(leaveTask).Forget()으로
                // 이미 단일 소비 원본 UniTask를 끝까지 관측하므로 중복 Forget()을 호출하지 않는다.
                return SessionOperationResult.Cancelled;
            }
        }

        /// <summary>
        /// [기능]: LeaveAsync와 동일한 세션 퇴장 진입점 별칭 (계획 §5.4 Leave() 표기 호환).
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask<SessionOperationResult> Leave(CancellationToken cancellationToken = default)
        {
            return LeaveAsync(cancellationToken);
        }
        #endregion
    }
}

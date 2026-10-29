using System;
using Semari.Core.Domain;

namespace Semari.Core.UseCases
{
    /// <summary>
    /// [기능]: SessionPhase 전이와 중복 진입 게이트를 소유한다. 취소 토큰이 아니라 이 게이트가 중복 Start/Leave를 막는다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SessionCoordinator
    {
        #region 프로퍼티 (Properties)
        public SessionPhase Phase { get; private set; } = SessionPhase.Offline;
        public bool IsTransitioning { get; private set; }
        #endregion

        #region 이벤트 (Events)
        public event Action<SessionPhase> PhaseChanged;
        #endregion

        #region 게이트 (Gates)
        /// <summary>
        /// [기능]: Offline이고 전환 중이 아닐 때만 Connecting으로 진입한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryBeginConnect()
        {
            if (Phase != SessionPhase.Offline || IsTransitioning)
            {
                return false;
            }
            IsTransitioning = true;
            SetPhase(SessionPhase.Connecting);
            return true;
        }

        /// <summary>
        /// [기능]: 접속 결과를 반영한다. 성공이면 InRoom, 실패·취소면 Offline.
        /// [작성자]: 윤승종
        /// </summary>
        public void CompleteConnect(bool isSuccess)
        {
            IsTransitioning = false;
            SetPhase(isSuccess ? SessionPhase.InRoom : SessionPhase.Offline);
        }

        /// <summary>
        /// [기능]: Offline이 아니고 전환 중이 아닐 때만 나가기를 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryBeginLeave()
        {
            if (Phase == SessionPhase.Offline || IsTransitioning)
            {
                return false;
            }
            IsTransitioning = true;
            return true;
        }

        /// <summary>
        /// [기능]: 나가기 완료를 반영해 Offline으로 돌아간다.
        /// [작성자]: 윤승종
        /// </summary>
        public void CompleteLeave()
        {
            IsTransitioning = false;
            SetPhase(SessionPhase.Offline);
        }

        /// <summary>
        /// [기능]: 외부(호스트 이탈·연결 끊김)로 세션이 끝났을 때 상태를 Offline으로 강제한다. 멱등.
        /// [작성자]: 윤승종
        /// </summary>
        public void ForceOffline()
        {
            IsTransitioning = false;
            SetPhase(SessionPhase.Offline);
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: 값이 바뀔 때만 Phase를 갱신하고 PhaseChanged를 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void SetPhase(SessionPhase next)
        {
            if (Phase == next)
            {
                return;
            }
            Phase = next;
            PhaseChanged?.Invoke(next);
        }
        #endregion
    }
}

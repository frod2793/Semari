using System;
using Semari.Core.Domain;

namespace Semari.Core.UseCases
{
    /// <summary>
    /// [기능]: SessionPhase 전이와 중복 진입 게이트를 소유한다. 취소 토큰이 아니라 이 게이트가 중복 Start/Leave를 막는다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-10-29
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 레벨 시작 전환 게이트 및 클라이언트 씬 진입 메서드 추가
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

        #region 내부 필드 (Private Fields)
        private int m_transitionToken;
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
            m_transitionToken++;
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
            m_transitionToken++;
            IsTransitioning = false;
            SetPhase(SessionPhase.Offline);
        }

        /// <summary>
        /// [기능]: InRoom이고 전환 중이 아닐 때만 레벨 시작 전환으로 진입한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryBeginStartLevel()
        {
            return TryBeginStartLevel(out _);
        }

        /// <summary>
        /// [기능]: InRoom이고 전환 중이 아닐 때만 레벨 시작 전환으로 진입하며, 작업 세대 식별 토큰을 발급한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryBeginStartLevel(out int token)
        {
            token = 0;
            if (Phase != SessionPhase.InRoom || IsTransitioning)
            {
                return false;
            }
            IsTransitioning = true;
            token = ++m_transitionToken;
            return true;
        }

        /// <summary>
        /// [기능]: 레벨 시작 전환 결과를 반영한다. 유효한 전환 상태일 때만 반영한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void CompleteStartLevel(bool isSuccess)
        {
            CompleteStartLevel(m_transitionToken, isSuccess);
        }

        /// <summary>
        /// [기능]: 레벨 시작 전환 결과를 반영한다. 발급받은 작업 토큰이 현재 세대 토큰과 일치하고 유효한 전환 상태(IsTransitioning && Phase == InRoom)일 때만 반영한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void CompleteStartLevel(int token, bool isSuccess)
        {
            if (!IsTransitioning || Phase != SessionPhase.InRoom || token != m_transitionToken)
            {
                return;
            }
            IsTransitioning = false;
            SetPhase(isSuccess ? SessionPhase.InLevel : SessionPhase.InRoom);
        }

        /// <summary>
        /// [기능]: 클라이언트 등 외부 스냅샷 수신 시 InLevel 단계로 진입시킨다. 멱등.
        /// [작성자]: 윤승종
        /// </summary>
        public void EnterLevel()
        {
            if (Phase == SessionPhase.InRoom && !IsTransitioning)
            {
                SetPhase(SessionPhase.InLevel);
            }
        }

        /// <summary>
        /// [기능]: 외부(호스트 이탈·연결 끊김)로 세션이 끝났을 때 상태를 Offline으로 강제한다. 멱등.
        /// [작성자]: 윤승종
        /// </summary>
        public void ForceOffline()
        {
            m_transitionToken++;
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
        /// <summary>
        /// [기능]: 레벨에서 로비 상태로 복귀한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ReturnToRoom()
        {
            if (Phase == SessionPhase.InLevel && !IsTransitioning)
            {
                SetPhase(SessionPhase.InRoom);
            }
        }
    }
}

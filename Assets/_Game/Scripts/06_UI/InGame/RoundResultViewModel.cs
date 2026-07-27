using System;
using GW_Devpirot.Data;
using GW_Devpirot.Managers;
using GW_Devpirot.Systems;
using VContainer.Unity;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 인게임 라운드 결과 단계(Cleared/Arrested)를 감지하여 결과 UI 표시 및 로비 이동 요청을 중계하는 뷰모델입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class RoundResultViewModel : IStartable, IDisposable
    {
        #region 내부 필드
        private readonly GameManager m_gameManager;
        private readonly RoundResultView m_view;
        private bool m_hasStartedResult;
        #endregion

        #region 초기화
        /// <summary>
        /// [기능]: GameManager와 RoundResultView 의존성을 주입받아 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="gameManager">게임 전체 상태 및 로비 이동을 관리하는 매니저</param>
        /// <param name="view">라운드 결과 연출 및 패널 표시를 담당하는 뷰</param>
        public RoundResultViewModel(GameManager gameManager, RoundResultView view)
        {
            m_gameManager = gameManager;
            m_view = view;
        }
        #endregion

        #region VContainer 생명주기
        /// <summary>
        /// [기능]: VContainer 생명주기 시작 시 이벤트를 구독하고 현재 단계를 평가하여 이미 종료 상태이면 결과 연출을 시작합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Start()
        {
            if (m_gameManager != null)
            {
                m_gameManager.OnObjectivePhaseChanged += HandleObjectivePhaseChanged;
            }

            if (m_view != null)
            {
                m_view.OnLobbyRequested += HandleLobbyRequested;
            }

            if (m_gameManager != null && m_gameManager.Object != null && m_gameManager.Object.IsValid)
            {
                HandleObjectivePhaseChanged(m_gameManager.ObjectivePhase);
            }
        }

        /// <summary>
        /// [기능]: VContainer 생명주기 종료 시 모든 이벤트 구독을 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Dispose()
        {
            if (m_gameManager != null)
            {
                m_gameManager.OnObjectivePhaseChanged -= HandleObjectivePhaseChanged;
            }

            if (m_view != null)
            {
                m_view.OnLobbyRequested -= HandleLobbyRequested;
            }
        }
        #endregion

        #region 이벤트 핸들러
        /// <summary>
        /// [기능]: 라운드 목표 단계 변경 시 최초 종료 상태(Cleared/Arrested)를 1회만 View로 전달합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="phase">변경된 라운드 목표 단계</param>
        private void HandleObjectivePhaseChanged(RoundObjectivePhase phase)
        {
            if (m_hasStartedResult || !RoundObjectiveTransition.IsTerminal(phase))
            {
                return;
            }

            m_hasStartedResult = true;

            if (m_view != null)
            {
                m_view.Play(phase);
            }
        }

        /// <summary>
        /// [기능]: View로부터 로비 이동 요청 이벤트를 전달받아 GameManager의 로비 전환 메서드를 호출합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleLobbyRequested()
        {
            if (m_gameManager != null)
            {
                m_gameManager.RequestReturnToLobby();
            }
        }
        #endregion
    }
}

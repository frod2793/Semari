using UnityEngine;
using DG.Tweening;
using VContainer;
using GW_Devpirot.Network;
using UnityEngine.Serialization;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 로비의 각 패널 가시성을 제어하고 하위 뷰어들에게 뷰모델을 분배하는 최상위 라우터 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class LobbyUIView : MonoBehaviour
    {
        #region 에디터 설정 - 패널 루트
        [Header("패널 루트 오브젝트")]
        [SerializeField] private GameObject m_titlePanel;
        [SerializeField, FormerlySerializedAs("m_mainPanel")] private GameObject m_lobbyMainPanel;
        [SerializeField] private GameObject m_roomListPanel;
        [SerializeField] private GameObject m_createRoomPanel;
        [SerializeField, FormerlySerializedAs("m_loadingPanel")] private GameObject m_roomWaitingPanel; 
        #endregion

        #region 에디터 설정 - 서브 뷰어
        [Header("서브 뷰어 (Sub-Views)")]
        [SerializeField] private TitlePanelView m_titleView;
        [SerializeField] private SplashPanelView m_splashView;
        [SerializeField] private MainPanelView m_mainView;
        [SerializeField] private RoomListPanelView m_roomListView;
        [SerializeField] private CreateRoomPanelView m_createRoomView;
        [SerializeField, FormerlySerializedAs("m_loadingView")] private RoomWaitingPanelView m_roomWaitingView;

        [Header("진짜 로딩 화면")]
        [SerializeField] private LoadingPanelView m_actualLoadingView;

        [Header("초기 설정")]
        [SerializeField] private bool m_initialTestMode = false;
        #endregion

        #region 내부 필드
        private LobbyViewModel m_viewModel;
        private bool m_isTitleEntrancePending;
        #endregion

        #region 초기화 및 바인딩 로직
        /// <summary>
        /// [기능]: VContainer로부터 뷰모델을 주입받고 하위 뷰어들을 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-24
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 스플래시 완료 신호를 구독해 타이틀 진입 연출의 시작 시점을 조정합니다.
        /// </summary>
        [Inject]
        public virtual void Initialize(LobbyViewModel viewModel)
        {
            m_viewModel = viewModel;

            if (m_splashView != null)
            {
                m_splashView.Completed -= HandleSplashCompleted;
                m_splashView.Completed += HandleSplashCompleted;
            }
            
            Debug.Log($"[LobbyUIView] 하위 뷰어 초기화 시작...");

            // 하위 뷰어들에게 뷰모델 분배
            if (m_titleView != null) m_titleView.Initialize(viewModel);
            if (m_mainView != null) m_mainView.Initialize(viewModel);
            if (m_roomListView != null) m_roomListView.Initialize(viewModel);
            if (m_createRoomView != null) m_createRoomView.Initialize(viewModel);
            if (m_roomWaitingView != null) m_roomWaitingView.Initialize(viewModel);

            if (m_viewModel != null)
            {
                // 테스트 모드 초기화
                m_viewModel.UpdateTestMode(m_initialTestMode);

                // 패널 변경 이벤트 구독
                m_viewModel.OnPanelChanged += UpdatePanelVisibility;

                // 초기 상태 동기화
                UpdatePanelVisibility(m_viewModel.CurrentPanel);
            }
        }
        
        private void Start()
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        /// <summary>
        /// [기능]: 오브젝트 제거 시 구독한 이벤트와 진행 중인 트윈을 정리합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-24
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 스플래시 완료 이벤트 구독 해제를 추가합니다.
        /// </summary>
        private void OnDestroy()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnPanelChanged -= UpdatePanelVisibility;
            }

            if (m_splashView != null)
            {
                m_splashView.Completed -= HandleSplashCompleted;
            }

            DOTween.Kill(transform, false);
        }
        #endregion

        #region UI 업데이트 로직 (Routing)
        /// <summary>
        /// [기능]: 요청된 패널 타입에 따라 패널들의 가시성을 업데이트합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-24
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 타이틀 진입 연출의 스플래시 대기 및 취소 흐름을 추가합니다.
        /// </summary>
        private void UpdatePanelVisibility(LobbyPanelType panelType)
        {
            Debug.Log($"[LobbyUIView] 패널 전환: {panelType}");

            if (panelType != LobbyPanelType.Title)
            {
                m_isTitleEntrancePending = false;
            }

            // 모든 패널 비활성화 (진짜 로딩 뷰는 별도로 관리될 수 있으므로 일단 제외)
            if (m_titlePanel != null) m_titlePanel.SetActive(false);
            if (m_lobbyMainPanel != null) m_lobbyMainPanel.SetActive(false);
            if (m_roomListPanel != null) m_roomListPanel.SetActive(false);
            if (m_createRoomPanel != null) m_createRoomPanel.SetActive(false);
            if (m_roomWaitingPanel != null) m_roomWaitingPanel.SetActive(false);

            // 지정된 패널 활성화 및 애니메이션
            switch (panelType)
            {
                case LobbyPanelType.Title:
                    if (m_titlePanel != null)
                    {
                        if (m_titleView != null)
                        {
                            m_titleView.PrepareEntranceState();
                        }

                        m_titlePanel.SetActive(true);
                        RequestTitleEntrance();
                    }
                    break;

                case LobbyPanelType.Main:
                    if (m_lobbyMainPanel != null) m_lobbyMainPanel.SetActive(true);
                    break;

                case LobbyPanelType.RoomList:
                    if (m_roomListPanel != null)
                    {
                        m_roomListPanel.SetActive(true);
                        PlayPanelBounceAnimation(m_roomListPanel);
                    }
                    break;

                case LobbyPanelType.CreateRoom:
                    if (m_createRoomPanel != null)
                    {
                        m_createRoomPanel.SetActive(true);
                        PlayPanelBounceAnimation(m_createRoomPanel);
                    }
                    break;

                case LobbyPanelType.RoomWaiting:
                    if (m_roomWaitingPanel != null)
                    {
                        if (m_roomWaitingView != null)
                        {
                            m_roomWaitingView.PrepareEntranceState();
                        }

                        m_roomWaitingPanel.SetActive(true);
                        m_roomWaitingView?.PlayEntrance();
                    }
                    break;
                
                case LobbyPanelType.Loading:
                    // 진짜 로딩 화면은 LobbyViewModel에서 전용 뷰모델을 통해 제어하거나, 
                    // 여기서 가시성만 처리할 수 있습니다. 
                    // 하지만 보통 로딩은 '위에 덮어씌우는' 형태이므로 다른 패널을 끄지 않을 수도 있습니다.
                    break;
            }
        }

        /// <summary>
        /// [기능]: 스플래시 완료 상태에 따라 타이틀 진입 연출을 즉시 재생하거나 완료 시점까지 대기합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-24
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 최초 타이틀 진입의 스플래시 완료 대기 상태를 관리합니다.
        /// </summary>
        private void RequestTitleEntrance()
        {
            if (m_titleView == null)
            {
                return;
            }

            if (m_splashView != null && !m_splashView.IsCompleted)
            {
                m_isTitleEntrancePending = true;
                return;
            }

            m_isTitleEntrancePending = false;
            m_titleView.PlayEntrance();
        }

        /// <summary>
        /// [기능]: 대기 중인 타이틀 패널이 활성 상태이면 스플래시 완료 후 진입 연출을 재생합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-24
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 스플래시 완료 이벤트와 타이틀 진입 연출을 연결합니다.
        /// </summary>
        private void HandleSplashCompleted()
        {
            if (!m_isTitleEntrancePending)
            {
                return;
            }

            m_isTitleEntrancePending = false;
            if (m_titlePanel != null && m_titlePanel.activeInHierarchy && m_titleView != null)
            {
                m_titleView.PlayEntrance();
            }
        }

        private void PlayPanelBounceAnimation(GameObject panel)
        {
            if (panel == null) return;
            panel.transform.DOKill(true);
            panel.transform.localScale = Vector3.zero;
            panel.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack);
        }
        #endregion
    }
}

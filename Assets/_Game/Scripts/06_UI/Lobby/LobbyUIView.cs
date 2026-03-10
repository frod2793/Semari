using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using Fusion;
using Cysharp.Threading.Tasks;
using VContainer;
using GW_Devpirot.Network;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [설명]: 로비 UI의 View 클래스입니다. ViewModel과 상호작용하여 UI를 업데이트합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class LobbyUIView : MonoBehaviour
    {
        #region 에디터 설정
        [Header("메인 메뉴 버튼")]
        [SerializeField] private Button m_matchingButton;
        [SerializeField] private Button m_hostButton;
        [SerializeField] private Button m_roomListButton;
        [SerializeField] private Button m_createRoomButton;
        [SerializeField] private Button m_settingsButton;

        [Header("패널")]
        [SerializeField] private GameObject m_mainPanel;
        [SerializeField] private GameObject m_roomListPanel;
        [SerializeField] private GameObject m_createRoomPanel;
        [SerializeField] private GameObject m_waitingRoomPanel;
        [SerializeField] private GameObject m_loadingPanel;
        [SerializeField] private SettingsView m_settingsUI;
        [SerializeField] private TextMeshProUGUI m_loadingText;

        [Header("방 목록 UI")]
        [SerializeField] private Transform m_sessionListContent;
        [SerializeField] private SessionEntryUI m_sessionEntryPrefab;
        [SerializeField] private Button m_closeListButton;

        [Header("방 생성 UI")]
        [SerializeField] private TMP_InputField m_roomNameInput;
        [SerializeField] private Button m_confirmCreateButton;
        [SerializeField] private Button m_cancelCreateButton;

        [Header("설정")]
        [SerializeField] private TMP_InputField m_nicknameInput;
        #endregion

        #region 내부 변수
        /// <summary>
        /// [설명]: 뷰와 연결된 뷰모델 인스턴스입니다.
        /// </summary>
        private LobbyViewModel m_viewModel;

        /// <summary>
        /// [설명]: 의존성 주입된 네트워크 매니저입니다.
        /// </summary>
        [Inject] private NetworkManager m_networkManagerInjected;

        /// <summary>
        /// [설명]: 로딩 애니메이션 취소 토큰입니다.
        /// </summary>
        private System.Threading.CancellationTokenSource m_loadingCts;
        
        /// <summary>
        /// [설명]: 세션 항목 풀링을 위한 큐입니다.
        /// </summary>
        private Queue<SessionEntryUI> m_entryPool = new Queue<SessionEntryUI>();

        /// <summary>
        /// [설명]: 현재 활성화된 세션 UI 항목 리스트입니다.
        /// </summary>
        private List<SessionEntryUI> m_activeEntries = new List<SessionEntryUI>();
        #endregion

        #region 초기화 및 바인딩 로직
        /// <summary>
        /// [설명]: VContainer 의존성 주입 후 호출됩니다.
        /// </summary>
        [Inject]
        public void Construct(NetworkManager networkManager)
        {
            m_networkManagerInjected = networkManager;
            m_viewModel = new LobbyViewModel(m_networkManagerInjected);
            
            // ViewModel 이벤트 바인딩
            m_viewModel.OnPanelChanged += UpdatePanelVisibility;
            m_viewModel.OnSessionListUpdated += UpdateSessionListUI;
            m_viewModel.OnNicknameChanged += UpdateNicknameUI;
            m_viewModel.OnLoadingStateChanged += HandleLoadingState;
        }

        private void Awake()
        {
            // [Refactor]: VContainer Construct에서 초기화되므로 Awake 로직 제거
        }

        private void Start()
        {
            InitializeButtons();
            
            // 초기 닉네임 설정
            if (m_nicknameInput != null)
                m_nicknameInput.text = m_viewModel.CurrentNickname;
        }

        private void OnDestroy()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnPanelChanged -= UpdatePanelVisibility;
                m_viewModel.OnSessionListUpdated -= UpdateSessionListUI;
                m_viewModel.OnNicknameChanged -= UpdateNicknameUI;
                m_viewModel.OnLoadingStateChanged -= HandleLoadingState;
                m_viewModel.Dispose();
            }
            StopLoadingAnimation();
        }
        #endregion

        #region 비즈니스 로직
        /// <summary>
        /// [기능]: 버튼 클릭 이벤트를 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-11
        /// [마지막 수정 작성자]: Antigravity
        /// [수정 내용]: README 규칙에 따른 주석 업데이트
        /// </summary>
        private void InitializeButtons()
        {
            // 메인 메뉴
            m_matchingButton?.onClick.AddListener(() => OnButtonClick(m_matchingButton, m_viewModel.StartMatchmaking));
            m_hostButton?.onClick.AddListener(() => OnButtonClick(m_hostButton, m_viewModel.StartHostGame));
            
            m_roomListButton?.onClick.AddListener(() => 
                OnButtonClick(m_roomListButton, () => m_viewModel.ChangePanel(LobbyPanelType.RoomList)));
            
            m_createRoomButton?.onClick.AddListener(() => 
                OnButtonClick(m_createRoomButton, () => m_viewModel.ChangePanel(LobbyPanelType.CreateRoom)));
            
            m_settingsButton?.onClick.AddListener(() => 
                OnButtonClick(m_settingsButton, () => m_settingsUI?.OpenPanel()));

            // 서브 패널
            m_closeListButton?.onClick.AddListener(() => m_viewModel.ChangePanel(LobbyPanelType.Main));
            m_cancelCreateButton?.onClick.AddListener(() => m_viewModel.ChangePanel(LobbyPanelType.Main));
            
            m_confirmCreateButton?.onClick.AddListener(() => 
                OnButtonClick(m_confirmCreateButton, () => m_viewModel.CreateRoom(m_roomNameInput.text)));

            // 닉네임 입력
            m_nicknameInput?.onValueChanged.AddListener(m_viewModel.UpdateNickname);
        }

        private void OnButtonClick(Button button, System.Action action)
        {
            button.transform.DOPunchScale(Vector3.one * 0.1f, 0.2f, 10, 1)
                .OnComplete(() => action?.Invoke());
        }
        #endregion

        #region 공개 메서드
        private void UpdatePanelVisibility(LobbyPanelType panelType)
        {
            // 모든 패널 비활성화
            m_mainPanel?.SetActive(false);
            m_roomListPanel?.SetActive(false);
            m_createRoomPanel?.SetActive(false);
            m_waitingRoomPanel?.SetActive(false);
            m_loadingPanel?.SetActive(false); // 로딩 패널은 별도 제어지만 상태 초기화 차원

            // 선택된 패널 활성화
            switch (panelType)
            {
                case LobbyPanelType.Main:
                    m_mainPanel?.SetActive(true);
                    break;
                case LobbyPanelType.RoomList:
                    m_roomListPanel?.SetActive(true);
                    AnimatePanel(m_roomListPanel);
                    break;
                case LobbyPanelType.CreateRoom:
                    m_createRoomPanel?.SetActive(true);
                    AnimatePanel(m_createRoomPanel);
                    break;
                case LobbyPanelType.WaitingRoom:
                    m_waitingRoomPanel?.SetActive(true);
                    AnimatePanel(m_waitingRoomPanel);
                    break;
                case LobbyPanelType.Loading:
                    HandleLoadingState(true);
                    break;
            }
        }

        /// <summary>
        /// [기능]: 세션 목록 UI를 업데이트합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-11
        /// [마지막 수정 작성자]: Antigravity
        /// [수정 내용]: README 규칙에 따른 주석 업데이트
        /// </summary>
        private void UpdateSessionListUI(List<SessionInfo> sessions)
        {
            if (m_sessionListContent == null) return;

            // 1. 활성 항목 반환 (Object Pooling)
            foreach (var entry in m_activeEntries)
            {
                entry.gameObject.SetActive(false);
                m_entryPool.Enqueue(entry);
            }
            m_activeEntries.Clear();

            // 2. 항목 재사용 또는 생성
            foreach (var session in sessions)
            {
                if (session.IsVisible && session.IsOpen)
                {
                    SessionEntryUI entry = null;

                    if (m_entryPool.Count > 0)
                    {
                        entry = m_entryPool.Dequeue();
                        entry.gameObject.SetActive(true);
                        entry.transform.SetAsLastSibling();
                    }
                    else if (m_sessionEntryPrefab != null)
                    {
                        entry = Instantiate(m_sessionEntryPrefab, m_sessionListContent);
                    }

                    if (entry != null)
                    {
                        entry.Initialize(session, m_viewModel.JoinSession);
                        m_activeEntries.Add(entry);
                    }
                }
            }
        }

        private void UpdateNicknameUI(string nickname)
        {
            // 뷰모델 상태 반영 (Input field는 이미 업데이트 되었을 수 있음)
            if (m_nicknameInput != null && m_nicknameInput.text != nickname)
            {
                m_nicknameInput.text = nickname;
            }
        }

        private void HandleLoadingState(bool isLoading)
        {
            if (m_loadingPanel == null) return;

            m_loadingPanel.SetActive(isLoading);
            
            if (isLoading)
                PlayLoadingAnimation();
            else
                StopLoadingAnimation();
        }

        private void AnimatePanel(GameObject panel)
        {
            if (panel != null)
            {
                panel.transform.localScale = Vector3.zero;
                panel.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack);
            }
        }
        #endregion

        #region 내부 로직
        private void PlayLoadingAnimation()
        {
            if (m_loadingText == null) return;
            
            StopLoadingAnimation();
            m_loadingCts = new System.Threading.CancellationTokenSource();
            AnimateLoadingTextAsync(m_loadingCts.Token).Forget();
        }

        private void StopLoadingAnimation()
        {
            if (m_loadingCts != null)
            {
                m_loadingCts.Cancel();
                m_loadingCts.Dispose();
                m_loadingCts = null;
            }
        }

        private async UniTaskVoid AnimateLoadingTextAsync(System.Threading.CancellationToken token)
        {
            string baseText = "Connecting";
            int dotCount = 0;

            try
            {
                while (!token.IsCancellationRequested)
                {
                    m_loadingText.text = baseText + new string('.', dotCount);
                    dotCount = (dotCount + 1) % 4;
                    await UniTask.Delay(500, cancellationToken: token);
                }
            }
            catch (System.OperationCanceledException)
            {
                // 애니메이션 취소됨
            }
        }
        #endregion
    }
}

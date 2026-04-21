using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using Fusion;
using Cysharp.Threading.Tasks;
using VContainer;
using GW_Devpirot.Network;
using UnityEngine.Serialization;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 로비의 각 패널 가시성을 제어하고 사용자 입력을 ViewModel로 전달하는 최상위 View 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class LobbyUIView : MonoBehaviour
    {
        #region 에디터 설정
        [Header("타이틀 UI")]
        [SerializeField] private GameObject m_titlePanel;
        [SerializeField] private Button m_titlePlayButton;
        [SerializeField] private Button m_titleSettingsButton;
        [SerializeField] private Button m_titleExitButton;

        [Header("로비 메인 메뉴 버튼")]
        [SerializeField] private Button m_matchingButton;
        [SerializeField] private Button m_hostButton;
        [SerializeField] private Button m_roomListButton;
        [SerializeField] private Button m_createRoomButton;
        [SerializeField] private Button m_settingsButton;

        [Header("패널")]
        [SerializeField, FormerlySerializedAs("m_mainPanel")] private GameObject m_lobbyMainPanel;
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

        [Header("설정 및 닉네임")]
        [SerializeField] private TMP_InputField m_nicknameInput;
        [SerializeField] private bool m_initialTestMode = false;
        #endregion

        #region 내부 필드
        private LobbyViewModel m_viewModel;
        private System.Threading.CancellationTokenSource m_loadingCts;
        private Queue<SessionEntryUI> m_entryPool = new Queue<SessionEntryUI>();
        private List<SessionEntryUI> m_activeEntries = new List<SessionEntryUI>();
        #endregion

        #region 초기화 및 바인딩 로직
        /// <summary>
        /// [기능]: VContainer로부터 뷰모델을 주입받고 이벤트를 바인딩합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public virtual void Initialize(LobbyViewModel viewModel)
        {
            m_viewModel = viewModel;
            
            Debug.Log($"[LobbyUIView] Initialize 완료: ViewModel={(m_viewModel != null)}");

            // [설명]: 인스펙터에 설정된 초기 테스트 모드 값을 모델에 적용합니다.
            if (m_viewModel != null)
            {
                m_viewModel.UpdateTestMode(m_initialTestMode);
            }

            if (m_viewModel != null)
            {
                m_viewModel.OnPanelChanged += UpdatePanelVisibility;
                m_viewModel.OnSessionListUpdated += UpdateSessionListUI;
                m_viewModel.OnNicknameChanged += UpdateNicknameUI;
                m_viewModel.OnLoadingStateChanged += HandleLoadingState;

                // 초기 상태 동기화
                UpdatePanelVisibility(m_viewModel.CurrentPanel);
            }
        }
        
        /// <summary>
        /// [기능]: 커서 설정을 초기화하고 버튼 리스너를 등록합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Start()
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            InitializeButtons();
            
            if (m_nicknameInput != null && m_viewModel != null)
            {
                m_nicknameInput.text = m_viewModel.CurrentNickname;
            }
        }

        /// <summary>
        /// [기능]: 뷰 파괴 시 뷰모델 이벤트 구독을 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnPanelChanged -= UpdatePanelVisibility;
                m_viewModel.OnSessionListUpdated -= UpdateSessionListUI;
                m_viewModel.OnNicknameChanged -= UpdateNicknameUI;
                m_viewModel.OnLoadingStateChanged -= HandleLoadingState;
            }
            StopLoadingAnimation();
        }
        #endregion

        #region 버튼 핸들러 로직
        /// <summary>
        /// [기능]: 모든 UI 버튼의 클릭 이벤트를 연결합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void InitializeButtons()
        {
            if (m_viewModel == null) return;

            // 타이틀 버튼
            if (m_titlePlayButton != null)
            {
                m_titlePlayButton.onClick.AddListener(() => OnButtonClick(m_titlePlayButton, m_viewModel.EnterLobby));
            }

            if (m_titleSettingsButton != null)
            {
                m_titleSettingsButton.onClick.AddListener(() => 
                    OnButtonClick(m_titleSettingsButton, () => { if (m_settingsUI != null) m_settingsUI.OpenPanel(); }));
            }

            if (m_titleExitButton != null)
            {
                m_titleExitButton.onClick.AddListener(() => OnButtonClick(m_titleExitButton, m_viewModel.RequestExitGame));
            }

            // 로비 메인 메뉴 버튼
            if (m_matchingButton != null) 
            {
                m_matchingButton.onClick.AddListener(() => OnButtonClick(m_matchingButton, m_viewModel.StartMatchmaking));
            }

            if (m_hostButton != null) 
            {
                m_hostButton.onClick.AddListener(() => OnButtonClick(m_hostButton, m_viewModel.StartHostGame));
            }
            
            if (m_roomListButton != null)
            {
                m_roomListButton.onClick.AddListener(() => 
                    OnButtonClick(m_roomListButton, () => m_viewModel.ChangePanel(LobbyPanelType.RoomList)));
            }
            
            if (m_createRoomButton != null)
            {
                m_createRoomButton.onClick.AddListener(() => 
                    OnButtonClick(m_createRoomButton, () => m_viewModel.ChangePanel(LobbyPanelType.CreateRoom)));
            }
            
            if (m_settingsButton != null)
            {
                m_settingsButton.onClick.AddListener(() => 
                    OnButtonClick(m_settingsButton, () => { if (m_settingsUI != null) m_settingsUI.OpenPanel(); }));
            }

            // 서브 패널 제어 버튼
            if (m_closeListButton != null) 
            {
                m_closeListButton.onClick.AddListener(() => 
                {
                    if (m_viewModel != null)
                    {
                        m_viewModel.ChangePanel(LobbyPanelType.Main);
                    }
                });
            }

            if (m_cancelCreateButton != null) 
            {
                m_cancelCreateButton.onClick.AddListener(() => 
                {
                    if (m_viewModel != null)
                    {
                        m_viewModel.ChangePanel(LobbyPanelType.Main);
                    }
                });
            }
            
            if (m_confirmCreateButton != null)
            {
                m_confirmCreateButton.onClick.AddListener(() => 
                    OnButtonClick(m_confirmCreateButton, () => 
                    {
                        if (m_roomNameInput != null) m_viewModel.CreateRoom(m_roomNameInput.text);
                    }));
            }

            if (m_nicknameInput != null)
            {
                m_nicknameInput.onValueChanged.AddListener((value) => m_viewModel.UpdateNickname(value));
            }
        }

        /// <summary>
        /// [기능]: 버튼 클릭 시 스케일 연출을 재생하고 지정된 동작을 실행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnButtonClick(Button button, System.Action action)
        {
            if (button == null)
            {
                return;
            }

            button.transform.DOPunchScale(Vector3.one * 0.1f, 0.2f, 10, 1)
                .OnComplete(() => 
                {
                    if (action != null)
                    {
                        action.Invoke();
                    }
                });
        }
        #endregion

        #region UI 업데이트 로직 (View Logic)
        /// <summary>
        /// [기능]: 요청된 패널 타입에 따라 패널들의 가시성을 업데이트합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdatePanelVisibility(LobbyPanelType panelType)
        {
            Debug.Log($"[LobbyUIView] 패널 가시성 업데이트: {panelType}");
            // 모든 패널 기본 비활성화
            if (m_titlePanel != null) m_titlePanel.SetActive(false);
            if (m_lobbyMainPanel != null) m_lobbyMainPanel.SetActive(false);
            if (m_roomListPanel != null) m_roomListPanel.SetActive(false);
            if (m_createRoomPanel != null) m_createRoomPanel.SetActive(false);
            if (m_waitingRoomPanel != null) m_waitingRoomPanel.SetActive(false);
            if (m_loadingPanel != null) m_loadingPanel.SetActive(false);

            // 지정된 패널 활성화
            switch (panelType)
            {
                case LobbyPanelType.Title:
                    if (m_titlePanel != null) m_titlePanel.SetActive(true);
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

                case LobbyPanelType.WaitingRoom:
                    if (m_waitingRoomPanel != null)
                    {
                        m_waitingRoomPanel.SetActive(true);
                        PlayPanelBounceAnimation(m_waitingRoomPanel);
                    }
                    break;

                case LobbyPanelType.Loading:
                    HandleLoadingState(true);
                    break;
            }
        }

        /// <summary>
        /// [기능]: 세션 리스트 데이터를 기반으로 UI 리스트 항목을 갱신합니다. (오브젝트 풀링 사용)
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateSessionListUI(List<SessionInfo> sessions)
        {
            if (m_sessionListContent == null) return;

            foreach (var entry in m_activeEntries)
            {
                if (entry != null)
                {
                    entry.gameObject.SetActive(false);
                    m_entryPool.Enqueue(entry);
                }
            }
            m_activeEntries.Clear();

            if (sessions == null) return;

            foreach (var session in sessions)
            {
                if (session.IsVisible && session.IsOpen)
                {
                    SessionEntryUI entry = null;

                    if (m_entryPool.Count > 0)
                    {
                        entry = m_entryPool.Dequeue();
                        if (entry != null)
                        {
                            entry.gameObject.SetActive(true);
                            entry.transform.SetAsLastSibling();
                        }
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

        /// <summary>
        /// [기능]: 뷰모델의 닉네임 상태 변화에 따라 입력 필드의 텍스트를 업데이트합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateNicknameUI(string nickname)
        {
            if (m_nicknameInput != null && m_nicknameInput.text != nickname)
            {
                m_nicknameInput.text = nickname;
            }
        }

        /// <summary>
        /// [기능]: 로딩 상태에 따라 로딩 패널을 활성화/비활성화하고 애니메이션을 제어합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleLoadingState(bool isLoading)
        {
            if (m_loadingPanel == null) return;

            m_loadingPanel.SetActive(isLoading);
            
            if (isLoading)
            {
                PlayLoadingAnimation();
            }
            else
            {
                StopLoadingAnimation();
            }
        }
        #endregion

        #region 내부 연출 로직
        /// <summary>
        /// [기능]: 패널 활성화 시 팝업되는 바운스 애니메이션을 DOTween으로 재생합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void PlayPanelBounceAnimation(GameObject panel)
        {
            if (panel == null) return;

            panel.transform.localScale = Vector3.zero;
            panel.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack);
        }

        /// <summary>
        /// [기능]: 연결 중 텍스트 애니메이션 루프를 시작합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void PlayLoadingAnimation()
        {
            if (m_loadingText == null) return;
            
            StopLoadingAnimation();
            m_loadingCts = new System.Threading.CancellationTokenSource();
            AnimateLoadingTextAsync(m_loadingCts.Token).Forget();
        }

        /// <summary>
        /// [기능]: 로딩 텍스트 애니메이션을 중단하고 리소스를 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void StopLoadingAnimation()
        {
            if (m_loadingCts != null)
            {
                m_loadingCts.Cancel();
                m_loadingCts.Dispose();
                m_loadingCts = null;
            }
        }

        /// <summary>
        /// [기능]: "Connecting..." 텍스트의 점(.) 개수를 비동기적으로 변경하는 애니메이션 루프입니다.
        /// [작성자]: 윤승종
        /// </summary>
        private async UniTaskVoid AnimateLoadingTextAsync(System.Threading.CancellationToken token)
        {
            string baseText = "Connecting";
            int dotCount = 0;

            try
            {
                while (!token.IsCancellationRequested)
                {
                    if (m_loadingText != null)
                    {
                        m_loadingText.text = baseText + new string('.', dotCount);
                    }
                    dotCount = (dotCount + 1) % 4;
                    await UniTask.Delay(500, cancellationToken: token);
                }
            }
            catch (System.OperationCanceledException) { }
        }
        #endregion
    }
}

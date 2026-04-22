using System.Collections.Generic;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 일시 정지 메뉴 UI를 관리하며, 플레이어 리스트 및 사용자 입력을 처리합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PauseMenuView : MonoBehaviour
    {
        #region 에디터 설정
        [Header("패널 설정")]
        [SerializeField] private GameObject m_pausePanel;

        #region 버튼 설정
        [SerializeField] private Button m_resumeButton;
        [SerializeField] private Button m_settingsButton;
        [SerializeField] private Button m_quitButton;
        #endregion

        #region 플레이어 리스트 설정
        [SerializeField] private Transform m_playerListContent;
        [SerializeField] private GameObject m_playerListItemPrefab;
        #endregion
        #endregion

        #region 내부 필드
        private PauseMenuViewModel m_viewModel;
        private SettingsView m_settingsView;
        private Dictionary<PlayerRef, GameObject> m_playerListEntries = new Dictionary<PlayerRef, GameObject>();
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [기능]: 현재 퍼즈 패널이 활성화되어 있는지 여부를 반환합니다.
        /// </summary>
        public bool IsPanelOpen => m_pausePanel != null && m_pausePanel.activeSelf;
        #endregion

        #region 초기화 (DI)
        /// <summary>
        /// [기능]: VContainer로부터 뷰모델을 주입받습니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public void Construct(PauseMenuViewModel viewModel)
        {
            m_viewModel = viewModel;
        }

        /// <summary>
        /// [기능]: 설정 뷰를 프로퍼티 주입으로 받아 순환 의존성을 방지합니다.
        /// </summary>
        [Inject]
        public SettingsView SettingsViewInjected { get; set; }
        #endregion

        #region 유니티 생명주기
        /// <summary>
        /// [기능]: 뷰모델이 주입되어 있다면 초기화를 진행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Start()
        {
            if (m_viewModel != null)
            {
                Initialize(m_viewModel);
            }
        }

        /// <summary>
        /// [기능]: 뷰 파괴 시 데이터 바인딩을 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            UnbindViewModel();
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 퍼즈 메뉴의 활성화 상태를 토글합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ToggleMenu()
        {
            if (m_viewModel != null)
            {
                m_viewModel.TogglePause();
            }
        }

        /// <summary>
        /// [기능]: 뷰모델을 설정하고 데이터 바인딩을 수행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Initialize(PauseMenuViewModel viewModel)
        {
            m_viewModel = viewModel;
            BindViewModel();
            UpdateUIState(m_viewModel.IsPaused);
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [기능]: 뷰모델의 이벤트를 구독하고 버튼 리스너를 등록합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void BindViewModel()
        {
            if (m_viewModel == null) return;
            m_viewModel.OnPauseStateChanged += UpdateUIState;
            m_viewModel.OnPlayerListUpdated += RefreshPlayerListUI;

            if (m_resumeButton != null) m_resumeButton.onClick.AddListener(OnResumeButtonClicked);
            if (m_settingsButton != null) m_settingsButton.onClick.AddListener(OnSettingsButtonClicked);
            if (m_quitButton != null) m_quitButton.onClick.AddListener(OnQuitButtonClicked);
        }

        /// <summary>
        /// [기능]: 뷰모델 이벤트 구독 및 버튼 리스너 등록을 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UnbindViewModel()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnPauseStateChanged -= UpdateUIState;
                m_viewModel.OnPlayerListUpdated -= RefreshPlayerListUI;
                m_viewModel.Dispose();
            }
        }

        /// <summary>
        /// [기능]: 재개 버튼 클릭 시 뷰모델의 Resume 메서드를 호출합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnResumeButtonClicked() => m_viewModel.Resume();

        /// <summary>
        /// [기능]: 설정 버튼 클릭 시 설정 패널을 엽니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnSettingsButtonClicked() => SettingsViewInjected?.OpenPanel();

        /// <summary>
        /// [기능]: 종료 버튼 클릭 시 뷰모델의 QuitGame 메서드를 호출합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnQuitButtonClicked() => m_viewModel.QuitGame();

        /// <summary>
        /// [기능]: 요청된 퍼즈 상태에 따라 UI 가시성과 커서 상태를 업데이트합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateUIState(bool isPaused)
        {
            if (m_pausePanel == null) return;

            m_pausePanel.SetActive(isPaused);

            if (isPaused)
            {
                RefreshPlayerListUI();
                
                // 마우스 포인터 활성화 및 조작 모드 변경
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;

                // 버튼 강제 포커싱 (UI 조작 환경 확보)
                if (m_resumeButton != null) m_resumeButton.Select();
            }
            else
            {
                // 퍼즈 창이 닫힐 때 설정창이 열려 있지 않다면 다시 마우스 포인터 비활성화
                bool isSettingsOpen = SettingsViewInjected != null && SettingsViewInjected.IsPanelOpen;
                if (!isSettingsOpen)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        /// <summary>
        /// [기능]: 인게임 플레이어 리스트 정보를 기반으로 UI 리스트 항목을 갱신합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void RefreshPlayerListUI()
        {
            if (m_playerListContent == null || m_playerListItemPrefab == null || m_viewModel == null) return;

            var playersInModel = new HashSet<PlayerRef>();
            foreach (var info in m_viewModel.PlayerList)
            {
                playersInModel.Add(info.PlayerRef);
            }

            List<PlayerRef> toRemove = new List<PlayerRef>();
            foreach (var kvp in m_playerListEntries)
            {
                if (!playersInModel.Contains(kvp.Key))
                {
                    toRemove.Add(kvp.Key);
                }
            }

            foreach (var playerRef in toRemove)
            {
                if (m_playerListEntries.TryGetValue(playerRef, out GameObject entry))
                {
                    if (entry != null)
                    {
                        Destroy(entry);
                    }
                    m_playerListEntries.Remove(playerRef);
                }
            }

            foreach (var info in m_viewModel.PlayerList)
            {
                if (!m_playerListEntries.ContainsKey(info.PlayerRef))
                {
                    GameObject entry = Instantiate(m_playerListItemPrefab, m_playerListContent);
                    m_playerListEntries.Add(info.PlayerRef, entry);
                }
                UpdateEntryText(info, m_playerListEntries[info.PlayerRef]);
            }
        }

        /// <summary>
        /// [기능]: 개별 플레이어 리스트 항목의 텍스트를 업데이트합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateEntryText(InGamePlayerInfo info, GameObject entry)
        {
            if (entry == null) return;
            string displayName = info.Nickname + (info.IsLocal ? " (You)" : "");
            var tmpText = entry.GetComponentInChildren<TMP_Text>();
            if (tmpText != null) 
            {
                tmpText.text = displayName;
            }
        }
        #endregion
    }
}

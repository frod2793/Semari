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
        private bool m_isInitialized = false;
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 현재 퍼즈 패널이 활성화되어 있는지 여부를 반환합니다.
        /// </summary>
        public bool IsPanelOpen => m_pausePanel != null && m_pausePanel.activeSelf;
        #endregion

        #region 초기화 (DI)
        [Inject]
        public void Construct(PauseMenuViewModel viewModel, SettingsView settingsView)
        {
            m_viewModel = viewModel;
            m_settingsView = settingsView;
        }
        #endregion

        #region 유니티 생명주기
        private void Start()
        {
            if (m_viewModel != null) Initialize(m_viewModel);
        }

        private void OnDestroy()
        {
            UnbindViewModel();
        }
        #endregion

        #region 공개 메서드
        public void ToggleMenu()
        {
            if (m_viewModel != null) m_viewModel.TogglePause();
        }

        public void Initialize(PauseMenuViewModel viewModel)
        {
            m_viewModel = viewModel;
            BindViewModel();
            UpdateUIState(m_viewModel.IsPaused);
            m_isInitialized = true;
        }
        #endregion

        #region 내부 로직
        private void BindViewModel()
        {
            if (m_viewModel == null) return;
            m_viewModel.OnPauseStateChanged += UpdateUIState;
            m_viewModel.OnPlayerListUpdated += RefreshPlayerListUI;

            if (m_resumeButton != null) m_resumeButton.onClick.AddListener(OnResumeButtonClicked);
            if (m_settingsButton != null) m_settingsButton.onClick.AddListener(OnSettingsButtonClicked);
            if (m_quitButton != null) m_quitButton.onClick.AddListener(OnQuitButtonClicked);
        }

        private void UnbindViewModel()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnPauseStateChanged -= UpdateUIState;
                m_viewModel.OnPlayerListUpdated -= RefreshPlayerListUI;
                m_viewModel.Dispose();
            }
        }

        private void OnResumeButtonClicked() => m_viewModel.Resume();
        private void OnSettingsButtonClicked() => m_settingsView?.OpenPanel();
        private void OnQuitButtonClicked() => m_viewModel.QuitGame();

        private void UpdateUIState(bool isPaused)
        {
            if (m_pausePanel == null) return;

            m_pausePanel.SetActive(isPaused);

            if (isPaused)
            {
                RefreshPlayerListUI();
                
                // [설명]: 마우스 포인터 활성화 및 조작 모드 변경
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;

                // [설명]: 버튼 강제 포커싱 (UI 조작 환경 확보)
                if (m_resumeButton != null) m_resumeButton.Select();
            }
            else
            {
                // [설명]: 퍼즈 창이 닫힐 때 설정창이 열려 있지 않다면 다시 마우스 포인터 비활성화
                bool isSettingsOpen = m_settingsView != null && m_settingsView.IsPanelOpen;
                if (!isSettingsOpen)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }

        private void RefreshPlayerListUI()
        {
            if (m_playerListContent == null || m_playerListItemPrefab == null || m_viewModel == null) return;

            var playersInModel = new HashSet<PlayerRef>();
            foreach (var info in m_viewModel.PlayerList) playersInModel.Add(info.PlayerRef);

            List<PlayerRef> toRemove = new List<PlayerRef>();
            foreach (var kvp in m_playerListEntries)
            {
                if (!playersInModel.Contains(kvp.Key)) toRemove.Add(kvp.Key);
            }

            foreach (var playerRef in toRemove)
            {
                if (m_playerListEntries.TryGetValue(playerRef, out GameObject entry))
                {
                    if (entry != null) Destroy(entry);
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

        private void UpdateEntryText(InGamePlayerInfo info, GameObject entry)
        {
            if (entry == null) return;
            string displayName = info.Nickname + (info.IsLocal ? " (You)" : "");
            var tmpText = entry.GetComponentInChildren<TMP_Text>();
            if (tmpText != null) tmpText.text = displayName;
        }
        #endregion
    }
}

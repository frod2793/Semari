using System.Collections.Generic;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 일시 정지 메뉴 UI를 관리하며, 플레이어 리스트 및 사용자 입력을 처리합니다. (인게임 서브 뷰)
    /// [작성자]: 윤승종
    /// </summary>
    public class PauseMenuView : InGameSubViewBase<PauseMenuViewModel>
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
        private SettingsView m_settingsView;
        private Dictionary<PlayerRef, GameObject> m_playerListEntries = new Dictionary<PlayerRef, GameObject>();
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [기능]: 현재 퍼즈 패널이 활성화되어 있는지 여부를 반환합니다.
        /// </summary>
        public bool IsPanelOpen => m_pausePanel != null && m_pausePanel.activeSelf;
        #endregion

        #region 초기화
        /// <summary>
        /// [기능]: 설정 뷰를 주입받아 초기화 시 활용합니다.
        /// </summary>
        public void SetSettingsView(SettingsView settingsView)
        {
            m_settingsView = settingsView;
        }

        public override void Initialize(PauseMenuViewModel viewModel)
        {
            if (m_isInitialized) return;

            m_viewModel = viewModel;
            
            // 초기 상태: 패널 끄기
            if (m_pausePanel != null) m_pausePanel.SetActive(false);

            base.Initialize();
        }

        protected override void BindEvents()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnPauseStateChanged += OnPauseStateChanged;
                m_viewModel.OnPlayerListUpdated += RefreshPlayerList;

                // [Fix]: 초기화 시점에 현재 상태 반영
                OnPauseStateChanged(m_viewModel.IsPaused);
            }

            if (m_resumeButton != null) m_resumeButton.onClick.AddListener(func_ToggleMenu);
            if (m_settingsButton != null) m_settingsButton.onClick.AddListener(func_OnSettingsClicked);
            if (m_quitButton != null) m_quitButton.onClick.AddListener(func_OnQuitClicked);
        }

        protected override void UnbindEvents()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnPauseStateChanged -= OnPauseStateChanged;
                m_viewModel.OnPlayerListUpdated -= RefreshPlayerList;
            }

            if (m_resumeButton != null) m_resumeButton.onClick.RemoveListener(func_ToggleMenu);
            if (m_settingsButton != null) m_settingsButton.onClick.RemoveListener(func_OnSettingsClicked);
            if (m_quitButton != null) m_quitButton.onClick.RemoveListener(func_OnQuitClicked);
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 퍼즈 메뉴의 활성화 상태를 토글합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 명명 표준(func_ 접두사)에 맞게 변경
        /// </summary>
        public void func_ToggleMenu()
        {
            if (m_viewModel != null)
            {
                m_viewModel.TogglePause();
            }
        }
        #endregion

        #region 내부 로직 (이벤트 핸들러)
        private void OnPauseStateChanged(bool isPaused)
        {
            if (m_pausePanel != null)
            {
                m_pausePanel.SetActive(isPaused);
            }

            // [Note]: 커서 락/언락은 보통 인게임 시스템에서 처리하거나 여기서 보조할 수 있습니다.
            if (isPaused)
            {
                RefreshPlayerList();
            }
        }

        /// <summary>
        /// [기능]: 설정 버튼 클릭 시 설정 패널을 엽니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// </summary>
        public void func_OnSettingsClicked()
        {
            if (m_settingsView != null)
            {
                m_settingsView.OpenPanel();
            }
        }

        /// <summary>
        /// [기능]: 종료 버튼 클릭 시 게임 나가기를 처리합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// </summary>
        public void func_OnQuitClicked()
        {
            if (m_viewModel != null)
            {
                m_viewModel.QuitGame();
            }
        }
        #endregion

        #region 플레이어 리스트 관리
        public void RefreshPlayerList()
        {
            if (m_viewModel == null || m_playerListContent == null || m_playerListItemPrefab == null) return;

            var playerList = m_viewModel.PlayerList;
            var activeRefs = new HashSet<PlayerRef>();

            // 1. 새로운 플레이어 추가 및 기존 플레이어 갱신
            foreach (var info in playerList)
            {
                activeRefs.Add(info.PlayerRef);
                UpdatePlayerEntry(info);
            }

            // 2. 나간 플레이어 제거
            var toRemove = new List<PlayerRef>();
            foreach (var entry in m_playerListEntries)
            {
                if (!activeRefs.Contains(entry.Key))
                {
                    toRemove.Add(entry.Key);
                }
            }

            foreach (var pRef in toRemove)
            {
                if (m_playerListEntries.TryGetValue(pRef, out GameObject entry))
                {
                    Destroy(entry);
                    m_playerListEntries.Remove(pRef);
                }
            }
        }

        private void UpdatePlayerEntry(InGamePlayerInfo info)
        {
            if (!m_playerListEntries.TryGetValue(info.PlayerRef, out GameObject entry))
            {
                entry = Instantiate(m_playerListItemPrefab, m_playerListContent);
                m_playerListEntries.Add(info.PlayerRef, entry);
            }

            if (entry != null)
            {
                var text = entry.GetComponentInChildren<TextMeshProUGUI>();
                if (text != null)
                {
                    text.text = info.IsLocal ? $"{info.Nickname} (You)" : info.Nickname;
                }
            }
        }
        #endregion
    }
}

using System.Collections.Generic;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using GW_Devpirot.Network;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 인게임 UI의 View 역할을 담당하며, ViewModel과 데이터를 바인딩합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InGameUIView : MonoBehaviour
    {
        #region UI 참조 (Inspector)
        
        [Header("상태 패널")]
        [SerializeField] private GameObject m_playerListPanel;
        [SerializeField] private Transform m_playerListContent;
        [SerializeField] private GameObject m_playerListItemPrefab;

        [Header("버튼")]
        [SerializeField] private Button m_leaveButton;
        [SerializeField] private Button m_toggleListButton;
        [SerializeField] private Button m_settingsButton;

        [Header("연관 UI")]
        [SerializeField] private SettingsView m_settingsUI;
        
        #endregion

        #region 내부 필드 (Private Fields)
        
        private InGameViewModel m_viewModel;
        private NetworkManager m_networkManagerInjected;
        private Dictionary<PlayerRef, GameObject> m_playerListEntries = new Dictionary<PlayerRef, GameObject>();
        
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        
        /// <summary>
        /// [기능]: Awake 메서드입니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-11
        /// [마지막 수정 작성자]: Antigravity
        /// [수정 내용]: README 규칙에 따른 주석 업데이트
        /// </summary>
        /// <summary>
        /// [설명]: VContainer에서 의존성이 주입된 후 호출됩니다.
        /// </summary>
        [Inject]
        public void Construct(NetworkManager networkManager)
        {
            m_networkManagerInjected = networkManager;
            
            // ViewModel 초기화 (주입된 객체 전달)
            m_viewModel = new InGameViewModel(m_networkManagerInjected);

            // ViewModel 이벤트 구독 (Data Binding)
            m_viewModel.OnPlayerListToggleStateChanged += HandlePlayerListToggle;
            m_viewModel.OnPlayerListUpdated += RefreshPlayerListUI;
        }

        private void Awake()
        {
            // [Refactor]: VContainer [Inject]에 의해 Construct에서 초기화되므로 Awake 로직 제거
        }

        /// <summary>
        /// [기능]: Start 메서드입니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-11
        /// [마지막 수정 작성자]: Antigravity
        /// [수정 내용]: README 규칙에 따른 주석 업데이트
        /// </summary>
        private void Start()
        {
            if (m_viewModel == null)
            {
                Debug.LogError("[InGameUIView] ViewModel이 초기화되지 않았습니다. VContainer LifetimeScope 등록을 확인하세요.");
                return;
            }

            // 버튼 이벤트 연결
            if (m_leaveButton != null) m_leaveButton.onClick.AddListener(m_viewModel.LeaveGame);
            if (m_toggleListButton != null) m_toggleListButton.onClick.AddListener(m_viewModel.TogglePlayerList);
            if (m_settingsButton != null) m_settingsButton.onClick.AddListener(OnSettingsClicked);

            // 초기 UI 갱신
            RefreshPlayerListUI();
        }

        /// <summary>
        /// [기능]: Update 메서드입니다. New Input System의 Keyboard polling을 사용하여 UI 토글을 처리합니다.
        /// </summary>
        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
            {
                Debug.Log("[UI] Tab Key Detected via Polling");
                m_viewModel.TogglePlayerList();
            }
        }

        /// <summary>
        /// [기능]: OnDestroy 메서드입니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            // 이벤트 구독 해제 및 메모리 정리
            if (m_viewModel != null)
            {
                m_viewModel.OnPlayerListToggleStateChanged -= HandlePlayerListToggle;
                m_viewModel.OnPlayerListUpdated -= RefreshPlayerListUI;
                m_viewModel.Dispose();
            }

            if (m_leaveButton != null) m_leaveButton.onClick.RemoveListener(m_viewModel.LeaveGame);
            if (m_toggleListButton != null) m_toggleListButton.onClick.RemoveListener(m_viewModel.TogglePlayerList);
            if (m_settingsButton != null) m_settingsButton.onClick.RemoveListener(OnSettingsClicked);
        }
        
        #endregion

        #region 이벤트 핸들러 (Event Handlers)
        
        /// <summary>
        /// [기능]: 플레이어 리스트 토글 상태 변경 핸들러입니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="isActive">활성화 상태</param>
        private void HandlePlayerListToggle(bool isActive)
        {
            if (m_playerListPanel != null)
            {
                m_playerListPanel.SetActive(isActive);
                if (isActive) m_viewModel.RefreshPlayerList();

                SetCursorAndInputState(isActive);
            }
        }

        /// <summary>
        /// [기능]: 플레이어 리스트 UI를 갱신합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void RefreshPlayerListUI()
        {
            if (m_playerListContent == null || m_playerListItemPrefab == null) return;

            // 기존 항목 중 제거된 플레이어 처리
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
                    Destroy(entry);
                    m_playerListEntries.Remove(playerRef);
                }
            }

            // 새로운 플레이어 추가 및 기존 플레이어 텍스트 업데이트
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
        /// [기능]: 항목 텍스트를 업데이트합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="info">플레이어 정보</param>
        /// <param name="entry">항목 게임 오브젝트</param>
        private void UpdateEntryText(InGamePlayerInfo info, GameObject entry)
        {
            string displayName = info.Nickname;
            if (info.IsLocal) displayName += " (You)";

            var tmpText = entry.GetComponentInChildren<TMP_Text>();
            if (tmpText != null)
            {
                tmpText.text = displayName;
            }
            else
            {
                var legacyText = entry.GetComponentInChildren<Text>();
                if (legacyText != null) legacyText.text = displayName;
            }
        }

        /// <summary>
        /// [기능]: 설정 버튼 클릭 핸들러입니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnSettingsClicked()
        {
            if (m_settingsUI != null) m_settingsUI.OpenPanel();
        }

        /// <summary>
        /// [기능]: 커서 및 입력 상태를 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="isOpen">열림 상태</param>
        private void SetCursorAndInputState(bool isOpen)
        {
            // 커서 제어
            if (isOpen)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                bool settingsOpen = (m_settingsUI != null && m_settingsUI.gameObject.activeInHierarchy);
                if (!settingsOpen)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }

            // 입력 제어
            if (m_networkManagerInjected != null && m_networkManagerInjected.LocalInput != null)
            {
                var starterInput = m_networkManagerInjected.LocalInput;
                var playerInputComponent = starterInput.GetComponent<PlayerInput>();

                if (isOpen)
                {
                    if (playerInputComponent != null) playerInputComponent.DeactivateInput();
                    
                    // 입력값 초기화
                    starterInput.MoveInput = Vector2.zero;
                    starterInput.LookInput = Vector2.zero;
                    starterInput.JumpInput = false;
                    starterInput.SprintInput = false;
                    starterInput.CursorInputForLook = false;
                }
                else
                {
                    if (playerInputComponent != null) playerInputComponent.ActivateInput();
                    starterInput.CursorInputForLook = true;
                }
            }
        }
        
        #endregion

        #region 공개 메서드 (Public Methods)
        
        /// <summary>
        /// [기능]: 플레이어 리스트가 활성화되었는지 확인합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <returns>활성화 상태</returns>
        public bool IsPlayerListActive() 
        {
            if (m_viewModel == null) return false;
            return m_viewModel.IsPlayerListActive;
        }
        
        /// <summary>
        /// [기능]: 플레이어 이름을 갱신합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void RefreshPlayerNames() => m_viewModel.RefreshPlayerList();
        
        #endregion
    }
}
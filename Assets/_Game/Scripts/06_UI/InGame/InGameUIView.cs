using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VContainer;
using GW_Devpirot.Network;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 인게임의 모든 UI 패널(HUD, 메뉴, 설정 등)을 중앙에서 관리하고 의존성을 분배하는 라우터 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InGameUIView : MonoBehaviour
    {
        #region 에디터 설정 - 하위 뷰어
        [Header("인게임 하위 뷰어 (Sub-Views)")]
        [SerializeField] private InventoryUI m_inventoryUI;
        [SerializeField] private InteractionUI m_interactionUI;
        [SerializeField] private PauseMenuView m_pauseMenuView;
        [SerializeField] private SettingsView m_settingsView;
        #endregion

        #region 에디터 설정 - 공통 버튼
        [Header("공통 컨트롤")]
        [SerializeField] private Button m_togglePauseButton;
        [SerializeField] private Button m_settingsButton;
        #endregion

        #region 내부 필드
        private InventoryViewModel m_inventoryViewModel;
        private InteractionViewModel m_interactionViewModel;
        private PauseMenuViewModel m_pauseMenuViewModel;
        #endregion

        #region 초기화 (DI)
        /// <summary>
        /// [기능]: VContainer로부터 필요한 모든 뷰모델을 주입받고 하위 뷰어들을 초기화합니다.
        /// </summary>
        [Inject]
        public void Construct(
            InventoryViewModel inventoryViewModel,
            InteractionViewModel interactionViewModel,
            PauseMenuViewModel pauseMenuViewModel,
            SettingsView settingsView) // SettingsView는 MonoBehaviour이므로 직접 주입 가능
        {
            m_inventoryViewModel = inventoryViewModel;
            m_interactionViewModel = interactionViewModel;
            m_pauseMenuViewModel = pauseMenuViewModel;
            m_settingsView = settingsView;

            Debug.Log("[InGameUIView] 모든 뷰모델 및 하위 뷰 참조 주입 완료. 초기화 시작...");
            
            InitializeSubViews();
        }

        private void InitializeSubViews()
        {
            // 하위 뷰어들에게 각각의 전용 뷰모델 분배
            if (m_inventoryUI != null) m_inventoryUI.Initialize(m_inventoryViewModel);
            if (m_interactionUI != null) m_interactionUI.Initialize(m_interactionViewModel);
            if (m_pauseMenuView != null)
            {
                m_pauseMenuView.SetSettingsView(m_settingsView);
                m_pauseMenuView.Initialize(m_pauseMenuViewModel);
            }

            // [Note]: SettingsView는 내부적으로 스스로 초기화하거나 InGameUIView에서 관리할 수 있습니다.
            // 현재는 기존 로직 유지를 위해 참조만 보유합니다.
        }
        #endregion

        #region 유니티 생명주기
        private void Start()
        {
            if (m_togglePauseButton != null) 
                m_togglePauseButton.onClick.AddListener(OnTogglePauseClicked);
                
            if (m_settingsButton != null) 
                m_settingsButton.onClick.AddListener(OnSettingsClicked);
        }

        private void Update()
        {
            // [설명]: ESC 키로 일시 정지 메뉴 토글 (설정창이 닫혀 있을 때만)
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                bool isSettingsOpen = m_settingsView != null && m_settingsView.IsPanelOpen;
                if (!isSettingsOpen)
                {
                    OnTogglePauseClicked();
                }
                else
                {
                    // 설정창이 열려있다면 설정창을 닫음 (SettingsView 내부 Update에서 처리 중이므로 보조만 함)
                }
            }
        }

        private void OnDestroy()
        {
            if (m_togglePauseButton != null) 
                m_togglePauseButton.onClick.RemoveListener(OnTogglePauseClicked);
                
            if (m_settingsButton != null) 
                m_settingsButton.onClick.RemoveListener(OnSettingsClicked);
        }
        #endregion

        #region UI 제어 로직 (Routing)
        private void OnTogglePauseClicked()
        {
            if (m_pauseMenuView != null) m_pauseMenuView.ToggleMenu();
        }

        private void OnSettingsClicked()
        {
            if (m_settingsView != null) m_settingsView.OpenPanel();
        }
        #endregion
    }
}

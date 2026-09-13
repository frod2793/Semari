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
        #region UI 참조 (Inspector)
        [Header("인게임 하위 뷰어 (Sub-Views)")]
        [SerializeField] private InventoryUI m_inventoryUI;
        [SerializeField] private InteractionUI m_interactionUI;
        [SerializeField] private PauseMenuView m_pauseMenuView;
        [SerializeField] private SettingsView m_settingsView;

        [Header("공통 컨트롤")]
        [SerializeField] private Button m_togglePauseButton;
        [SerializeField] private Button m_settingsButton;
        #endregion

        #region 내부 필드 (Private Fields)
        private InventoryViewModel m_inventoryViewModel;
        private InteractionViewModel m_interactionViewModel;
        private PauseMenuViewModel m_pauseMenuViewModel;
        private PauseMenuLogic m_pauseMenuLogic;
        #endregion

        #region 초기화 (Initialization)
        /// <summary>
        /// [기능]: VContainer로부터 필요한 모든 뷰모델을 주입받고 하위 뷰어들을 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        /// <param name="inventoryViewModel">인벤토리 뷰모델</param>
        /// <param name="interactionViewModel">상호작용 뷰모델</param>
        /// <param name="pauseMenuViewModel">일시정지 메뉴 뷰모델</param>
        /// <param name="settingsView">설정창 뷰 컴포넌트</param>
        [Inject]
        public void Construct(
            InventoryViewModel inventoryViewModel,
            InteractionViewModel interactionViewModel,
            PauseMenuViewModel pauseMenuViewModel,
            SettingsView settingsView,
            PauseMenuLogic pauseMenuLogic = null)
        {
            m_inventoryViewModel = inventoryViewModel;
            m_interactionViewModel = interactionViewModel;
            m_pauseMenuViewModel = pauseMenuViewModel;
            m_settingsView = settingsView;
            m_pauseMenuLogic = pauseMenuLogic;

            Debug.Log("[InGameUIView] 모든 뷰모델 및 하위 뷰 참조 주입 완료. 초기화 시작...");
            
            InitializeSubViews();
        }

        /// <summary>
        /// [기능]: 하위 서브 UI 뷰들에 각각의 전용 뷰모델 및 설정을 전달하여 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중괄호 생략 복구
        /// </summary>
        private void InitializeSubViews()
        {
            if (m_inventoryUI != null)
            {
                m_inventoryUI.Initialize(m_inventoryViewModel);
            }

            if (m_interactionUI != null)
            {
                m_interactionUI.Initialize(m_interactionViewModel);
            }

            if (m_pauseMenuView != null)
            {
                m_pauseMenuView.SetSettingsView(m_settingsView);
                m_pauseMenuView.Initialize(m_pauseMenuViewModel);
            }
        }
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        /// <summary>
        /// [기능]: 버튼 클릭 리스너를 바인딩합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중괄호 생략 복구
        /// </summary>
        private void Start()
        {
            if (m_togglePauseButton != null)
            {
                m_togglePauseButton.onClick.AddListener(func_OnTogglePauseClicked);
            }
                
            if (m_settingsButton != null)
            {
                m_settingsButton.onClick.AddListener(func_OnSettingsClicked);
            }
        }

        /// <summary>
        /// [기능]: ESC 키 입력을 감지하여 일시정지 패널을 토글시킵니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private void Update()
        {
            if (m_pauseMenuLogic != null && m_pauseMenuLogic.IsResultInputBlocked)
            {
                if (m_settingsView != null && m_settingsView.IsPanelOpen)
                {
                    m_settingsView.ClosePanel();
                }
                return;
            }
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                bool isSettingsOpen = m_settingsView != null && m_settingsView.IsPanelOpen;
                if (!isSettingsOpen)
                {
                    func_OnTogglePauseClicked();
                }
            }
        }

        /// <summary>
        /// [기능]: 오브젝트 파괴 시 버튼 이벤트 리스너 해제를 수행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중괄호 생략 복구
        /// </summary>
        private void OnDestroy()
        {
            if (m_togglePauseButton != null)
            {
                m_togglePauseButton.onClick.RemoveListener(func_OnTogglePauseClicked);
            }
                
            if (m_settingsButton != null)
            {
                m_settingsButton.onClick.RemoveListener(func_OnSettingsClicked);
            }
        }
        #endregion

        #region UI 제어 로직 (Routing)
        /// <summary>
        /// [기능]: 일시정지 메뉴 열기/닫기를 요청합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 명명 표준(func_ 접두사)에 맞게 변경
        /// </summary>
        public void func_OnTogglePauseClicked()
        {
            if (m_pauseMenuLogic != null && m_pauseMenuLogic.IsResultInputBlocked)
            {
                return;
            }
            if (m_pauseMenuView != null)
            {
                m_pauseMenuView.func_ToggleMenu();
            }
        }

        /// <summary>
        /// [기능]: 설정창 UI 패널을 활성화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 명명 표준(func_ 접두사)에 맞게 변경
        /// </summary>
        public void func_OnSettingsClicked()
        {
            if (m_pauseMenuLogic != null && m_pauseMenuLogic.IsResultInputBlocked)
            {
                return;
            }
            if (m_settingsView != null)
            {
                m_settingsView.OpenPanel();
            }
        }
        #endregion
    }
}

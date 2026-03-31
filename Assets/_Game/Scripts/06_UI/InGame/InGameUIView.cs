using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Serialization;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 인게임 HUD 및 기본 UI 제어를 담당합니다. 
    /// </summary>
    public class InGameUIView : MonoBehaviour
    {
        #region 에디터 설정
        [Header("버튼 및 컨트롤")]
        [SerializeField] private Button m_togglePauseButton;
        [SerializeField] private Button m_settingsButton;
        #endregion

        #region 내부 필드
        private PauseMenuView m_pauseMenuView;
        private SettingsView m_settingsView;
        #endregion

        #region 초기화 (DI)
        [Inject]
        public void Construct(PauseMenuView pauseMenuView, SettingsView settingsView)
        {
            m_pauseMenuView = pauseMenuView;
            m_settingsView = settingsView;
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

        #region 내부 로직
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

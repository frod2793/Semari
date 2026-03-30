using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Serialization;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 인게임 HUD 및 기본 UI 제어를 담당합니다. 
    /// 기존의 플레이어 리스트 및 일시 정지 로직은 PauseMenuView로 이관되었습니다.
    /// [작성자]: 윤승종 (Updated by Gemini)
    /// </summary>
    public class InGameUIView : MonoBehaviour
    {
        #region UI 참조 (Inspector)
        [Header("버튼 및 컨트롤")]
        [FormerlySerializedAs("m_toggleListButton")]
        [SerializeField] private Button m_togglePauseButton; // 기존 m_toggleListButton 역할을 수행
        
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
            // 버튼 이벤트 연결
            if (m_togglePauseButton != null) 
                m_togglePauseButton.onClick.AddListener(OnTogglePauseClicked);
                
            if (m_settingsButton != null) 
                m_settingsButton.onClick.AddListener(OnSettingsClicked);
        }

        private void Update()
        {
            // TAB 키로 일시 정지(플레이어 리스트) 토글 (PC 대응)
            if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
            {
                OnTogglePauseClicked();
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
            if (m_pauseMenuView != null)
            {
                m_pauseMenuView.ToggleMenu();
            }
        }

        private void OnSettingsClicked()
        {
            if (m_settingsView != null)
            {
                if (m_settingsView != null) m_settingsView.OpenPanel();
            }
        }
        #endregion
    }
}
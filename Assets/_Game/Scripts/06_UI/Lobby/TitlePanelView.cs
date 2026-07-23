using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 로비 타이틀 화면의 UI 상호작용을 담당하는 뷰 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class TitlePanelView : LobbySubViewBase
    {
        [Header("타이틀 UI 요소")]
        [SerializeField] private Button m_titlePlayButton;
        [SerializeField] private Button m_titleSettingsButton;
        [FormerlySerializedAs("m_titleExitButton")]
        [SerializeField] private Button m_titleGuideButton;
        [SerializeField] private SettingsView m_settingsUI;
        [SerializeField] private GameObject m_guidePanel;
        [SerializeField] private Button m_guideCloseButton;

        protected override void BindEvents()
        {
            if (m_titlePlayButton != null)
                m_titlePlayButton.onClick.AddListener(() => OnButtonClick(m_titlePlayButton, m_viewModel.EnterLobby));

            if (m_titleSettingsButton != null)
                m_titleSettingsButton.onClick.AddListener(() => OnButtonClick(m_titleSettingsButton, () => { if (m_settingsUI != null) m_settingsUI.OpenPanel(); }));

            if (m_titleGuideButton != null)
                m_titleGuideButton.onClick.AddListener(() => OnButtonClick(m_titleGuideButton, func_OpenGuide));

            if (m_guideCloseButton != null)
                m_guideCloseButton.onClick.AddListener(func_CloseGuide);
        }

        /// <summary>
        /// [기능]: 타이틀 화면의 가이드 패널을 표시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void func_OpenGuide()
        {
            if (m_guidePanel != null)
            {
                m_guidePanel.SetActive(true);
            }
        }

        /// <summary>
        /// [기능]: 타이틀 화면의 가이드 패널을 숨깁니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void func_CloseGuide()
        {
            if (m_guidePanel != null)
            {
                m_guidePanel.SetActive(false);
            }
        }
    }
}

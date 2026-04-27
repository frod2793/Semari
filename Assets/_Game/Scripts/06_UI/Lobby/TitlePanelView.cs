using UnityEngine;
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
        [SerializeField] private Button m_titleExitButton;
        [SerializeField] private SettingsView m_settingsUI;

        protected override void BindEvents()
        {
            if (m_titlePlayButton != null)
                m_titlePlayButton.onClick.AddListener(() => OnButtonClick(m_titlePlayButton, m_viewModel.EnterLobby));

            if (m_titleSettingsButton != null)
                m_titleSettingsButton.onClick.AddListener(() => OnButtonClick(m_titleSettingsButton, () => { if (m_settingsUI != null) m_settingsUI.OpenPanel(); }));

            if (m_titleExitButton != null)
                m_titleExitButton.onClick.AddListener(() => OnButtonClick(m_titleExitButton, m_viewModel.RequestExitGame));
        }
    }
}
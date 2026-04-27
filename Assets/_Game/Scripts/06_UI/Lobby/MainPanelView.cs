using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 로비 메인 화면의 버튼 및 닉네임 설정을 담당하는 뷰 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class MainPanelView : LobbySubViewBase
    {
        [Header("메인 메뉴 버튼")]
        [SerializeField] private Button m_matchingButton;
        [SerializeField] private Button m_hostButton;
        [SerializeField] private Button m_roomListButton;
        [SerializeField] private Button m_createRoomButton;
        [SerializeField] private Button m_settingsButton;
        [SerializeField] private SettingsView m_settingsUI;

        [Header("닉네임 입력")]
        [SerializeField] private TMP_InputField m_nicknameInput;

        public override void Initialize(LobbyViewModel viewModel)
        {
            base.Initialize(viewModel);
            if (m_nicknameInput != null)
            {
                m_nicknameInput.SetTextWithoutNotify(viewModel.CurrentNickname);
            }
        }

        protected override void BindEvents()
        {
            if (m_matchingButton != null) 
                m_matchingButton.onClick.AddListener(() => OnButtonClick(m_matchingButton, m_viewModel.StartMatchmaking));

            if (m_hostButton != null) 
                m_hostButton.onClick.AddListener(() => OnButtonClick(m_hostButton, m_viewModel.StartHostGame));
            
            if (m_roomListButton != null)
                m_roomListButton.onClick.AddListener(() => 
                    OnButtonClick(m_roomListButton, () => m_viewModel.ChangePanel(LobbyPanelType.RoomList)));
            
            if (m_createRoomButton != null)
                m_createRoomButton.onClick.AddListener(() => 
                    OnButtonClick(m_createRoomButton, () => m_viewModel.ChangePanel(LobbyPanelType.CreateRoom)));
            
            if (m_settingsButton != null)
                m_settingsButton.onClick.AddListener(() => OnButtonClick(m_settingsButton, () => { if (m_settingsUI != null) m_settingsUI.OpenPanel(); }));

            if (m_nicknameInput != null)
                m_nicknameInput.onValueChanged.AddListener((value) => m_viewModel.UpdateNickname(value));

            m_viewModel.OnNicknameChanged += UpdateNicknameUI;
        }

        protected override void UnbindEvents()
        {
            if (m_viewModel != null)
                m_viewModel.OnNicknameChanged -= UpdateNicknameUI;
        }

        private void UpdateNicknameUI(string nickname)
        {
            if (m_nicknameInput != null && m_nicknameInput.text != nickname)
            {
                m_nicknameInput.SetTextWithoutNotify(nickname);
            }
        }
    }
}
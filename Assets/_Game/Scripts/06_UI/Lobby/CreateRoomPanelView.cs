using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 새로운 게임 세션을 생성하기 위한 입력을 담당하는 뷰 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class CreateRoomPanelView : LobbySubViewBase
    {
        [Header("방 생성 UI 요소")]
        [SerializeField] private TMP_InputField m_roomNameInput;
        [SerializeField] private Button m_confirmCreateButton;
        [SerializeField] private Button m_cancelCreateButton;

        protected override void BindEvents()
        {
            if (m_cancelCreateButton != null) 
                m_cancelCreateButton.onClick.AddListener(() => 
                    OnButtonClick(m_cancelCreateButton, () => m_viewModel.ChangePanel(LobbyPanelType.Main)));
            
            if (m_confirmCreateButton != null)
                m_confirmCreateButton.onClick.AddListener(() => 
                    OnButtonClick(m_confirmCreateButton, () => 
                    {
                        if (m_roomNameInput != null) m_viewModel.CreateRoom(m_roomNameInput.text);
                    }));
        }
    }
}
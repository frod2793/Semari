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
        [SerializeField] private TMP_InputField m_passwordInput; // [New]: 비밀번호 입력 필드
        [SerializeField] private Toggle m_allowQuickJoinToggle;
        [SerializeField] private TMP_InputField m_maxPlayersInput;
        [SerializeField] private Button m_confirmCreateButton;
        [SerializeField] private Button m_cancelCreateButton;

        protected override void BindEvents()
        {
            if (m_cancelCreateButton != null) 
            {
                m_cancelCreateButton.onClick.AddListener(() => 
                    OnButtonClick(m_cancelCreateButton, () => m_viewModel.ChangePanel(LobbyPanelType.Main)));
            }
            
            if (m_confirmCreateButton != null)
            {
                m_confirmCreateButton.onClick.AddListener(() => 
                    OnButtonClick(m_confirmCreateButton, () => 
                    {
                        if (m_roomNameInput != null) 
                        {
                            string password = (m_passwordInput != null) ? m_passwordInput.text : string.Empty;
                            bool allowQuickJoin = m_allowQuickJoinToggle == null
                                ? string.IsNullOrWhiteSpace(password)
                                : m_allowQuickJoinToggle.isOn;
                            int maxPlayers = ResolveMaxPlayers();
                            m_viewModel.CreateRoom(m_roomNameInput.text, password, allowQuickJoin, maxPlayers);
                        }
                    }));
            }
        }

        /// <summary>
        /// [기능]: 최대 인원 입력값을 허용 범위로 제한하고 기본 정원 4명을 보장합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 설정형 방 생성의 최대 인원 옵션을 추가했습니다.
        /// </summary>
        private int ResolveMaxPlayers()
        {
            if (m_maxPlayersInput == null
                || !int.TryParse(m_maxPlayersInput.text, out int maxPlayers))
            {
                return 4;
            }

            return Mathf.Clamp(maxPlayers, 2, 8);
        }
    }
}

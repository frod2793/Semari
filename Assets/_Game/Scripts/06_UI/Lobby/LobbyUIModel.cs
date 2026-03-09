using System.Collections.Generic;
using Fusion;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 로비 UI의 패널 타입 정의
    /// [작성자]: 윤승종
    /// </summary>
    public enum LobbyPanelType
    {
        Main,
        RoomList,
        CreateRoom,
        WaitingRoom,
        Loading
    }

    /// <summary>
    /// [기능]: 로비 UI의 상태 데이터를 관리하는 모델 클래스입니다. (POCO)
    /// [작성자]: 윤승종
    /// </summary>
    public class LobbyUIModel
    {
        #region 내부 필드 (Private Fields)
        private LobbyPanelType m_currentPanel = LobbyPanelType.Main;
        private List<SessionInfo> m_sessionList = new List<SessionInfo>();
        private string m_nickname = "Player";
        private string m_roomNameInput = "";
        #endregion

        #region 공개 프로퍼티 (Public Properties)
        /// <summary>
        /// [기능]: 현재 활성화된 패널 타입을 반환하거나 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public LobbyPanelType CurrentPanel
        {
            get => m_currentPanel;
            set => m_currentPanel = value;
        }

        /// <summary>
        /// [기능]: 현재 세션 목록을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public List<SessionInfo> SessionList 
        { 
            get => m_sessionList; 
            private set => m_sessionList = value; 
        }

        /// <summary>
        /// [기능]: 플레이어 닉네임을 반환하거나 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public string Nickname
        {
            get => m_nickname;
            set => m_nickname = value;
        }

        /// <summary>
        /// [기능]: 방 생성 시 입력된 방 이름을 반환하거나 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public string RoomNameInput
        {
            get => m_roomNameInput;
            set => m_roomNameInput = value;
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 세션 목록을 업데이트합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void UpdateSessionList(List<SessionInfo> sessions)
        {
            m_sessionList = sessions;
        }
        #endregion
    }
}

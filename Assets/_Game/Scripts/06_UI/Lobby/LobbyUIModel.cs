using System.Collections.Generic;
using Fusion;

namespace GW_Devpirot.UI
{
    #region 패널 타입 정의
    /// <summary>
    /// [설명]: 로비에서 표시할 수 있는 UI 패널들의 논리적 타입을 정의합니다.
    /// Title 상태가 추가되어 최초 시작 지점으로 사용됩니다.
    /// </summary>
    public enum LobbyPanelType
    {
        Title,
        Main,
        RoomList,
        CreateRoom,
        Loading,
        RoomWaiting
    }
    #endregion

    #region 데이터 모델
    /// <summary>
    /// [설명]: 로비 UI의 상태와 데이터를 관리하는 POCO(순수 C#) 모델 클래스입니다.
    /// </summary>
    public class LobbyUIModel
    {
        #region 내부 필드
        private LobbyPanelType m_currentPanel = LobbyPanelType.Title;
        private List<SessionInfo> m_sessionList = new List<SessionInfo>();
        private string m_nickname = "Player";
        private string m_roomNameInput = string.Empty;
        private bool m_isTestMode = false;
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 현재 활성화된 패널의 타입을 관리합니다.
        /// </summary>
        public LobbyPanelType CurrentPanel
        {
            get
            {
                return m_currentPanel;
            }
            set
            {
                m_currentPanel = value;
            }
        }

        /// <summary>
        /// [설명]: 서버로부터 동기화된 현재 세션 목록을 관리합니다.
        /// </summary>
        public List<SessionInfo> SessionList 
        { 
            get
            {
                return m_sessionList;
            }
            private set
            {
                m_sessionList = value;
            }
        }

        /// <summary>
        /// [설명]: 플레이어의 현재 닉네임을 관리합니다.
        /// </summary>
        public string Nickname
        {
            get
            {
                return m_nickname;
            }
            set
            {
                m_nickname = value;
            }
        }

        /// <summary>
        /// [설명]: 방 생성 화면에서 입력된 방 이름을 임시 저장합니다.
        /// </summary>
        public string RoomNameInput
        {
            get
            {
                return m_roomNameInput;
            }
            set
            {
                m_roomNameInput = value;
            }
        }

        /// <summary>
        /// [설명]: 테스트 모드 활성화 여부를 관리합니다.
        /// </summary>
        public bool IsTestMode
        {
            get => m_isTestMode;
            set => m_isTestMode = value;
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [설명]: 세션 목록 데이터 전체를 최신 정보로 갱신합니다.
        /// </summary>
        /// <param name="sessions">새로운 세션 리스트</param>
        public void UpdateSessionList(List<SessionInfo> sessions)
        {
            m_sessionList = sessions;
        }
        #endregion
    }
    #endregion
}

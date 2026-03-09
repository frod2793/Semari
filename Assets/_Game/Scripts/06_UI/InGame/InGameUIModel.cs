using System.Collections.Generic;
using Fusion;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 인게임 플레이어의 기본 정보를 담는 데이터 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InGamePlayerInfo
    {
        public PlayerRef PlayerRef { get; set; }
        public string Nickname { get; set; }
        public bool IsLocal { get; set; }

        public InGamePlayerInfo(PlayerRef playerRef, string nickname, bool isLocal)
        {
            PlayerRef = playerRef;
            Nickname = nickname;
            IsLocal = isLocal;
        }
    }

    /// <summary>
    /// [기능]: 인게임 UI의 상태 데이터를 관리하는 모델 클래스입니다. 
    /// [작성자]: 윤승종
    /// </summary>
    public class InGameUIModel
    {
        #region 내부 필드 (Private Fields)
        
        private bool m_isPlayerListActive = false;
        private List<InGamePlayerInfo> m_playerList = new List<InGamePlayerInfo>();
        
        #endregion

        #region 공개 속성 (Public Properties)
        
        /// <summary>
        /// [기능]: 플레이어 리스트 활성화 상태를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsPlayerListActive 
        { 
            get => m_isPlayerListActive; 
            set => m_isPlayerListActive = value; 
        }
        
        /// <summary>
        /// [기능]: 플레이어 리스트를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public List<InGamePlayerInfo> PlayerList 
        { 
            get => m_playerList; 
            private set => m_playerList = value; 
        }
        
        #endregion

        #region 공개 메서드 (Public Methods)
        
        /// <summary>
        /// [기능]: 플레이어 정보를 추가합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="playerInfo">추가할 플레이어 정보</param>
        public void AddPlayer(InGamePlayerInfo playerInfo)
        {
            if (!m_playerList.Exists(p => p.PlayerRef == playerInfo.PlayerRef))
            {
                m_playerList.Add(playerInfo);
            }
        }

        /// <summary>
        /// [기능]: 플레이어 정보를 제거합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="playerRef">제거할 플레이어의 참조</param>
        public void RemovePlayer(PlayerRef playerRef)
        {
            m_playerList.RemoveAll(p => p.PlayerRef == playerRef);
        }

        /// <summary>
        /// [기능]: 모든 플레이어 정보를 삭제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ClearPlayers()
        {
            m_playerList.Clear();
        }
        
        #endregion
    }
}
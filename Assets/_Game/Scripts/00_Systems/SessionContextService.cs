using System.Collections.Generic;
using Fusion;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 씬 전환 시 데이터를 유지하고 계층 간 의존성을 해소하는 세션 컨텍스트 서비스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class SessionContextService
    {
        #region 내부 데이터
        private PlayerSessionDTO m_localSessionData = new PlayerSessionDTO();
        private Dictionary<PlayerRef, PlayerSessionDTO> m_remoteSessions = new Dictionary<PlayerRef, PlayerSessionDTO>();
        #endregion

        #region 프로퍼티
        public PlayerSessionDTO LocalSession => m_localSessionData;
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 로컬 플레이어의 세션 데이터를 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetLocalNickname(string nickname)
        {
            m_localSessionData.Nickname = nickname;
        }

        /// <summary>
        /// [기능]: 씬 전환 후에도 사용할 로컬 플레이어 소지금을 저장합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 인게임 정산 결과를 DTO에 반영하도록 추가했습니다.
        /// </summary>
        public void SetLocalWallet(int wallet)
        {
            m_localSessionData.Wallet = wallet;
        }

        /// <summary>
        /// [기능]: 원격 플레이어의 데이터를 캐싱합니다. (필요 시)
        /// [작성자]: 윤승종
        /// </summary>
        public void UpdateRemoteSession(PlayerRef player, PlayerSessionDTO data)
        {
            m_remoteSessions[player] = data;
        }

        /// <summary>
        /// [기능]: 캐싱된 모든 원격 플레이어 세션 데이터를 삭제합니다.
        /// </summary>
        public void ClearRemoteSessions()
        {
            m_remoteSessions.Clear();
            UnityEngine.Debug.Log("[SessionContextService] 원격 세션 캐시 초기화 완료.");
        }

        /// <summary>
        /// [기능]: 특정 플레이어의 세션 데이터를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public PlayerSessionDTO GetSessionData(PlayerRef player, bool isLocal)
        {
            if (isLocal) return m_localSessionData;
            return m_remoteSessions.TryGetValue(player, out var data) ? data : null;
        }
        #endregion
    }
}

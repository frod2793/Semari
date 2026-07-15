using System;
using System.Collections.Generic;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 씬 전환 시 유지해야 할 플레이어 세션 데이터를 담는 DTO 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [Serializable]
    public class PlayerSessionDTO
    {
        public string Nickname;
        public int CharacterTypeId;
        public int Wallet;
        public List<int> InitialItemIds = new List<int>();
        
        // 향후 확장성: 코스튬, 스탯, 업적 등 추가 가능
    }
}

using UnityEngine;

namespace GW_Devpirot.Items
{
    /// <summary>
    /// [기능]: 게임 시작 시 플레이어에게 기본 지급할 이모지 세트 데이터를 정의하는 ScriptableObject입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CreateAssetMenu(fileName = "EmojiStartingLoadout", menuName = "GW_Devpirot/Items/Emoji Starting Loadout")]
    public class EmojiStartingLoadoutData : ScriptableObject
    {
        #region 에디터 설정
        [Header("기본 지급 이모지 카드 설정")]
        [SerializeField, Tooltip("첫 번째 이모지 카드")]
        private EmojiCardData m_card1;

        [SerializeField, Tooltip("첫 번째 이모지 카드 수량 (기본값: 5)")]
        private int m_card1Count = 5;

        [SerializeField, Tooltip("두 번째 이모지 카드")]
        private EmojiCardData m_card2;

        [SerializeField, Tooltip("두 번째 이모지 카드 수량 (기본값: 5)")]
        private int m_card2Count = 5;

        [SerializeField, Tooltip("세 번째 이모지 카드")]
        private EmojiCardData m_card3;

        [SerializeField, Tooltip("세 번째 이모지 카드 수량 (기본값: 5)")]
        private int m_card3Count = 5;
        #endregion

        #region 프로퍼티
        public EmojiCardData Card1 => m_card1;
        public int Card1Count => m_card1Count;
        public EmojiCardData Card2 => m_card2;
        public int Card2Count => m_card2Count;
        public EmojiCardData Card3 => m_card3;
        public int Card3Count => m_card3Count;
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 시작 로드아웃 설정의 유효성을 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="errorMessage">검증 실패 시 원인 메시지</param>
        /// <returns>모든 카드가 non-null이고 distinct한 ID를 가졌으며 수량이 5개이면 true</returns>
        public bool ValidateLoadout(out string errorMessage)
        {
            if (m_card1 == null || m_card2 == null || m_card3 == null)
            {
                errorMessage = "시작 이모지 카드 3종 중 누락된 항목이 있습니다.";
                return false;
            }

            if (m_card1Count != 5 || m_card2Count != 5 || m_card3Count != 5)
            {
                errorMessage = $"모든 시작 이모지 카드의 수량은 5개여야 합니다. (Card1: {m_card1Count}, Card2: {m_card2Count}, Card3: {m_card3Count})";
                return false;
            }

            if (m_card1.ID == m_card2.ID || m_card1.ID == m_card3.ID || m_card2.ID == m_card3.ID)
            {
                errorMessage = $"시작 이모지 카드의 ItemID는 서로 중복될 수 없습니다. (Card1: {m_card1.ID}, Card2: {m_card2.ID}, Card3: {m_card3.ID})";
                return false;
            }

            errorMessage = string.Empty;
            return true;
        }
        #endregion

#if UNITY_EDITOR
        /// <summary>
        /// [기능]: Inspector 변경 시 시작 지급 계약 오류를 알립니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnValidate()
        {
            if (!ValidateLoadout(out string error))
            {
                Debug.LogWarning($"[EmojiStartingLoadoutData] 검증 오류: {error}", this);
            }
        }
#endif
    }
}

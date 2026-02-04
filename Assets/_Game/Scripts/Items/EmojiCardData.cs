using UnityEngine;

namespace GW_Devpirot.Items
{
    /// <summary>
    /// [기능]: 이모지 카드의 데이터를 정의하는 ScriptableObject입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CreateAssetMenu(fileName = "NewEmojiCard", menuName = "GW_Devpirot/Emoji Card Data")]
    public class EmojiCardData : ItemData
    {
        [Header("이모지 설정 (Emoji Settings)")]
        [Tooltip("투척 시 생성될 투사체 프리팹")]
        [SerializeField] private GameObject m_projectilePrefab;

        public GameObject ProjectilePrefab => m_projectilePrefab;
    }
}

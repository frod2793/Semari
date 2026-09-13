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
        #region 에디터 설정
        [Header("이모지 전용 설정 (Emoji Specific)")]
        [SerializeField, Tooltip("투척 시 생성될 투사체 프리팹 (Throw_Card)")]
        private GameObject m_projectilePrefab;

        [SerializeField, Tooltip("비행 중인 카드 메쉬에 적용할 매테리얼")]
        private Material m_cardMeshMaterial;

        [SerializeField, Tooltip("벽/바닥에 부착되었을 때 표시할 데칼 스프라이트")]
        private Sprite m_decalSprite;

        [SerializeField, Tooltip("부착 시 생성할 데칼 카드 프리펩 (Decal_card)")]
        private GameObject m_decalPrefab;

        [SerializeField, Tooltip("아이템 랜덤 획득 시 적용되는 확률 가중치")]
        private int m_weight = 10;

        [SerializeField, Min(1), Tooltip("폭발 전까지 허용되는 최대 표면 부착 횟수")]
        private int m_maxRecoveryCount = 5;
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [기능]: 이모지 카드는 손 슬롯에서 사용하는 아이템이므로 가방 저장을 허용하지 않습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 카드 타입의 가방 저장 불가 정책을 고정했습니다.
        /// </summary>
        public override bool CanStoreInBag => false;

        public GameObject ProjectilePrefab => m_projectilePrefab;
        // 부모(ItemData)의 WorldPrefab (m_worldItemPrefab)을 사용합니다.
        public GameObject WorldItemPrefab => WorldPrefab; 
        public Material CardMeshMaterial => m_cardMeshMaterial;
        public Sprite DecalSprite => m_decalSprite;
        public GameObject DecalPrefab => m_decalPrefab;
        /// <summary>
        /// [설명]: 랜덤 획득 시 적용되는 확률 가중치입니다.
        /// </summary>
        public new int Weight => m_weight;

        /// <summary>
        /// [설명]: 폭발 전까지 허용되는 최대 표면 부착 횟수입니다.
        /// </summary>
        public int MaxRecoveryCount => m_maxRecoveryCount;
        #endregion
    }
}

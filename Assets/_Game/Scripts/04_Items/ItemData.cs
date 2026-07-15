using UnityEngine;

namespace GW_Devpirot.Items
{
    /// <summary>
    /// [기능]: 아이템의 정적 데이터를 관리하는 ScriptableObject입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CreateAssetMenu(fileName = "NewItem", menuName = "GW_Devpirot/Item Data")]
    public class ItemData : ScriptableObject
    {
        [Header("기본 정보 (Basic Information)")]
        [SerializeField] private int m_id;
        [SerializeField] private string m_itemName;
        [SerializeField] private Sprite m_icon;
        
        [Header("설정 (Settings)")]
        [SerializeField] private int m_maxStack = 99;

        [SerializeField, Min(0.0f), Tooltip("가방에 보관했을 때 적용되는 개당 운반 무게입니다.")]
        private float m_carryWeight = 1.0f;

        [SerializeField, Min(0), Tooltip("스테이지 종료 정산 시 적용되는 개당 판매 가격입니다.")]
        private int m_sellPrice = 10;
        
        [UnityEngine.Serialization.FormerlySerializedAs("m_worldPrefab")]
        [SerializeField] private GameObject m_worldItemPrefab; // 이름을 변경하여 상속 구조 충돌 방지
        
        [SerializeField] private GameObject m_equipPrefab; // [New] 장착 시 모델

        public int ID => m_id;
        public string ItemName => m_itemName;
        public Sprite Icon => m_icon;
        public int MaxStack => m_maxStack;
        public float CarryWeight => m_carryWeight;
        public int SellPrice => m_sellPrice;
        public GameObject WorldPrefab => m_worldItemPrefab;
        public GameObject EquipPrefab => m_equipPrefab;
    }
}

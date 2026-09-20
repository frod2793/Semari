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
        [SerializeField] private string m_itemNameKey;
        [SerializeField] private KoreanItemNameTable m_itemNameTable;
        [SerializeField] private Sprite m_icon;
        
        [Header("설정 (Settings)")]
        [SerializeField] private int m_maxStack = 99;

        [SerializeField, Tooltip("가방에 영구 저장할 수 있는 아이템인지 여부입니다.")]
        private bool m_canStoreInBag = true;

        [SerializeField, Min(1), Tooltip("한 개를 가방에 보관할 때 사용하는 수용량입니다.")]
        [UnityEngine.Serialization.FormerlySerializedAs("m_carryWeight")]
        private int m_bagCapacityCost = 1;

        [SerializeField, Min(0), Tooltip("가방 저장 성공 시 공용 스테이지 재화에 더해지는 개당 가격입니다.")]
        private int m_sellPrice = 10;

        [SerializeField, Range(1, 4), Tooltip("운반에 필요한 최소 정족 인원입니다. (1~4, 기본 1)")]
        private int m_requiredCarrierCount = 1;

        [UnityEngine.Serialization.FormerlySerializedAs("m_worldPrefab")]
        [SerializeField] private GameObject m_worldItemPrefab; // 이름을 변경하여 상속 구조 충돌 방지

        [SerializeField] private GameObject m_equipPrefab; // [New] 장착 시 모델

        public int ID => m_id;
        public string ItemName => m_itemNameTable != null ? m_itemNameTable.Resolve(m_itemNameKey, m_itemName) : m_itemName;
        public Sprite Icon => m_icon;
        public int MaxStack => m_maxStack;
        public virtual bool CanStoreInBag => m_canStoreInBag;
        public int BagCapacityCost => Mathf.Max(1, m_bagCapacityCost);
        public virtual float Weight => BagCapacityCost;
        public virtual float Volume => BagCapacityCost;
        public int SellPrice => m_sellPrice;
        public int RequiredCarrierCount => Mathf.Clamp(m_requiredCarrierCount, 1, 4);
        public GameObject WorldPrefab => m_worldItemPrefab;
        public GameObject EquipPrefab => m_equipPrefab;
    }
}

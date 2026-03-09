using Fusion;
using UnityEngine;
using GW_Devpirot.Items;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어의 현재 장착 상태(인벤토리 선택 슬롯)를 시각적으로 반영합니다.
    /// 선택된 아이템의 EquipPrefab을 손 위치에 생성합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerEquipment : NetworkBehaviour
    {
        [Header("Settings")]
        [SerializeField] private Transform m_handTransform;
        // [Optimization] 중앙화된 DB 사용으로 제거
        // [SerializeField] private ItemDatabase m_itemDatabase;

        [Header("References")]
        [SerializeField] private PlayerInventory m_inventory;

        // 현재 장착된 비주얼 객체
        private GameObject m_currentEquippedModel;
        private int m_currentEquippedItemID = -1;

        private void Awake()
        {
            if (m_inventory == null)
                m_inventory = GetComponent<PlayerInventory>();
        }

        public override void Spawned()
        {
            // 초기 장착 상태 반영
            UpdateEquipmentVisuals();
            
            // 인벤토리 이벤트 연결
            if (m_inventory != null)
            {
                m_inventory.OnSelectionChangedEvent += OnSelectionChanged;
                m_inventory.InventoryChangedEvent += OnInventoryItemChanged;
            }
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (m_inventory != null)
            {
                m_inventory.OnSelectionChangedEvent -= OnSelectionChanged;
                m_inventory.InventoryChangedEvent -= OnInventoryItemChanged;
            }
        }

        #region Event Handlers
        
        private void OnSelectionChanged(int newIndex)
        {
            UpdateEquipmentVisuals();
        }

        private void OnInventoryItemChanged()
        {
            UpdateEquipmentVisuals();
        }

        #endregion

        /// <summary>
        /// [기능]: 현재 선택된 슬롯의 아이템을 확인하고 모델을 교체합니다.
        /// </summary>
        private void UpdateEquipmentVisuals()
        {
            if (m_inventory == null || m_handTransform == null) return;
            
            // [Optimization] DB 참조 확인
            if (Network.NetworkManager.Instance == null || Network.NetworkManager.Instance.ItemDatabase == null) return;

            int selectedIndex = m_inventory.SelectedSlotIndex;
            
            // 인덱스 유효성 체크
            if (selectedIndex < 0 || selectedIndex >= m_inventory.Items.Length)
            {
                UnequipCurrent();
                return;
            }

            var item = m_inventory.Items[selectedIndex];

            // 빈 슬롯이거나 아이템 ID가 없으면 해제
            if (item.IsEmpty || item.ItemID == 0)
            {
                UnequipCurrent();
                return;
            }

            // 이미 같은 아이템을 들고 있다면 패스
            if (m_currentEquippedItemID == item.ItemID)
            {
                return; 
            }

            // 새 아이템 장착
            EquipItem(item.ItemID);
        }

        private void EquipItem(int itemID)
        {
            // 기존 것 제거
            UnequipCurrent();

            // 데이터 조회 [Optimization]
            var data = Network.NetworkManager.Instance.ItemDatabase.GetItem(itemID);
            if (data == null || data.EquipPrefab == null)
            {
                // 데이터가 없거나 장착 모델이 없으면 빈손 처리
                return;
            }

            // 생성 및 부착
            m_currentEquippedModel = Instantiate(data.EquipPrefab, m_handTransform);
            m_currentEquippedModel.transform.localPosition = Vector3.zero;
            m_currentEquippedModel.transform.localRotation = Quaternion.identity;
            
            // [Fix] 부모(손)의 스케일 영향을 받지 않도록 역보정
            if (m_handTransform.lossyScale.sqrMagnitude > 0)
            {
                Vector3 parentScale = m_handTransform.lossyScale;
                m_currentEquippedModel.transform.localScale = new Vector3(
                    1f / parentScale.x,
                    1f / parentScale.y,
                    1f / parentScale.z
                );
            }
            
            // [Fix] 손에 든 물체는 물리 연산/충돌 제거
            var rb = m_currentEquippedModel.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true; // 중력/물리 영향 받지 않음
                rb.useGravity = false;
            }

            var colliders = m_currentEquippedModel.GetComponentsInChildren<Collider>();
            foreach (var col in colliders)
            {
                col.enabled = false; // 플레이어 충돌 방지
            }
            
            m_currentEquippedItemID = itemID;
            
            // Debug.Log($"[PlayerEquipment] Equipped {data.ItemName} (ID: {itemID})");
        }

        private void UnequipCurrent()
        {
            if (m_currentEquippedModel != null)
            {
                Destroy(m_currentEquippedModel);
                m_currentEquippedModel = null;
            }
            m_currentEquippedItemID = -1;
        }
    }
}

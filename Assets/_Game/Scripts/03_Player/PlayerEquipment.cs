using Fusion;
using UnityEngine;
using GW_Devpirot.Items;
using GW_Devpirot.Network;
using VContainer;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [설명]: 플레이어의 현재 장착 상태(인벤토리 선택 슬롯)를 시각적으로 반영합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerEquipment : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("Settings")]
        [SerializeField] private Transform m_handTransform;
        // [Optimization] 중앙화된 DB 사용으로 제거
        // [SerializeField] private ItemDatabase m_itemDatabase;

        [Header("References")]
        [SerializeField] private PlayerInventory m_inventory;
        #endregion

        #region 내부 필드
        /// <summary>
        /// [설명]: 플레이어의 인벤토리 컴포넌트 참조입니다.
        /// </summary>
        // m_inventory는 에디터 설정 리전에 이미 존재하므로 제거합니다.

        /// <summary>
        /// [설명]: 현재 장착된 비주얼 객체입니다.
        /// </summary>
        private GameObject m_currentEquippedModel;

        /// <summary>
        /// [설명]: 현재 장착된 아이템의 ID입니다.
        /// </summary>
        private int m_currentEquippedItemID = -1;

        /// <summary>
        /// [설명]: VContainer를 통해 주입된 전역 네트워크 매니저입니다.
        /// </summary>
        [Inject]
        public NetworkManager NetworkManagerInjected { get; set; }
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            if (m_inventory == null)
            {
                var bridge = GetComponentInParent<NetworkCharacterBridge>();
                if (bridge != null)
                {
                    m_inventory = bridge.GetComponentInChildren<PlayerInventory>();
                }
                else
                {
                    m_inventory = GetComponentInChildren<PlayerInventory>();
                }
            }
        }

        public override void Spawned()
        {
            // 의존성 수동 복구
            TryRecoverDependency();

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

        public override void Render()
        {
            UpdateEquipmentVisuals();
        }
        #endregion

        #region UI 이벤트 핸들러
        
        private void OnSelectionChanged(int newIndex)
        {
            UpdateEquipmentVisuals();
        }

        private void OnInventoryItemChanged()
        {
            UpdateEquipmentVisuals();
        }

        #endregion

        #region 내부 로직
        /// <summary>
        /// [설명]: 현재 인벤토리 선택 슬롯에 따라 장비의 시각적 표현을 업데이트합니다.
        /// </summary>
        /// <summary>
        /// [기능]: 의존성 자가 복구 헬퍼 메서드
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 의존성 누락 시 VContainer LifetimeScope를 검색하여 수동 주입
        /// </summary>
        private void TryRecoverDependency()
        {
            if (NetworkManagerInjected == null)
            {
                var scope = VContainer.Unity.LifetimeScope.Find<VContainer.Unity.LifetimeScope>(gameObject.scene);
                if (scope != null && scope.Container != null)
                {
                    scope.Container.Inject(this);
                    Debug.Log($"[PlayerEquipment] 수동 복구(Auto-Recovery)를 통해 NetworkManager 의존성을 확보했습니다.");
                }
            }
        }

        private void UpdateEquipmentVisuals()
        {
            // 의존성 수동 복구 재시도
            TryRecoverDependency();

            if (m_inventory == null || m_handTransform == null)
            {
                return;
            }
            
            // [Optimization] DB 참조 확인
            if (NetworkManagerInjected == null || NetworkManagerInjected.ItemDatabase == null)
            {
                return;
            }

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

            ItemData itemData = NetworkManagerInjected.ItemDatabase.GetItem(item.ItemID);
            if (!HotbarItemPolicy.ShouldShowEquippedModel(itemData))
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
            var data = NetworkManagerInjected.ItemDatabase.GetItem(itemID);
            if (data == null || data.EquipPrefab == null)
            {
                // 데이터가 없거나 장착 모델이 없으면 빈손 처리
                return;
            }

            // 생성 및 부착
            m_currentEquippedModel = Instantiate(data.EquipPrefab, m_handTransform);
            m_currentEquippedModel.transform.localPosition = Vector3.zero;
            m_currentEquippedModel.transform.localRotation = Quaternion.identity;

            ItemPickup pickup = m_currentEquippedModel.GetComponentInChildren<ItemPickup>(true);
            if (pickup != null)
            {
                pickup.SetItemData(data);
            }

            EmojiCardWorldVisuals emojiVisuals = m_currentEquippedModel.GetComponentInChildren<EmojiCardWorldVisuals>(true);
            if (emojiVisuals != null)
            {
                emojiVisuals.UpdateVisuals();
            }
            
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
        #endregion
    }
}

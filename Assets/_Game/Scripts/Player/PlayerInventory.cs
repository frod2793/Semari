using Fusion;
using UnityEngine;
using System.Collections.Generic;
using GW_Devpirot.Items;
using GW_Devpirot.Network;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어의 인벤토리를 관리하고 네트워크 동기화를 처리합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerInventory : NetworkBehaviour
    {
        [Header("인벤토리 설정 (Inventory Settings)")]
        [SerializeField] private int m_inventorySize = 20;
        
        // [Optimization] m_itemDatabase 필드 제거 (NetworkManager 사용)

        // 네트워크 동기화되는 아이템 배열
        [Networked, Capacity(20)] 
        public NetworkArray<InventoryItem> Items => default;

        // [Feature] 선택된 슬롯 인덱스 (0~4 for 5 slots)
        [Networked] public int SelectedSlotIndex { get; set; }
        
        // 버튼 상태 추적용
        [Networked] private NetworkButtons m_previousButtons { get; set; }

        // UI 갱신을 위한 델리게이트
        public delegate void OnInventoryChanged();
        public event OnInventoryChanged InventoryChangedEvent;
        public event System.Action<int> OnSelectionChangedEvent;

        private ChangeDetector m_changeDetector;

        public override void Spawned()
        {
            m_changeDetector = GetChangeDetector(ChangeDetector.Source.SimulationState);
        }

        public override void FixedUpdateNetwork()
        {
            if (GetInput(out NetworkInputData data))
            {
                // [Feature] 핫바 슬롯 선택 입력 처리 (1~5 -> 0~4)
                if (data.HotbarSlot > 0 && data.HotbarSlot <= 5)
                {
                    SelectedSlotIndex = data.HotbarSlot - 1;
                }
                
                // [Feature] 아이템 버리기 (Drop)
                // 버튼이 아까는 안 눌렸는데 지금 눌렸는지 확인 (GetPressed)
                if (data.buttons.IsSet(MyButtons.Drop) && !m_previousButtons.IsSet(MyButtons.Drop))
                {
                    DropCurrentItem();
                }

                m_previousButtons = data.buttons;
            }
        }

        private void DropCurrentItem()
        {
            // 인덱스 검증
            if (SelectedSlotIndex < 0 || SelectedSlotIndex >= Items.Length) return;

            var item = Items[SelectedSlotIndex];
            if (item.IsEmpty || item.ItemID == 0) return;

            // 1. 아이템 데이터 가져오기 (프리팹 확인)
            // [Optimization] 중앙화된 DB 사용
            if (Network.NetworkManager.Instance == null || Network.NetworkManager.Instance.ItemDatabase == null)
            {
                Debug.LogError("[PlayerInventory] ItemDatabase is not accessible via NetworkManager!");
                return;
            }

            var data = Network.NetworkManager.Instance.ItemDatabase.GetItem(item.ItemID);
            if (data == null || data.WorldPrefab == null)
            {
                Debug.LogWarning($"[PlayerInventory] Cannot drop item {item.ItemID}. Data or WorldPrefab missing.");
                return;
            }

            // 2. 월드에 스폰 (플레이어 앞)
            Vector3 spawnPos = transform.position + transform.forward * 1.5f + Vector3.up * 1.0f;
            var obj = Runner.Spawn(data.WorldPrefab, spawnPos, Quaternion.identity);
            
            // 3. 물리 힘 가하기 (던지기)
            if (obj != null)
            {
                var rb = obj.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.AddForce(transform.forward * 5.0f + Vector3.up * 2.0f, ForceMode.Impulse);
                }
            }

            // 4. 인벤토리에서 차감
            if (item.Amount > 1)
            {
                item.Amount--;
                Items.Set(SelectedSlotIndex, item);
            }
            else
            {
                Items.Set(SelectedSlotIndex, InventoryItem.Empty);
            }
            
            // Debug.Log($"[PlayerInventory] Dropped item {data.ItemName}");
        }

        public override void Render()
        {
            foreach (var change in m_changeDetector.DetectChanges(this))
            {
                if (change == nameof(Items))
                {
                    InventoryChangedEvent?.Invoke();
                }
                else if (change == nameof(SelectedSlotIndex))
                {
                    OnSelectionChangedEvent?.Invoke(SelectedSlotIndex);
                }
            }
        }

        /// <summary>
        /// 아이템 추가 시도 (서버 전용 권장)
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_TryAddItem(int itemId, int amount)
        {
            // 1. 기존 스택 확인
            for (int i = 0; i < Items.Length; i++)
            {
                if (Items[i].ItemID == itemId)
                {
                    // 여기서는 간단하게 스택 제한 없이 추가하거나, ItemData를 조회하여 체크 가능
                    // 복잡한 로직은 별도 Manager에서 처리하는 것이 좋으나, 우선 기본 구현
                    var item = Items[i];
                    item.Amount += amount;
                    Items.Set(i, item);
                    return;
                }
            }

            // 2. 빈 공간 확인
            for (int i = 0; i < Items.Length; i++)
            {
                if (Items[i].IsEmpty)
                {
                    Items.Set(i, new InventoryItem { ItemID = itemId, Amount = amount });
                    return;
                }
            }

            Debug.LogWarning("[PlayerInventory] 인벤토리가 가득 찼습니다.");
        }

        /// <summary>
        /// 아이템 제거 시도
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_RemoveItem(int index)
        {
            if (index >= 0 && index < Items.Length)
            {
                Items.Set(index, InventoryItem.Empty);
            }
        }

        /// <summary>
        /// [기능]: 지정된 인덱스의 아이템 수량을 차감합니다. (서버 전용)
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_ConsumeItem(int index, int amount = 1)
        {
            if (index < 0 || index >= Items.Length) return;

            var item = Items[index];
            if (item.IsEmpty) return;

            if (item.Amount > amount)
            {
                item.Amount -= amount;
                Items.Set(index, item);
            }
            else
            {
                Items.Set(index, InventoryItem.Empty);
            }
        }

        /// <summary>
        /// [기능]: 선택된 핫바 슬롯을 변경합니다. (UI 클릭 등)
        /// </summary>
        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        public void RPC_SetSelectedSlot(int slotIndex)
        {
            if (slotIndex >= 0 && slotIndex < m_inventorySize)
            {
                SelectedSlotIndex = slotIndex;
            }
        }
    }
}

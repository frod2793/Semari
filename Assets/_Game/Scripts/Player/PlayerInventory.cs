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

        // 네트워크 동기화되는 아이템 배열
        [Networked, Capacity(20)] 
        public NetworkArray<InventoryItem> Items => default;

        // [Feature] 선택된 슬롯 인덱스 (0~4 for 5 slots)
        [Networked] public int SelectedSlotIndex { get; set; }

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
            }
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
    }
}

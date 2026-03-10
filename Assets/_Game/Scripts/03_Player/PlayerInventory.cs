using Fusion;
using UnityEngine;
using System.Collections.Generic;
using GW_Devpirot.Items;
using GW_Devpirot.Network;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어의 인벤토리를 관리하고 네트워크 동기화를 처리합니다.
    /// [작성자]: 윤승종 (수정: Antigravity)
    /// [수정 날짜]: 2026-02-12
    /// [마지막 수정 작성자]: Antigravity
    /// [수정 내용]: NetworkInputData 필드 변경 반영 및 코드 스타일 정리
    /// </summary>
    public class PlayerInventory : NetworkBehaviour
    {
        #region 설정 및 참조 (Settings & References)
        [Header("인벤토리 설정")]
        [SerializeField] private int m_inventorySize = 20;
        
        // 네트워크 동기화되는 아이템 배열
        [Networked, Capacity(20)] 
        public NetworkArray<InventoryItem> Items => default;

        // 선택된 슬롯 인덱스 (0~4 for 5 slots)
        [Networked] public int SelectedSlotIndex { get; set; }
        
        [Networked] private NetworkButtons m_previousButtons { get; set; }

        // 이벤트 및 델리게이트
        public delegate void OnInventoryChanged();
        public event OnInventoryChanged InventoryChangedEvent;
        public event System.Action<int> OnSelectionChangedEvent;

        private ChangeDetector m_changeDetector;
        #endregion

        #region 네트워크 생명주기 (Network Lifecycle)
        public override void Spawned()
        {
            m_changeDetector = GetChangeDetector(ChangeDetector.Source.SimulationState);
        }

        public override void FixedUpdateNetwork()
        {
            if (GetInput(out NetworkInputData data))
            {
                // 핫바 슬롯 선택 입력 처리 (1~5 -> 0~4)
                if (data.HotbarSlot > 0 && data.HotbarSlot <= 5)
                {
                    SelectedSlotIndex = data.HotbarSlot - 1;
                }
                
                // 아이템 버리기 (Drop)
                if (data.Buttons.IsSet(MyButtons.Drop) && !m_previousButtons.IsSet(MyButtons.Drop))
                {
                    DropCurrentItem();
                }

                m_previousButtons = data.Buttons;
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
        #endregion

        #region 내부 인벤토리 로직 (Internal Inventory Logic)
        private void DropCurrentItem()
        {
            if (SelectedSlotIndex < 0 || SelectedSlotIndex >= Items.Length) return;

            var item = Items[SelectedSlotIndex];
            if (item.IsEmpty || item.ItemID == 0) return;

            if (NetworkManager.Instance == null || NetworkManager.Instance.ItemDatabase == null)
            {
                Debug.LogError("[PlayerInventory] ItemDatabase에 접근할 수 없습니다!");
                return;
            }

            var data = NetworkManager.Instance.ItemDatabase.GetItem(item.ItemID);
            if (data == null || data.WorldPrefab == null)
            {
                Debug.LogWarning($"[PlayerInventory] 아이템 {item.ItemID}을 버릴 수 없습니다. 데이터 또는 프리팹이 누락되었습니다.");
                return;
            }

            // 월드에 스폰 (플레이어 앞)
            Vector3 spawnPos = transform.position + transform.forward * 1.5f + Vector3.up * 1.0f;
            var obj = Runner.Spawn(data.WorldPrefab, spawnPos, Quaternion.identity);
            
            if (obj != null)
            {
                var rb = obj.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.AddForce(transform.forward * 5.0f + Vector3.up * 2.0f, ForceMode.Impulse);
                }
            }

            // 인벤토리 수량 차감
            if (item.Amount > 1)
            {
                item.Amount--;
                Items.Set(SelectedSlotIndex, item);
            }
            else
            {
                Items.Set(SelectedSlotIndex, InventoryItem.Empty);
            }
        }
        /// <summary>
        /// [설명]: 서버에서 직접 인벤토리에 아이템을 추가합니다 (RPC 오버헤드 없이 직접 호출용).
        /// </summary>
        public void Internal_AddItem(int itemId, int amount)
        {
            if (itemId <= 0) return;
            
            // 기존 스택 확인
            for (int i = 0; i < Items.Length; i++)
            {
                if (Items[i].ItemID == itemId)
                {
                    var item = Items[i];
                    item.Amount += amount;
                    Items.Set(i, item);
                    return;
                }
            }
        
            // 빈 공간 확인
            for (int i = 0; i < Items.Length; i++)
            {
                if (Items[i].IsEmpty)
                {
                    Items.Set(i, new InventoryItem { ItemID = itemId, Amount = amount });
                    return;
                }
            }
        }
        #endregion

        #region RPC (Remote Procedure Calls)
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_TryAddItem(int itemId, int amount)
        {
            if (itemId <= 0) return;
            Debug.Log($"[Inventory] RPC_TryAddItem: id={itemId}, amount={amount}");
            Internal_AddItem(itemId, amount);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_RemoveItem(int index)
        {
            if (index >= 0 && index < Items.Length)
            {
                Items.Set(index, InventoryItem.Empty);
            }
        }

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

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        public void RPC_SetSelectedSlot(int slotIndex)
        {
            if (slotIndex >= 0 && slotIndex < m_inventorySize)
            {
                SelectedSlotIndex = slotIndex;
            }
        }
        #endregion
    }
}

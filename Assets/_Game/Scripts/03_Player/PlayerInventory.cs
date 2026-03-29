using Fusion;
using UnityEngine;
using System.Collections.Generic;
using GW_Devpirot.Items;
using GW_Devpirot.Network;
using VContainer;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [설명]: 플레이어의 인벤토리를 관리하고 네트워크 동기화를 처리합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerInventory : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("인벤토리 설정")]
        [SerializeField] private int m_inventorySize = 20;
        
        // 네트워크 동기화되는 아이템 배열
        /// <summary>
        /// [설명]: 네트워크 동기화되는 아이템 배열입니다.
        /// </summary>
        [Networked, Capacity(20)] 
        [OnChangedRender(nameof(OnItemsChanged))]
        public NetworkArray<InventoryItem> Items => default;

        /// <summary>
        /// [설명]: 현재 선택된 슬롯 인덱스입니다. (0부터 시작)
        /// </summary>
        [Networked] public int SelectedSlotIndex { get; set; }
        #endregion

        #region 내부 변수
        /// <summary>
        /// [설명]: 이전 네트워크 버튼 상태를 저장하여 버튼 입력 감지에 사용합니다.
        /// </summary>
        [Networked] private NetworkButtons m_previousButtons { get; set; }

        /// <summary>
        /// [설명]: 네트워크 상태 변경 감지를 위한 객체입니다.
        /// </summary>
        private ChangeDetector m_changeDetector;

        /// <summary>
        /// [설명]: 의존성 주입된 네트워크 매니저입니다. 아이템 데이터베이스 접근 등에 사용됩니다.
        /// </summary>
        [Inject] private NetworkManager m_networkManagerInjected;
        #endregion


        #region 프로퍼티 및 이벤트
        /// <summary>
        /// [설명]: 인벤토리 아이템 변경 시 호출되는 이벤트입니다.
        /// </summary>
        public event System.Action InventoryChangedEvent;

        /// <summary>
        /// [설명]: 선택 슬롯 변경 시 호출되는 이벤트입니다.
        /// </summary>
        public event System.Action<int> OnSelectionChangedEvent;
        #endregion

        #region 유니티 생명주기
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
            // [V31]: ChangeDetector 대신 OnChangedRender 콜백을 사용하도록 구조 개선
            // SelectedSlotIndex와 같은 단일 값은 여전히 ChangeDetector 또는 개별 OnChanged 사용 가능
            foreach (var change in m_changeDetector.DetectChanges(this))
            {
                if (change == nameof(SelectedSlotIndex))
                {
                    OnSelectionChangedEvent?.Invoke(SelectedSlotIndex);
                }
            }
        }

        /// <summary>
        /// [설명]: 아이템 배열 변경 시 호출되는 네트워크 콜백입니다. (Fusion 2 인스턴스 메서드 방식)
        /// UI 갱신 이벤트를 트리거합니다.
        /// </summary>
        public void OnItemsChanged()
        {
            InventoryChangedEvent?.Invoke();
        }
        #endregion

        #region 내부 로직
        private void DropCurrentItem()
        {
            if (SelectedSlotIndex < 0 || SelectedSlotIndex >= Items.Length) return;

            var item = Items[SelectedSlotIndex];
            if (item.IsEmpty || item.ItemID == 0) return;

            if (m_networkManagerInjected == null || m_networkManagerInjected.ItemDatabase == null)
            {
                Debug.LogError("[PlayerInventory] ItemDatabase에 접근할 수 없습니다!");
                return;
            }

            var data = m_networkManagerInjected.ItemDatabase.GetItem(item.ItemID);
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
        public void Internal_AddItem(int itemId, int amount, int recoveryCount = 0)
        {
            Debug.Log($"[Inventory] Internal_AddItem 호출: ID={itemId}, Amount={amount}, Recovery={recoveryCount}");
            if (itemId <= 0) return;
            
            // 기존 스택 확인 (회수 횟수가 같은 경우에만 병합 가능하도록 규칙 설정 가능하지만, 여기서는 일단 단순화)
            for (int i = 0; i < Items.Length; i++)
            {
                if (Items[i].ItemID == itemId && Items[i].RecoveryCount == recoveryCount)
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
                    Items.Set(i, new InventoryItem { ItemID = itemId, Amount = amount, RecoveryCount = recoveryCount });
                    Debug.Log($"[Inventory] 새 슬롯({i})에 아이템 추가 완료: ID={itemId}, Amount={amount}, Recovery={recoveryCount}");
                    return;
                }
            }
            Debug.LogWarning($"[Inventory] 인벤토리가 가득 차서 아이템을 추가할 수 없습니다: ID={itemId}");
        }
        #endregion

        #region 공개 메서드
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_TryAddItem(int itemId, int amount, int recoveryCount = 0)
        {
            if (itemId <= 0) return;
            Debug.Log($"[Inventory] RPC_TryAddItem: id={itemId}, amount={amount}, recovery={recoveryCount}");
            Internal_AddItem(itemId, amount, recoveryCount);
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

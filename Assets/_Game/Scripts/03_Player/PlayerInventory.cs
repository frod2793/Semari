using Fusion;
using UnityEngine;
using System.Collections.Generic;
using GW_Devpirot.Items;
using GW_Devpirot.Network;
using VContainer;

namespace GW_Devpirot.Player
{
    [System.Serializable]
    public struct TestItemConfig
    {
        public int ItemID;
        public int Amount;
    }

    /// <summary>
    /// [설명]: 플레이어의 인벤토리를 관리하고 네트워크 동기화를 처리합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerInventory : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("인벤토리 설정")]
        [SerializeField] private int m_inventorySize = 20;

        [Header("테스트 설정")]
        [SerializeField] private List<TestItemConfig> m_testItems = new List<TestItemConfig>
        {
            new TestItemConfig { ItemID = 200, Amount = 10 }, // Exclamation
            new TestItemConfig { ItemID = 201, Amount = 10 }  // Question
        };
        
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
        /// [설명]: 이전 핫바 입력 상태를 저장하여 상태 변경 감지 및 UI (RPC) 충돌을 방지합니다.
        /// </summary>
        private int m_previousHotbarSlot = -1;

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

            // [설명]: 테스트 모드일 경우 서버에서 로컬 플레이어에게 초기 아이템 지급
            if (Runner.IsServer)
            {
                var gameManager = FindFirstObjectByType<Managers.GameManager>();
                if (gameManager != null && gameManager.IsTestMode)
                {
                    Debug.Log("[PlayerInventory] 테스트 모드 확인됨. 초기 아이템을 추가합니다.");
                    
                    foreach (var config in m_testItems)
                    {
                        Internal_AddItem(config.ItemID, config.Amount);
                    }
                }
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (GetInput(out NetworkInputData data))
            {
                // [Fix]: 핫바 입력(HotbarSlot)이 패킷 유실 방지를 위해 지속(Stateful) 데이터로 들어옵니다.
                // 따라서 이전 입력값과 비교하여 "변경되었을 때"만 SelectedSlotIndex에 반영하도록 하여
                // UI에서 마우스 클릭(RPC)으로 슬롯을 변경하는 로직과 충돌하지 않게 개선합니다.
                if (data.HotbarSlot > 0 && data.HotbarSlot <= 5)
                {
                    if (data.HotbarSlot != m_previousHotbarSlot)
                    {
                        SelectedSlotIndex = data.HotbarSlot - 1;
                    }
                }
                
                // 이번 틱의 HotbarSlot 상태 저장
                m_previousHotbarSlot = data.HotbarSlot;

                // 아이템 버리기 (Drop) - 1틱 입력 유지되도록 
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

        public void OnItemsChanged()
        {
            string summary = "";
            for (int i = 0; i < Items.Length; i++)
            {
                if (!Items[i].IsEmpty) summary += $"[{i}: ID={Items[i].ItemID}, Qty={Items[i].Amount}] ";
            }
            
            Debug.Log($"[PlayerInventory] 인벤토리 동기화 완료: {summary}");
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
            if (itemId <= 0) return;
            
            // 기존 스택 확인
            for (int i = 0; i < Items.Length; i++)
            {
                if (Items[i].ItemID == itemId && Items[i].RecoveryCount == recoveryCount)
                {
                    var item = Items[i];
                    item.Amount += amount;
                    Items.Set(i, item);
                    Debug.Log($"[PlayerInventory] 기존 슬롯 {i}에 아이템 추가: ID={itemId}, NewAmount={item.Amount}");
                    return;
                }
            }
        
            // 빈 공간 확인 (현재 선택된 슬롯부터 순환 탐색)
            for (int i = 0; i < Items.Length; i++)
            {
                int targetIndex = (SelectedSlotIndex + i) % Items.Length;
                if (Items[targetIndex].IsEmpty)
                {
                    Items.Set(targetIndex, new InventoryItem { ItemID = itemId, Amount = amount, RecoveryCount = recoveryCount });
                    
                    // 로그 보강: 아이템 데이터베이스에서 이름 가져오기
                    string itemName = "Unknown";
                    if (m_networkManagerInjected != null && m_networkManagerInjected.ItemDatabase != null)
                    {
                        var data = m_networkManagerInjected.ItemDatabase.GetItem(itemId);
                        if (data != null)
                        {
                            itemName = data.ItemName;
                        }
                    }

                    Debug.Log($"[PlayerInventory] 슬롯 {targetIndex}에 새 아이템 추가 (우선순위 적용): {itemName} (ID:{itemId}), Amount:{amount}");
                    return;
                }
            }
            
            Debug.LogWarning($"[PlayerInventory] 인벤토리가 가득 차서 아이템을 추가할 수 없습니다! (ID: {itemId})");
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

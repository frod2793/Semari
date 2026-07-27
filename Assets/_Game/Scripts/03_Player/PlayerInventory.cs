using System;
using Fusion;
using UnityEngine;
using System.Collections.Generic;
using System.Text;
using GW_Devpirot.Items;
using GW_Devpirot.Managers;
using GW_Devpirot.Network;
using VContainer;
using GW_Devpirot.Systems;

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
        [SerializeField] private int m_inventorySize = 6;
        [SerializeField, Min(1)] private int m_maxBagCapacity = 1000;


        
        // 네트워크 동기화되는 아이템 배열
        /// <summary>
        /// [설명]: 네트워크 동기화되는 아이템 배열입니다.
        /// </summary>
        [Networked, Capacity(20)] 
        [OnChangedRender(nameof(OnItemsChanged))]
        public NetworkArray<InventoryItem> Items => default;

        /// <summary>
        /// [설명]: 즉시 현금화되어 다시 꺼낼 수 없는 가방 아이템 배열입니다.
        /// </summary>
        [Networked, Capacity(20)]
        [OnChangedRender(nameof(OnBagItemsChanged))]
        public NetworkArray<InventoryItem> BagItems => default;

        /// <summary>
        /// [설명]: 가방에 보관된 아이템이 차지하는 현재 총 용량입니다.
        /// </summary>
        [Networked, OnChangedRender(nameof(OnBagStateChanged))]
        public int UsedBagCapacity { get; set; }

        /// <summary>
        /// [설명]: 가방 중량 및 부피 동기화 프로퍼티입니다.
        /// </summary>
        [Networked, OnChangedRender(nameof(OnBagStateChanged))]
        public float CurrentBagWeight { get; set; }

        [Networked, OnChangedRender(nameof(OnBagStateChanged))]
        public float CurrentBagVolume { get; set; }

        /// <summary>
        /// [설명]: 플레이어 개인 스테이지 재화(지갑) 수량입니다.
        /// </summary>
        [Networked, OnChangedRender(nameof(OnStageCurrencyChanged))]
        public int StageCurrency { get; set; }

        public event Action<int> OnStageCurrencyChangedEvent;

        public void OnStageCurrencyChanged()
        {
            OnStageCurrencyChangedEvent?.Invoke(StageCurrency);
        }

        [SerializeField, Min(1f)] private float m_maxBagWeight = 1000f;
        [SerializeField, Min(1f)] private float m_maxBagVolume = 1000f;

        public float MaxBagWeight
        {
            get => m_maxBagWeight > 0f ? m_maxBagWeight : MaxBagCapacity;
            set => m_maxBagWeight = value;
        }

        public float MaxBagVolume
        {
            get => m_maxBagVolume > 0f ? m_maxBagVolume : MaxBagCapacity;
            set => m_maxBagVolume = value;
        }

        /// <summary>
        /// [설명]: 현재 선택된 슬롯 인덱스입니다. (0부터 시작)
        /// </summary>
        [Networked] 
        [OnChangedRender(nameof(OnSelectedSlotChanged))]
        public int SelectedSlotIndex { get; set; }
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

        // [Optimization]: 매 프레임 Render() 감지용 무거운 ChangeDetector 캐싱 제거

        // [Optimization]: Zero Allocation 로깅을 위한 정적 버퍼
        private static readonly StringBuilder s_logBuilder = new StringBuilder(256);

        /// <summary>
        /// [설명]: VContainer를 통해 주입된 전역 네트워크 매니저입니다.
        /// </summary>
        [Inject]
        public NetworkManager NetworkManagerInjected { get; set; }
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

        /// <summary>
        /// [설명]: 가방 내용이나 사용 용량이 변경되었을 때 호출됩니다.
        /// </summary>
        public event System.Action BagChangedEvent;

        /// <summary>
        /// [설명]: PDF HUD가 표시하는 손 슬롯의 고정 개수입니다.
        /// </summary>
        public int HandSlotCount => Mathf.Min(m_inventorySize, HotbarItemPolicy.SlotCount);

        /// <summary>
        /// [설명]: 가방 사용 용량 비율에 따라 적용되는 이동속도 배율입니다.
        /// </summary>
        public int MaxBagCapacity => Mathf.Max(1, m_maxBagCapacity);

        public float BagUsageRatio => BagCapacityPolicy != null
            ? BagCapacityPolicy.CalculateUsageRatio(UsedBagCapacity, MaxBagCapacity)
            : 0.0f;

        public float BagSpeedMultiplier => BagCapacityPolicy != null
            ? BagCapacityPolicy.CalculateSpeedMultiplier(UsedBagCapacity, MaxBagCapacity)
            : 1.0f;

        [Inject]
        public IBagCapacityPolicy BagCapacityPolicy { get; set; }

        [Inject]
        public SessionContextService SessionContext { get; set; }
        #endregion

        #region 유니티 생명주기
        /// <summary>
        /// [기능]: 네트워크 오브젝트 스폰 시 초기화를 수행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-29
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: GC 할당 방지를 위해 ChangeDetector 비활성화
        /// </summary>
        public override void Spawned()
        {
            if (HasStateAuthority && !HasGrantedStartingLoadout)
            {
                GameManager manager = UnityEngine.Object.FindFirstObjectByType<GameManager>();
                if (manager != null && manager.StartingEmojiLoadout != null)
                {
                    Internal_TryGrantStartingLoadout(manager.StartingEmojiLoadout);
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
                if (data.HotbarSlot > 0 && data.HotbarSlot <= HandSlotCount)
                {
                    if (data.HotbarSlot != m_previousHotbarSlot)
                    {
                        SelectedSlotIndex = data.HotbarSlot - 1;
                    }
                }
                
                // 이번 틱의 HotbarSlot 상태 저장
                m_previousHotbarSlot = data.HotbarSlot;

                if (data.HotbarDirection != 0)
                {
                    int nextIndex = (SelectedSlotIndex + data.HotbarDirection + HandSlotCount) % HandSlotCount;
                    SelectedSlotIndex = nextIndex;
                }

                // 아이템 버리기 (Drop) - 1틱 입력 유지되도록 
                if (data.Buttons.IsSet(MyButtons.Drop) && !m_previousButtons.IsSet(MyButtons.Drop))
                {
                    DropCurrentItem();
                }

                m_previousButtons = data.Buttons;
            }
        }

        /// <summary>
        /// [기능]: 매 프레임 비주얼 갱신을 처리하는 유니티 렌더 메서드입니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-29
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: ChangeDetector 틱 순회를 차단하고 OnChangedRender 콜백으로 전환하여 Zero Allocation 달성
        /// </summary>
        public override void Render()
        {
        }

        /// <summary>
        /// [기능]: SelectedSlotIndex 값이 변경되었을 때 이벤트 기반으로 선택 변경을 통지합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-29
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        public void OnSelectedSlotChanged()
        {
            OnSelectionChangedEvent?.Invoke(SelectedSlotIndex);
        }

        public void OnItemsChanged()
        {
            s_logBuilder.Clear();
            for (int i = 0; i < Items.Length; i++)
            {
                if (!Items[i].IsEmpty)
                {
                    s_logBuilder.Append('[').Append(i).Append(": ID=").Append(Items[i].ItemID)
                                .Append(", Qty=").Append(Items[i].Amount).Append("] ");
                }
            }
            
            Debug.Log($"[PlayerInventory] 인벤토리 동기화 완료: {s_logBuilder}");
            InventoryChangedEvent?.Invoke();
        }

        /// <summary>
        /// [기능]: 가방 아이템 변경을 HUD에 통지합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 가방 HUD 갱신 이벤트를 추가했습니다.
        /// </summary>
        public void OnBagItemsChanged()
        {
            BagChangedEvent?.Invoke();
        }

        /// <summary>
        /// [기능]: 가방 사용 용량 변경을 HUD에 통지합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 가방 사용 용량 변화 이벤트를 추가했습니다.
        /// </summary>
        public void OnBagStateChanged()
        {
            BagChangedEvent?.Invoke();
        }


        #endregion

        #region 내부 로직
        private void DropCurrentItem()
        {
            if (!HasStateAuthority)
            {
                return;
            }

            if (SelectedSlotIndex < 0 || SelectedSlotIndex >= HandSlotCount)
            {
                return;
            }

            var item = Items[SelectedSlotIndex];
            if (item.IsEmpty || item.ItemID == 0)
            {
                return;
            }

            if (NetworkManagerInjected == null || NetworkManagerInjected.ItemDatabase == null)
            {
                Debug.LogError("[PlayerInventory] ItemDatabase에 접근할 수 없습니다!");
                return;
            }

            var data = NetworkManagerInjected.ItemDatabase.GetItem(item.ItemID);
            if (data == null)
            {
                return;
            }

            if (!HotbarItemPolicy.CanDrop(data))
            {
                Debug.LogWarning($"[PlayerInventory] 아이템 {item.ItemID}은 버릴 수 없는 아이템입니다.");
                return;
            }

            if (data.WorldPrefab == null)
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
            Internal_TryAddItem(itemId, amount, recoveryCount);
        }

        /// <summary>
        /// [기능]: 서버 권한으로 아이템 전체 수량을 원자적으로 추가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 최대 스택과 잔여 슬롯을 사전 검증하고 성공 여부를 반환하도록 개선했습니다.
        /// </summary>
        public bool Internal_TryAddItem(int itemId, int amount, int recoveryCount = 0)
        {
            if (!HasStateAuthority
                || itemId <= 0
                || amount <= 0
                || HandSlotCount <= 0
                || NetworkManagerInjected == null
                || NetworkManagerInjected.ItemDatabase == null)
            {
                return false;
            }

            ItemData itemData = NetworkManagerInjected.ItemDatabase.GetItem(itemId);
            if (!HotbarItemPolicy.CanStore(itemData))
            {
                Debug.LogWarning($"[PlayerInventory] 이모지 카드가 아닌 아이템은 핫바에 저장할 수 없습니다: ID={itemId}");
                return false;
            }

            int maxStack = HotbarItemPolicy.ResolveMaxStack(itemData);
            long availableCapacity = 0L;
            for (int i = 0; i < HandSlotCount; i++)
            {
                InventoryItem item = Items[i];
                if (item.IsEmpty)
                {
                    availableCapacity += maxStack;
                }
                else if (item.ItemID == itemId && item.RecoveryCount == recoveryCount)
                {
                    availableCapacity += Mathf.Max(0, maxStack - item.Amount);
                }
            }

            if (availableCapacity < amount)
            {
                Debug.LogWarning($"[PlayerInventory] 인벤토리 용량이 부족해 아이템을 추가하지 않았습니다: ID={itemId}, 요청={amount}, 여유={availableCapacity}");
                return false;
            }

            int remainingAmount = amount;
            for (int i = 0; i < HandSlotCount && remainingAmount > 0; i++)
            {
                InventoryItem item = Items[i];
                if (item.ItemID != itemId || item.RecoveryCount != recoveryCount || item.Amount >= maxStack)
                {
                    continue;
                }

                int addAmount = Mathf.Min(remainingAmount, maxStack - item.Amount);
                item.Amount += addAmount;
                remainingAmount -= addAmount;
                Items.Set(i, item);
            }

            for (int targetIndex = 0; targetIndex < HandSlotCount && remainingAmount > 0; targetIndex++)
            {
                if (Items[targetIndex].IsEmpty)
                {
                    int addAmount = Mathf.Min(remainingAmount, maxStack);
                    Items.Set(targetIndex, new InventoryItem { ItemID = itemId, Amount = addAmount, RecoveryCount = recoveryCount });
                    remainingAmount -= addAmount;
                }
            }

            Debug.Log($"[PlayerInventory] 아이템 추가 완료: ID={itemId}, 수량={amount}, 회수={recoveryCount}");

            return true;
        }

        /// <summary>
        /// [기능]: 시작 로드아웃의 이모지 카드 3종(각 5개)이 핫바 슬롯에 모두 들어갈 수 있는지 상태 변경 없이 시뮬레이션 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Internal_CanGrantStartingLoadout(EmojiStartingLoadoutData loadout)
        {
            if (loadout == null || !loadout.ValidateLoadout(out _))
            {
                return false;
            }

            int slotCount = HandSlotCount;
            if (slotCount <= 0)
            {
                return false;
            }

            (int itemId, int amount)[] simSlots = new (int itemId, int amount)[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                InventoryItem item = Items[i];
                simSlots[i] = (item.ItemID, item.Amount);
            }

            EmojiCardData[] cards = { loadout.Card1, loadout.Card2, loadout.Card3 };
            int[] counts = { loadout.Card1Count, loadout.Card2Count, loadout.Card3Count };

            for (int c = 0; c < cards.Length; c++)
            {
                EmojiCardData card = cards[c];
                if (card == null)
                {
                    return false;
                }

                int itemId = card.ID;
                int remaining = counts[c];
                int maxStack = HotbarItemPolicy.ResolveMaxStack(card);

                for (int i = 0; i < slotCount && remaining > 0; i++)
                {
                    if (simSlots[i].itemId == itemId && simSlots[i].amount < maxStack)
                    {
                        int add = Mathf.Min(remaining, maxStack - simSlots[i].amount);
                        simSlots[i].amount += add;
                        remaining -= add;
                    }
                }

                for (int i = 0; i < slotCount && remaining > 0; i++)
                {
                    if (simSlots[i].itemId == 0 || simSlots[i].amount == 0)
                    {
                        int add = Mathf.Min(remaining, maxStack);
                        simSlots[i] = (itemId, add);
                        remaining -= add;
                    }
                }

                if (remaining > 0)
                {
                    return false;
                }
            }

            return true;
        }

        [Networked]
        public NetworkBool HasGrantedStartingLoadout { get; set; }

        /// <summary>
        /// [기능]: 서버 권한으로 초기 이모지 3종(각 5장)을 원자적으로 1회 지급합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Internal_TryGrantStartingLoadout(EmojiStartingLoadoutData loadout)
        {
            if (!HasStateAuthority || HasGrantedStartingLoadout || loadout == null)
            {
                return false;
            }

            if (!Internal_CanGrantStartingLoadout(loadout))
            {
                return false;
            }

            EmojiCardData[] cards = { loadout.Card1, loadout.Card2, loadout.Card3 };
            int[] counts = { loadout.Card1Count, loadout.Card2Count, loadout.Card3Count };

            for (int c = 0; c < cards.Length; c++)
            {
                EmojiCardData card = cards[c];
                if (card == null)
                {
                    return false;
                }

                int itemId = card.ID;
                int remaining = counts[c];
                int maxStack = HotbarItemPolicy.ResolveMaxStack(card);

                for (int i = 0; i < HandSlotCount && remaining > 0; i++)
                {
                    InventoryItem item = Items[i];
                    if (item.ItemID == itemId && item.Amount < maxStack)
                    {
                        int add = Mathf.Min(remaining, maxStack - item.Amount);
                        Items.Set(i, new InventoryItem { ItemID = itemId, Amount = item.Amount + add });
                        remaining -= add;
                    }
                }

                for (int i = 0; i < HandSlotCount && remaining > 0; i++)
                {
                    InventoryItem item = Items[i];
                    if (item.IsEmpty || item.Amount == 0)
                    {
                        int add = Mathf.Min(remaining, maxStack);
                        Items.Set(i, new InventoryItem { ItemID = itemId, Amount = add });
                        remaining -= add;
                    }
                }

                if (remaining > 0)
                {
                    return false;
                }
            }

            HasGrantedStartingLoadout = true;
            return true;
        }

        /// <summary>
        /// [기능]: 서버 권한으로 가방 저장을 위한 순수 도메인 계획(BagStoragePlan)을 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Internal_TryCreateBagStoragePlan(ItemData itemData, int amount, int currentStageCurrency, out BagStoragePlan plan)
        {
            if (!HasStateAuthority || itemData == null || itemData is EmojiCardData || !itemData.CanStoreInBag)
            {
                plan = default;
                return false;
            }

            BagSlotState[] slots = new BagSlotState[BagItems.Length];
            for (int i = 0; i < BagItems.Length; i++)
            {
                slots[i] = new BagSlotState(BagItems[i].ItemID, BagItems[i].Amount);
            }

            return BagStorageRules.TryCreate(
                slots,
                CurrentBagWeight,
                MaxBagWeight,
                CurrentBagVolume,
                MaxBagVolume,
                currentStageCurrency,
                itemData.ID,
                amount,
                itemData.Weight,
                itemData.Volume,
                itemData.SellPrice,
                out plan);
        }

        /// <summary>
        /// [기능]: 검증된 가방 저장 계획을 서버 권한으로 원자적으로 반영합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool Internal_TryCommitBagStorage(BagStoragePlan plan)
        {
            if (!HasStateAuthority)
            {
                return false;
            }

            if (plan.TargetIndex < 0 || plan.TargetIndex >= BagItems.Length)
            {
                return false;
            }

            InventoryItem currentSlot = BagItems[plan.TargetIndex];
            if (currentSlot.ItemID != plan.Before.ItemId || currentSlot.Amount != plan.Before.Amount)
            {
                return false;
            }

            if (!Mathf.Approximately(CurrentBagWeight, plan.PreviousWeight) || !Mathf.Approximately(CurrentBagVolume, plan.PreviousVolume) || StageCurrency != plan.PreviousStageCurrency)
            {
                return false;
            }

            BagItems.Set(plan.TargetIndex, new InventoryItem { ItemID = plan.After.ItemId, Amount = plan.After.Amount });
            CurrentBagWeight = plan.FinalWeight;
            CurrentBagVolume = plan.FinalVolume;
            UsedBagCapacity = Mathf.CeilToInt(plan.FinalVolume);
            StageCurrency = plan.FinalStageCurrency;

            return true;
        }

        /// <summary>
        /// [기능]: 스테이지 종료 시 가방 아이템과 사용 용량을 초기화하고 기존 소지금은 유지합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이미 즉시 현금화된 가방 내용의 스테이지 종료 초기화를 구현했습니다.
        /// </summary>
        public void ClearBagForStageEnd()
        {
            if (!HasStateAuthority)
            {
                return;
            }

            for (int i = 0; i < BagItems.Length; i++)
            {
                BagItems.Set(i, InventoryItem.Empty);
            }

            UsedBagCapacity = 0;
            CurrentBagWeight = 0f;
            CurrentBagVolume = 0f;
        }

        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 서버 권한으로 지정된 손 슬롯의 아이템을 제거합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 임의 클라이언트 호출이 가능했던 공개 RPC를 서버 내부 명령으로 교체했습니다.
        /// </summary>
        public bool Internal_RemoveItem(int index)
        {
            if (!HasStateAuthority || index < 0 || index >= HandSlotCount)
            {
                return false;
            }

            Items.Set(index, InventoryItem.Empty);
            return true;
        }

        /// <summary>
        /// [기능]: 서버 권한으로 지정된 손 슬롯의 아이템 수량을 소비합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 수량과 권한을 검증하고 성공 여부를 반환하도록 변경했습니다.
        /// </summary>
        public bool Internal_ConsumeItem(int index, int amount = 1)
        {
            if (!HasStateAuthority || index < 0 || index >= HandSlotCount || amount <= 0)
            {
                return false;
            }

            var item = Items[index];
            if (item.IsEmpty || item.Amount < amount)
            {
                return false;
            }

            if (item.Amount > amount)
            {
                item.Amount -= amount;
                Items.Set(index, item);
            }
            else
            {
                Items.Set(index, InventoryItem.Empty);
            }

            return true;
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        public void RPC_SetSelectedSlot(int slotIndex)
        {
            if (slotIndex >= 0 && slotIndex < HandSlotCount)
            {
                SelectedSlotIndex = slotIndex;
            }
        }
        #endregion
    }
}

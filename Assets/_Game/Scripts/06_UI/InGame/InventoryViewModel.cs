using System;
using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Player;
using GW_Devpirot.Items;
using GW_Devpirot.Network;
using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 인벤토리 UI와 데이터(Model)를 연결하는 뷰모델 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InventoryViewModel : IDisposable
    {
        #region 내부 필드
        private PlayerInventory m_inventory;
        private PlayerInteractionController m_interactionController;
        private NetworkManager m_networkManager;
        private bool m_isInitialized;
        private readonly float[] m_lastCooldownRatios = new float[HotbarItemPolicy.SlotCount];
        #endregion

        #region 프로퍼티 및 이벤트
        /// <summary>
        /// [설명]: 인벤토리 데이터가 변경되었을 때 호출되는 이벤트입니다.
        /// </summary>
        public event Action OnInventoryUpdated;

        /// <summary>
        /// [설명]: 선택된 슬롯이 변경되었을 때 호출되는 이벤트입니다.
        /// </summary>
        public event Action<int> OnSelectionChanged;

        /// <summary>
        /// [설명]: 슬롯 쿨다운 상태가 변경되었을 때 호출되는 이벤트입니다.
        /// </summary>
        public event Action<int, float> OnSlotCooldownUpdated;

        public void UpdateSlotCooldown(int slotIndex, float remainingRatio)
        {
            OnSlotCooldownUpdated?.Invoke(slotIndex, remainingRatio);
        }

        public void TickCooldowns()
        {
            if (!m_isInitialized || m_inventory == null || m_interactionController == null)
            {
                return;
            }

            int slotCount = Mathf.Min(m_inventory.HandSlotCount, m_lastCooldownRatios.Length);
            for (int slotIndex = 0; slotIndex < slotCount; slotIndex++)
            {
                float ratio = m_interactionController.GetEmojiCooldownRatio(slotIndex);
                if (Mathf.Approximately(ratio, m_lastCooldownRatios[slotIndex]))
                {
                    continue;
                }

                m_lastCooldownRatios[slotIndex] = ratio;
                UpdateSlotCooldown(slotIndex, ratio);
            }
        }

        /// <summary>
        /// [설명]: 초기화 완료 여부를 반환합니다.
        /// </summary>
        public bool IsInitialized => m_isInitialized;

        /// <summary>
        /// [설명]: 인벤토리 아이템 배열을 반환합니다.
        /// </summary>
        public NetworkArray<InventoryItem> Items => m_inventory != null ? m_inventory.Items : default;

        /// <summary>
        /// [설명]: 현재 선택된 슬롯 인덱스를 반환합니다.
        /// </summary>
        public int SelectedSlotIndex => m_inventory != null ? m_inventory.SelectedSlotIndex : 0;
        #endregion

        #region 초기화
        /// <summary>
        /// [기능]: 뷰모델을 생성합니다. 의존성은 VContainer를 통해 주입됩니다.
        /// [작성자]: 윤승종
        /// </summary>
        public InventoryViewModel(NetworkManager networkManager)
        {
            m_networkManager = networkManager;

            // [Strict DI]: 주입 시점에 정품 인스턴스 여부를 검증합니다.
            if (m_networkManager == null || m_networkManager.gameObject == null)
            {
                Debug.LogError("[InventoryViewModel] 유효하지 않은 NetworkManager가 주입되었습니다! (Shadowing 또는 Fake Null 리스크)");
            }
            else
            {
                Debug.Log($"[InventoryViewModel] 생성 완료: NetworkManager={m_networkManager.gameObject.name} (ID: {m_networkManager.gameObject.GetInstanceID()})");
            }
        }

        /// <summary>
        /// [기능]: 로컬 플레이어의 인벤토리를 탐색하고 데이터 바인딩을 시작합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask InitializeAsync(CancellationToken token)
        {
            if (m_isInitialized) return;

            try
            {
                if (m_networkManager == null)
                {
                    Debug.LogError("[InventoryViewModel] NetworkManager가 주입되지 않았습니다.");
                    return;
                }

                // 1. Runner 대기
                await UniTask.WaitUntil(() => m_networkManager.Runner != null && m_networkManager.Runner.IsRunning, cancellationToken: token);

                // 2. 로컬 플레이어 오브젝트 대기
                NetworkObject localPlayerNO = null;
                while (localPlayerNO == null && !token.IsCancellationRequested)
                {
                    localPlayerNO = m_networkManager.Runner.GetPlayerObject(m_networkManager.Runner.LocalPlayer);
                    if (localPlayerNO == null)
                    {
                        // GetPlayerObject가 null일 경우 수동 검색 (폴백)
                        foreach (var no in m_networkManager.Runner.ActivePlayers)
                        {
                            var obj = m_networkManager.Runner.GetPlayerObject(no);
                            if (obj != null && obj.InputAuthority == m_networkManager.Runner.LocalPlayer)
                            {
                                localPlayerNO = obj;
                                break;
                            }
                        }
                    }

                    if (localPlayerNO == null)
                    {
                        await UniTask.Delay(100, cancellationToken: token);
                    }
                }

                if (localPlayerNO == null) return;

                // 3. 인벤토리 컴포넌트 획득
                m_inventory = localPlayerNO.GetComponentInChildren<PlayerInventory>();
                m_interactionController = localPlayerNO.GetComponentInChildren<PlayerInteractionController>();
                if (m_inventory != null)
                {
                    m_inventory.InventoryChangedEvent += HandleInventoryChanged;
                    m_inventory.OnSelectionChangedEvent += HandleSelectionChanged;
                    m_isInitialized = true;

                    Debug.Log($"[InventoryViewModel] 초기화 완료: Player={localPlayerNO.name}");

                    // 초기 상태 로드
                    HandleInventoryChanged();
                    HandleSelectionChanged(m_inventory.SelectedSlotIndex);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                Debug.LogError($"[InventoryViewModel] InitializeAsync 예외: {ex.Message}");
            }
        }

        public void Dispose()
        {
            if (m_inventory != null)
            {
                m_inventory.InventoryChangedEvent -= HandleInventoryChanged;
                m_inventory.OnSelectionChangedEvent -= HandleSelectionChanged;
            }
        }
        #endregion

        #region 명령 (Commands)
        /// <summary>
        /// [설명]: 특정 슬롯을 선택하도록 요청합니다.
        /// </summary>
        /// <param name="index">슬롯 인덱스</param>
        public void SelectSlot(int index)
        {
            if (m_inventory != null && m_inventory.HasInputAuthority)
            {
                m_inventory.RPC_SetSelectedSlot(index);
            }
        }

        /// <summary>
        /// [설명]: 특정 아이템 ID에 대한 정보를 데이터베이스에서 가져옵니다.
        /// [작성자]: 윤승종
        /// </summary>
        public ItemData GetItemData(int itemId)
        {
            if (m_networkManager != null && m_networkManager.ItemDatabase != null)
            {
                var data = m_networkManager.ItemDatabase.GetItem(itemId);
                if (data == null)
                {
                    Debug.LogWarning($"[InventoryViewModel] ID {itemId}인 아이템을 DB에서 찾을 수 없습니다. Registry 확인 필요.");
                }
                return data;
            }

            if (m_networkManager == null) Debug.LogError("[InventoryViewModel] NetworkManager가 누락되었습니다.");
            return null;
        }
        #endregion

        #region 내부 로직
        private void HandleInventoryChanged()
        {
            OnInventoryUpdated?.Invoke();
        }

        private void HandleSelectionChanged(int index)
        {
            OnSelectionChanged?.Invoke(index);
        }
        #endregion
    }
}

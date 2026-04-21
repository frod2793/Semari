using System;
using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Player;
using GW_Devpirot.Items;
using GW_Devpirot.Network;
using UnityEngine;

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
        private NetworkManager m_networkManager;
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
        /// [설명]: 인벤토리 아이템 배열을 반환합니다.
        /// </summary>
        public NetworkArray<InventoryItem> Items => m_inventory != null ? m_inventory.Items : default;

        /// <summary>
        /// [설명]: 현재 선택된 슬롯 인덱스를 반환합니다.
        /// </summary>
        public int SelectedSlotIndex => m_inventory != null ? m_inventory.SelectedSlotIndex : 0;
        #endregion

        #region 초기화
        public InventoryViewModel(PlayerInventory inventory, NetworkManager networkManager)
        {
            m_inventory = inventory;
            m_networkManager = networkManager;

            Debug.Log($"[InventoryViewModel] 생성 및 의존성 주입 완료: Inventory={(m_inventory != null)}, NetworkManager={(m_networkManager != null)}");

            if (m_inventory != null)
            {
                m_inventory.InventoryChangedEvent += HandleInventoryChanged;
                m_inventory.OnSelectionChangedEvent += HandleSelectionChanged;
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

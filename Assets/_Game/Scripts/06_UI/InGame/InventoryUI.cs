using UnityEngine;
using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Player;
using GW_Devpirot.Items;
using VContainer;

using GW_Devpirot.Network;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [설명]: 플레이어 로컬 인벤토리 데이터를 UI로 시각화합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InventoryUI : MonoBehaviour
    {
        #region 에디터 설정
        [SerializeField] private GameObject m_slotPrefab;
        [SerializeField] private Transform m_slotParent;
        [SerializeField] private GameObject m_mainPanel;
        #endregion

        #region 내부 변수
        /// <summary>
        /// [설명]: 생성된 슬롯 UI 리스트입니다.
        /// </summary>
        private List<InventorySlotUI> m_slots = new List<InventorySlotUI>();

        /// <summary>
        /// [설명]: 감시 대상인 플레이어 인벤토리입니다.
        /// </summary>
        private PlayerInventory m_targetInventory;

        /// <summary>
        /// [설명]: 의존성 주입된 네트워크 매니저입니다.
        /// </summary>
        [Inject] private NetworkManager m_networkManagerInjected;

        /// <summary>
        /// [설명]: HUD에 표시할 최대 슬롯 개수입니다.
        /// </summary>
        private const int k_MaxHudSlots = 5;
        #endregion

        #region 유니티 생명주기
        /// <summary>
        /// MonoBehaviour의 Start 메서드.
        /// UI 패널을 활성화하고 로컬 인벤토리 연결을 시도합니다.
        /// </summary>
        private void Start()
        {
            // Panel은 항상 활성화
            if (m_mainPanel != null) m_mainPanel.SetActive(true);
            
            // 시작 시 로컬 인벤토리 연결 시도
            Invoke(nameof(FindLocalInventory), 0.5f); // 딜레이 연결 (네트워크 초기화 대기)
        }

        /// <summary>
        /// MonoBehaviour의 OnDestroy 메서드.
        /// 인벤토리 변경 이벤트 구독을 해제하여 메모리 누수를 방지합니다.
        /// </summary>
        private void OnDestroy()
        {
            if (m_targetInventory != null)
            {
                m_targetInventory.InventoryChangedEvent -= RefreshUI;
                m_targetInventory.OnSelectionChangedEvent -= OnSelectionChanged;
            }
        }
        #endregion

        #region 비즈니스 로직
        /// <summary>
        /// 로컬 플레이어의 인벤토리를 찾아 연결합니다.
        /// 네트워크 초기화 대기를 위해 Invoke로 호출됩니다.
        /// </summary>
        private void FindLocalInventory()
        {
            if (m_targetInventory != null) return;

            // NetworkManager를 통해 로컬 플레이어 객체 찾기
            if (m_networkManagerInjected != null && m_networkManagerInjected.Runner != null)
            {
                var inventories = Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None);
                foreach (var inv in inventories)
                {
                    if (inv.HasInputAuthority)
                    {
                        m_targetInventory = inv;
                        m_targetInventory.InventoryChangedEvent += RefreshUI;
                        m_targetInventory.OnSelectionChangedEvent += OnSelectionChanged; // [New] 선택 변경 이벤트 연결
                        
                        Debug.Log("[인벤토리UI] HUD가 로컬 인벤토리에 연결되었습니다.");
                        RefreshUI();
                        OnSelectionChanged(m_targetInventory.SelectedSlotIndex); // 초기 선택 상태 반영
                        break;
                    }
                }
            }
            
            if (m_targetInventory == null) Invoke(nameof(FindLocalInventory), 1.0f); // 실패 시 재시도
        }

        private void RefreshUI()
        {
            if (m_targetInventory == null) return;

            // [HUD] 최대 5칸까지만 표시
            int targetCount = Mathf.Min(m_targetInventory.Items.Length, k_MaxHudSlots);
            
            while (m_slots.Count < targetCount)
            {
                var go = Instantiate(m_slotPrefab, m_slotParent);
                var slot = go.GetComponent<InventorySlotUI>();
                slot.Initialize(m_slots.Count, this);
                m_slots.Add(slot);
            }

            // 각 슬롯 갱신
            for (int i = 0; i < targetCount; i++)
            {
                var netItem = m_targetInventory.Items[i];
                
                // [Debug] ID가 0인데 수량이 있는 경우 경고 (데이터 설정 실수 감지)
                if (netItem.ItemID == 0 && netItem.Amount > 0)
                {
                    Debug.LogWarning($"[인벤토리UI] 슬롯 {i}: 수량이 {netItem.Amount}이지만 ItemID가 0입니다! ItemData ID 설정을 확인하세요.");
                }

                if (netItem.IsEmpty)
                {
                    m_slots[i].ClearSlot();
                }
                else
                {
                    // [Optimization] 중앙화된 DB 사용
                    if (m_networkManagerInjected != null && m_networkManagerInjected.ItemDatabase != null)
                    {
                        var data = m_networkManagerInjected.ItemDatabase.GetItem(netItem.ItemID);
                        m_slots[i].UpdateSlot(data, netItem.Amount);
                    }
                    else
                    {
                        // DB 준비 안됨
                    }
                }
            }
            
            // 선택 상태 갱신
            OnSelectionChanged(m_targetInventory.SelectedSlotIndex);
        }

        private void OnSelectionChanged(int selectedIndex)
        {
            for (int i = 0; i < m_slots.Count; i++)
            {
                // [Requirement] 선택된 슬롯 강조 (구현 필요: InventorySlotUI에 SetSelected 메서드 추가)
                m_slots[i].SetSelected(i == selectedIndex);
            }
        }

        public void OnSlotClicked(int index)
        {
            if (m_targetInventory != null && m_targetInventory.HasInputAuthority)
            {
                m_targetInventory.RPC_SetSelectedSlot(index);
                // Debug.Log($"[인벤토리UI] 슬롯 {index}이 클릭되었습니다. 선택 요청 중.");  
            }
        }
        #endregion
    }
}

using UnityEngine;
using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Player;
using GW_Devpirot.Items;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 플레이어 로컬 인벤토리 데이터를 UI로 시각화합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InventoryUI : MonoBehaviour
    {
        [Header("참조 (References)")]
        // [Optimization] 중앙화된 DB 사용으로 제거
        // [SerializeField] private ItemDatabase m_itemDatabase;
        [SerializeField] private GameObject m_slotPrefab;
        [SerializeField] private Transform m_slotParent;

        [Header("비주얼 (Visuals)")]
        [SerializeField] private GameObject m_mainPanel;

        private List<InventorySlotUI> m_slots = new List<InventorySlotUI>();
        private PlayerInventory m_targetInventory;
        

        // [HUD] 항상 보이는 핫바 형태로 변경 (최대 5칸)
        private const int k_MaxHudSlots = 5;

        private void Start()
        {
            // Panel은 항상 활성화
            if (m_mainPanel != null) m_mainPanel.SetActive(true);
            
            // 시작 시 로컬 인벤토리 연결 시도
            Invoke(nameof(FindLocalInventory), 0.5f); // 딜레이 연결 (네트워크 초기화 대기)
        }

        private void Update()
        {
            // [HUD] 항상 활성화이므로 토글 로직 제거
            // 연결 재시도 (아직 연결 안됐다면)
            if (m_targetInventory == null)
            {
               // FindLocalInventory(); // Update에서 매번 호출은 비효율적이므로 코루틴이나 이벤트 방식 권장. 여기선 Invoke로 대체.
            }
        }

        private void FindLocalInventory()
        {
            if (m_targetInventory != null) return;

            // NetworkManager를 통해 로컬 플레이어 객체 찾기
            if (Network.NetworkManager.Instance != null && Network.NetworkManager.Instance.Runner != null)
            {
                var inventories = Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None);
                foreach (var inv in inventories)
                {
                    if (inv.HasInputAuthority)
                    {
                        m_targetInventory = inv;
                        m_targetInventory.InventoryChangedEvent += RefreshUI;
                        m_targetInventory.OnSelectionChangedEvent += OnSelectionChanged; // [New] 선택 변경 이벤트 연결
                        
                        Debug.Log("[InventoryUI] HUD Linked to Local Inventory.");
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
                    Debug.LogWarning($"[InventoryUI] Slot {i}: Amount is {netItem.Amount} but ItemID is 0! Check ItemData ID setting.");
                }

                if (netItem.IsEmpty)
                {
                    m_slots[i].ClearSlot();
                }
                else
                {
                    // [Optimization] 중앙화된 DB 사용
                    if (Network.NetworkManager.Instance != null && Network.NetworkManager.Instance.ItemDatabase != null)
                    {
                        var data = Network.NetworkManager.Instance.ItemDatabase.GetItem(netItem.ItemID);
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
                // Debug.Log($"[InventoryUI] Slot {index} clicked. Requesting selection.");
            }
        }


        private void OnDestroy()
        {
            if (m_targetInventory != null)
            {
                m_targetInventory.InventoryChangedEvent -= RefreshUI;
            }
        }
    }
}

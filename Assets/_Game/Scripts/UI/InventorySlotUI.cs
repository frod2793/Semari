using UnityEngine;
using UnityEngine.UI;
using TMPro;
using GW_Devpirot.Items;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 인벤토리의 개별 슬롯 UI를 관리합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InventorySlotUI : MonoBehaviour
    {
        [Header("UI 참조 (UI References)")]
        [SerializeField] private Image m_iconImage;
        [SerializeField] private TextMeshProUGUI m_amountText;
        [SerializeField] private Button m_slotButton;

        private int m_slotIndex;
        private InventoryUI m_owner;

        public void Initialize(int index, InventoryUI owner)
        {
            m_slotIndex = index;
            m_owner = owner;
            
            if (m_slotButton != null)
            {
                m_slotButton.onClick.RemoveAllListeners();
                m_slotButton.onClick.AddListener(() => m_owner.OnSlotClicked(m_slotIndex));
            }
            
            ClearSlot();
        }

        public void UpdateSlot(ItemData data, int amount)
        {
            if (data == null)
            {
                ClearSlot();
                return;
            }

            m_iconImage.sprite = data.Icon;
            m_iconImage.enabled = true;
            m_amountText.text = amount > 1 ? amount.ToString() : "";
            m_amountText.enabled = true;
        }

        public void ClearSlot()
        {
            m_iconImage.sprite = null;
            m_iconImage.enabled = false;
            m_amountText.enabled = false;
        }

        public void SetSelected(bool isSelected)
        {
            // 선택 효과: 버튼 색상 변경 (또는 별도 이미지 활성화)
            if (m_slotButton != null && m_slotButton.image != null)
            {
                m_slotButton.image.color = isSelected ? Color.yellow : Color.white;
            }
        }
    }
}

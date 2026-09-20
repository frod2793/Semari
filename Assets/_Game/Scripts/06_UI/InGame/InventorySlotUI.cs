using UnityEngine;
using UnityEngine.UI;
using TMPro;
using GW_Devpirot.Items;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 인벤토리의 개별 슬롯 UI를 관리하며 아이템 아이콘, 수량, 선택 상태를 시각화합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InventorySlotUI : MonoBehaviour
    {
        private const string k_MockupSlotResourcePath = "ingame/Bottom Icons Container";
        private const string k_SelectedSlotSpriteName = "Bottom Icons Container_select";
        private const string k_DefaultSlotSpriteName = "Bottom Icons Container_normal";
        private static Sprite[] s_mockupSlotSprites;

        #region 에디터 설정
        [SerializeField, Tooltip("[설명]: 아이템의 이미지를 표시할 아이콘 Image 컴포넌트입니다.")]
        private Image m_iconImage;

        [SerializeField, Tooltip("[설명]: 아이템의 수량을 표시할 TextMeshProUGUI 컴포넌트입니다.")]
        private TextMeshProUGUI m_amountText;

        [SerializeField, Tooltip("[설명]: 슬롯 클릭 이벤트를 수신할 Button 컴포넌트입니다.")]
        private Button m_slotButton;

        [SerializeField, Tooltip("[설명]: 현재 슬롯이 선택되었을 때 강조 표시를 할 배경 Image 컴포넌트입니다.")]
        private Image m_Selectable;

        [SerializeField, Tooltip("[설명]: 선택되지 않은 슬롯에 표시할 기본 배경 Sprite입니다.")]
        private Sprite m_defaultSlotSprite;

        [SerializeField, Tooltip("[설명]: 현재 선택된 슬롯에 표시할 강조 배경 Sprite입니다.")]
        private Sprite m_selectedSlotSprite;

        [SerializeField, Tooltip("[설명]: 쿨다운 오버레이 Image 컴포넌트입니다.")]
        private Image m_cooldownOverlay;

        private Image m_selectionOverlay;
        #endregion

        #region 내부 필드
        /// <summary>
        /// [설명]: 이 슬롯의 인벤토리 내 인덱스입니다.
        /// </summary>
        private int m_slotIndex;

        /// <summary>
        /// [설명]: 이 슬롯을 관리하는 상위 InventoryUI 참조입니다.
        /// </summary>
        private InventoryUI m_owner;
        #endregion

        #region 초기화 및 바인딩 로직
        /// <summary>
        /// [설명]: 슬롯의 인덱스와 소유자 UI를 설정하고 버튼 이벤트를 연결합니다.
        /// </summary>
        /// <param name="index">인벤토리 슬롯 인덱스</param>
        /// <param name="owner">상위 인벤토리 UI 객체</param>
        public void Initialize(int index, InventoryUI owner)
        {
            m_slotIndex = index;
            m_owner = owner;
            ApplyMockupSlotSprites();
            
            if (m_slotButton != null)
            {
                m_slotButton.onClick.RemoveAllListeners();
                m_slotButton.onClick.AddListener(() => m_owner.OnSlotClicked(m_slotIndex));
            }
            
            ClearSlot();
        }

        /// <summary>
        /// [기능]: 영상 목업에서 분리된 일반 및 선택 슬롯 리소스를 적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ApplyMockupSlotSprites()
        {
            if (s_mockupSlotSprites == null)
            {
                s_mockupSlotSprites = Resources.LoadAll<Sprite>(k_MockupSlotResourcePath);
            }

            string defaultSpriteName = GetDefaultSlotSpriteName(m_slotIndex);
            for (int index = 0; index < s_mockupSlotSprites.Length; index++)
            {
                Sprite sprite = s_mockupSlotSprites[index];
                if (sprite.name == defaultSpriteName)
                {
                    m_defaultSlotSprite = sprite;
                }

                if (sprite.name == k_SelectedSlotSpriteName)
                {
                    m_selectedSlotSprite = sprite;
                }
            }

            ApplyMockupSlotSize();
        }

        /// <summary>
        /// [기능]: 영상 리소스에서 현재 슬롯 위치에 대응하는 일반 Sprite 이름을 반환합니다.
        /// </summary>
        private static string GetDefaultSlotSpriteName(int slotIndex)
        {
            if (slotIndex <= 1)
            {
                return k_DefaultSlotSpriteName;
            }

            return $"Bottom Icons Container_{Mathf.Clamp(slotIndex, 2, 5)}";
        }

        /// <summary>
        /// [기능]: 잘린 Sprite의 원본 픽셀 크기를 슬롯과 선택 배경에 적용합니다.
        /// </summary>
        private void ApplyMockupSlotSize()
        {
            if (m_defaultSlotSprite == null)
            {
                return;
            }

            Vector2 nativeSize = m_defaultSlotSprite.rect.size;
            if (transform is RectTransform slotRect)
            {
                slotRect.sizeDelta = nativeSize;
            }

            if (m_Selectable != null)
            {
                RectTransform selectableRect = m_Selectable.rectTransform;
                selectableRect.anchorMin = new Vector2(0.5f, 0.5f);
                selectableRect.anchorMax = new Vector2(0.5f, 0.5f);
                selectableRect.pivot = new Vector2(0.5f, 0.5f);
                selectableRect.anchoredPosition = Vector2.zero;
                selectableRect.sizeDelta = nativeSize;
            }
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [설명]: 아이템 데이터와 수량 정보를 바탕으로 슬롯의 시각적 정보를 갱신합니다.
        /// </summary>
        /// <param name="data">표시할 아이템의 데이터 (ScriptableObject)</param>
        /// <param name="amount">아이템의 수량</param>
        public void UpdateSlot(ItemData data, int amount)
        {
            if (data == null)
            {
                ClearSlot();
                return;
            }

            if (m_iconImage != null)
            {
                // [Optimization]: 동일한 아이콘일 경우 갱신 건너뜀
                if (m_iconImage.sprite != data.Icon)
                {
                    if (data.Icon == null)
                    {
                        Debug.LogWarning($"[인벤토리슬롯] {data.ItemName}의 아이콘이 NULL입니다.");
                    }

                    m_iconImage.sprite = data.Icon;
                    m_iconImage.color = Color.white;
                    m_iconImage.enabled = true;
                    m_iconImage.gameObject.SetActive(true);
                }
            }
            else
            {
                Debug.LogError($"[인벤토리슬롯] m_iconImage 레퍼런스가 누락되었습니다! (슬롯 인덱스: {m_slotIndex})");
            }

            if (m_amountText != null)
            {
                // [Optimization]: 동일한 텍스트일 경우 갱신 건너뜀 (문자열 할당 방지)
                string targetText = amount > 1 ? amount.ToString() : "";
                if (m_amountText.text != targetText)
                {
                    m_amountText.text = targetText;
                    m_amountText.enabled = true;
                    m_amountText.gameObject.SetActive(true);
                }
            }
        }

        /// <summary>
        /// [설명]: 슬롯의 모든 정보를 초기화하고 아이콘을 숨깁니다.
        /// </summary>
        public void ClearSlot()
        {
            if (m_iconImage != null && m_iconImage.enabled)
            {
                m_iconImage.sprite = null;
                m_iconImage.enabled = false;
                m_iconImage.gameObject.SetActive(false);
            }

            if (m_amountText != null && m_amountText.enabled)
            {
                m_amountText.text = "";
                m_amountText.enabled = false;
                m_amountText.gameObject.SetActive(false);
            }

            // 슬롯 초기화 시 선택 상태도 함께 초기화합니다.
            SetSelected(false);
        }

        /// <summary>
        /// [설명]: 이 슬롯의 선택 상태(하이라이트)를 설정합니다.
        /// 활성화/비활성화가 아닌 색상 변경(Alpha)을 통해 시각적으로 표시합니다.
        /// </summary>
        /// <param name="isSelected">선택 여부</param>
        public void SetSelected(bool isSelected)
        {
            if (m_Selectable != null)
            {
                if (!m_Selectable.preserveAspect)
                {
                    m_Selectable.preserveAspect = true;
                }

                if (m_defaultSlotSprite != null && m_Selectable.sprite != m_defaultSlotSprite)
                {
                    m_Selectable.sprite = m_defaultSlotSprite;
                }

                Color targetBackgroundColor = isSelected
                    ? new Color(1f, 1f, 1f, 0f)
                    : Color.white;
                if (m_Selectable.color != targetBackgroundColor)
                {
                    m_Selectable.color = targetBackgroundColor;
                }
            }

            if (isSelected && m_selectedSlotSprite != null)
            {
                EnsureSelectionOverlay();
                m_selectionOverlay.sprite = m_selectedSlotSprite;
                m_selectionOverlay.color = Color.white;
                m_selectionOverlay.SetNativeSize();
                AlignSelectionOverlayBottom();
                m_selectionOverlay.enabled = true;
            }
            else if (m_selectionOverlay != null)
            {
                m_selectionOverlay.enabled = false;
            }
        }

        /// <summary>
        /// [기능]: 슬롯 쿨다운 비율(0~1)을 반투명 오버레이로 표시합니다. 0 이하일 때 오버레이를 숨깁니다.
        /// </summary>
        public void SetCooldown(float ratio)
        {
            float clampedRatio = Mathf.Clamp01(ratio);
            if (m_cooldownOverlay != null)
            {
                if (clampedRatio <= 0f)
                {
                    m_cooldownOverlay.enabled = false;
                    m_cooldownOverlay.gameObject.SetActive(false);
                }
                else
                {
                    m_cooldownOverlay.type = Image.Type.Filled;
                    m_cooldownOverlay.fillAmount = clampedRatio;
                    m_cooldownOverlay.enabled = true;
                    m_cooldownOverlay.gameObject.SetActive(true);
                }
            }
        }

        /// <summary>
        /// [기능]: 슬롯 레이아웃과 독립적으로 원본 크기를 유지하는 선택 강조 이미지를 준비합니다.
        /// </summary>
        private void EnsureSelectionOverlay()
        {
            if (m_selectionOverlay != null)
            {
                return;
            }

            Transform existingOverlay = transform.Find("SelectionOverlay");
            if (existingOverlay != null)
            {
                m_selectionOverlay = existingOverlay.GetComponent<Image>();
            }

            if (m_selectionOverlay == null)
            {
                GameObject overlayObject = new GameObject(
                    "SelectionOverlay",
                    typeof(RectTransform),
                    typeof(CanvasRenderer),
                    typeof(Image));
                overlayObject.transform.SetParent(transform, false);
                overlayObject.transform.SetSiblingIndex(0);
                m_selectionOverlay = overlayObject.GetComponent<Image>();
            }

            RectTransform overlayRect = m_selectionOverlay.rectTransform;
            overlayRect.anchorMin = new Vector2(0.5f, 0.5f);
            overlayRect.anchorMax = new Vector2(0.5f, 0.5f);
            overlayRect.pivot = new Vector2(0.5f, 0.5f);
            overlayRect.anchoredPosition = Vector2.zero;
            overlayRect.localScale = Vector3.one;
            m_selectionOverlay.raycastTarget = false;
            m_selectionOverlay.preserveAspect = true;
        }

        /// <summary>
        /// [기능]: 높이가 큰 선택 이미지의 하단을 기본 슬롯 하단에 맞춥니다.
        /// </summary>
        private void AlignSelectionOverlayBottom()
        {
            RectTransform overlayRect = m_selectionOverlay.rectTransform;
            RectTransform slotRect = transform as RectTransform;
            float slotHeight = slotRect != null ? slotRect.rect.height : 0f;
            float verticalOffset = (overlayRect.rect.height - slotHeight) * 0.5f;
            overlayRect.anchoredPosition = new Vector2(0f, verticalOffset);
        }
        #endregion
    }
}

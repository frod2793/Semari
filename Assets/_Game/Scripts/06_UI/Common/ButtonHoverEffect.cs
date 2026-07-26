using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 버튼 호버 시 적용할 시각 효과 범위를 정의합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum ButtonHoverEffectMode
    {
        ScaleAndColor = 0,
        ScaleOnly = 1
    }

    /// <summary>
    /// [기능]: 버튼의 포인터 호버 및 선택 상태를 공통 시각 효과로 표현합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class ButtonHoverEffect : MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        ISelectHandler,
        IDeselectHandler
    {
        #region 내부 상수 (Private Constants)
        private const string k_InteractionOverlayName = "InteractionColorOverlay";
        #endregion

        #region 직렬화 필드 (Serialized Fields)
        [Header("호버 대상")]
        [SerializeField] private RectTransform m_scaleTarget;
        [SerializeField] private Image m_background;
        [SerializeField] private TMP_Text m_label;

        [Header("호버 연출")]
        [SerializeField] private ButtonHoverEffectMode m_effectMode = ButtonHoverEffectMode.ScaleAndColor;
        [SerializeField, Min(1f)] private float m_hoverScale = 1.06f;
        [SerializeField, Min(0f)] private float m_duration = 0.12f;
        [SerializeField] private Color m_normalTextColor = Color.white;
        [SerializeField] private Color m_hoverTextColor = new(1f, 0.8509804f, 0.33333334f, 1f);
        [SerializeField] private Color m_hoverBackgroundColor = new(0.93333334f, 0.28235295f, 0.41568628f, 1f);
        #endregion

        #region 내부 상태 (Private State)
        private Vector3 m_normalScale;
        private bool m_isPointerOver;
        private bool m_isSelected;
        private Tween m_scaleTween;
        private Tween m_backgroundTween;
        private Tween m_labelTween;
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        /// <summary>
        /// [기능]: 직렬화 참조와 최초 비호버 상태를 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Awake()
        {
            GetComponent<Button>().transition = Selectable.Transition.None;

            if (m_effectMode == ButtonHoverEffectMode.ScaleAndColor)
            {
                EnsureInteractionOverlay();
            }

            if (m_scaleTarget == null)
            {
                m_scaleTarget = transform as RectTransform;
            }

            if (m_effectMode == ButtonHoverEffectMode.ScaleAndColor && m_label == null)
            {
                m_label = GetComponentInChildren<TMP_Text>(true);
            }

            m_normalScale = m_scaleTarget != null ? m_scaleTarget.localScale : Vector3.one;
            ApplyImmediate(false);
        }

        /// <summary>
        /// [기능]: 비활성화될 때 진행 중인 연출을 종료하고 기본 상태로 복원합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDisable()
        {
            m_isPointerOver = false;
            m_isSelected = false;
            KillTweens();
            ApplyImmediate(false);
        }

        /// <summary>
        /// [기능]: 오브젝트 제거 시 남아 있는 Tween을 정리합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            KillTweens();
        }
        #endregion

        #region 이벤트 처리 (Event Handlers)
        /// <summary>
        /// [기능]: 포인터 진입 상태를 호버 연출에 반영합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnPointerEnter(PointerEventData eventData)
        {
            m_isPointerOver = true;
            RefreshState();
        }

        /// <summary>
        /// [기능]: 포인터 이탈 상태를 호버 연출에 반영합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnPointerExit(PointerEventData eventData)
        {
            m_isPointerOver = false;
            RefreshState();
        }

        /// <summary>
        /// [기능]: 키보드 또는 게임패드 선택 상태를 호버 연출에 반영합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnSelect(BaseEventData eventData)
        {
            m_isSelected = true;
            RefreshState();
        }

        /// <summary>
        /// [기능]: 키보드 또는 게임패드 선택 해제를 호버 연출에 반영합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnDeselect(BaseEventData eventData)
        {
            m_isSelected = false;
            RefreshState();
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: 원본 버튼 이미지를 보존하면서 상호작용 색상 전용 흰색 오버레이를 준비합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void EnsureInteractionOverlay()
        {
            Button button = GetComponent<Button>();
            Image sourceImage = button.targetGraphic as Image;
            if (sourceImage == null)
            {
                sourceImage = GetComponent<Image>();
            }

            if (m_background != null && m_background != sourceImage)
            {
                ConfigureOverlayInteraction(m_background);
                return;
            }

            Transform existingOverlay = transform.Find(k_InteractionOverlayName);
            if (existingOverlay != null && existingOverlay.TryGetComponent(out Image existingImage))
            {
                m_background = existingImage;
                ConfigureOverlayInteraction(m_background);
                return;
            }

            if (sourceImage == null)
            {
                return;
            }

            Mask silhouetteMask = GetComponent<Mask>();
            if (silhouetteMask == null)
            {
                silhouetteMask = gameObject.AddComponent<Mask>();
            }
            silhouetteMask.showMaskGraphic = true;

            GameObject overlayObject = new(
                k_InteractionOverlayName,
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            RectTransform overlayTransform = overlayObject.GetComponent<RectTransform>();
            overlayTransform.SetParent(transform, false);
            overlayTransform.anchorMin = Vector2.zero;
            overlayTransform.anchorMax = Vector2.one;
            overlayTransform.offsetMin = Vector2.zero;
            overlayTransform.offsetMax = Vector2.zero;
            overlayTransform.SetAsFirstSibling();

            Image overlayImage = overlayObject.GetComponent<Image>();
            overlayImage.sprite = null;
            overlayImage.type = Image.Type.Simple;
            overlayImage.color = new Color(1f, 1f, 1f, 0f);
            ConfigureOverlayInteraction(overlayImage);
            m_background = overlayImage;

            button.transition = Selectable.Transition.None;
        }

        /// <summary>
        /// [기능]: 호버 색상 오버레이가 부모 Button의 포인터 입력을 가로채지 않도록 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="overlayImage">입력을 통과시킬 오버레이 이미지입니다.</param>
        private static void ConfigureOverlayInteraction(Image overlayImage)
        {
            if (overlayImage == null)
            {
                return;
            }

            overlayImage.raycastTarget = false;

            CanvasGroup overlayCanvasGroup = overlayImage.GetComponent<CanvasGroup>();
            if (overlayCanvasGroup == null)
            {
                overlayCanvasGroup = overlayImage.gameObject.AddComponent<CanvasGroup>();
            }

            overlayCanvasGroup.interactable = false;
            overlayCanvasGroup.blocksRaycasts = false;
        }

        /// <summary>
        /// [기능]: 현재 포인터 및 선택 상태에 맞는 Tween을 시작합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void RefreshState()
        {
            bool isHighlighted = m_isPointerOver || m_isSelected;
            KillTweens();

            if (m_scaleTarget != null)
            {
                Vector3 targetScale = isHighlighted ? m_normalScale * m_hoverScale : m_normalScale;
                m_scaleTween = m_scaleTarget
                    .DOScale(targetScale, m_duration)
                    .SetEase(isHighlighted ? Ease.OutBack : Ease.OutCubic)
                    .SetUpdate(true);
            }

            if (m_effectMode == ButtonHoverEffectMode.ScaleAndColor && m_background != null)
            {
                Color targetColor = m_hoverBackgroundColor;
                targetColor.a = isHighlighted ? m_hoverBackgroundColor.a : 0f;
                m_backgroundTween = DOTween
                    .To(() => m_background.color, color => m_background.color = color, targetColor, m_duration)
                    .SetUpdate(true);
            }

            if (m_effectMode == ButtonHoverEffectMode.ScaleAndColor && m_label != null)
            {
                Color targetColor = isHighlighted ? m_hoverTextColor : m_normalTextColor;
                m_labelTween = DOTween
                    .To(() => m_label.color, color => m_label.color = color, targetColor, m_duration)
                    .SetUpdate(true);
            }
        }

        /// <summary>
        /// [기능]: Tween 없이 지정한 호버 상태를 즉시 적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ApplyImmediate(bool isHighlighted)
        {
            if (m_scaleTarget != null)
            {
                m_scaleTarget.localScale = isHighlighted ? m_normalScale * m_hoverScale : m_normalScale;
            }

            if (m_effectMode == ButtonHoverEffectMode.ScaleAndColor && m_background != null)
            {
                Color backgroundColor = m_hoverBackgroundColor;
                backgroundColor.a = isHighlighted ? m_hoverBackgroundColor.a : 0f;
                m_background.color = backgroundColor;
            }

            if (m_effectMode == ButtonHoverEffectMode.ScaleAndColor && m_label != null)
            {
                m_label.color = isHighlighted ? m_hoverTextColor : m_normalTextColor;
            }
        }

        /// <summary>
        /// [기능]: 이 컴포넌트가 생성한 Tween만 안전하게 종료합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void KillTweens()
        {
            if (!ReferenceEquals(m_scaleTween, null))
            {
                m_scaleTween.Kill();
            }

            if (!ReferenceEquals(m_backgroundTween, null))
            {
                m_backgroundTween.Kill();
            }

            if (!ReferenceEquals(m_labelTween, null))
            {
                m_labelTween.Kill();
            }

            m_scaleTween = null;
            m_backgroundTween = null;
            m_labelTween = null;
        }
        #endregion
    }
}

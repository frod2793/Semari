using UnityEngine;
using UnityEngine.UI;
using TMPro;
using VContainer;
using DG.Tweening;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 상호작용 프롬프트 및 가방 보관 차징 UI의 가시성과 텍스트를 제어하는 컴포넌트입니다. (인게임 서브 뷰)
    /// [작성자]: 윤승종
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class InteractionUI : InGameSubViewBase<InteractionViewModel>
    {
        #region 내부 필드 (Private Fields)
        private CanvasGroup m_canvasGroup;
        private RectTransform m_rectTransform;
        private TMP_Text m_promptText;

        [Header("가방 보관 차징 UI 참조")]
        [SerializeField] private Image m_holdProgressFill;
        [SerializeField] private TMP_Text m_holdTargetText;
        
        private Tween m_fadeTween;
        private Tween m_scaleTween;
        #endregion

        #region 초기화
        public override void Initialize(InteractionViewModel viewModel)
        {
            m_canvasGroup = GetComponent<CanvasGroup>();
            m_rectTransform = GetComponent<RectTransform>();
            m_promptText = GetComponentInChildren<TMP_Text>(true);

            if (m_holdProgressFill == null || m_holdTargetText == null)
            {
                Debug.LogError($"[InteractionUI] {gameObject.name}: m_holdProgressFill or m_holdTargetText is unassigned in Inspector.");
            }

            // UI 레이아웃 및 상호작용 방해 금지 설정
            if (m_canvasGroup != null)
            {
                m_canvasGroup.interactable = false;
                m_canvasGroup.blocksRaycasts = false;
            }

            base.Initialize(viewModel);

            if (m_viewModel != null)
            {
                // [Initial Sync]: 초기 상태 동기화
                UpdateText(m_viewModel.InteractionText);
                UpdateHoldProgress(m_viewModel.BagStoreHoldProgress);
                UpdateHoldTargetText(m_viewModel.BagStoreTargetItemName);
                OnBagStoreHoldingStateChangedHandler(m_viewModel.IsBagStoreHolding);
                ApplyInitialState(m_viewModel.IsVisible || m_viewModel.IsBagStoreHolding);
                
                Debug.Log($"[InteractionUI] 초기화 완료 - TextFound: {m_promptText != null}");
            }
        }

        protected override void BindEvents()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnTextChanged += UpdateText;
                m_viewModel.OnVisibilityChanged += OnVisibilityChangedHandler;
                m_viewModel.OnBagStoreHoldProgressChanged += UpdateHoldProgress;
                m_viewModel.OnBagStoreHoldingStateChanged += OnBagStoreHoldingStateChangedHandler;
                m_viewModel.OnBagStoreTargetItemNameChanged += UpdateHoldTargetText;
            }
        }

        protected override void UnbindEvents()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnTextChanged -= UpdateText;
                m_viewModel.OnVisibilityChanged -= OnVisibilityChangedHandler;
                m_viewModel.OnBagStoreHoldProgressChanged -= UpdateHoldProgress;
                m_viewModel.OnBagStoreHoldingStateChanged -= OnBagStoreHoldingStateChangedHandler;
                m_viewModel.OnBagStoreTargetItemNameChanged -= UpdateHoldTargetText;
            }

            m_fadeTween?.Kill();
            m_scaleTween?.Kill();
        }

        /// <summary>
        /// [기능]: UI의 초기 시각적 상태를 설정합니다. 연출 없이 즉시 반영합니다.
        /// </summary>
        private void ApplyInitialState(bool isVisible)
        {
            if (m_canvasGroup != null)
            {
                m_canvasGroup.alpha = isVisible ? 1f : 0f;
            }

            if (m_rectTransform != null)
            {
                m_rectTransform.localScale = isVisible ? Vector3.one : Vector3.one * 0.8f;
            }
        }
        #endregion

        #region 뷰 업데이트 로직
        private void OnVisibilityChangedHandler(bool isVisible)
        {
            RefreshPanelVisibility();
        }

        private void OnBagStoreHoldingStateChangedHandler(bool isHolding)
        {
            if (m_holdProgressFill != null)
            {
                m_holdProgressFill.gameObject.SetActive(isHolding);
            }

            if (m_holdTargetText != null)
            {
                m_holdTargetText.gameObject.SetActive(isHolding);
            }

            RefreshPanelVisibility();
        }

        private void RefreshPanelVisibility()
        {
            bool shouldBeActive = m_viewModel != null && (m_viewModel.IsVisible || m_viewModel.IsBagStoreHolding);
            SetPanelActive(shouldBeActive);
        }

        /// <summary>
        /// [기능]: 가시성 상태에 따라 애니메이션 연출과 함께 패널을 활성화/비활성화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void SetPanelActive(bool isActive)
        {
            m_fadeTween?.Kill();
            m_scaleTween?.Kill();

            if (isActive)
            {
                // 나타날 때: 페이드 인 + 스케일 업 (Bounce)
                m_fadeTween = DOTween.To(() => m_canvasGroup.alpha, x => m_canvasGroup.alpha = x, 1f, 0.2f).SetEase(Ease.OutCubic);
                m_scaleTween = m_rectTransform.DOScale(1f, 0.3f).SetEase(Ease.OutBack);
            }
            else
            {
                // 사라질 때: 페이드 아웃 + 스케일 다운
                m_fadeTween = DOTween.To(() => m_canvasGroup.alpha, x => m_canvasGroup.alpha = x, 0f, 0.15f).SetEase(Ease.InCubic);
                m_scaleTween = m_rectTransform.DOScale(0.8f, 0.15f).SetEase(Ease.InCubic);
            }
        }

        /// <summary>
        /// [기능]: 상호작용 텍스트 내용을 갱신합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateText(string newText)
        {
            if (m_promptText != null && (m_viewModel == null || !m_viewModel.IsBagStoreHolding))
            {
                m_promptText.text = newText;
            }
        }

        private void UpdateHoldProgress(float progress)
        {
            if (m_holdProgressFill != null)
            {
                m_holdProgressFill.fillAmount = Mathf.Clamp01(progress);
            }
        }

        private void UpdateHoldTargetText(string itemName)
        {
            string text = string.IsNullOrEmpty(itemName) ? string.Empty : $"가방에 보관 중... [{itemName}]";
            if (m_holdTargetText != null)
            {
                m_holdTargetText.text = text;
            }
        }
        #endregion
    }
}

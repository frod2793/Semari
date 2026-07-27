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

        [Header("접근 안내 UI 참조")]
        [SerializeField] private TMP_Text m_promptText;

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
            ResolvePromptText();

            if (m_promptText == null
                || m_holdProgressFill == null
                || m_holdTargetText == null)
            {
                Debug.LogError($"[InteractionUI] {gameObject.name}: 필수 UI 참조가 Inspector에 할당되지 않았습니다.");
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
                m_viewModel.OnItemDetailsChanged += RefreshPromptText;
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
                m_viewModel.OnItemDetailsChanged -= RefreshPromptText;
                m_viewModel.OnVisibilityChanged -= OnVisibilityChangedHandler;
                m_viewModel.OnBagStoreHoldProgressChanged -= UpdateHoldProgress;
                m_viewModel.OnBagStoreHoldingStateChanged -= OnBagStoreHoldingStateChangedHandler;
                m_viewModel.OnBagStoreTargetItemNameChanged -= UpdateHoldTargetText;
            }

            m_fadeTween?.Kill();
            m_scaleTween?.Kill();
        }

        /// <summary>
        /// [기능]: 명시적 프롬프트 참조를 우선하고 가방 홀드 텍스트를 제외한 안전한 대상을 찾습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-27
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 홀드 대상 텍스트가 일반 프롬프트로 잘못 선택되는 문제를 방지했습니다.
        /// </summary>
        private void ResolvePromptText()
        {
            if (m_promptText != null)
            {
                return;
            }

            TMP_Text ownText = GetComponent<TMP_Text>();
            if (ownText != null && ownText != m_holdTargetText)
            {
                m_promptText = ownText;
                return;
            }

            TMP_Text[] candidates = GetComponentsInChildren<TMP_Text>(true);
            for (int index = 0; index < candidates.Length; index++)
            {
                if (candidates[index] != null
                    && candidates[index] != m_holdTargetText)
                {
                    m_promptText = candidates[index];
                    return;
                }
            }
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
                RefreshPromptText();
            }
        }

        /// <summary>
        /// [기능]: 일반 프롬프트 또는 아이템명·가격·조작 안내를 현재 상태에 맞춰 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-27
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 목업의 우하단 아이템 접근 정보 구성을 실제 텍스트 요소로 구현했습니다.
        /// </summary>
        private void RefreshPromptText()
        {
            if (m_promptText == null || m_viewModel == null)
            {
                return;
            }

            if (!m_viewModel.HasItemDetails)
            {
                m_promptText.text = m_viewModel.InteractionText;
                return;
            }

            m_promptText.text =
                $"<size=24>{m_viewModel.TargetItemName}</size>\n"
                + $"<size=30><b>${m_viewModel.TargetItemPrice:N0}</b></size>\n"
                + "<size=19><b><color=#F24870>[E]</color></b> 손에 들기\n"
                + "<b><color=#F24870>[B]</color></b> 1.5초 유지 · 가방 보관</size>";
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

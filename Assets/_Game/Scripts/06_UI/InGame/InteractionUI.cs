using UnityEngine;
using TMPro;
using VContainer;
using DG.Tweening;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 상호작용 프롬프트 UI의 가시성과 텍스트를 제어하는 컴포넌트입니다.
    ///         인스펙터 의존성을 제거하고 컴포넌트 자동 탐색 및 CanvasGroup 제어를 통해 안정성을 극대화했습니다.
    /// [작성자]: 윤승종
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public class InteractionUI : MonoBehaviour
    {
        #region 내부 필드 (Private Fields)
        private InteractionViewModel m_viewModel;
        private CanvasGroup m_canvasGroup;
        private RectTransform m_rectTransform;
        private TMP_Text m_promptText;
        
        private Tween m_fadeTween;
        private Tween m_scaleTween;
        #endregion

        #region 의존성 주입 및 초기화
        /// <summary>
        /// [기능]: VContainer를 통해 뷰모델을 주입받고 컴포넌트를 자동 구성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public void Construct(InteractionViewModel viewModel)
        {
            m_viewModel = viewModel;

            // [Component Discovery]: 인스펙터 설정 없이 내부에서 탐색
            m_canvasGroup = GetComponent<CanvasGroup>();
            m_rectTransform = GetComponent<RectTransform>();
            m_promptText = GetComponentInChildren<TMP_Text>(true);

            // [Safety Check]: 필수 컴포넌트 확인
            if (m_promptText == null)
            {
                Debug.LogError($"[InteractionUI] 하위에서 TMP_Text를 찾을 수 없습니다! UI가 정상적으로 표시되지 않습니다. (Path: {gameObject.name})");
            }

            // UI 레이아웃 및 상호작용 방해 금지 설정
            if (m_canvasGroup != null)
            {
                m_canvasGroup.interactable = false;
                m_canvasGroup.blocksRaycasts = false;
            }

            if (m_viewModel != null)
            {
                // 이벤트 중복 구독 방지
                m_viewModel.OnTextChanged -= UpdateText;
                m_viewModel.OnVisibilityChanged -= SetPanelActive;

                m_viewModel.OnTextChanged += UpdateText;
                m_viewModel.OnVisibilityChanged += SetPanelActive;

                // [Initial Sync]: 초기 상태 동기화
                UpdateText(m_viewModel.InteractionText);
                ApplyInitialState(m_viewModel.IsVisible);
                
                Debug.Log($"[InteractionUI] 초기화 완료 - TextFound: {m_promptText != null}, VM Hash: {m_viewModel.GetHashCode()}");
            }
            else
            {
                Debug.LogError("[InteractionUI] InteractionViewModel이 주입되지 않았습니다!");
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

        private void OnDestroy()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnTextChanged -= UpdateText;
                m_viewModel.OnVisibilityChanged -= SetPanelActive;
            }

            m_fadeTween?.Kill();
            m_scaleTween?.Kill();
        }
        #endregion

        #region 내부 로직 (Private Methods)
        /// <summary>
        /// [기능]: 상호작용 안내 문구를 갱신합니다.
        /// </summary>
        private void UpdateText(string text)
        {
            if (m_promptText == null) return;

            string finalValue = string.IsNullOrWhiteSpace(text) ? "[E] 상호작용" : text;
            
            // 변경이 있을 때만 텍스트 대입 및 연출
            if (m_promptText.text != finalValue)
            {
                m_promptText.text = finalValue;
                
                // 가벼운 펀치 효과 (가시 상태일 때만)
                if (m_viewModel != null && m_viewModel.IsVisible)
                {
                    m_promptText.transform.DOPunchScale(Vector3.one * 0.1f, 0.2f).SetUpdate(true);
                }
            }
        }

        /// <summary>
        /// [기능]: 패널의 가시성을 트윈 애니메이션과 함께 제어합니다.
        /// </summary>
        private void SetPanelActive(bool isActive)
        {
            if (m_canvasGroup == null) return;

            // 이전 연출 정리
            m_fadeTween?.Kill();
            m_scaleTween?.Kill();

            if (isActive)
            {
                // 항상 최상단에 표시되도록 설정
                transform.SetAsLastSibling();

                // 가시성 확보 로직 (페이드 인)
                m_fadeTween = DOTween.To(() => m_canvasGroup.alpha, x => m_canvasGroup.alpha = x, 1f, 0.15f)
                    .SetEase(Ease.OutCubic)
                    .SetUpdate(true);

                // 스케일 연출 (스냅감 있는 등장)
                if (m_rectTransform != null)
                {
                    m_scaleTween = m_rectTransform.DOScale(1f, 0.2f)
                        .SetEase(Ease.OutBack)
                        .SetUpdate(true);
                }
                
                Debug.Log($"[InteractionUI] Visible -> TRUE (Text: {m_promptText?.text})");
            }
            else
            {
                // 가시성 제거 로직 (페이드 아웃)
                m_fadeTween = DOTween.To(() => m_canvasGroup.alpha, x => m_canvasGroup.alpha = x, 0f, 0.1f)
                    .SetEase(Ease.InQuad)
                    .SetUpdate(true);

                // 스케일 축소
                if (m_rectTransform != null)
                {
                    m_scaleTween = m_rectTransform.DOScale(0.8f, 0.1f)
                        .SetEase(Ease.InQuad)
                        .SetUpdate(true);
                }
                
                Debug.Log("[InteractionUI] Visible -> FALSE");
            }
        }
        #endregion
    }
}

using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 타이틀 진입 전 이미지 기반 스플래시 연출을 표시합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SplashPanelView : MonoBehaviour
    {
        private const float k_IntroDelay = 0.15f;
        private const float k_TitleEnterDuration = 0.45f;
        private const float k_HoldDuration = 1.15f;
        private const float k_FadeDuration = 0.28f;
        private const float k_TitleStartOffsetY = -80f;

        #region UI 참조 (Inspector)
        [Header("스플래시 UI")]
        [SerializeField] private GameObject m_panelRoot;
        [SerializeField] private CanvasGroup m_panelCanvasGroup;
        [SerializeField] private Image m_backgroundImage;
        [SerializeField] private Image m_splashTitleImage;
        [SerializeField] private CanvasGroup m_titleCanvasGroup;
        #endregion

        #region 내부 필드 (Private Fields)
        private SplashSessionState m_sessionState;
        private Sequence m_sequence;
        private bool m_isCompleted;
        #endregion

        #region 이벤트 (Events)
        public event Action Completed;
        #endregion

        #region 공개 프로퍼티 (Public Properties)
        public bool IsCompleted => m_isCompleted;
        #endregion

        #region 초기화 (Initialization)
        /// <summary>
        /// [기능]: 실행 세션 상태를 주입받습니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="sessionState">스플래시 최초 재생 상태입니다.</param>
        [Inject]
        public void Initialize(SplashSessionState sessionState)
        {
            m_sessionState = sessionState;
        }
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        /// <summary>
        /// [기능]: 최초 진입이면 스플래시를 재생하고 재진입이면 즉시 숨깁니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Start()
        {
            if (m_sequence != null)
            {
                if (m_sequence.IsActive())
                {
                    return;
                }

                m_sequence = null;
            }

            if (m_sessionState != null && !m_sessionState.TryBeginSplash())
            {
                CompletePresentation();
                return;
            }

            if (m_sessionState == null)
            {
                Debug.LogWarning("[SplashPanelView] 세션 상태가 없어 현재 씬에서 스플래시를 재생합니다.");
            }

            if (!HasRequiredReferences())
            {
                Debug.LogError("[SplashPanelView] 필수 UI 참조가 누락되어 스플래시를 종료합니다.");
                CompletePresentation();
                return;
            }

            PlaySequence();
        }

        /// <summary>
        /// [기능]: 비활성화될 때 View가 소유한 진행 중 Sequence를 종료합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDisable()
        {
            StopSequence();
        }

        /// <summary>
        /// [기능]: View가 파괴될 때 View가 소유한 진행 중 Sequence를 종료합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            StopSequence();
        }
        #endregion

        #region 내부 로직 (Private Methods)
        /// <summary>
        /// [기능]: 원본 영상과 같은 2.03초 타이틀 진입 Sequence를 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void PlaySequence()
        {
            RectTransform titleRect = m_splashTitleImage.rectTransform;
            Vector2 targetPosition = titleRect.anchoredPosition;

            m_panelRoot.SetActive(true);
            m_panelCanvasGroup.alpha = 1f;
            m_panelCanvasGroup.blocksRaycasts = true;
            m_panelCanvasGroup.interactable = false;
            m_titleCanvasGroup.alpha = 0f;
            titleRect.anchoredPosition =
                targetPosition + new Vector2(0f, k_TitleStartOffsetY);
            titleRect.localScale = Vector3.one * 0.9f;

            m_sequence = DOTween.Sequence()
                .SetId(this)
                .SetUpdate(true)
                .AppendInterval(k_IntroDelay)
                .Append(DOTween.To(
                    () => titleRect.anchoredPosition,
                    value => titleRect.anchoredPosition = value,
                    targetPosition,
                    k_TitleEnterDuration)
                    .SetEase(Ease.OutBack))
                .Join(DOTween.To(
                    () => titleRect.localScale,
                    value => titleRect.localScale = value,
                    Vector3.one,
                    k_TitleEnterDuration)
                    .SetEase(Ease.OutBack))
                .Join(DOTween.To(
                    () => m_titleCanvasGroup.alpha,
                    value => m_titleCanvasGroup.alpha = value,
                    1f,
                    k_TitleEnterDuration))
                .AppendInterval(k_HoldDuration)
                .Append(DOTween.To(
                    () => m_panelCanvasGroup.alpha,
                    value => m_panelCanvasGroup.alpha = value,
                    0f,
                    k_FadeDuration))
                .OnComplete(HandleSequenceCompleted);
        }

        /// <summary>
        /// [기능]: 완료된 Sequence 참조를 정리하고 스플래시 표시를 완료합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleSequenceCompleted()
        {
            m_sequence = null;
            CompletePresentation();
        }

        /// <summary>
        /// [기능]: 스플래시 표시를 한 번만 완료하고 완료 신호를 발행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void CompletePresentation()
        {
            if (m_isCompleted)
            {
                return;
            }

            m_isCompleted = true;
            HideImmediate();
            Completed?.Invoke();
        }

        /// <summary>
        /// [기능]: 필수 직렬화 참조가 모두 유효한지 확인합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <returns>모든 참조가 유효하면 true입니다.</returns>
        private bool HasRequiredReferences()
        {
            return m_panelRoot != null
                && m_panelCanvasGroup != null
                && m_backgroundImage != null
                && m_splashTitleImage != null
                && m_titleCanvasGroup != null;
        }

        /// <summary>
        /// [기능]: 스플래시의 입력 차단을 해제하고 패널을 숨깁니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HideImmediate()
        {
            if (m_panelCanvasGroup != null)
            {
                m_panelCanvasGroup.alpha = 0f;
                m_panelCanvasGroup.blocksRaycasts = false;
            }

            GameObject target = m_panelRoot != null ? m_panelRoot : gameObject;
            target.SetActive(false);
        }

        /// <summary>
        /// [기능]: View가 소유한 Sequence를 종료하고 참조를 정리합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void StopSequence()
        {
            if (m_sequence != null)
            {
                m_sequence.Kill(false);
                m_sequence = null;
            }
        }
        #endregion
    }
}

using UnityEngine;
using TMPro;
using VContainer;
using Cysharp.Threading.Tasks;
using DG.Tweening;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 네트워크 지연 상황에서 사용자 입력을 차단하고 로딩 연출을 보여주는 뷰(View) 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class LoadingPanelView : MonoBehaviour
    {
        #region UI 참조 (Inspector)
        [SerializeField] private GameObject m_rootPanel;
        [SerializeField] private CanvasGroup m_visualCanvasGroup;
        [SerializeField] private TextMeshProUGUI m_loadingText;
        [SerializeField] private RectTransform m_loadingIcon;
        [SerializeField] private RectTransform m_mockupBackground;
        [SerializeField] private RectTransform m_titleRect;
        [SerializeField] private RectTransform m_descriptionRect;
        [SerializeField] private CanvasGroup m_descriptionCanvasGroup;
        [SerializeField] private RectTransform m_loadingIndicator;

        [Header("진입 연출")]
        [SerializeField, Range(0.1f, 3f)] private float m_entranceSpeed = 1f;
        #endregion

        #region 내부 필드 (Private Fields)
        private const float k_SequenceDuration = 5.03f;
        private const float k_FadeStartTime = 0.53f;
        private const float k_FadeDuration = 0.47f;
        private const float k_ElementSlideDuration = 0.37f;
        private const float k_DescriptionStartTime = 0.90f;
        private const float k_DescriptionDuration = 0.10f;
        private const float k_IconRotationDuration = 1.00f;
        private const int k_DotIntervalMilliseconds = 500;
        private const float k_TitleStartOffsetX = 626f;
        private const float k_DescriptionStartOffsetX = 120f;
        private const float k_LoadingStartOffsetX = -420f;
        private const string k_DefaultLoadingMessage = "LOADING";

        private LoadingPanelViewModel m_viewModel;
        private System.Threading.CancellationTokenSource m_animationCts;
        private Tween m_iconRotationTween;
        private Sequence m_entranceSequence;
        private Vector2 m_backgroundTargetPosition;
        private Vector2 m_titleTargetPosition;
        private Vector2 m_descriptionTargetPosition;
        private Vector2 m_loadingTargetPosition;
        private bool m_hasCachedEntranceTargets;
        private string m_currentBaseText = k_DefaultLoadingMessage;
        #endregion

        #region 초기화 (Initialization)
        /// <summary>
        /// [기능]: VContainer를 통해 뷰모델 의존성을 주입하고 이벤트를 연결합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중괄호 생략 복구 및 초기 세팅 보완
        /// </summary>
        /// <param name="viewModel">로딩 패널 뷰모델 객체</param>
        [Inject]
        public void Construct(LoadingPanelViewModel viewModel)
        {
            m_viewModel = viewModel;
            
            if (m_viewModel != null)
            {
                m_viewModel.OnLoadingStateChanged += HandleLoadingStateChanged;
            }
            
            // 초기 상태는 숨김
            if (m_rootPanel != null)
            {
                m_rootPanel.SetActive(false);
            }
        }

        /// <summary>
        /// [기능]: 이벤트를 구독 해제하고 텍스트 애니메이션을 중지합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnLoadingStateChanged -= HandleLoadingStateChanged;
            }
            StopAnimation();
        }
        #endregion

        #region 이벤트 핸들러 (Event Handlers)
        /// <summary>
        /// [기능]: 로딩 상태 업데이트 이벤트를 처리하여 패널 활성화 여부를 전환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        /// <param name="message">로딩 텍스트에 나타낼 메시지</param>
        /// <param name="isActive">패널 활성화 상태 여부</param>
        private void HandleLoadingStateChanged(string message, bool isActive)
        {
            if (!isActive)
            {
                StopAnimation();
                if (m_rootPanel != null)
                {
                    m_rootPanel.SetActive(false);
                }
                return;
            }

            StartAnimation(message);
        }
        #endregion

        #region 내부 로직 (Private Methods)
        /// <summary>
        /// [기능]: Loading.mp4의 페이드 타이밍과 반복 로딩 연출을 처음부터 재생합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void PlayEntrance()
        {
            PrepareEntranceState();
            if (!HasEntranceReferences())
            {
                Debug.LogError("[LoadingPanelView] 로딩 연출 필수 참조가 누락되었습니다.");
                return;
            }

            if (m_rootPanel != null && !m_rootPanel.activeSelf)
            {
                m_rootPanel.SetActive(true);
            }

            m_entranceSequence = DOTween.Sequence()
                .SetId(this)
                .SetUpdate(true);
            m_entranceSequence.Insert(
                k_FadeStartTime,
                DOTween.To(
                    () => m_visualCanvasGroup.alpha,
                    value => m_visualCanvasGroup.alpha = value,
                    1f,
                    k_FadeDuration).SetEase(Ease.InSine));
            m_entranceSequence.Insert(
                k_FadeStartTime,
                DOTween.To(
                        () => m_mockupBackground.anchoredPosition,
                        value => m_mockupBackground.anchoredPosition = value,
                        m_backgroundTargetPosition,
                        k_FadeDuration)
                    .SetEase(Ease.OutCubic));
            m_entranceSequence.Insert(
                k_FadeStartTime,
                DOTween.To(
                        () => m_titleRect.anchoredPosition,
                        value => m_titleRect.anchoredPosition = value,
                        m_titleTargetPosition,
                        k_ElementSlideDuration)
                    .SetEase(Ease.OutQuad));
            m_entranceSequence.Insert(
                k_DescriptionStartTime,
                DOTween.To(
                        () => m_descriptionRect.anchoredPosition,
                        value => m_descriptionRect.anchoredPosition = value,
                        m_descriptionTargetPosition,
                        k_DescriptionDuration)
                    .SetEase(Ease.OutQuad));
            m_entranceSequence.Insert(
                k_DescriptionStartTime,
                DOTween.To(
                        () => m_descriptionCanvasGroup.alpha,
                        value => m_descriptionCanvasGroup.alpha = value,
                        1f,
                        k_DescriptionDuration)
                    .SetEase(Ease.Linear));
            m_entranceSequence.Insert(
                k_FadeStartTime,
                DOTween.To(
                        () => m_loadingIndicator.anchoredPosition,
                        value => m_loadingIndicator.anchoredPosition = value,
                        m_loadingTargetPosition,
                        k_ElementSlideDuration)
                    .SetEase(Ease.OutQuad));
            m_entranceSequence.AppendInterval(
                Mathf.Max(0f, k_SequenceDuration - m_entranceSequence.Duration()));
            m_entranceSequence.timeScale = Mathf.Clamp(m_entranceSpeed, 0.1f, 3f);

            StartIconRotation();
            StartTextAnimation(m_currentBaseText);
        }

        /// <summary>
        /// [기능]: 패널 활성화 전에 영상의 암전 시작 상태를 적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void PrepareEntranceState()
        {
            StopAnimation();
            CacheEntranceTargets();
            if (!HasEntranceReferences())
            {
                return;
            }

            m_visualCanvasGroup.alpha = 0f;
            m_visualCanvasGroup.interactable = false;
            m_visualCanvasGroup.blocksRaycasts = true;
            m_mockupBackground.anchoredPosition = m_backgroundTargetPosition;
            m_mockupBackground.localScale = Vector3.one;
            m_titleRect.anchoredPosition =
                m_titleTargetPosition + Vector2.right * k_TitleStartOffsetX;
            m_descriptionRect.anchoredPosition =
                m_descriptionTargetPosition + Vector2.right * k_DescriptionStartOffsetX;
            m_descriptionCanvasGroup.alpha = 0f;
            m_loadingIndicator.anchoredPosition =
                m_loadingTargetPosition + Vector2.right * k_LoadingStartOffsetX;

            if (m_loadingIcon != null)
            {
                m_loadingIcon.localRotation = Quaternion.identity;
            }
        }

        /// <summary>
        /// [기능]: 진입 연출 대상의 정위치를 최초 한 번 저장합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void CacheEntranceTargets()
        {
            if (m_hasCachedEntranceTargets ||
                m_mockupBackground == null ||
                m_titleRect == null ||
                m_descriptionRect == null ||
                m_descriptionCanvasGroup == null ||
                m_loadingIndicator == null)
            {
                return;
            }

            m_backgroundTargetPosition = m_mockupBackground.anchoredPosition;
            m_titleTargetPosition = m_titleRect.anchoredPosition;
            m_descriptionTargetPosition = m_descriptionRect.anchoredPosition;
            m_loadingTargetPosition = m_loadingIndicator.anchoredPosition;
            m_hasCachedEntranceTargets = true;
        }

        /// <summary>
        /// [기능]: DOTween 진입 연출에 필요한 참조가 연결되었는지 확인합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <returns>필수 참조가 모두 있으면 true입니다.</returns>
        private bool HasEntranceReferences()
        {
            return m_visualCanvasGroup != null &&
                m_mockupBackground != null &&
                m_titleRect != null &&
                m_descriptionRect != null &&
                m_descriptionCanvasGroup != null &&
                m_loadingIndicator != null;
        }

        /// <summary>
        /// [기능]: 텍스트 연출 애니메이션 태스크를 가동합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        /// <param name="baseText">기초 메시지 문자열</param>
        private void StartAnimation(string baseText)
        {
            m_currentBaseText = string.IsNullOrWhiteSpace(baseText)
                ? k_DefaultLoadingMessage
                : baseText;
            PlayEntrance();
        }

        /// <summary>
        /// [기능]: 지정한 기준 문구로 로딩 점 애니메이션을 시작합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="baseText">기준 로딩 문구입니다.</param>
        private void StartTextAnimation(string baseText)
        {
            m_animationCts = new System.Threading.CancellationTokenSource();
            AnimateTextAsync(baseText, m_animationCts.Token).Forget();
        }

        /// <summary>
        /// [기능]: 텍스트 연출 애니메이션 취소 토큰을 발행하여 비동기 루프를 중지합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private void StopAnimation()
        {
            if (m_animationCts != null)
            {
                m_animationCts.Cancel();
                m_animationCts.Dispose();
                m_animationCts = null;
            }

            if (!ReferenceEquals(m_iconRotationTween, null))
            {
                m_iconRotationTween.Kill();
                m_iconRotationTween = null;
            }

            if (!ReferenceEquals(m_entranceSequence, null))
            {
                m_entranceSequence.Kill(false);
                m_entranceSequence = null;
            }
        }

        /// <summary>
        /// [기능]: 로딩 아이콘을 시간 배율과 무관하게 계속 회전시킵니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void StartIconRotation()
        {
            if (m_loadingIcon == null)
            {
                return;
            }

            float speed = Mathf.Clamp(m_entranceSpeed, 0.1f, 3f);
            m_iconRotationTween = m_loadingIcon
                .DOLocalRotate(
                    new Vector3(0f, 0f, -360f),
                    k_IconRotationDuration / speed,
                    RotateMode.FastBeyond360)
                .SetEase(Ease.Linear)
                .SetLoops(-1, LoopType.Restart)
                .SetUpdate(true);
        }

        /// <summary>
        /// [기능]: 500ms 간격으로 메시지에 온점(.)을 추가하는 애니메이션 루프입니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        /// <param name="baseText">기준 텍스트</param>
        /// <param name="token">취소 토큰</param>
        private async UniTaskVoid AnimateTextAsync(
            string baseText,
            System.Threading.CancellationToken token)
        {
            int dotCount = 0;
            float speed = Mathf.Clamp(m_entranceSpeed, 0.1f, 3f);
            int delayMilliseconds =
                Mathf.RoundToInt(k_DotIntervalMilliseconds / speed);
            try
            {
                while (!token.IsCancellationRequested)
                {
                    if (m_loadingText != null)
                    {
                        m_loadingText.text = baseText + new string('.', dotCount);
                    }
                    dotCount = (dotCount + 1) % 4;
                    await UniTask.Delay(
                        delayMilliseconds,
                        ignoreTimeScale: true,
                        cancellationToken: token);
                }
            }
            catch (System.OperationCanceledException) { }
        }
        #endregion
    }
}

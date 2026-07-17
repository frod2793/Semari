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
        [SerializeField] private TextMeshProUGUI m_loadingText;
        [SerializeField] private RectTransform m_loadingIcon;
        #endregion

        #region 내부 필드 (Private Fields)
        private LoadingPanelViewModel m_viewModel;
        private System.Threading.CancellationTokenSource m_animationCts;
        private Tween m_iconRotationTween;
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
            if (m_rootPanel != null)
            {
                m_rootPanel.SetActive(isActive);
            }

            if (isActive)
            {
                StartAnimation(message);
            }
            else
            {
                StopAnimation();
            }
        }
        #endregion

        #region 내부 로직 (Private Methods)
        /// <summary>
        /// [기능]: 텍스트 연출 애니메이션 태스크를 가동합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        /// <param name="baseText">기초 메시지 문자열</param>
        private void StartAnimation(string baseText)
        {
            StopAnimation();
            m_animationCts = new System.Threading.CancellationTokenSource();
            StartIconRotation();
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

            m_iconRotationTween = m_loadingIcon
                .DOLocalRotate(new Vector3(0f, 0f, -360f), 1f, RotateMode.FastBeyond360)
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
        private async UniTaskVoid AnimateTextAsync(string baseText, System.Threading.CancellationToken token)
        {
            int dotCount = 0;
            try
            {
                while (!token.IsCancellationRequested)
                {
                    if (m_loadingText != null)
                    {
                        m_loadingText.text = baseText + new string('.', dotCount);
                    }
                    dotCount = (dotCount + 1) % 4;
                    await UniTask.Delay(500, cancellationToken: token);
                }
            }
            catch (System.OperationCanceledException) { }
        }
        #endregion
    }
}

using UnityEngine;
using TMPro;
using VContainer;
using Cysharp.Threading.Tasks;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 네트워크 지연 상황에서 사용자 입력을 차단하고 로딩 연출을 보여주는 뷰(View) 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class LoadingPanelView : MonoBehaviour
    {
        #region UI 참조
        [SerializeField] private GameObject m_rootPanel;
        [SerializeField] private TextMeshProUGUI m_loadingText;
        #endregion

        #region 내부 변수
        private LoadingPanelViewModel m_viewModel;
        private System.Threading.CancellationTokenSource m_animationCts;
        #endregion

        #region 초기화 (DI)
        [Inject]
        public void Construct(LoadingPanelViewModel viewModel)
        {
            m_viewModel = viewModel;
            
            if (m_viewModel != null)
            {
                m_viewModel.OnLoadingStateChanged += HandleLoadingStateChanged;
            }
            
            // 초기 상태는 숨김
            if (m_rootPanel != null) m_rootPanel.SetActive(false);
        }

        private void OnDestroy()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnLoadingStateChanged -= HandleLoadingStateChanged;
            }
            StopAnimation();
        }
        #endregion

        #region 이벤트 핸들링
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

        #region 애니메이션 로직
        private void StartAnimation(string baseText)
        {
            StopAnimation();
            m_animationCts = new System.Threading.CancellationTokenSource();
            AnimateTextAsync(baseText, m_animationCts.Token).Forget();
        }

        private void StopAnimation()
        {
            if (m_animationCts != null)
            {
                m_animationCts.Cancel();
                m_animationCts.Dispose();
                m_animationCts = null;
            }
        }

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

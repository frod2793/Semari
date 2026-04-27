using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 로비 하위 패널 뷰들의 공통 기능을 제공하는 베이스 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public abstract class LobbySubViewBase : MonoBehaviour
    {
        protected LobbyViewModel m_viewModel;
        private bool m_isInitialized = false;

        public virtual void Initialize(LobbyViewModel viewModel)
        {
            if (m_isInitialized) return;
            m_viewModel = viewModel;
            BindEvents();
            m_isInitialized = true;
        }

        protected virtual void BindEvents() { }
        protected virtual void UnbindEvents() { }

        protected virtual void OnDestroy()
        {
            UnbindEvents();
            DOTween.Kill(transform, false);
        }

        /// <summary>
        /// [기능]: 버튼 클릭 시 스케일 연출을 재생하고 지정된 동작을 '즉시' 실행합니다.
        /// </summary>
        protected void OnButtonClick(Button button, System.Action action)
        {
            if (button == null || !button.interactable) return;

            // [Fix]: 1. 연타 방지를 위해 즉시 상호작용 비활성화
            button.interactable = false;

            // [Fix]: 2. 피드백 애니메이션 재생 (비동기적 실행)
            button.transform.DOKill(true);
            button.transform.localScale = Vector3.one;
            button.transform.DOPunchScale(Vector3.one * 0.1f, 0.2f, 10, 1)
                .OnComplete(() => 
                {
                    // 애니메이션 완료 후 버튼 상태 복구
                    if (button != null) button.interactable = true;
                });

            // [Fix]: 3. 실제 동작은 지연 없이 즉시 실행 (반응성 확보)
            action?.Invoke();
        }
    }
}
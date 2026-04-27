using UnityEngine;
using DG.Tweening;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 인게임 하위 패널 뷰들의 공통 기능을 제공하고 생명주기를 관리하는 베이스 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public abstract class InGameSubViewBase : MonoBehaviour
    {
        protected bool m_isInitialized = false;

        /// <summary>
        /// [기능]: InGameUIView로부터 호출되는 공통 초기화 메서드입니다.
        /// </summary>
        public virtual void Initialize()
        {
            if (m_isInitialized) return;
            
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
    }

    /// <summary>
    /// [기능]: 특정 뷰모델 타입을 사용하는 인게임 서브 뷰를 위한 제네릭 베이스 클래스입니다.
    /// </summary>
    public abstract class InGameSubViewBase<TViewModel> : InGameSubViewBase
    {
        protected TViewModel m_viewModel;

        public virtual void Initialize(TViewModel viewModel)
        {
            if (m_isInitialized) return;
            
            m_viewModel = viewModel;
            base.Initialize();
        }
    }
}

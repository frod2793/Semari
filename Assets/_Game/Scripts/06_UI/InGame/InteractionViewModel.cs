using System;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 상호작용 가능한 객체가 감지되었을 때 UI에 표시될 상태(텍스트, 가시성)를 관리하는 뷰모델입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InteractionViewModel
    {
        #region 내부 필드 (Private Fields)
        private string m_interactionText = string.Empty;
        private bool m_isVisible = false;
        #endregion

        #region 초기화
        public InteractionViewModel()
        {
            UnityEngine.Debug.Log("[InteractionViewModel] 생성 및 의존성 주입 확인됨.");
        }
        #endregion

        #region 이벤트 (Events)
        /// <summary>
        /// [설명]: 상호작용 안내 텍스트가 변경되었을 때 발생합니다.
        /// </summary>
        public event Action<string> OnTextChanged;

        /// <summary>
        /// [설명]: 상호작용 UI의 가시성 상태가 변경되었을 때 발생합니다.
        /// </summary>
        public event Action<bool> OnVisibilityChanged;
        #endregion

        #region 공개 프로퍼티 (Public Properties)
        /// <summary>
        /// [설명]: 화면에 표시될 상호작용 안내 문자열입니다.
        /// </summary>
        public string InteractionText
        {
            get => m_interactionText;
            set
            {
                if (m_interactionText != value)
                {
                    m_interactionText = value;
                    OnTextChanged?.Invoke(m_interactionText);
                }
            }
        }

        /// <summary>
        /// [설명]: 상호작용 UI 패널의 활성화 여부입니다.
        /// </summary>
        public bool IsVisible
        {
            get => m_isVisible;
            set
            {
                if (m_isVisible != value)
                {
                    m_isVisible = value;
                    UnityEngine.Debug.Log($"[InteractionViewModel] 가시성 변경: {m_isVisible}");
                    OnVisibilityChanged?.Invoke(m_isVisible);
                }
            }
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 상호작용 안내를 표시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Show(string text)
        {
            InteractionText = text;
            IsVisible = true;
        }

        /// <summary>
        /// [기능]: 상호작용 안내를 숨깁니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Hide()
        {
            IsVisible = false;
        }
        #endregion
    }
}

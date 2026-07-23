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
        private float m_bagStoreHoldProgress = 0f;
        private bool m_isBagStoreHolding = false;
        private string m_bagStoreTargetItemName = string.Empty;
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

        /// <summary>
        /// [설명]: 가방 보관 차징 진행도(0.0f ~ 1.0f)가 변경되었을 때 발생합니다.
        /// </summary>
        public event Action<float> OnBagStoreHoldProgressChanged;

        /// <summary>
        /// [설명]: 가방 보관 차징 진행 중 여부가 변경되었을 때 발생합니다.
        /// </summary>
        public event Action<bool> OnBagStoreHoldingStateChanged;

        /// <summary>
        /// [설명]: 가방 보관 차징 타겟 아이템 이름이 변경되었을 때 발생합니다.
        /// </summary>
        public event Action<string> OnBagStoreTargetItemNameChanged;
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

        /// <summary>
        /// [설명]: 가방 보관 차징 진행도(0.0f ~ 1.0f)입니다.
        /// </summary>
        public float BagStoreHoldProgress
        {
            get => m_bagStoreHoldProgress;
            set
            {
                float clampedValue = UnityEngine.Mathf.Clamp01(value);
                if (UnityEngine.Mathf.Abs(m_bagStoreHoldProgress - clampedValue) > 0.001f)
                {
                    m_bagStoreHoldProgress = clampedValue;
                    OnBagStoreHoldProgressChanged?.Invoke(m_bagStoreHoldProgress);
                }
            }
        }

        /// <summary>
        /// [설명]: 가방 보관 차징 진행 중 여부입니다.
        /// </summary>
        public bool IsBagStoreHolding
        {
            get => m_isBagStoreHolding;
            set
            {
                if (m_isBagStoreHolding != value)
                {
                    m_isBagStoreHolding = value;
                    OnBagStoreHoldingStateChanged?.Invoke(m_isBagStoreHolding);
                }
            }
        }

        /// <summary>
        /// [설명]: 가방 보관 차징 타겟 아이템 이름입니다.
        /// </summary>
        public string BagStoreTargetItemName
        {
            get => m_bagStoreTargetItemName;
            set
            {
                if (m_bagStoreTargetItemName != value)
                {
                    m_bagStoreTargetItemName = value ?? string.Empty;
                    OnBagStoreTargetItemNameChanged?.Invoke(m_bagStoreTargetItemName);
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

        /// <summary>
        /// [기능]: 가방 보관 홀드 상태, 진행도 및 타겟 아이템 정보를 일괄 업데이트합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-23
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 가방 보관 홀드 UI 바인딩 데이터 업데이트
        /// </summary>
        public void UpdateBagStoreHold(bool isHolding, float progress, string targetItemName)
        {
            IsBagStoreHolding = isHolding;
            BagStoreHoldProgress = progress;
            BagStoreTargetItemName = targetItemName;
        }
        #endregion
    }
}

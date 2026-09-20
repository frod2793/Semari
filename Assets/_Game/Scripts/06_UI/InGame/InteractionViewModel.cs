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
        private string m_targetItemName = string.Empty;
        private int m_targetItemPrice = 0;
        private bool m_hasItemDetails = false;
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

        /// <summary>
        /// [설명]: 접근 중인 아이템의 이름 또는 가격 정보가 변경되었을 때 발생합니다.
        /// </summary>
        public event Action OnItemDetailsChanged;

        /// <summary>
        /// [설명]: 크로스헤어 상태가 변경되었을 때 발생합니다.
        /// </summary>
        public event Action<GW_Devpirot.Player.Logic.CrosshairState> OnCrosshairStateChanged;
        #endregion

        #region 공개 프로퍼티 (Public Properties)
        private GW_Devpirot.Player.Logic.CrosshairState m_crosshairState = GW_Devpirot.Player.Logic.CrosshairState.Default;

        public GW_Devpirot.Player.Logic.CrosshairState CrosshairState
        {
            get => m_crosshairState;
            set
            {
                if (m_crosshairState != value)
                {
                    m_crosshairState = value;
                    OnCrosshairStateChanged?.Invoke(m_crosshairState);
                }
            }
        }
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

        /// <summary>
        /// [설명]: 접근 중인 아이템 이름입니다.
        /// </summary>
        public string TargetItemName => m_targetItemName;

        /// <summary>
        /// [설명]: 접근 중인 아이템의 판매 가격입니다.
        /// </summary>
        public int TargetItemPrice => m_targetItemPrice;

        /// <summary>
        /// [설명]: 아이템 전용 접근 안내를 표시할 수 있는지 여부입니다.
        /// </summary>
        public bool HasItemDetails => m_hasItemDetails;
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 상호작용 안내를 표시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Show(string text)
        {
            ClearItemDetails();
            InteractionText = text;
            IsVisible = true;
        }

        /// <summary>
        /// [기능]: 아이템명, 가격 및 현재 입력 계약이 포함된 접근 안내를 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-27
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 아이템 접근 패널용 구조화 데이터를 추가했습니다.
        /// </summary>
        public void ShowItem(string text, string itemName, int itemPrice)
        {
            bool hasChanged = !m_hasItemDetails
                || m_targetItemName != itemName
                || m_targetItemPrice != itemPrice;

            m_targetItemName = itemName ?? string.Empty;
            m_targetItemPrice = Math.Max(0, itemPrice);
            m_hasItemDetails = true;
            InteractionText = text;

            if (hasChanged)
            {
                OnItemDetailsChanged?.Invoke();
            }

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
        /// [기능]: 일반 상호작용 안내로 전환하기 위해 아이템 상세 정보를 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-27
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 아이템 전용 표시 상태가 남지 않도록 정리합니다.
        /// </summary>
        private void ClearItemDetails()
        {
            if (!m_hasItemDetails
                && string.IsNullOrEmpty(m_targetItemName)
                && m_targetItemPrice == 0)
            {
                return;
            }

            m_targetItemName = string.Empty;
            m_targetItemPrice = 0;
            m_hasItemDetails = false;
            OnItemDetailsChanged?.Invoke();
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

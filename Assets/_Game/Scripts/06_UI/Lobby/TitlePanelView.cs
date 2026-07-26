using DG.Tweening;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 로비 타이틀 화면의 UI 상호작용을 담당하는 뷰 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class TitlePanelView : LobbySubViewBase
    {
        #region 내부 상수 (Private Constants)
        private const float k_ButtonDuration = 0.28f;
        private const float k_OptionStartTime = 0.10f;
        private const float k_GuideStartTime = 0.20f;
        private const float k_LogoStartTime = 0.45f;
        private const float k_LogoDuration = 0.40f;
        private const float k_HoldDuration = 1.18f;
        private const float k_ButtonStartOffsetX = -560f;
        private const float k_LogoStartOffsetY = -80f;
        #endregion

        #region 직렬화 필드 (Serialized Fields)
        [Header("타이틀 UI 요소")]
        [SerializeField] private Button m_titlePlayButton;
        [SerializeField] private Button m_titleSettingsButton;
        [FormerlySerializedAs("m_titleExitButton")]
        [SerializeField] private Button m_titleGuideButton;
        [SerializeField] private SettingsView m_settingsUI;
        [SerializeField] private GameObject m_guidePanel;
        [SerializeField] private Button m_guideCloseButton;
        [SerializeField] private RectTransform m_logoRect;
        [SerializeField] private CanvasGroup m_logoCanvasGroup;

        [Header("진입 연출")]
        [SerializeField, Range(0.1f, 3f)] private float m_entranceSpeed = 1f;
        #endregion

        #region 내부 상태 (Private State)
        private Sequence m_entranceSequence;
        private RectTransform[] m_buttonRects;
        private Button[] m_entranceButtons;
        private Vector2[] m_buttonTargetPositions;
        private Vector2 m_logoTargetPosition;
        private bool m_hasCachedFinalState;
        #endregion

        #region 초기화 (Initialization)
        /// <summary>
        /// [기능]: 타이틀 화면 버튼의 클릭 이벤트를 연결합니다.
        /// [작성자]: 윤승종
        /// </summary>
        protected override void BindEvents()
        {
            if (m_titlePlayButton != null)
                m_titlePlayButton.onClick.AddListener(() => OnButtonClick(m_titlePlayButton, m_viewModel.EnterLobby));

            if (m_titleSettingsButton != null)
                m_titleSettingsButton.onClick.AddListener(() => OnButtonClick(m_titleSettingsButton, () => { if (m_settingsUI != null) m_settingsUI.OpenPanel(); }));

            if (m_titleGuideButton != null)
                m_titleGuideButton.onClick.AddListener(() => OnButtonClick(m_titleGuideButton, func_OpenGuide));

            if (m_guideCloseButton != null)
                m_guideCloseButton.onClick.AddListener(func_CloseGuide);
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 메인 타이틀 UI의 순차 진입 연출을 재생합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void PlayEntrance()
        {
            PrepareEntranceState();
            if (!HasEntranceReferences())
            {
                return;
            }

            m_entranceSequence = DOTween.Sequence()
                .SetId(this)
                .SetRecyclable(false)
                .SetUpdate(true);

            InsertButtonTween(0f, 0);
            InsertButtonTween(k_OptionStartTime, 1);
            InsertButtonTween(k_GuideStartTime, 2);
            m_entranceSequence.Insert(
                k_LogoStartTime,
                DOTween.To(
                    () => m_logoRect.anchoredPosition,
                    value => m_logoRect.anchoredPosition = value,
                    m_logoTargetPosition,
                    k_LogoDuration).SetEase(Ease.OutBack));
            m_entranceSequence.Insert(
                k_LogoStartTime,
                DOTween.To(
                    () => m_logoRect.localScale,
                    value => m_logoRect.localScale = value,
                    Vector3.one,
                    k_LogoDuration).SetEase(Ease.OutBack));
            m_entranceSequence.Insert(
                k_LogoStartTime,
                DOTween.To(
                    () => m_logoCanvasGroup.alpha,
                    value => m_logoCanvasGroup.alpha = value,
                    1f,
                    k_LogoDuration));
            m_entranceSequence.AppendInterval(k_HoldDuration);
            m_entranceSequence.timeScale = Mathf.Clamp(m_entranceSpeed, 0.1f, 3f);
            m_entranceSequence.OnComplete(HandleEntranceCompleted);
        }

        /// <summary>
        /// [기능]: 타이틀 패널이 보이기 전에 버튼, 로고와 입력을 진입 시작 상태로 준비합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void PrepareEntranceState()
        {
            StopEntrance();
            CacheFinalState();

            if (!HasEntranceReferences())
            {
                Debug.LogError("[TitlePanelView] 메인 진입 연출의 필수 UI 참조가 누락되었습니다.");
                RestoreFinalState();
                return;
            }

            SetInteractionEnabled(false);
            for (int i = 0; i < m_buttonRects.Length; i++)
            {
                m_buttonRects[i].anchoredPosition =
                    m_buttonTargetPositions[i] + Vector2.right * k_ButtonStartOffsetX;
                m_buttonRects[i].localScale = Vector3.one;
            }

            m_logoRect.anchoredPosition =
                m_logoTargetPosition + Vector2.up * k_LogoStartOffsetY;
            m_logoRect.localScale = Vector3.one * 0.9f;
            m_logoCanvasGroup.alpha = 0f;
        }

        /// <summary>
        /// [기능]: 타이틀 화면의 가이드 패널을 표시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void func_OpenGuide()
        {
            if (m_guidePanel != null)
            {
                m_guidePanel.SetActive(true);
            }
        }

        /// <summary>
        /// [기능]: 타이틀 화면의 가이드 패널을 숨깁니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void func_CloseGuide()
        {
            if (m_guidePanel != null)
            {
                m_guidePanel.SetActive(false);
            }
        }
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        /// <summary>
        /// [기능]: 비활성화될 때 진행 중인 진입 연출을 종료합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDisable()
        {
            StopEntrance();
        }

        /// <summary>
        /// [기능]: 오브젝트 제거 시 진행 중인 진입 연출을 정리합니다.
        /// [작성자]: 윤승종
        /// </summary>
        protected override void OnDestroy()
        {
            StopEntrance();
            base.OnDestroy();
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: 버튼과 로고의 최종 표시 상태를 최초 한 번 캐시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void CacheFinalState()
        {
            if (m_hasCachedFinalState)
            {
                return;
            }

            m_entranceButtons = new[]
            {
                m_titlePlayButton,
                m_titleSettingsButton,
                m_titleGuideButton
            };
            m_buttonRects = new RectTransform[m_entranceButtons.Length];
            m_buttonTargetPositions = new Vector2[m_entranceButtons.Length];
            for (int i = 0; i < m_entranceButtons.Length; i++)
            {
                if (m_entranceButtons[i] == null)
                {
                    continue;
                }

                m_buttonRects[i] = m_entranceButtons[i].transform as RectTransform;
                if (m_buttonRects[i] != null)
                {
                    m_buttonTargetPositions[i] = m_buttonRects[i].anchoredPosition;
                }
            }

            if (m_logoRect != null)
            {
                m_logoTargetPosition = m_logoRect.anchoredPosition;
            }

            m_hasCachedFinalState = true;
        }

        /// <summary>
        /// [기능]: 진입 연출에 필요한 모든 UI 참조가 유효한지 확인합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private bool HasEntranceReferences()
        {
            if (m_logoRect == null || m_logoCanvasGroup == null)
            {
                return false;
            }

            for (int i = 0; i < m_entranceButtons.Length; i++)
            {
                if (m_entranceButtons[i] == null || m_buttonRects[i] == null)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// [기능]: 진입 연출 중 버튼과 호버 효과의 상호작용 가능 여부를 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void SetInteractionEnabled(bool isEnabled)
        {
            if (m_entranceButtons == null)
            {
                return;
            }

            for (int i = 0; i < m_entranceButtons.Length; i++)
            {
                Button button = m_entranceButtons[i];
                if (button == null)
                {
                    continue;
                }

                button.interactable = isEnabled;
                ButtonHoverEffect hover = button.GetComponent<ButtonHoverEffect>();
                if (hover != null)
                {
                    hover.enabled = isEnabled;
                }
            }
        }

        /// <summary>
        /// [기능]: 진입 연출 완료 후 최종 UI 상태와 입력을 복구합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleEntranceCompleted()
        {
            m_entranceSequence = null;
            RestoreFinalState();
        }

        /// <summary>
        /// [기능]: 캐시한 최종 위치, 크기, 투명도와 입력 상태를 복구합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void RestoreFinalState()
        {
            if (m_buttonRects != null)
            {
                for (int i = 0; i < m_buttonRects.Length; i++)
                {
                    if (m_buttonRects[i] == null)
                    {
                        continue;
                    }

                    m_buttonRects[i].anchoredPosition = m_buttonTargetPositions[i];
                    m_buttonRects[i].localScale = Vector3.one;
                }
            }

            if (m_logoRect != null)
            {
                m_logoRect.anchoredPosition = m_logoTargetPosition;
                m_logoRect.localScale = Vector3.one;
            }

            if (m_logoCanvasGroup != null)
            {
                m_logoCanvasGroup.alpha = 1f;
            }

            SetInteractionEnabled(true);
        }

        /// <summary>
        /// [기능]: 진행 중인 진입 Sequence를 종료하고 참조를 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void StopEntrance()
        {
            if (m_entranceSequence != null)
            {
                m_entranceSequence.Pause();
                m_entranceSequence.Kill(false);
                m_entranceSequence = null;
            }
        }

        /// <summary>
        /// [기능]: 지정한 시간에 버튼 이동 Tween을 삽입합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void InsertButtonTween(float startTime, int index)
        {
            m_entranceSequence.Insert(
                startTime,
                DOTween.To(
                    () => m_buttonRects[index].anchoredPosition,
                    value => m_buttonRects[index].anchoredPosition = value,
                    m_buttonTargetPositions[index],
                    k_ButtonDuration).SetEase(Ease.OutBack));
        }
        #endregion
    }
}

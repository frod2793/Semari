using UnityEngine;
using TMPro;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 상호작용 가능한 아이템이 근처에 있을 때 UI 텍스트를 표시합니다.
    ///         MVVM 패턴에 따라 InteractionViewModel의 상태를 관찰하고 UI를 갱신합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-04-20
    /// </summary>
    public class InteractionUI : MonoBehaviour
    {
        #region UI 참조 (Inspector)
        [SerializeField] private GameObject m_panel;
        [SerializeField] private TMP_Text m_promptText;
        #endregion

        #region 내부 필드 (Private Fields)
        private InteractionViewModel m_viewModel;
        #endregion

        #region 초기화 (Initialization)
        /// <summary>
        /// [기능]: VContainer로부터 뷰모델을 주입받고 이벤트를 바인딩합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public void Construct(InteractionViewModel viewModel)
        {
            m_viewModel = viewModel;

            // [Fix]: 상호작용 가이드 UI가 카메라 조작(마우스 레이캐스트)을 방해하지 않도록 철저히 차단합니다.
            // UI Panel이 활성화되어도 blocksRaycasts가 false이면 마우스 델타값이 카메라 컨트롤러로 전달됩니다.
            var canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.alpha = 1f;

            if (m_viewModel != null)
            {
                m_viewModel.OnTextChanged += UpdateText;
                m_viewModel.OnVisibilityChanged += SetPanelActive;

                // 초기 상태 반영
                UpdateText(m_viewModel.InteractionText);
                SetPanelActive(m_viewModel.IsVisible);
                
                Debug.Log("[InteractionUI] InteractionViewModel 주입 및 이벤트 바인딩 성공");
            }
            else
            {
                Debug.LogError("[InteractionUI] InteractionViewModel 주입 실패!");
            }
        }

        /// <summary>
        /// [기능]: 객체 파괴 시 이벤트 구독을 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnTextChanged -= UpdateText;
                m_viewModel.OnVisibilityChanged -= SetPanelActive;
            }
        }
        #endregion

        #region 내부 로직 (Internal Logic)
        /// <summary>
        /// [기능]: 상호작용 안내 텍스트를 UI에 적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateText(string text)
        {
            if (m_promptText != null)
            {
                m_promptText.text = text;
                Debug.Log($"[InteractionUI] 텍스트 갱신: {text}");
            }
        }

        /// <summary>
        /// [기능]: 상호작용 패널의 활성화 상태를 제어합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void SetPanelActive(bool isActive)
        {
            if (m_panel != null)
            {
                m_panel.SetActive(isActive);
                Debug.Log($"[InteractionUI] 패널 가시성 변경: {isActive}");
            }
        }
        #endregion
    }
}

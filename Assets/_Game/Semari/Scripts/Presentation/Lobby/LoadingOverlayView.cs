using Semari.Core.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Semari.Presentation.Lobby
{
    /// <summary>[기능]: 로컬 진행률과 전체 준비 상태를 구분해 표시한다. [작성자]: 윤승종</summary>
    public sealed class LoadingOverlayView : MonoBehaviour
    {
        [SerializeField]
        private GameObject m_panel;
        [SerializeField]
        private Image m_progress;
        [SerializeField]
        private TMP_Text m_readyText;
        private LoadingOverlayViewModel m_viewModel;
        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        [Inject]
        public void Construct(LoadingOverlayViewModel viewModel)
        {
            m_viewModel = viewModel;
            if (isActiveAndEnabled)
            {
                Bind();
            }
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void OnEnable()
        {
            if (m_viewModel != null)
            {
                Bind();
            }
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void OnDisable()
        {
            if (m_viewModel != null)
            {
                m_viewModel.Changed -= Render;
            }
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void Bind()
        {
            m_viewModel.Changed -= Render;
            m_viewModel.Changed += Render;
            Render(m_viewModel.Current);
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void Render(LoadingStatus state)
        {
            if (m_panel != null)
            {
                m_panel.SetActive(state.IsWaiting || state.HasFailed);
            }

            if (m_progress != null)
            {
                m_progress.fillAmount = state.LocalProgress;
            }

            if (m_readyText != null)
            {
                m_readyText.text = state.HasFailed ? "로딩 실패" : $"플레이어 준비 {state.ReadyCount}/3";
            }
        }
    }
}

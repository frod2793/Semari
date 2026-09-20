using GW_Devpirot.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace GW_Devpirot.UI
{
    public sealed class BagCapacityIndicatorView : MonoBehaviour
    {
        [SerializeField] private Image m_fillImage;
        [SerializeField] private Image m_frameImage;
        [SerializeField] private Color m_normalFillColor = new Color(0.431f, 0.776f, 0.792f, 1.0f);
        [SerializeField] private Color m_warningFillColor = new Color(0.933f, 0.282f, 0.416f, 1.0f);
        [SerializeField] private Color m_normalFrameColor = new Color(0.118f, 0.110f, 0.298f, 1.0f);
        [SerializeField] private Color m_warningFrameColor = new Color(0.933f, 0.282f, 0.416f, 1.0f);

        public float CurrentFillAmount => m_fillImage != null ? m_fillImage.fillAmount : 0.0f;
        public bool IsWarning { get; private set; }

        public void Apply(BagCapacityHudState state)
        {
            if (m_fillImage != null)
            {
                m_fillImage.fillAmount = Mathf.Clamp01(state.FillAmount);
                m_fillImage.color = state.IsWarning ? m_warningFillColor : m_normalFillColor;
            }

            if (m_frameImage != null)
            {
                m_frameImage.color = state.IsWarning ? m_warningFrameColor : m_normalFrameColor;
            }

            IsWarning = state.IsWarning;
        }

        public void Apply(BagHudState state)
        {
            Apply(BagCapacityHudState.Create(null, 0, 0));
            if (m_fillImage != null)
            {
                m_fillImage.fillAmount = Mathf.Clamp01(state.FillAmount);
                m_fillImage.color = state.IsWarning ? m_warningFillColor : m_normalFillColor;
            }

            if (m_frameImage != null)
            {
                m_frameImage.color = state.IsWarning ? m_warningFrameColor : m_normalFrameColor;
            }

            IsWarning = state.IsWarning;
        }
    }
}

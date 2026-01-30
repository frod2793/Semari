using UnityEngine;
using TMPro;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 상호작용 가능한 아이템이 근처에 있을 때 UI 텍스트를 표시합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InteractionUI : MonoBehaviour
    {
        public static InteractionUI Instance { get; private set; }

        [Header("UI 참조")]
        [SerializeField] private GameObject m_panel;
        [SerializeField] private TMP_Text m_promptText;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);

            Hide(); // 시작 시 숨김
        }

        public void Show(string text)
        {
            if (m_panel != null) m_panel.SetActive(true);
            if (m_promptText != null) m_promptText.text = text;
        }

        public void Hide()
        {
            if (m_panel != null) m_panel.SetActive(false);
        }
    }
}

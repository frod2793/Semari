using UnityEngine;
using TMPro;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 상호작용 가능한 아이템이 근처에 있을 때 UI 텍스트를 표시합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-02-11
    /// [마지막 수정 작성자]: Antigravity
    /// [수정 내용]: README 규칙에 따른 주석 및 리전 정리
    /// </summary>
    public class InteractionUI : MonoBehaviour
    {
        #region 싱글톤 (Singleton)
        public static InteractionUI Instance { get; private set; }
        #endregion

        #region UI 참조 (Inspector)
        [SerializeField] private GameObject m_panel;
        [SerializeField] private TMP_Text m_promptText;
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        private void Awake()
        {
            if (Instance == null) Instance = this;
            else Destroy(gameObject);

            Hide();
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        public void Show(string text)
        {
            if (m_panel != null) m_panel.SetActive(true);
            if (m_promptText != null) m_promptText.text = text;
        }

        public void Hide()
        {
            if (m_panel != null) m_panel.SetActive(false);
        }
        #endregion
    }
}

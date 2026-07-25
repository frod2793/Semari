using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 대기실 플레이어 한 명의 카드형 표시를 담당합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class PlayerWaitingCardView : MonoBehaviour
    {
        #region UI 참조 (Inspector)
        [SerializeField] private Image m_pinImage;
        [SerializeField] private Image m_portraitImage;
        [SerializeField] private GameObject m_emptyStateRoot;
        [SerializeField] private TextMeshProUGUI m_nicknameText;
        [SerializeField] private TextMeshProUGUI m_statusText;
        #endregion

        /// <summary>
        /// [기능]: 플레이어 카드의 닉네임, 로컬 여부, 준비 상태와 구분 색상을 갱신합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="displayName">화면에 표시할 플레이어 닉네임입니다.</param>
        /// <param name="isLocal">로컬 플레이어 여부입니다.</param>
        /// <param name="isReady">준비 완료 여부입니다.</param>
        /// <param name="accentColor">플레이어를 구분할 핀 색상입니다.</param>
        public void Apply(string displayName, bool isLocal, bool isReady, Color accentColor)
        {
            if (m_portraitImage != null)
            {
                m_portraitImage.gameObject.SetActive(true);
            }

            if (m_emptyStateRoot != null)
            {
                m_emptyStateRoot.SetActive(false);
            }

            SetAccentColor(accentColor);

            if (m_nicknameText != null)
            {
                string localSuffix = isLocal ? " (나)" : string.Empty;
                m_nicknameText.text = $"{displayName}{localSuffix}";
                m_nicknameText.enableAutoSizing = false;
                m_nicknameText.fontSize = 13f;
                m_nicknameText.color = new Color(0.97f, 0.95f, 1f, 1f);
            }

            if (m_statusText != null)
            {
                m_statusText.gameObject.SetActive(isReady);
                m_statusText.text = "WANTED";
                m_statusText.color = new Color(0.48f, 0.46f, 0.65f, 1f);
            }
        }

        /// <summary>
        /// [기능]: 참가자를 기다리는 빈 카드 슬롯으로 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetEmpty()
        {
            if (m_portraitImage != null)
            {
                m_portraitImage.gameObject.SetActive(false);
            }

            if (m_emptyStateRoot != null)
            {
                m_emptyStateRoot.SetActive(true);
            }

            if (m_nicknameText != null)
            {
                m_nicknameText.text = string.Empty;
            }

            if (m_statusText != null)
            {
                m_statusText.gameObject.SetActive(false);
                m_statusText.text = string.Empty;
            }
        }

        /// <summary>
        /// [기능]: 빈 슬롯을 포함한 카드의 플레이어 구분 색상을 갱신합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="accentColor">핀에 적용할 플레이어 구분 색상입니다.</param>
        public void SetAccentColor(Color accentColor)
        {
            if (m_pinImage != null)
            {
                m_pinImage.color = accentColor;
            }
        }
    }
}

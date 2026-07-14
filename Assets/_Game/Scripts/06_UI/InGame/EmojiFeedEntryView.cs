using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 최근 이모지 피드 한 행의 플레이어 배지와 최대 3개의 이모지 이미지를 표시합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class EmojiFeedEntryView : MonoBehaviour
    {
        #region UI 참조 (Inspector)
        [SerializeField] private TMP_Text m_playerLabel;
        [SerializeField] private Image m_playerBadgeBackground;
        [SerializeField] private Image m_bubbleBackground;
        [FormerlySerializedAs("m_emojiImage")]
        [SerializeField] private Image[] m_emojiImages;
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 피드 행에 플레이어 배지와 최근 이모지 Sprite를 순서대로 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 사용자별 최대 3개 이모지를 하나의 말풍선에 표시하도록 확장했습니다.
        /// </summary>
        /// <param name="state">ViewModel에서 가공한 이모지 표시 상태입니다.</param>
        public void Show(EmojiFeedEntryViewState state)
        {
            if (m_playerLabel != null)
            {
                m_playerLabel.text = $"P{state.PlayerRawId}";
            }

            ApplyPlayerColors(state.PlayerRawId);

            if (m_emojiImages != null)
            {
                for (int index = 0; index < m_emojiImages.Length; index++)
                {
                    Image emojiImage = m_emojiImages[index];
                    if (emojiImage == null)
                    {
                        continue;
                    }

                    bool isVisible = index < state.EmojiCount;
                    emojiImage.gameObject.SetActive(isVisible);
                    if (isVisible)
                    {
                        emojiImage.sprite = GetEmojiIcon(state, index);
                        emojiImage.preserveAspect = true;
                    }
                }
            }

            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }
        }

        /// <summary>
        /// [기능]: 사용 내역이 없는 피드 행을 비활성화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 고정 UI 풀의 빈 항목을 숨기도록 추가했습니다.
        /// </summary>
        public void Hide()
        {
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: 플레이어 식별자에 따라 배지와 말풍선 색상을 일관되게 적용합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: PDF 시안의 사용자별 채팅 말풍선 구분을 반영했습니다.
        /// </summary>
        private void ApplyPlayerColors(int playerRawId)
        {
            int colorIndex = (playerRawId & int.MaxValue) % 3;
            Color badgeColor;
            Color bubbleColor;
            switch (colorIndex)
            {
                case 0:
                    badgeColor = new Color(0.28f, 0.58f, 0.86f, 1.0f);
                    bubbleColor = new Color(0.25f, 0.70f, 0.86f, 0.92f);
                    break;
                case 1:
                    badgeColor = new Color(0.95f, 0.67f, 0.30f, 1.0f);
                    bubbleColor = new Color(0.90f, 0.76f, 0.42f, 0.92f);
                    break;
                default:
                    badgeColor = new Color(0.56f, 0.42f, 0.82f, 1.0f);
                    bubbleColor = new Color(0.58f, 0.50f, 0.86f, 0.92f);
                    break;
            }

            if (m_playerBadgeBackground != null)
            {
                m_playerBadgeBackground.color = badgeColor;
            }

            if (m_bubbleBackground != null)
            {
                m_bubbleBackground.color = bubbleColor;
            }
        }

        /// <summary>
        /// [기능]: 표시 상태의 고정 슬롯에서 이모지 Sprite를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 배열 할당 없이 3개의 이미지 슬롯을 조회하도록 추가했습니다.
        /// </summary>
        private static Sprite GetEmojiIcon(EmojiFeedEntryViewState state, int index)
        {
            switch (index)
            {
                case 0:
                    return state.FirstEmojiIcon;
                case 1:
                    return state.SecondEmojiIcon;
                case 2:
                    return state.ThirdEmojiIcon;
                default:
                    return null;
            }
        }
        #endregion
    }
}

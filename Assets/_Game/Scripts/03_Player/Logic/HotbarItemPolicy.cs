using GW_Devpirot.Items;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 손 핫바에 저장할 수 있는 아이템 종류를 판정합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class HotbarItemPolicy
    {
        /// <summary>
        /// [기능]: 이모지 카드만 손 핫바 저장 대상으로 허용합니다.
        /// </summary>
        public static bool CanStore(ItemData itemData)
        {
            return itemData is EmojiCardData;
        }

        /// <summary>
        /// [기능]: 핫바 이모지는 선택 상태여도 손 장착 모델을 표시하지 않습니다.
        /// </summary>
        public static bool ShouldShowEquippedModel(ItemData itemData)
        {
            return itemData != null && !(itemData is EmojiCardData);
        }
    }
}

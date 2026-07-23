using GW_Devpirot.Items;
using UnityEngine;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 손 핫바에 저장할 수 있는 아이템 종류 및 스택/드롭 정책을 관리합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class HotbarItemPolicy
    {
        /// <summary>
        /// [기능]: 핫바 슬롯의 총 개수입니다. (6개)
        /// </summary>
        public const int SlotCount = 6;

        /// <summary>
        /// [기능]: 핫바 아이템 타입당 최대 스택 수량입니다. (9개)
        /// </summary>
        public const int MaxStackPerType = 9;

        /// <summary>
        /// [기능]: 이모지 카드만 손 핫바 저장 대상으로 허용합니다.
        /// </summary>
        public static bool CanStore(ItemData itemData)
        {
            return itemData is EmojiCardData;
        }

        /// <summary>
        /// [기능]: 아이템 데이터에 설정된 최대 스택 수를 핫바 정책에 맞게 계산하여 반환합니다.
        /// </summary>
        public static int ResolveMaxStack(ItemData itemData)
        {
            return CanStore(itemData) ? Mathf.Min(Mathf.Max(1, itemData != null ? itemData.MaxStack : 0), MaxStackPerType) : 0;
        }

        /// <summary>
        /// [기능]: 핫바 이모지는 선택 상태여도 손 장착 모델을 표시하지 않습니다.
        /// </summary>
        public static bool ShouldShowEquippedModel(ItemData itemData)
        {
            return itemData != null && !(itemData is EmojiCardData);
        }

        /// <summary>
        /// [기능]: 핫바 아이템을 월드에 버릴 수 있는지 여부를 판정합니다. (이모지 카드는 버리기 불가)
        /// </summary>
        public static bool CanDrop(ItemData itemData)
        {
            return itemData != null && !(itemData is EmojiCardData);
        }
    }
}


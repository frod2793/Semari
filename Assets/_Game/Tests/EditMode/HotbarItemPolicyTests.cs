using GW_Devpirot.Items;
using GW_Devpirot.Player;
using NUnit.Framework;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 핫바에 이모지 카드만 저장할 수 있는 정책을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class HotbarItemPolicyTests
    {
        [Test]
        public void CanStore_EmojiCard_ReturnsTrue()
        {
            EmojiCardData emojiCard = ScriptableObject.CreateInstance<EmojiCardData>();
            try
            {
                Assert.IsTrue(HotbarItemPolicy.CanStore(emojiCard));
            }
            finally
            {
                Object.DestroyImmediate(emojiCard);
            }
        }

        [Test]
        public void CanStore_OrdinaryItem_ReturnsFalse()
        {
            ItemData ordinaryItem = ScriptableObject.CreateInstance<ItemData>();
            try
            {
                Assert.IsFalse(HotbarItemPolicy.CanStore(ordinaryItem));
            }
            finally
            {
                Object.DestroyImmediate(ordinaryItem);
            }
        }

        [Test]
        public void CanStore_Null_ReturnsFalse()
        {
            Assert.IsFalse(HotbarItemPolicy.CanStore(null));
        }

        [Test]
        public void SlotCount_IsSix()
        {
            Assert.AreEqual(6, HotbarItemPolicy.SlotCount);
        }

        [Test]
        public void MaxStackPerType_IsNine()
        {
            Assert.AreEqual(9, HotbarItemPolicy.MaxStackPerType);
        }

        [Test]
        public void ResolveMaxStack_EmojiConfiguredAboveNine_ReturnsNine()
        {
            EmojiCardData emojiCard = ScriptableObject.CreateInstance<EmojiCardData>();
            try
            {
                System.Reflection.FieldInfo field = typeof(ItemData).GetField(
                    "m_maxStack",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.IsNotNull(field);
                field.SetValue(emojiCard, 99);

                Assert.AreEqual(9, HotbarItemPolicy.ResolveMaxStack(emojiCard));
            }
            finally
            {
                Object.DestroyImmediate(emojiCard);
            }
        }

        [Test]
        public void ShouldShowEquippedModel_EmojiCard_ReturnsFalse()
        {
            EmojiCardData emojiCard = ScriptableObject.CreateInstance<EmojiCardData>();
            try
            {
                Assert.IsFalse(HotbarItemPolicy.ShouldShowEquippedModel(emojiCard));
            }
            finally
            {
                Object.DestroyImmediate(emojiCard);
            }
        }

        [Test]
        public void CanDrop_EmojiCard_ReturnsFalse()
        {
            EmojiCardData emojiCard = ScriptableObject.CreateInstance<EmojiCardData>();
            try
            {
                Assert.IsFalse(HotbarItemPolicy.CanDrop(emojiCard));
            }
            finally
            {
                Object.DestroyImmediate(emojiCard);
            }
        }

        [Test]
        public void CanDrop_OrdinaryItem_ReturnsTrue()
        {
            ItemData ordinaryItem = ScriptableObject.CreateInstance<ItemData>();
            try
            {
                Assert.IsTrue(HotbarItemPolicy.CanDrop(ordinaryItem));
            }
            finally
            {
                Object.DestroyImmediate(ordinaryItem);
            }
        }

        [Test]
        public void CanDrop_Null_ReturnsFalse()
        {
            Assert.IsFalse(HotbarItemPolicy.CanDrop(null));
        }
    }
}

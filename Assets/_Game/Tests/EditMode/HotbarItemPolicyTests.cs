using System.Linq;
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
        public void TryAdd_EightToNineThenOverflow_PreservesOneSlotAndAllLifetimes()
        {
            var slots = new InventoryItem[HotbarItemPolicy.SlotCount];
            for (int index = 0; index < 8; index++)
            {
                Assert.IsTrue(HotbarItemPolicy.TryAdd(slots, 217, 1, index % 5, 9));
            }

            InventoryItem atEight = slots[0];
            Assert.IsFalse(HotbarItemPolicy.TryAdd(slots, 217, 2, 4, 9));
            Assert.AreEqual(atEight, slots[0], "부분 추가로 기존 8장의 상태를 변경하면 안 됩니다.");
            Assert.IsTrue(HotbarItemPolicy.TryAdd(slots, 217, 1, 3, 9));
            InventoryItem full = slots[0];
            Assert.IsFalse(HotbarItemPolicy.TryAdd(slots, 217, 1, 2, 9));
            Assert.AreEqual(full, slots[0]);
            Assert.AreEqual(9, full.Amount);
            Assert.AreEqual(3, full.GetRecoveryCount(8));
            for (int index = 0; index < 8; index++)
            {
                Assert.AreEqual(index % 5, full.GetRecoveryCount(index));
            }

            for (int index = 1; index < slots.Length; index++)
            {
                Assert.AreEqual(InventoryItem.Empty, slots[index], "초과 카드는 빈 슬롯으로 분산하지 않습니다.");
            }
        }

        [Test]
        public void InventoryItem_CopyConsumeAndRefill_PreserveFifoAndClearTail()
        {
            InventoryItem item = InventoryItem.Empty;
            Assert.IsTrue(item.TryAppend(217, 2, 4, 9));
            Assert.IsTrue(item.TryAppend(217, 2, 1, 9));
            InventoryItem copy = item;
            Assert.IsFalse(item.TryConsume(5));
            Assert.IsFalse(item.TryConsume(0));
            Assert.AreEqual(copy, item);
            Assert.IsTrue(item.TryConsume(3));
            Assert.AreEqual(1, item.Amount);
            Assert.AreEqual(1, item.RecoveryCount);
            Assert.AreEqual(4, copy.Amount);
            Assert.AreEqual(4, copy.RecoveryCount);
            Assert.AreEqual(1, copy.GetRecoveryCount(3));
            Assert.IsTrue(item.TryAppend(217, 8, 2, 9));
            for (int index = 1; index < 9; index++)
            {
                Assert.AreEqual(2, item.GetRecoveryCount(index));
            }

            Assert.IsTrue(item.TryConsume(9));
            Assert.AreEqual(InventoryItem.Empty, item);
            Assert.IsTrue(item.TryAppend(202, 1, 0, 9));
            Assert.AreEqual(new InventoryItem { ItemID = 202, Amount = 1 }, item);
        }

        [Test]
        public void TryAdd_DuplicateTypeSlotsOrOversizedRequest_FailsWithoutMutation()
        {
            var slots = new InventoryItem[HotbarItemPolicy.SlotCount];
            Assert.IsFalse(HotbarItemPolicy.TryAdd(slots, 217, 10, 0, 9));
            Assert.IsFalse(HotbarItemPolicy.TryAdd(slots, 217, int.MaxValue, 0, 9));
            Assert.IsFalse(HotbarItemPolicy.TryAdd(slots, 217, 1, -1, 9));
            CollectionAssert.AreEqual(new InventoryItem[slots.Length], slots);
            slots[0] = new InventoryItem { ItemID = 217, Amount = 1, RecoveryCount = 2 };
            slots[1] = new InventoryItem { ItemID = 217, Amount = 1, RecoveryCount = 3 };
            var before = (InventoryItem[])slots.Clone();
            Assert.IsFalse(HotbarItemPolicy.TryAdd(slots, 217, 1, 0, 9));
            CollectionAssert.AreEqual(before, slots);
        }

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

        [Test]
        public void TryAddDetailed_SixTypes_ReturnsTypeSlotsFullWithoutMutation()
        {
            var slots = System.Linq.Enumerable.Range(200, 6)
                .Select(id => new InventoryItem { ItemID = id, Amount = 1 }).ToArray();
            InventoryItem[] before = (InventoryItem[])slots.Clone();
            Assert.That(HotbarItemPolicy.TryAddDetailed(slots, 217, 1, 0, 9),
                Is.EqualTo(HotbarAddResult.TypeSlotsFull));
            CollectionAssert.AreEqual(before, slots);
        }

        [Test]
        public void TryAddDetailed_NineCards_ReturnsStackFullWithoutMutation()
        {
            var slots = new InventoryItem[6];
            Assert.That(HotbarItemPolicy.TryAddDetailed(slots, 217, 9, 0, 9),
                Is.EqualTo(HotbarAddResult.Success));
            InventoryItem before = slots[0];
            Assert.That(HotbarItemPolicy.TryAddDetailed(slots, 217, 1, 0, 9),
                Is.EqualTo(HotbarAddResult.StackFull));
            Assert.That(slots[0], Is.EqualTo(before));
        }

        [Test]
        public void TryAddDetailed_ZeroAmount_ReturnsInvalidRequest()
        {
            var slots = new InventoryItem[6];
            Assert.That(HotbarItemPolicy.TryAddDetailed(slots, 217, 0, 0, 9),
                Is.EqualTo(HotbarAddResult.InvalidRequest));
            CollectionAssert.AreEqual(new InventoryItem[6], slots);
        }
    }
}

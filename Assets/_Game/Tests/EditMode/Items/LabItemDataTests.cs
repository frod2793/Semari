using System.Collections.Generic;
using System.Reflection;
using GW_Devpirot.Items;
using GW_Devpirot.Items.Lab;
using NUnit.Framework;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 연구소 아이템 데이터의 잘못된 설정을 순수 검증 결과로 확인합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LabItemDataTests
    {
        /// <summary>
        /// [기능]: 음수 중력 배율이 설정 오류인지 검증합니다.
        /// </summary>
        [Test]
        public void Validate_NegativeGravity_ReturnsError()
        {
            LabItemData item = CreateItem();
            SetField(item, "m_gravityScale", -0.1f);

            AssertHasSingleError(item.ValidateConfiguration(), "중력");
        }

        /// <summary>
        /// [기능]: 파괴 가능 아이템의 최대 체력이 양수여야 하는지 검증합니다.
        /// </summary>
        [Test]
        public void Validate_DestructibleWithoutPositiveHealth_ReturnsError()
        {
            LabItemData item = CreateItem();
            SetField(item, "m_isDestructible", true);
            SetField(item, "m_maxHealth", 0);

            AssertHasSingleError(item.ValidateConfiguration(), "체력");
        }

        /// <summary>
        /// [기능]: 드롭 개수가 양수일 때 드롭 테이블이 필요한지 검증합니다.
        /// </summary>
        [Test]
        public void Validate_DropCountWithoutTable_ReturnsError()
        {
            LabItemData item = CreateItem();
            SetField(item, "m_dropCount", 1);
            SetField<WeightedEmojiDropTable>(item, "m_dropTable", null);

            AssertHasSingleError(item.ValidateConfiguration(), "드롭");
        }

        /// <summary>
        /// [기능]: 가방에 저장할 수 없는 아이템은 양수 판매가를 가질 수 없는지 검증합니다.
        /// </summary>
        [Test]
        public void Validate_NonStorablePositivePrice_ReturnsError()
        {
            LabItemData item = CreateItem();
            SetBaseField(item, "m_canStoreInBag", false);
            SetBaseField(item, "m_sellPrice", 1);

            AssertHasSingleError(item.ValidateConfiguration(), "판매가");
        }

        /// <summary>
        /// [기능]: 연구소 열쇠가 저장 또는 파괴 가능으로 설정될 수 없는지 검증합니다.
        /// </summary>
        [Test]
        public void Validate_KeyThatIsStorableOrDestructible_ReturnsError()
        {
            LabItemData item = CreateItem();
            SetField(item, "m_labKeyIdentity", LabKeyIdentity.CardRed);
            SetField(item, "m_isDestructible", true);
            SetField(item, "m_maxHealth", 1);
            SetBaseField(item, "m_canStoreInBag", true);
            SetBaseField(item, "m_sellPrice", 0);

            AssertHasSingleError(item.ValidateConfiguration(), "열쇠");
        }

        /// <summary>
        /// [기능]: 금고 개방 후 등장하는 일반 아이템이 설정 오류인지 검증합니다.
        /// </summary>
        [Test]
        public void Validate_AfterVaultOpenedNonReward_ReturnsError()
        {
            LabItemData item = CreateItem();
            SetField(item, "m_availability", LabItemAvailability.AfterVaultOpened);
            SetField(item, "m_isVaultReward", false);

            AssertHasSingleError(item.ValidateConfiguration(), "금고");
        }

        private static LabItemData CreateItem()
        {
            LabItemData item = ScriptableObject.CreateInstance<LabItemData>();
            SetBaseField(item, "m_canStoreInBag", true);
            SetBaseField(item, "m_sellPrice", 0);
            return item;
        }

        private static void AssertHasSingleError(IReadOnlyList<string> errors, string expectedText)
        {
            Assert.AreEqual(1, errors.Count);
            StringAssert.Contains(expectedText, errors[0]);
        }

        private static void SetField<T>(LabItemData target, string name, T value)
        {
            FieldInfo field = typeof(LabItemData).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"필드를 찾을 수 없습니다: {name}");
            field.SetValue(target, value);
        }

        private static void SetBaseField<T>(LabItemData target, string name, T value)
        {
            FieldInfo field = typeof(ItemData).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"필드를 찾을 수 없습니다: {name}");
            field.SetValue(target, value);
        }
    }
}

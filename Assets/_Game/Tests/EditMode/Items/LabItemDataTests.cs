using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GW_Devpirot.Items;
using GW_Devpirot.Items.Lab;
using NUnit.Framework;
using UnityEngine;

namespace GW_Devpirot.Tests.Items
{
    /// <summary>
    /// [기능]: 연구소 아이템 데이터의 잘못된 설정을 순수 검증 결과로 확인합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LabItemDataTests
    {
        private readonly List<UnityEngine.Object> m_createdObjects = new List<UnityEngine.Object>();

        /// <summary>
        /// [기능]: 테스트가 생성한 모든 ScriptableObject를 즉시 정리합니다.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object createdObject in m_createdObjects)
            {
                UnityEngine.Object.DestroyImmediate(createdObject);
            }

            m_createdObjects.Clear();
        }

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
        /// [기능]: 음수 드롭 개수가 드롭 설정 오류로 반환되고 원본 값이 유지되는지 검증합니다.
        /// </summary>
        [Test]
        public void Validate_NegativeDropCount_ReturnsError()
        {
            LabItemData item = CreateItem();
            SetField(item, "m_dropCount", -1);

            AssertHasSingleError(item.ValidateConfiguration(), "드롭");
            Assert.AreEqual(-1, item.DropCount);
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

        /// <summary>
        /// [기능]: 음수 중력 원본 값과 금고 보상 표식이 공개 읽기 계약으로 노출되는지 검증합니다.
        /// </summary>
        [Test]
        public void PublicProperties_ExposeRawGravityAndVaultRewardFlag()
        {
            LabItemData item = CreateItem();
            SetField(item, "m_gravityScale", -0.1f);
            SetField(item, "m_isVaultReward", true);

            Assert.AreEqual(-0.1f, item.GravityScale);
            Assert.IsTrue(item.IsVaultReward);
        }

        /// <summary>
        /// [기능]: 연구소 열쇠 목록이 정확한 아홉 식별자를 순서대로 포함하며 수정 불가능한지 검증합니다.
        /// </summary>
        [Test]
        public void LabKeyRules_All_ContainsExactNineAndIsReadOnly()
        {
            CollectionAssert.AreEqual(
                new[]
                {
                    LabKeyIdentity.CardRed,
                    LabKeyIdentity.CardBlue,
                    LabKeyIdentity.CardYellow,
                    LabKeyIdentity.FloppyRed,
                    LabKeyIdentity.FloppyBlue,
                    LabKeyIdentity.FloppyYellow,
                    LabKeyIdentity.SmallKeyRed,
                    LabKeyIdentity.SmallKeyBlue,
                    LabKeyIdentity.SmallKeyYellow
                },
                LabKeyRules.All);

            IList list = (IList)LabKeyRules.All;
            Assert.IsTrue(list.IsReadOnly);
            Assert.Throws<NotSupportedException>(() => list[0] = LabKeyIdentity.None);

            Assert.AreEqual(0, (int)LabKeyIdentity.None);
            for (int index = 0; index < LabKeyRules.All.Count; index++)
            {
                Assert.AreEqual(index + 1, (int)LabKeyRules.All[index]);
            }
        }

        /// <summary>
        /// [기능]: 연구소 열쇠 선택기가 정확한 인덱스 범위를 받고 범위를 벗어난 결과를 거부하는지 검증합니다.
        /// </summary>
        [Test]
        public void LabKeyRules_Draw_UsesIndexBoundsAndRejectsOutOfRange()
        {
            Assert.AreEqual(
                LabKeyIdentity.SmallKeyYellow,
                LabKeyRules.Draw((min, max) =>
                {
                    Assert.AreEqual(0, min);
                    Assert.AreEqual(9, max);
                    return 8;
                }));
            Assert.Throws<ArgumentOutOfRangeException>(() => LabKeyRules.Draw((min, max) => 9));
            Assert.Throws<ArgumentNullException>(() => LabKeyRules.Draw(null));
        }

        /// <summary>
        /// [기능]: 아홉 가지 연구소 열쇠가 각각 구체적인 한국어 이름으로 표시되는지 검증합니다.
        /// </summary>
        [Test]
        public void LabKeyRules_Format_ReturnsNineKoreanNames()
        {
            string[] expected =
            {
                "빨간 카드키",
                "파란 카드키",
                "노란 카드키",
                "빨간 플로피 디스크",
                "파란 플로피 디스크",
                "노란 플로피 디스크",
                "빨간 소형 열쇠",
                "파란 소형 열쇠",
                "노란 소형 열쇠"
            };

            for (int index = 0; index < LabKeyRules.All.Count; index++)
            {
                Assert.AreEqual(expected[index], LabKeyRules.Format(LabKeyRules.All[index]));
            }
        }

        [Test]
        public void Validate_VaultRewardAfterVaultOpened_IsValid()
        {
            LabItemData item = CreateItem();
            SetField(item, "m_availability", LabItemAvailability.AfterVaultOpened);
            SetField(item, "m_isVaultReward", true);

            Assert.AreEqual(0, item.ValidateConfiguration().Count);
        }

        [TestCase(1141)]
        [TestCase(1142)]
        public void CrateHitCount_RequiresThreeAndOtherItemsKeepHealth(int id)
        {
            var item = CreateItem();
            SetBaseField(item, "m_id", id);
            Assert.That(item.HitsToDestroy, Is.EqualTo(3));
            Assert.That(item.ValidateConfiguration(), Is.Empty);
            SetBaseField(item, "m_id", 1101);
            Assert.That(item.HitsToDestroy, Is.Zero);
            Assert.That(item.ValidateConfiguration(), Is.Empty);
        }

        [TestCase("item.test.name", "한국어 이름", true, "한국어 이름")]
        [TestCase("", "한국어 이름", true, "기존 이름")]
        [TestCase("missing", "한국어 이름", true, "기존 이름")]
        [TestCase("item.test.name", "", true, "기존 이름")]
        [TestCase("item.test.name", "한국어 이름", false, "기존 이름")]
        public void ItemName_ResolvesSharedTableOrPreservesFallback(string key, string value, bool hasTable, string expected)
        {
            var table = Track(ScriptableObject.CreateInstance<KoreanItemNameTable>());
            typeof(KoreanItemNameTable).GetField("m_entries", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(table, new[] { new KoreanItemNameTable.Entry("item.test.name", value) });
            var item = CreateItem();
            SetBaseField(item, "m_itemName", "기존 이름");
            SetBaseField(item, "m_itemNameKey", key);
            SetBaseField(item, "m_itemNameTable", hasTable ? table : null);
            Assert.That(item.ItemName, Is.EqualTo(expected));
        }

        [Test]
        public void PropName_BeforeSpawnUsesSerializedKeyAndSameTableWithoutNetworkReads()
        {
            var table = Track(ScriptableObject.CreateInstance<KoreanItemNameTable>());
            typeof(KoreanItemNameTable).GetField("m_entries", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(table, new[] { new KoreanItemNameTable.Entry("item.test.name", "한국어 이름") });
            var root = Track(new GameObject("OriginalProp"));
            var prop = root.AddComponent<GW_Devpirot.Props.InteractableProp>();
            var serialized = new UnityEditor.SerializedObject(prop);
            serialized.FindProperty("m_objectNameKey").stringValue = "item.test.name";
            serialized.FindProperty("m_itemNameTable").objectReferenceValue = table;
            serialized.FindProperty("m_isGrabbable").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(prop.GetInteractText(), Is.EqualTo("[E] 한국어 이름 들기"));
            serialized.FindProperty("m_itemNameTable").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(prop.GetInteractText(), Is.EqualTo("[E] item.test.name 들기"));
            serialized.FindProperty("m_objectNameKey").stringValue = "";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Assert.That(prop.GetInteractText(), Is.EqualTo("[E] OriginalProp 들기"));
        }

        private LabItemData CreateItem()
        {
            LabItemData item = Track(ScriptableObject.CreateInstance<LabItemData>());
            SetBaseField(item, "m_canStoreInBag", true);
            SetBaseField(item, "m_sellPrice", 0);
            return item;
        }

        private T Track<T>(T createdObject)
            where T : UnityEngine.Object
        {
            m_createdObjects.Add(createdObject);
            return createdObject;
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

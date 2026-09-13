using System;
using System.Collections.Generic;
using System.Reflection;
using GW_Devpirot.Items;
using GW_Devpirot.Items.Lab;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Tests.Items
{
    /// <summary>
    /// [기능]: 연구소 이모지 가중치 드롭의 경계와 복원 추출 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LabWeightedDropTests
    {
        private readonly List<UnityEngine.Object> m_createdObjects = new List<UnityEngine.Object>();

        [Test]
        public void ApprovedTable_AllEighteenCumulativeBoundariesUseCardWeights()
        {
            WeightedEmojiDropTable table = AssetDatabase.LoadAssetAtPath<WeightedEmojiDropTable>(
                "Assets/_Game/Data/Items/Lab/LabEmojiDropTable.asset");
            Assert.IsNotNull(table);
            int[] ids = { 200, 201, 202, 203, 204, 205, 206, 207, 208, 209, 210, 211, 212, 213, 214, 215, 216, 217 };
            int[] weights = { 3, 1, 3, 1, 1, 1, 7, 3, 3, 1, 1, 1, 1, 2, 7, 7, 2, 3 };
            const int total = 48;
            int cumulative = 0;
            for (int index = 0; index < ids.Length; index++)
            {
                int lower = cumulative;
                int upper = cumulative + weights[index] - 1;
                Assert.IsTrue(table.TryDraw((min, max) =>
                {
                    Assert.AreEqual(0, min);
                    Assert.AreEqual(total, max);
                    return lower;
                }, out EmojiCardData atLower));
                Assert.IsTrue(table.TryDraw((min, max) => upper, out EmojiCardData atUpper));
                Assert.AreEqual(ids[index], atLower.ID);
                Assert.AreSame(atLower, atUpper);
                Assert.AreEqual(weights[index], atLower.Weight);
                cumulative += weights[index];
            }

            Assert.AreEqual(total, cumulative);
            Assert.IsFalse(table.TryDraw((min, max) => -1, out _));
            Assert.IsFalse(table.TryDraw((min, max) => total, out _));
        }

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
        /// [기능]: 1:3 가중치에서 난수 0과 3이 각각 첫 항목과 둘째 항목을 선택하는지 검증합니다.
        /// </summary>
        [Test]
        public void TryDraw_OneToThreeWeights_UsesZeroAndThreeBoundaries()
        {
            EmojiCardData first = Track(ScriptableObject.CreateInstance<EmojiCardData>());
            EmojiCardData second = Track(ScriptableObject.CreateInstance<EmojiCardData>());
            WeightedEmojiDropTable table = CreateTable(
                new WeightedEmojiDropTable.Entry(first, 1),
                new WeightedEmojiDropTable.Entry(second, 3));

            Assert.IsTrue(table.TryDraw((min, max) => 0, out EmojiCardData atZero));
            Assert.AreSame(first, atZero);
            Assert.IsTrue(table.TryDraw((min, max) => 3, out EmojiCardData atThree));
            Assert.AreSame(second, atThree);
        }

        /// <summary>
        /// [기능]: 여러 번 추출할 때 항목을 제거하지 않고 요청한 개수만큼 반환하는지 검증합니다.
        /// </summary>
        [Test]
        public void DrawMany_WithReplacement_ReturnsExactFour()
        {
            EmojiCardData card = Track(ScriptableObject.CreateInstance<EmojiCardData>());
            WeightedEmojiDropTable table = CreateTable(new WeightedEmojiDropTable.Entry(card, 1));

            EmojiCardData[] drawn = table.DrawMany(4, (min, max) => 0);

            Assert.AreEqual(4, drawn.Length);
            CollectionAssert.AreEqual(new[] { card, card, card, card }, drawn);
        }

        /// <summary>
        /// [기능]: 비어 있거나 유효하지 않은 항목만 가진 테이블이 안전하게 실패하는지 검증합니다.
        /// </summary>
        [Test]
        public void TryDraw_EmptyOrInvalidEntries_ReturnsFalse()
        {
            WeightedEmojiDropTable empty = CreateTable();
            WeightedEmojiDropTable invalid = CreateTable(
                new WeightedEmojiDropTable.Entry(null, 10),
                new WeightedEmojiDropTable.Entry(Track(ScriptableObject.CreateInstance<EmojiCardData>()), 0));

            Assert.IsFalse(empty.TryDraw((min, max) => 0, out EmojiCardData emptyResult));
            Assert.IsNull(emptyResult);
            Assert.IsFalse(invalid.TryDraw((min, max) => 0, out EmojiCardData invalidResult));
            Assert.IsNull(invalidResult);
        }

        /// <summary>
        /// [기능]: null 난수 범위 공급자와 음수 개수 요청이 빈 결과를 반환하는지 검증합니다.
        /// </summary>
        [Test]
        public void DrawMany_InvalidArguments_ReturnsEmpty()
        {
            WeightedEmojiDropTable table = CreateTable(
                new WeightedEmojiDropTable.Entry(Track(ScriptableObject.CreateInstance<EmojiCardData>()), 1));

            Assert.AreEqual(0, table.DrawMany(1, null).Length);
            Assert.AreEqual(0, table.DrawMany(-1, (min, max) => 0).Length);
        }

        /// <summary>
        /// [기능]: int 범위를 초과하는 양수 가중치 합계를 오버플로 없이 거부하는지 검증합니다.
        /// </summary>
        [Test]
        public void TryDraw_TotalAboveIntMaxValue_ReturnsFalseWithoutCallingRange()
        {
            EmojiCardData first = Track(ScriptableObject.CreateInstance<EmojiCardData>());
            EmojiCardData second = Track(ScriptableObject.CreateInstance<EmojiCardData>());
            WeightedEmojiDropTable table = CreateTable(
                new WeightedEmojiDropTable.Entry(first, int.MaxValue),
                new WeightedEmojiDropTable.Entry(second, int.MaxValue));
            bool rangeCalled = false;

            bool succeeded = table.TryDraw(
                (min, max) =>
                {
                    rangeCalled = true;
                    return 0;
                },
                out EmojiCardData card);

            Assert.IsFalse(succeeded);
            Assert.IsFalse(rangeCalled);
            Assert.IsNull(card);
        }

        private WeightedEmojiDropTable CreateTable(params WeightedEmojiDropTable.Entry[] entries)
        {
            WeightedEmojiDropTable table = Track(ScriptableObject.CreateInstance<WeightedEmojiDropTable>());
            FieldInfo field = typeof(WeightedEmojiDropTable).GetField(
                "m_entries",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            field.SetValue(table, entries);
            return table;
        }

        private T Track<T>(T createdObject)
            where T : UnityEngine.Object
        {
            m_createdObjects.Add(createdObject);
            return createdObject;
        }
    }
}

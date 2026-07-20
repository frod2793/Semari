using System.Collections.Generic;
using GW_Devpirot.Editor.Items;
using GW_Devpirot.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 아이템 데이터베이스 Editor 동기화 정책을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class ItemDatabaseEditorSynchronizerTests
    {
        /// <summary>
        /// [기능]: 자동 동기화 대상 데이터 에셋 경로를 정확히 판별하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 프로젝트 데이터 루트 변경 감지 계약을 추가했습니다.
        /// </summary>
        [TestCase("Assets/_Game/Data/Misc/Cube.asset", true)]
        [TestCase("Assets/_Game/Data/Items/EmojiCards/Emoji_04_Good.asset", true)]
        [TestCase("Assets/_Game/Scenes/GameScene.unity", false)]
        [TestCase("Assets/ThirdParty/Sample.asset", false)]
        public void IsDataPath_ReturnsExpectedValue(string path, bool expected)
        {
            Assert.AreEqual(expected, ItemAssetPostprocessor.IsDataPath(path));
        }

        /// <summary>
        /// [기능]: null을 제거하고 ID와 에셋 경로 순으로 정렬하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 아이템 DB 동기화 정렬 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void BuildSynchronizedList_RemovesNullAndSortsByIdThenPath()
        {
            ItemData high = CreateItem("High", 20);
            ItemData low = CreateItem("Low", 10);
            try
            {
                ItemDatabaseSyncResult result = ItemDatabaseEditorSynchronizer.BuildSynchronizedList(
                    new[] { high, null, low },
                    item => item == high ? "Assets/Z.asset" : "Assets/A.asset");

                Assert.IsTrue(result.IsValid);
                CollectionAssert.AreEqual(new[] { low, high }, result.Items);
            }
            finally
            {
                Object.DestroyImmediate(high);
                Object.DestroyImmediate(low);
            }
        }

        /// <summary>
        /// [기능]: 중복 ID가 있으면 결과 목록을 만들지 않고 모든 충돌 에셋을 보고하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중복 ID 차단 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void BuildSynchronizedList_WithDuplicateId_ReturnsConflictWithoutItems()
        {
            ItemData first = CreateItem("First", 7);
            ItemData second = CreateItem("Second", 7);
            try
            {
                ItemDatabaseSyncResult result = ItemDatabaseEditorSynchronizer.BuildSynchronizedList(
                    new[] { first, second },
                    item => item == first ? "Assets/First.asset" : "Assets/Second.asset");

                Assert.IsFalse(result.IsValid);
                Assert.IsEmpty(result.Items);
                Assert.That(result.Error, Does.Contain("ID 7"));
                Assert.That(result.Error, Does.Contain("First"));
                Assert.That(result.Error, Does.Contain("Second"));
            }
            finally
            {
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(second);
            }
        }

        /// <summary>
        /// [기능]: DB 직렬화 목록을 기존 순서로 읽고 null 참조를 제외하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Inspector와 씬 검증기가 공유할 DB 읽기 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void ReadDatabaseItems_PreservesOrderAndRemovesNull()
        {
            ItemDatabase database = ScriptableObject.CreateInstance<ItemDatabase>();
            ItemData first = CreateItem("First", 1);
            ItemData second = CreateItem("Second", 2);
            try
            {
                SerializedObject serializedDatabase = new SerializedObject(database);
                SerializedProperty items = serializedDatabase.FindProperty("m_allItemData");
                items.arraySize = 3;
                items.GetArrayElementAtIndex(0).objectReferenceValue = second;
                items.GetArrayElementAtIndex(1).objectReferenceValue = null;
                items.GetArrayElementAtIndex(2).objectReferenceValue = first;
                serializedDatabase.ApplyModifiedPropertiesWithoutUndo();

                IReadOnlyList<ItemData> result = ItemDatabaseEditorSynchronizer.ReadDatabaseItems(database);

                CollectionAssert.AreEqual(new[] { second, first }, result);
            }
            finally
            {
                Object.DestroyImmediate(database);
                Object.DestroyImmediate(first);
                Object.DestroyImmediate(second);
            }
        }

        /// <summary>
        /// [기능]: 테스트용 아이템 데이터를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비공개 직렬화 필드를 안전하게 설정하는 테스트 헬퍼를 추가했습니다.
        /// </summary>
        private static ItemData CreateItem(string name, int id)
        {
            ItemData item = ScriptableObject.CreateInstance<ItemData>();
            item.name = name;
            SerializedObject serializedItem = new SerializedObject(item);
            serializedItem.FindProperty("m_id").intValue = id;
            serializedItem.FindProperty("m_itemName").stringValue = name;
            serializedItem.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }
    }
}

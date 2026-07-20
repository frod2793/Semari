using System;
using System.Collections.Generic;
using System.Linq;
using GW_Devpirot.Items;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Editor.Items
{
    /// <summary>
    /// [기능]: 아이템 데이터베이스 동기화 결과를 제공합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class ItemDatabaseSyncResult
    {
        public bool IsValid { get; }
        public IReadOnlyList<ItemData> Items { get; }
        public string Error { get; }

        /// <summary>
        /// [기능]: 동기화 결과를 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 아이템 DB 동기화 결과 계약을 추가했습니다.
        /// </summary>
        public ItemDatabaseSyncResult(bool isValid, IReadOnlyList<ItemData> items, string error)
        {
            IsValid = isValid;
            Items = items;
            Error = error;
        }
    }

    /// <summary>
    /// [기능]: 프로젝트의 모든 아이템 데이터를 중앙 데이터베이스와 동기화합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class ItemDatabaseEditorSynchronizer
    {
        public const string DataRoot = "Assets/_Game/Data";
        public const string DatabasePath = "Assets/_Game/Data/Items/ItemDatabase.asset";

        /// <summary>
        /// [기능]: 아이템 목록의 null과 중복 참조를 제거하고 ID 및 경로 순으로 정렬합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중복 ID를 차단하는 결정적 목록 생성 정책을 추가했습니다.
        /// </summary>
        public static ItemDatabaseSyncResult BuildSynchronizedList(
            IEnumerable<ItemData> source,
            Func<ItemData, string> pathResolver)
        {
            List<ItemData> items = source.Where(item => item != null).Distinct().ToList();
            IGrouping<int, ItemData> duplicate = items.GroupBy(item => item.ID)
                .FirstOrDefault(group => group.Count() > 1);
            if (duplicate != null)
            {
                string paths = string.Join(", ", duplicate.Select(item => $"{item.name} ({pathResolver(item)})"));
                return new ItemDatabaseSyncResult(
                    false,
                    Array.Empty<ItemData>(),
                    $"중복 아이템 ID {duplicate.Key}: {paths}");
            }

            items.Sort((left, right) =>
            {
                int idCompare = left.ID.CompareTo(right.ID);
                return idCompare != 0
                    ? idCompare
                    : string.CompareOrdinal(pathResolver(left), pathResolver(right));
            });
            return new ItemDatabaseSyncResult(true, items, string.Empty);
        }

        /// <summary>
        /// [기능]: 프로젝트 아이템 에셋을 검색해 중앙 데이터베이스를 동기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실제 변경이 있을 때만 ItemDatabase 에셋을 저장합니다.
        /// </summary>
        public static ItemDatabaseSyncResult SynchronizeProjectDatabase()
        {
            string[] guids = AssetDatabase.FindAssets("t:ItemData", new[] { DataRoot });
            List<ItemData> items = guids.Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<ItemData>)
                .Where(item => item != null)
                .ToList();
            ItemDatabaseSyncResult result = BuildSynchronizedList(items, AssetDatabase.GetAssetPath);
            if (!result.IsValid)
            {
                Debug.LogError($"[ItemDatabaseEditorSynchronizer] {result.Error}");
                return result;
            }

            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DatabasePath);
            if (database == null)
            {
                string error = $"ItemDatabase를 찾을 수 없습니다: {DatabasePath}";
                Debug.LogError($"[ItemDatabaseEditorSynchronizer] {error}");
                return new ItemDatabaseSyncResult(false, Array.Empty<ItemData>(), error);
            }

            SerializedObject serializedDatabase = new SerializedObject(database);
            SerializedProperty list = serializedDatabase.FindProperty("m_allItemData");
            bool isChanged = list.arraySize != result.Items.Count;
            if (!isChanged)
            {
                for (int index = 0; index < list.arraySize; index++)
                {
                    if (list.GetArrayElementAtIndex(index).objectReferenceValue != result.Items[index])
                    {
                        isChanged = true;
                        break;
                    }
                }
            }

            if (isChanged)
            {
                list.arraySize = result.Items.Count;
                for (int index = 0; index < result.Items.Count; index++)
                {
                    list.GetArrayElementAtIndex(index).objectReferenceValue = result.Items[index];
                }

                serializedDatabase.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(database);
                AssetDatabase.SaveAssetIfDirty(database);
            }

            return result;
        }

        /// <summary>
        /// [기능]: 데이터베이스의 직렬화 목록을 기존 순서로 읽고 null 참조를 제외합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Editor 검증기에서 공유하는 안전한 DB 목록 조회를 추가했습니다.
        /// </summary>
        public static IReadOnlyList<ItemData> ReadDatabaseItems(ItemDatabase database)
        {
            if (database == null)
            {
                return Array.Empty<ItemData>();
            }

            SerializedObject serializedDatabase = new SerializedObject(database);
            SerializedProperty list = serializedDatabase.FindProperty("m_allItemData");
            List<ItemData> items = new List<ItemData>(list.arraySize);
            for (int index = 0; index < list.arraySize; index++)
            {
                ItemData item = list.GetArrayElementAtIndex(index).objectReferenceValue as ItemData;
                if (item != null)
                {
                    items.Add(item);
                }
            }

            return items;
        }
    }
}

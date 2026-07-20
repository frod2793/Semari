using System.Collections.Generic;
using System.Linq;
using System.Text;
using GW_Devpirot.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GW_Devpirot.Editor.Items
{
    /// <summary>
    /// [기능]: 씬 아이템 픽업 검증 오류 유형입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum ItemPickupValidationError
    {
        None,
        MissingItemData,
        MissingIcon,
        MissingDatabaseEntry,
        ConflictingDatabaseEntry
    }

    /// <summary>
    /// [기능]: 단일 씬 아이템 픽업의 검증 결과를 제공합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct ItemPickupValidationResult
    {
        public ItemPickup Pickup { get; }
        public ItemPickupValidationError Error { get; }
        public bool IsValid => Error == ItemPickupValidationError.None;

        /// <summary>
        /// [기능]: 아이템 픽업 검증 결과를 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 픽업 참조와 오류 유형을 묶는 결과 계약을 추가했습니다.
        /// </summary>
        public ItemPickupValidationResult(ItemPickup pickup, ItemPickupValidationError error)
        {
            Pickup = pickup;
            Error = error;
        }
    }

    /// <summary>
    /// [기능]: 열린 씬의 획득 가능 ItemPickup 데이터 계약을 저장 전에 검사합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [InitializeOnLoad]
    public static class SceneItemPickupValidator
    {
        /// <summary>
        /// [기능]: 씬 저장 콜백을 중복 없이 등록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 열린 씬 저장 시 ItemPickup 검증을 자동 실행합니다.
        /// </summary>
        static SceneItemPickupValidator()
        {
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            EditorSceneManager.sceneSaving += OnSceneSaving;
        }

        /// <summary>
        /// [기능]: 단일 ItemPickup의 데이터, 아이콘, DB 등록 상태를 검사합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 누락 및 동일 ID 다른 에셋 충돌 검사를 추가했습니다.
        /// </summary>
        public static ItemPickupValidationResult ValidatePickup(
            ItemPickup pickup,
            IReadOnlyList<ItemData> databaseItems)
        {
            SerializedObject serializedPickup = new SerializedObject(pickup);
            ItemData data = serializedPickup.FindProperty("m_itemData").objectReferenceValue as ItemData;
            if (data == null)
            {
                return new ItemPickupValidationResult(pickup, ItemPickupValidationError.MissingItemData);
            }

            if (data.Icon == null)
            {
                return new ItemPickupValidationResult(pickup, ItemPickupValidationError.MissingIcon);
            }

            if (databaseItems.Any(item => item == data))
            {
                return new ItemPickupValidationResult(pickup, ItemPickupValidationError.None);
            }

            bool hasConflictingId = databaseItems.Any(item => item != null && item.ID == data.ID);
            return new ItemPickupValidationResult(
                pickup,
                hasConflictingId
                    ? ItemPickupValidationError.ConflictingDatabaseEntry
                    : ItemPickupValidationError.MissingDatabaseEntry);
        }

        /// <summary>
        /// [기능]: 지정한 씬의 모든 ItemPickup을 검사합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비활성 자식을 포함하되 ItemPickup 컴포넌트만 수집합니다.
        /// </summary>
        public static IReadOnlyList<ItemPickupValidationResult> ValidateScene(
            Scene scene,
            IReadOnlyList<ItemData> databaseItems)
        {
            List<ItemPickupValidationResult> results = new List<ItemPickupValidationResult>();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
            {
                ItemPickup[] pickups = roots[rootIndex].GetComponentsInChildren<ItemPickup>(true);
                for (int pickupIndex = 0; pickupIndex < pickups.Length; pickupIndex++)
                {
                    results.Add(ValidatePickup(pickups[pickupIndex], databaseItems));
                }
            }

            return results;
        }

        /// <summary>
        /// [기능]: 씬 저장 직전에 모든 잘못된 ItemPickup을 Console에 보고합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 및 계층 경로가 포함된 선택 가능한 진단을 추가했습니다.
        /// </summary>
        private static void OnSceneSaving(Scene scene, string path)
        {
            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(
                ItemDatabaseEditorSynchronizer.DatabasePath);
            IReadOnlyList<ItemData> databaseItems = ItemDatabaseEditorSynchronizer.ReadDatabaseItems(database);
            IReadOnlyList<ItemPickupValidationResult> results = ValidateScene(scene, databaseItems);
            for (int index = 0; index < results.Count; index++)
            {
                ItemPickupValidationResult result = results[index];
                if (result.IsValid)
                {
                    continue;
                }

                string hierarchyPath = BuildHierarchyPath(result.Pickup.transform);
                Debug.LogError(
                    $"[SceneItemPickupValidator] {path} / {hierarchyPath}: {GetValidationMessage(result.Error)}",
                    result.Pickup);
            }
        }

        /// <summary>
        /// [기능]: Transform의 루트부터 현재 오브젝트까지 계층 경로를 만듭니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 오류 위치를 찾기 위한 결정적 계층 경로 생성을 추가했습니다.
        /// </summary>
        private static string BuildHierarchyPath(Transform target)
        {
            StringBuilder path = new StringBuilder(target.name);
            Transform parent = target.parent;
            while (parent != null)
            {
                path.Insert(0, '/');
                path.Insert(0, parent.name);
                parent = parent.parent;
            }

            return path.ToString();
        }

        /// <summary>
        /// [기능]: 검증 오류 유형을 한글 진단 메시지로 변환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 저장 및 Inspector가 공유할 오류 문구를 추가했습니다.
        /// </summary>
        public static string GetValidationMessage(ItemPickupValidationError error)
        {
            switch (error)
            {
                case ItemPickupValidationError.MissingItemData:
                    return "ItemData 참조가 없습니다.";
                case ItemPickupValidationError.MissingIcon:
                    return "ItemData 아이콘이 없습니다.";
                case ItemPickupValidationError.MissingDatabaseEntry:
                    return "ItemData가 중앙 데이터베이스에 등록되지 않았습니다.";
                case ItemPickupValidationError.ConflictingDatabaseEntry:
                    return "같은 ID를 가진 다른 ItemData가 중앙 데이터베이스에 등록되어 있습니다.";
                default:
                    return string.Empty;
            }
        }
    }
}

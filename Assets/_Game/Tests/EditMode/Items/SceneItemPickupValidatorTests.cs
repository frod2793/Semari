using System.Collections.Generic;
using System.Linq;
using GW_Devpirot.Editor.Items;
using GW_Devpirot.Editor;
using GW_Devpirot.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 씬에 배치된 획득 가능 아이템의 Editor 검증 정책을 확인합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SceneItemPickupValidatorTests
    {
        /// <summary>
        /// [기능]: Inspector 아이템 목록이 데이터 루트만 사용하고 ID 및 경로 순으로 정렬되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 아이템 추가 시 결정적인 Inspector 선택 목록 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void LoadSelectableItems_UsesDataRootAndDeterministicOrder()
        {
            IReadOnlyList<ItemData> items = ItemPickupEditor.LoadSelectableItems();

            Assert.IsTrue(items.All(item => AssetDatabase.GetAssetPath(item)
                .StartsWith(ItemDatabaseEditorSynchronizer.DataRoot + "/")));
            for (int index = 1; index < items.Count; index++)
            {
                ItemData previous = items[index - 1];
                ItemData current = items[index];
                Assert.LessOrEqual(previous.ID, current.ID);
                if (previous.ID == current.ID)
                {
                    Assert.LessOrEqual(
                        string.CompareOrdinal(
                            AssetDatabase.GetAssetPath(previous),
                            AssetDatabase.GetAssetPath(current)),
                        0);
                }
            }
        }

        /// <summary>
        /// [기능]: 아이템 데이터가 없는 픽업을 오류로 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: ItemData 필수 계약 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void ValidatePickup_MissingData_ReturnsDataError()
        {
            GameObject target = new GameObject("MissingDataPickup");
            try
            {
                ItemPickup pickup = target.AddComponent<ItemPickup>();
                ItemPickupValidationResult result = SceneItemPickupValidator.ValidatePickup(
                    pickup,
                    System.Array.Empty<ItemData>());

                Assert.IsFalse(result.IsValid);
                Assert.AreEqual(ItemPickupValidationError.MissingItemData, result.Error);
            }
            finally
            {
                Object.DestroyImmediate(target);
            }
        }

        /// <summary>
        /// [기능]: 아이콘이 없는 픽업 데이터를 오류로 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: ItemData 아이콘 필수 계약 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void ValidatePickup_MissingIcon_ReturnsIconError()
        {
            GameObject target = new GameObject("MissingIconPickup");
            ItemData data = CreateItem("NoIcon", 31, false);
            try
            {
                ItemPickup pickup = target.AddComponent<ItemPickup>();
                SetPickupData(pickup, data);

                ItemPickupValidationResult result = SceneItemPickupValidator.ValidatePickup(
                    pickup,
                    new[] { data });

                Assert.AreEqual(ItemPickupValidationError.MissingIcon, result.Error);
            }
            finally
            {
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(data);
            }
        }

        /// <summary>
        /// [기능]: DB에 없는 픽업 데이터를 미등록 오류로 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중앙 DB 등록 필수 계약 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void ValidatePickup_MissingDatabaseEntry_ReturnsDatabaseError()
        {
            GameObject target = new GameObject("MissingDatabasePickup");
            ItemData data = CreateItem("NotRegistered", 32, true);
            try
            {
                ItemPickup pickup = target.AddComponent<ItemPickup>();
                SetPickupData(pickup, data);

                ItemPickupValidationResult result = SceneItemPickupValidator.ValidatePickup(
                    pickup,
                    System.Array.Empty<ItemData>());

                Assert.AreEqual(ItemPickupValidationError.MissingDatabaseEntry, result.Error);
            }
            finally
            {
                DestroyItem(data);
                Object.DestroyImmediate(target);
            }
        }

        /// <summary>
        /// [기능]: 같은 ID의 다른 DB 에셋이 있으면 충돌 오류로 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 동일 ID 다른 참조 충돌 계약 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void ValidatePickup_ConflictingDatabaseEntry_ReturnsConflictError()
        {
            GameObject target = new GameObject("ConflictPickup");
            ItemData selected = CreateItem("Selected", 33, true);
            ItemData conflict = CreateItem("Conflict", 33, true);
            try
            {
                ItemPickup pickup = target.AddComponent<ItemPickup>();
                SetPickupData(pickup, selected);

                ItemPickupValidationResult result = SceneItemPickupValidator.ValidatePickup(
                    pickup,
                    new[] { conflict });

                Assert.AreEqual(ItemPickupValidationError.ConflictingDatabaseEntry, result.Error);
            }
            finally
            {
                DestroyItem(selected);
                DestroyItem(conflict);
                Object.DestroyImmediate(target);
            }
        }

        /// <summary>
        /// [기능]: 데이터, 아이콘, DB 참조가 모두 일치하면 정상으로 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 정상 픽업 계약 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void ValidatePickup_ValidData_ReturnsNoError()
        {
            GameObject target = new GameObject("ValidPickup");
            ItemData data = CreateItem("Valid", 34, true);
            try
            {
                ItemPickup pickup = target.AddComponent<ItemPickup>();
                SetPickupData(pickup, data);

                ItemPickupValidationResult result = SceneItemPickupValidator.ValidatePickup(
                    pickup,
                    new[] { data });

                Assert.IsTrue(result.IsValid);
            }
            finally
            {
                DestroyItem(data);
                Object.DestroyImmediate(target);
            }
        }

        /// <summary>
        /// [기능]: 씬 검사 결과가 ItemPickup만 포함하고 환경 오브젝트는 제외하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비획득 환경 오브젝트 제외 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void ValidateScene_EnvironmentObjectWithoutPickup_IsExcluded()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject environment = new GameObject("EnvironmentBox");
            try
            {
                IReadOnlyList<ItemPickupValidationResult> results = SceneItemPickupValidator.ValidateScene(
                    scene,
                    System.Array.Empty<ItemData>());

                Assert.IsEmpty(results);
            }
            finally
            {
                Object.DestroyImmediate(environment);
            }
        }

        /// <summary>
        /// [기능]: 테스트용 ItemData를 생성하고 선택적으로 임시 아이콘을 연결합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 검증 상태별 테스트 데이터를 생성합니다.
        /// </summary>
        private static ItemData CreateItem(string name, int id, bool hasIcon)
        {
            ItemData item = ScriptableObject.CreateInstance<ItemData>();
            item.name = name;
            SerializedObject serializedItem = new SerializedObject(item);
            serializedItem.FindProperty("m_id").intValue = id;
            serializedItem.FindProperty("m_itemName").stringValue = name;
            if (hasIcon)
            {
                Texture2D texture = new Texture2D(1, 1);
                texture.name = name + "Texture";
                Sprite sprite = Sprite.Create(texture, new Rect(0, 0, 1, 1), Vector2.zero);
                sprite.name = name + "Sprite";
                serializedItem.FindProperty("m_icon").objectReferenceValue = sprite;
            }

            serializedItem.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }

        /// <summary>
        /// [기능]: ItemPickup의 비공개 데이터 참조를 테스트용으로 설정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 직렬화 계약을 통해 픽업 데이터를 설정합니다.
        /// </summary>
        private static void SetPickupData(ItemPickup pickup, ItemData data)
        {
            SerializedObject serializedPickup = new SerializedObject(pickup);
            serializedPickup.FindProperty("m_itemData").objectReferenceValue = data;
            serializedPickup.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// [기능]: 테스트 ItemData와 임시 아이콘 리소스를 정리합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 테스트 실행 간 임시 Unity Object 누수를 방지합니다.
        /// </summary>
        private static void DestroyItem(ItemData data)
        {
            if (data.Icon != null)
            {
                Texture2D texture = data.Icon.texture;
                Object.DestroyImmediate(data.Icon);
                Object.DestroyImmediate(texture);
            }

            Object.DestroyImmediate(data);
        }
    }
}

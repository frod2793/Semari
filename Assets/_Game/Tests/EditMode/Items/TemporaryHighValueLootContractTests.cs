using System.IO;
using System.Text.RegularExpressions;
using GW_Devpirot.Editor.Items;
using GW_Devpirot.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 임시 고가치 전리품의 데이터 계약, 전용 프리팹 구성, DB 등록, 씬 인스턴스별 Fusion 재베이크 SortKey 및 전체 Transform 불변조건을 정밀 검증하는 계약 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class TemporaryHighValueLootContractTests
    {
        private const string ItemPath =
            "Assets/_Game/Data/Items/Temporary/TemporaryHighValueLoot.asset";
        private const string IconPath =
            "Assets/_Game/Art_2D/ItemIcons/wooden-crate-temp.png";
        private const string SourcePrefabPath =
            "Assets/_Game/Prefabs/world_card.prefab";
        private const string WorldPrefabPath =
            "Assets/_Game/Prefabs/Items/TemporaryHighValueLoot.prefab";
        private const string ScenePath =
            "Assets/_Game/Scenes/GameScene.unity";

        /// <summary>
        /// [기능]: 임시 고가치 전리품 ItemData의 고정 계약 값 및 전용 프리팹 에셋 참조를 검증합니다.
        /// </summary>
        [Test]
        public void TemporaryHighValueLoot_HasExpectedEconomyAndAssetReferences()
        {
            ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(ItemPath);
            Assert.IsNotNull(item, $"임시 고가치 전리품 에셋이 없습니다: {ItemPath}");
            Assert.AreEqual(typeof(ItemData), item.GetType());
            Assert.AreEqual(1001, item.ID);
            Assert.AreEqual("임시 고가치 전리품", item.ItemName);
            Assert.AreEqual(1, item.MaxStack);
            Assert.IsTrue(item.CanStoreInBag);
            Assert.AreEqual(100, item.BagCapacityCost);
            Assert.AreEqual(1000, item.SellPrice);
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<Sprite>(IconPath), item.Icon);
            Assert.AreSame(AssetDatabase.LoadAssetAtPath<GameObject>(WorldPrefabPath), item.WorldPrefab);
            Assert.IsNull(item.EquipPrefab);
        }

        /// <summary>
        /// [기능]: 전용 네트워크 픽업 프리팹의 네트워크·물리 컴포넌트, ItemData 참조 및 FusionPrefab 라벨 계약을 검증합니다.
        /// </summary>
        [Test]
        public void TemporaryHighValueLootPrefab_HasDedicatedNetworkPickupContract()
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePrefabPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WorldPrefabPath);

            Assert.IsNotNull(source, $"원본 프리팹이 없습니다: {SourcePrefabPath}");
            Assert.IsNotNull(prefab, $"전용 프리팹이 없습니다: {WorldPrefabPath}");
            Assert.AreNotEqual(
                AssetDatabase.AssetPathToGUID(SourcePrefabPath),
                AssetDatabase.AssetPathToGUID(WorldPrefabPath));

            Assert.IsNotNull(prefab.GetComponent("NetworkObject"), "NetworkObject 컴포넌트가 누락되었습니다");
            Assert.IsNotNull(prefab.GetComponent("NetworkRigidbody3D"), "NetworkRigidbody3D 컴포넌트가 누락되었습니다");
            Assert.IsNotNull(prefab.GetComponent<Rigidbody>(), "Rigidbody 컴포넌트가 누락되었습니다");
            Assert.IsNotNull(prefab.GetComponent<Collider>(), "Collider 컴포넌트가 누락되었습니다");
            Assert.AreEqual(Vector3.one, prefab.transform.localScale, "전용 프리팹 루트의 localScale이 (1, 1, 1)이 아닙니다");
            Assert.IsTrue(prefab.activeSelf, "전용 프리팹 루트가 비활성 상태입니다");

            ItemPickup pickup = prefab.GetComponent<ItemPickup>();
            Assert.IsNotNull(pickup, "ItemPickup 컴포넌트가 누락되었습니다");

            SerializedObject serializedPickup = new SerializedObject(pickup);
            Object boundItem = serializedPickup.FindProperty("m_itemData").objectReferenceValue;
            Assert.AreSame(
                AssetDatabase.LoadAssetAtPath<ItemData>(ItemPath),
                boundItem,
                "전용 프리팹의 ItemPickup.m_itemData가 TemporaryHighValueLoot.asset을 참조하지 않습니다");

            CollectionAssert.Contains(
                AssetDatabase.GetLabels(prefab),
                "FusionPrefab",
                "전용 프리팹에 FusionPrefab 라벨이 누락되었습니다");
        }

        /// <summary>
        /// [기능]: 임시 고가치 전리품이 중앙 DB에 등록되고 GameScene의 HighValueLoot_1~3 인스턴스별 소스 프리팹, Fusion 재베이크 SortKey 및 전체 Transform 불변조건이 엄격히 검증되었는지 테스트합니다.
        /// </summary>
        [Test]
        public void TemporaryHighValueLoot_IsRegisteredAndReferencedByThreeScenePlacements()
        {
            ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(ItemPath);
            Assert.IsNotNull(item, $"임시 고가치 전리품 에셋이 없습니다: {ItemPath}");

            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(
                ItemDatabaseEditorSynchronizer.DatabasePath);
            CollectionAssert.Contains(
                ItemDatabaseEditorSynchronizer.ReadDatabaseItems(database),
                item,
                "ItemDatabase.asset에 TemporaryHighValueLoot.asset이 등록되지 않았습니다");

            string sceneYaml = File.ReadAllText(ScenePath);
            string dedicatedPrefabGuid = AssetDatabase.AssetPathToGUID(WorldPrefabPath);
            string sourcePrefabGuid = AssetDatabase.AssetPathToGUID(SourcePrefabPath);

            Assert.IsFalse(string.IsNullOrEmpty(dedicatedPrefabGuid), $"전용 프리팹 GUID를 읽을 수 없습니다: {WorldPrefabPath}");
            Assert.IsFalse(string.IsNullOrEmpty(sourcePrefabGuid), $"원본 프리팹 GUID를 읽을 수 없습니다: {SourcePrefabPath}");

            // 1. 전용 프리팹 참조 3회 검증
            string dedicatedSourceRef = $"m_SourcePrefab: {{fileID: 100100000, guid: {dedicatedPrefabGuid}, type: 3}}";
            Assert.AreEqual(
                3,
                Regex.Matches(sceneYaml, Regex.Escape(dedicatedSourceRef)).Count,
                "GameScene.unity 내 전용 프리팹(TemporaryHighValueLoot.prefab) 참조가 정확히 3개가 아닙니다");

            // 2. Fusion이 전용 프리팹 GlobalObjectId로 재산출한 SortKey의 nonzero 및 고유성 검증
            uint[] approvedSortKeys = { 2741890477u, 2560278373u, 423021402u };
            foreach (uint sortKey in approvedSortKeys)
            {
                Assert.AreNotEqual(0u, sortKey, "Fusion 재베이크 SortKey는 0일 수 없습니다");
            }

            CollectionAssert.AllItemsAreUnique(approvedSortKeys, "Fusion 재베이크 SortKey는 인스턴스마다 고유해야 합니다");

            // 3. 인스턴스별 소스 프리팹, 단일 Fusion 재베이크 SortKey 및 전체 Transform 불변조건 검증
            ValidatePlacementInstanceStrict(sceneYaml, "HighValueLoot_1", approvedSortKeys[0].ToString(), "-0.8", "0.5", "-0.4", dedicatedPrefabGuid, sourcePrefabGuid);
            ValidatePlacementInstanceStrict(sceneYaml, "HighValueLoot_2", approvedSortKeys[1].ToString(), "0", "0.5", "-0.4", dedicatedPrefabGuid, sourcePrefabGuid);
            ValidatePlacementInstanceStrict(sceneYaml, "HighValueLoot_3", approvedSortKeys[2].ToString(), "0.8", "0.5", "-0.4", dedicatedPrefabGuid, sourcePrefabGuid);
        }

        private static void ValidatePlacementInstanceStrict(
            string sceneYaml,
            string instanceName,
            string expectedSortKey,
            string expectedPosX,
            string expectedPosY,
            string expectedPosZ,
            string dedicatedGuid,
            string sourceGuid)
        {
            string namePattern = $@"value: {instanceName}";
            int nameIndex = sceneYaml.IndexOf(namePattern);
            Assert.IsTrue(nameIndex >= 0, $"씬 내 {instanceName} 배치를 찾을 수 없습니다");

            int blockStart = sceneYaml.LastIndexOf("PrefabInstance:", nameIndex);
            int blockEnd = sceneYaml.IndexOf("--- !", nameIndex);
            if (blockEnd < 0) blockEnd = sceneYaml.Length;

            string blockYaml = sceneYaml.Substring(blockStart, blockEnd - blockStart);

            // 1. 소스 프리팹 지시자 검증
            StringAssert.Contains($"m_SourcePrefab: {{fileID: 100100000, guid: {dedicatedGuid}, type: 3}}", blockYaml, $"{instanceName}의 소스 프리팹이 전용 프리팹 GUID({dedicatedGuid})가 아닙니다");
            Assert.IsFalse(blockYaml.Contains($"m_SourcePrefab: {{fileID: 100100000, guid: {sourceGuid}, type: 3}}"), $"{instanceName}에 구형 world_card.prefab 소스 참조({sourceGuid})가 남아있습니다");

            // 2. 부모 Transform 지시자 검증 (RoundObjectives/Vault/HighValueLoot container: fileID 14557817)
            StringAssert.Contains("m_TransformParent: {fileID: 14557817}", blockYaml, $"{instanceName}의 부모 Transform(14557817)이 보존되지 않았습니다");

            // 3. Fusion 재베이크 SortKey 단일 직렬화 및 승인값 정밀 검증
            MatchCollection sortKeyMatches = Regex.Matches(blockYaml, @"propertyPath: SortKey");
            Assert.AreEqual(1, sortKeyMatches.Count, $"{instanceName} 블록 내 SortKey 오버라이드가 중복으로 존재합니다 (개수: {sortKeyMatches.Count})");

            string expectedSortKeyPattern = @"- target: \{fileID: -?\d+, guid: "
                + Regex.Escape(dedicatedGuid)
                + @", type: 3\}\r?\n\s+propertyPath: SortKey\r?\n\s+value: "
                + Regex.Escape(expectedSortKey)
                + @"(?:\r?\n|$)";
            Assert.IsTrue(Regex.IsMatch(blockYaml, expectedSortKeyPattern), $"{instanceName}의 SortKey 직렬화 구조 또는 승인값 {expectedSortKey}가 일치하지 않습니다");
            Assert.IsFalse(blockYaml.Contains($"guid: {sourceGuid}, type: 3}}\n      propertyPath: SortKey"), $"{instanceName}에 구형 world_card.prefab 대상 SortKey 오버라이드가 남아있습니다");

            // 4. 전체 Transform (Position, Rotation, EulerAngles) 정밀 경로 및 값 검증
            StringAssert.Contains("propertyPath: m_LocalPosition.x\n      value: " + expectedPosX, blockYaml, $"{instanceName}의 m_LocalPosition.x가 {expectedPosX}와 일치하지 않습니다");
            StringAssert.Contains("propertyPath: m_LocalPosition.y\n      value: " + expectedPosY, blockYaml, $"{instanceName}의 m_LocalPosition.y가 {expectedPosY}와 일치하지 않습니다");
            StringAssert.Contains("propertyPath: m_LocalPosition.z\n      value: " + expectedPosZ, blockYaml, $"{instanceName}의 m_LocalPosition.z가 {expectedPosZ}와 일치하지 않습니다");

            StringAssert.Contains("propertyPath: m_LocalRotation.w\n      value: 1", blockYaml, $"{instanceName}의 m_LocalRotation.w가 1과 일치하지 않습니다");
            StringAssert.Contains("propertyPath: m_LocalRotation.x\n      value: 0", blockYaml, $"{instanceName}의 m_LocalRotation.x가 0과 일치하지 않습니다");
            StringAssert.Contains("propertyPath: m_LocalRotation.y\n      value: 0", blockYaml, $"{instanceName}의 m_LocalRotation.y가 0과 일치하지 않습니다");
            StringAssert.Contains("propertyPath: m_LocalRotation.z\n      value: 0", blockYaml, $"{instanceName}의 m_LocalRotation.z가 0과 일치하지 않습니다");

            StringAssert.Contains("propertyPath: m_LocalEulerAnglesHint.x\n      value: 0", blockYaml, $"{instanceName}의 m_LocalEulerAnglesHint.x가 0과 일치하지 않습니다");
            StringAssert.Contains("propertyPath: m_LocalEulerAnglesHint.y\n      value: 0", blockYaml, $"{instanceName}의 m_LocalEulerAnglesHint.y가 0과 일치하지 않습니다");
            StringAssert.Contains("propertyPath: m_LocalEulerAnglesHint.z\n      value: 0", blockYaml, $"{instanceName}의 m_LocalEulerAnglesHint.z가 0과 일치하지 않습니다");

            // 5. 전용 프리팹 루트 기본값에 반하는 인스턴스 scale/active 오버라이드가 없는지 검증
            Assert.IsFalse(Regex.IsMatch(blockYaml, @"propertyPath: m_LocalScale\.(x|y|z)\r?\n\s+value: (?!1(?:\.0+)?(?:\r?\n|$))[^\r\n]+"), $"{instanceName}에 (1, 1, 1)이 아닌 비정상 m_LocalScale 오버라이드가 존재합니다");
            Assert.IsFalse(blockYaml.Contains("propertyPath: m_IsActive\n      value: 0"), $"{instanceName}가 비활성화(m_IsActive: 0) 상태로 오버라이드되어 있습니다");
        }
    }
}

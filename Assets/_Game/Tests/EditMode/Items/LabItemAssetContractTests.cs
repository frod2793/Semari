using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fusion;
using GW_Devpirot.Editor.Items;
using GW_Devpirot.Editor.Items.Lab;
using GW_Devpirot.Items;
using GW_Devpirot.Items.Lab;
using GW_Devpirot.Systems;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Assert = NUnit.Framework.Assert;

namespace GW_Devpirot.Tests.Items
{
    /// <summary>
    /// [기능]: 승인된 연구소 가치 아이템 21종의 실제 직렬화 자산 계약을 독립 기대값으로 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LabItemAssetContractTests
    {
        private const string DataRoot = "Assets/_Game/Data/Items/Lab";
        private const string PrefabRoot = "Assets/_Game/Prefabs/Items/Lab";
        private const string IconRoot = "Assets/_Game/Art_2D/ItemIcons/Lab";
        private const string DropTablePath = DataRoot + "/LabEmojiDropTable.asset";
        private const string GraphicsRoot = "Assets/_Game/Art_3D/Items/Lab/GraphicsCard";
        private const string GraphicsFbxPath = GraphicsRoot + "/LabGraphicsCard.fbx";
        private const float ApprovedMedianLongAxisFill = 0.535156f;

        private readonly struct ExpectedItem
        {
            public int Id { get; }
            public string Name { get; }
            public int Price { get; }
            public int Weight { get; }
            public float Gravity { get; }
            public bool Collision { get; }
            public bool Destructible { get; }
            public int DropCount { get; }
            public LabKeyIdentity Key { get; }
            public LabItemAvailability Availability { get; }

            public bool Storable => Key == LabKeyIdentity.None && Id is not (1141 or 1142);
            public string DataPath => $"{DataRoot}/{Name}.asset";
            public string PrefabPath => $"{PrefabRoot}/{Name}.prefab";
            public string IconPath => $"{IconRoot}/{Name}.png";

            public ExpectedItem(
                int id,
                string name,
                int price,
                int weight,
                float gravity,
                bool collision,
                bool destructible,
                int dropCount = 0,
                LabKeyIdentity key = LabKeyIdentity.None,
                LabItemAvailability availability = LabItemAvailability.Default)
            {
                Id = id;
                Name = name;
                Price = price;
                Weight = weight;
                Gravity = gravity;
                Collision = collision;
                Destructible = destructible;
                DropCount = dropCount;
                Key = key;
                Availability = availability;
            }
        }

        // 생성기 manifest를 기대값으로 재사용하지 않아 manifest와 산출물이 함께 틀리는 경우를 검출합니다.
        private static readonly ExpectedItem[] s_expected =
        {
            E(1101, "LabLaptopBlack", 2000, 100, 1f, true, true),
            E(1102, "LabLaptopBlue", 2000, 100, 1f, true, true),
            K(1111, "LabCardKeyRed", LabKeyIdentity.CardRed),
            K(1112, "LabCardKeyBlue", LabKeyIdentity.CardBlue),
            K(1113, "LabCardKeyYellow", LabKeyIdentity.CardYellow),
            K(1121, "LabFloppyRed", LabKeyIdentity.FloppyRed),
            K(1122, "LabFloppyBlue", LabKeyIdentity.FloppyBlue),
            K(1123, "LabFloppyYellow", LabKeyIdentity.FloppyYellow),
            K(1131, "LabSmallKeyRed", LabKeyIdentity.SmallKeyRed),
            K(1132, "LabSmallKeyBlue", LabKeyIdentity.SmallKeyBlue),
            K(1133, "LabSmallKeyYellow", LabKeyIdentity.SmallKeyYellow),
            E(1141, "LabSuspiciousCrate", 0, 1, 1f, true, true, 4),
            E(1142, "LabCrate", 0, 1, 1f, true, true, 2),
            E(1151, "LabRadio", 40, 40, 1f, true, true),
            E(1152, "LabPistol", 500, 10, 1f, false, false),
            E(1153, "LabRobotHead", 3000, 200, 1.3f, true, true),
            E(1154, "LabFryingPan", 10, 20, 1f, true, false),
            E(1155, "LabDeskLight", 20, 10, 1f, true, true),
            E(1156, "LabRadar", 3000, 600, 1f, true, false),
            E(1157, "LabGraphicsCard", 3000, 100, 1f, true, true, availability: LabItemAvailability.AfterVaultOpened),
            E(1158, "LabDDR5Ram", 2000, 20, 1f, true, true, availability: LabItemAvailability.AfterVaultOpened),
        };

        private static readonly IReadOnlyDictionary<int, string> s_displayNames =
            new Dictionary<int, string>
            {
                [1101] = "검은색 노트북", [1102] = "파란색 노트북",
                [1111] = "빨간색 카드 키", [1112] = "파란색 카드 키", [1113] = "노란색 카드 키",
                [1121] = "빨간색 플로피 디스크", [1122] = "파란색 플로피 디스크", [1123] = "노란색 플로피 디스크",
                [1131] = "빨간색 작은 키", [1132] = "파란색 작은 키", [1133] = "노란색 작은 키",
                [1141] = "수상한 상자", [1142] = "상자", [1151] = "라디오", [1152] = "권총",
                [1153] = "로봇 머리", [1154] = "후라이팬", [1155] = "전등", [1156] = "레이더",
                [1157] = "그래픽 카드", [1158] = "DDR5 RAM",
            };

        private static readonly ISet<int> s_maxHealthOneHundredIds = new HashSet<int>
        {
            1101, 1102, 1141, 1142, 1151, 1153, 1155, 1157, 1158,
        };

        private readonly struct ExpectedSource
        {
            public int Id { get; }
            public string Path { get; }
            public string Guid { get; }

            public ExpectedSource(int id, string path, string guid)
            {
                Id = id;
                Path = path;
                Guid = guid;
            }
        }

        // 원본 Git blob 불변 자체는 별도 git diff 경계로 확인한다. 이 표는 승인 source GUID와 prefab 참조 계약이다.
        private static readonly ExpectedSource[] s_sources =
        {
            S(1101, "Assets/Akduman/ToonTastic - Electronic Devices/Prefabs/Prop_Notebook_00.prefab", "15bec516aabad7c4c847a9331244343b"),
            S(1102, "Assets/Akduman/ToonTastic - Electronic Devices/Prefabs/Prop_Notebook_02.prefab", "5249e1842c1d3fe4a9b185e7b34c3181"),
            S(1111, "Assets/HorrorPuzzleItems/Card/Prefabs/Card_GateRed.prefab", "5bbc0ec83dface3418b0ae505a847eb0"),
            S(1112, "Assets/HorrorPuzzleItems/Card/Prefabs/Card_GateBlue.prefab", "9ffd4edfa5582d9498e607317781e880"),
            S(1113, "Assets/HorrorPuzzleItems/Card/Prefabs/Card_GateYellow.prefab", "266b86b5ac92ce34f994acba480f6ed1"),
            S(1121, "Assets/HorrorPuzzleItems/Floppy/Prefabs/Floppy_Red.prefab", "cea4dd268a7f22e4d9cc0b6adc262371"),
            S(1122, "Assets/HorrorPuzzleItems/Floppy/Prefabs/Floppy_Blue.prefab", "e708374af0de9e14da7554eeda144fb0"),
            S(1123, "Assets/HorrorPuzzleItems/Floppy/Prefabs/Floppy_Yellow.prefab", "319dd94a1b94d5d42828fc9a55f6b6fb"),
            S(1131, "Assets/HorrorPuzzleItems/SmallKey/Prefabs/SmallKey_Rusty.prefab", "05e314c9e067138498f7c1e1f6aca83d"),
            S(1132, "Assets/HorrorPuzzleItems/SmallKey/Prefabs/SmallKey_Rusty.prefab", "05e314c9e067138498f7c1e1f6aca83d"),
            S(1133, "Assets/HorrorPuzzleItems/SmallKey/Prefabs/SmallKey_Rusty.prefab", "05e314c9e067138498f7c1e1f6aca83d"),
            S(1141, "Assets/_Game/_DesignSource/stuff/box_A.fbx", "afb4ec52e783544288b8904c43bed1b6"),
            S(1142, "Assets/_Game/_DesignSource/stuff/Pickup_Crate.fbx", "f7ad2e41d0f1b482880fac9450996fc1"),
            S(1151, "Assets/_Game/_DesignSource/stuff/Radio.fbx", "f00eece6f353240fba12e178f83621f9"),
            S(1152, "Assets/_Game/_DesignSource/stuff/Pistol_3.fbx", "5f951bdb1f3de4f70a041d9ee7a1010e"),
            S(1153, "Assets/_Game/_DesignSource/stuff/Robot Kit v.1 by Jarlan Perez - 9L2Lt-sxzdp/model.obj", "4198052992f7949739c0282f55318eac"),
            S(1154, "Assets/_Game/_DesignSource/stuff/Pan.fbx", "7f0f9fcf3ebb046b5872b70cfebf5de1"),
            S(1155, "Assets/_Game/_DesignSource/stuff/Light_Desk.fbx", "8daa728eba5b94754b3e3361265ce7d7"),
            S(1156, "Assets/_Game/_DesignSource/stuff/Roof_Radar.fbx", "1fb3754f2f4554a029a853262d3a3d27"),
            S(1157, GraphicsFbxPath, "7d523cb4030154ad6b4003e2917bb06a"),
            S(1158, "Assets/_Game/_DesignSource/stuff/RAM by iPoly3D - obBMPOGYvy/RAM.fbx", "f3029ca4bcf4549cea2e83cd6bf2f6ab"),
        };

        private static readonly IReadOnlyDictionary<string, string> s_graphicsMaterialTextureGuids =
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["LabGraphicsCard_Material"] = "15fd1e720aa824506a97b0a6794f3380",
                ["LabGraphicsCard_Material.001"] = "15fd1e720aa824506a97b0a6794f3380",
                ["LabGraphicsCard_Material.002"] = "15fd1e720aa824506a97b0a6794f3380",
                ["LabGraphicsCard_Material.003"] = "15fd1e720aa824506a97b0a6794f3380",
                ["LabGraphicsCard_Material.004"] = "15fd1e720aa824506a97b0a6794f3380",
                ["LabGraphicsCard_Material.005"] = "15fd1e720aa824506a97b0a6794f3380",
                ["LabGraphicsCard_Material.006"] = "15fd1e720aa824506a97b0a6794f3380",
                ["LabGraphicsCard_Material.007"] = "e1d3876ea75244760965e02449ffa090",
                ["LabGraphicsCard_Material.008"] = "e1d3876ea75244760965e02449ffa090",
            };

        [Test]
        public void Manifest_FourteenLogicalRowsExpandToTwentyOneEntries()
        {
            IReadOnlyList<LabItemAssetManifest.Entry> entries = LabItemAssetManifest.Entries;

            Assert.That(entries.Count, Is.EqualTo(21));
            CollectionAssert.AllItemsAreUnique(entries.Select(entry => entry.Id).ToArray());

            int[] logicalRowIds = entries.Select(entry => entry.LogicalRowId).Distinct().OrderBy(id => id).ToArray();
            Assert.That(logicalRowIds, Has.Length.EqualTo(14));
            CollectionAssert.AreEqual(Enumerable.Range(1, 14), logicalRowIds);

            Assert.That(entries.Where(e => e.LogicalRowId == 1).Select(e => e.Id), Is.EquivalentTo(new[] { 1101, 1102 }));
            Assert.That(entries.Where(e => e.LogicalRowId == 2).Select(e => e.Id), Is.EquivalentTo(new[] { 1111, 1112, 1113 }));
            Assert.That(entries.Where(e => e.LogicalRowId == 3).Select(e => e.Id), Is.EquivalentTo(new[] { 1121, 1122, 1123 }));
            Assert.That(entries.Where(e => e.LogicalRowId == 4).Select(e => e.Id), Is.EquivalentTo(new[] { 1131, 1132, 1133 }));
            Assert.That(entries.Where(e => e.LogicalRowId == 5).Select(e => e.Id), Is.EquivalentTo(new[] { 1141 }));
            Assert.That(entries.Where(e => e.LogicalRowId == 6).Select(e => e.Id), Is.EquivalentTo(new[] { 1142 }));
            Assert.That(entries.Where(e => e.LogicalRowId == 7).Select(e => e.Id), Is.EquivalentTo(new[] { 1151 }));
            Assert.That(entries.Where(e => e.LogicalRowId == 8).Select(e => e.Id), Is.EquivalentTo(new[] { 1152 }));
            Assert.That(entries.Where(e => e.LogicalRowId == 9).Select(e => e.Id), Is.EquivalentTo(new[] { 1153 }));
            Assert.That(entries.Where(e => e.LogicalRowId == 10).Select(e => e.Id), Is.EquivalentTo(new[] { 1154 }));
            Assert.That(entries.Where(e => e.LogicalRowId == 11).Select(e => e.Id), Is.EquivalentTo(new[] { 1155 }));
            Assert.That(entries.Where(e => e.LogicalRowId == 12).Select(e => e.Id), Is.EquivalentTo(new[] { 1156 }));
            Assert.That(entries.Where(e => e.LogicalRowId == 13).Select(e => e.Id), Is.EquivalentTo(new[] { 1157 }));
            Assert.That(entries.Where(e => e.LogicalRowId == 14).Select(e => e.Id), Is.EquivalentTo(new[] { 1158 }));
        }

        [Test]
        public void Manifest_EntriesHaveExplicitNonEmptyAndUniqueVariantIds()
        {
            IReadOnlyList<LabItemAssetManifest.Entry> entries = LabItemAssetManifest.Entries;

            Assert.That(entries.Count, Is.EqualTo(21));
            Assert.That(entries, Has.All.Matches<LabItemAssetManifest.Entry>(e => !string.IsNullOrWhiteSpace(e.VariantId)));

            List<(int LogicalRowId, string VariantId)> identityPairs = entries
                .Select(e => (e.LogicalRowId, e.VariantId))
                .ToList();
            CollectionAssert.AllItemsAreUnique(identityPairs);
            Assert.That(identityPairs.Count, Is.EqualTo(21));

            Assert.That(entries.Where(e => e.LogicalRowId == 1).Select(e => e.VariantId), Is.EquivalentTo(new[] { "black", "blue" }));
            Assert.That(entries.Where(e => e.LogicalRowId == 2).Select(e => e.VariantId), Is.EquivalentTo(new[] { "red", "blue", "yellow" }));
            Assert.That(entries.Where(e => e.LogicalRowId == 3).Select(e => e.VariantId), Is.EquivalentTo(new[] { "red", "blue", "yellow" }));
            Assert.That(entries.Where(e => e.LogicalRowId == 4).Select(e => e.VariantId), Is.EquivalentTo(new[] { "red", "blue", "yellow" }));

            for (int rowId = 5; rowId <= 14; rowId++)
            {
                int current = rowId;
                Assert.That(
                    entries.Where(e => e.LogicalRowId == current).Select(e => e.VariantId),
                    Is.EquivalentTo(new[] { "default" }),
                    $"Row {current}");
            }
        }

        [Test]
        public void Manifest_KeysHaveUniqueIdentitiesAndAreNonStorable()
        {
            List<LabItemAssetManifest.Entry> keyEntries = LabItemAssetManifest.Entries
                .Where(e => e.LabKeyIdentity != LabKeyIdentity.None)
                .ToList();
            Assert.That(keyEntries.Count, Is.EqualTo(9));
            CollectionAssert.AllItemsAreUnique(keyEntries.Select(e => e.LabKeyIdentity).ToArray());
            Assert.That(keyEntries, Has.All.Matches<LabItemAssetManifest.Entry>(e =>
                !e.CanStoreInBag && !e.IsDestructible && e.SellPrice == 0 && e.DropCount == 0 && !e.UsesCollision));
        }

        [Test]
        public void LabData_HasTwentyOneApprovedUniqueEntries()
        {
            var names = AssetDatabase.LoadAssetAtPath<KoreanItemNameTable>(LabItemAssetBuilder.KoreanNamesPath);
            Assert.That(names, Is.Not.Null);
            var entries = new SerializedObject(names).FindProperty("m_entries");
            Assert.That(entries.arraySize, Is.EqualTo(39));
            var keys = new HashSet<string>();
            for (int index = 0; index < entries.arraySize; index++)
            {
                var entry = entries.GetArrayElementAtIndex(index);
                Assert.That(keys.Add(entry.FindPropertyRelative("m_key").stringValue), Is.True);
                Assert.That(entry.FindPropertyRelative("m_koreanValue").stringValue, Is.Not.Empty);
            }
            string[] paths = AssetDatabase.FindAssets("t:LabItemData", new[] { DataRoot })
                .Select(AssetDatabase.GUIDToAssetPath)
                .ToArray();
            LabItemData[] items = paths.Select(AssetDatabase.LoadAssetAtPath<LabItemData>).ToArray();

            Assert.That(items, Has.Length.EqualTo(21));
            CollectionAssert.AreEquivalent(s_expected.Select(item => item.Id), items.Select(item => item.ID));
            CollectionAssert.AllItemsAreUnique(items.Select(item => item.ID).ToArray());
            CollectionAssert.AreEquivalent(s_expected.Select(item => item.DataPath), paths);
        }

        [Test]
        public void LabData_MatchesEconomyPhysicsDestructionAndAvailability()
        {
            foreach (ExpectedItem expected in s_expected)
            {
                LabItemData data = RequireData(expected);
                {
                    Assert.That(data.ID, Is.EqualTo(expected.Id), expected.Name);
                    Assert.That(data.ItemName, Is.EqualTo(s_displayNames[expected.Id]), expected.Name);
                    Assert.That(data.HitsToDestroy, Is.EqualTo(expected.Id is 1141 or 1142 ? 3 : 0));
                    var nameProperties = new SerializedObject(data);
                    Assert.That(nameProperties.FindProperty("m_itemNameKey").stringValue, Is.EqualTo($"item.{expected.Id}.name"));
                    Assert.That(nameProperties.FindProperty("m_itemNameTable").objectReferenceValue,
                        Is.SameAs(AssetDatabase.LoadAssetAtPath<KoreanItemNameTable>(LabItemAssetBuilder.KoreanNamesPath)));
                    var nameClone = UnityEngine.Object.Instantiate(data);
                    try
                    {
                        var cloneProperties = new SerializedObject(nameClone);
                        cloneProperties.FindProperty("m_itemNameTable").objectReferenceValue = null;
                        cloneProperties.ApplyModifiedPropertiesWithoutUndo();
                        Assert.That(nameClone.ItemName, Is.EqualTo(s_displayNames[expected.Id]));
                    }
                    finally { UnityEngine.Object.DestroyImmediate(nameClone); }
                    Assert.That(data.SellPrice, Is.EqualTo(expected.Price), expected.Name);
                    Assert.That(data.BagCapacityCost, Is.EqualTo(expected.Weight), expected.Name);
                    Assert.That(data.MaxStack, Is.EqualTo(1), expected.Name);
                    Assert.That(data.CanStoreInBag, Is.EqualTo(expected.Storable), expected.Name);
                    Assert.That(data.GravityScale, Is.EqualTo(expected.Gravity).Within(0.0001f), expected.Name);
                    Assert.That(data.UsesCollision, Is.EqualTo(expected.Collision), expected.Name);
                    Assert.That(data.IsPickable, Is.True, expected.Name);
                    Assert.That(data.IsDestructible, Is.EqualTo(expected.Destructible), expected.Name);
                    Assert.That(
                        data.MaxHealth,
                        Is.EqualTo(s_maxHealthOneHundredIds.Contains(expected.Id) ? 100 : 0),
                        expected.Name);
                    Assert.That(data.DropCount, Is.EqualTo(expected.DropCount), expected.Name);
                    Assert.That(data.LabKeyIdentity, Is.EqualTo(expected.Key), expected.Name);
                    Assert.That(data.Availability, Is.EqualTo(expected.Availability), expected.Name);
                    Assert.That(data.IsVaultReward, Is.EqualTo(expected.Availability == LabItemAvailability.AfterVaultOpened), expected.Name);
                    Assert.That(data.ValidateConfiguration(), Is.Empty, expected.Name);
                }
            }
        }

        [Test]
        public void LabDatabase_ContainsEachLabItemExactlyOnce()
        {
            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(
                ItemDatabaseEditorSynchronizer.DatabasePath);
            Assert.That(database, Is.Not.Null);
            IReadOnlyList<ItemData> databaseItems = ItemDatabaseEditorSynchronizer.ReadDatabaseItems(database);

            foreach (ExpectedItem expected in s_expected)
            {
                LabItemData data = RequireData(expected);
                Assert.That(databaseItems.Count(item => item == data), Is.EqualTo(1), expected.Name);
            }
        }

        [Test]
        public void LabPrefabs_HaveNetworkPhysicsPickupColliderAndFusionLabel()
        {
            foreach (ExpectedItem expected in s_expected)
            {
                GameObject prefab = RequirePrefab(expected);
                Bounds bounds = CalculateRendererBounds(prefab);
                float targetDimension = ExpectedDimension(expected.Id);
                float actualDimension = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                float centerTolerance = Mathf.Max(0.01f, targetDimension * 0.05f);
                BoxCollider boxCollider = prefab.GetComponent<BoxCollider>();
                Rigidbody rigidbody = prefab.GetComponent<Rigidbody>();
                Bounds localBounds = CalculateRootLocalRendererBounds(prefab);
                {
                    Assert.That(prefab.activeSelf, Is.True, expected.Name);
                    Assert.That(prefab.transform.localScale, Is.EqualTo(Vector3.one), expected.Name);
                    Assert.That(prefab.GetComponent<NetworkObject>(), Is.Not.Null, expected.Name);
                    Assert.That(prefab.GetComponent<Rigidbody>(), Is.Not.Null, expected.Name);
                    Assert.That(rigidbody.useGravity, Is.False, expected.Name);
                    Assert.That(prefab.GetComponent("NetworkRigidbody3D"), Is.Not.Null, expected.Name);
                    Assert.That(prefab.GetComponent<NetworkObjectGravity>(), Is.Not.Null, expected.Name);
                    Assert.That(prefab.GetComponent<ItemPickup>(), Is.Not.Null, expected.Name);
                    Assert.That(prefab.GetComponentsInChildren<MonoBehaviour>(true).Count(component => component is IDestructible),
                        Is.EqualTo(expected.Destructible ? 1 : 0), expected.Name);
                    Assert.That(prefab.GetComponent<GW_Devpirot.Props.InteractableProp>(), Is.Null, expected.Name);
                    Assert.That(prefab.GetComponent<Collider>(), Is.Not.Null, expected.Name);
                    Assert.That(boxCollider, Is.Not.Null, expected.Name);
                    Assert.That(AssetDatabase.GetLabels(prefab), Does.Contain("FusionPrefab"), expected.Name);
                    Assert.That(actualDimension, Is.EqualTo(targetDimension).Within(0.01f), expected.Name);
                    Assert.That(
                        prefab.transform.InverseTransformPoint(bounds.center).magnitude,
                        Is.LessThanOrEqualTo(centerTolerance),
                        expected.Name);
                    Assert.That(boxCollider.center.magnitude, Is.LessThanOrEqualTo(centerTolerance), expected.Name);
                    Assert.That(boxCollider.size.x, Is.GreaterThan(0f), expected.Name);
                    Assert.That(boxCollider.size.y, Is.GreaterThan(0f), expected.Name);
                    Assert.That(boxCollider.size.z, Is.GreaterThan(0f), expected.Name);
                    AssertColliderContains(boxCollider, localBounds, expected.Name);
                    Assert.That(
                        prefab.GetComponent<LabItemDestructible>() != null,
                        Is.EqualTo(expected.Destructible),
                        expected.Name);
                }
            }
        }

        [Test]
        public void LabPrefabs_ProjectGravityCollisionDataAndReverseReferences()
        {
            foreach (ExpectedItem expected in s_expected)
            {
                LabItemData data = RequireData(expected);
                GameObject prefab = RequirePrefab(expected);
                ItemPickup pickup = prefab.GetComponent<ItemPickup>();
                NetworkObjectGravity gravity = prefab.GetComponent<NetworkObjectGravity>();
                Collider collider = prefab.GetComponent<Collider>();

                SerializedObject pickupObject = new SerializedObject(pickup);
                SerializedObject gravityObject = new SerializedObject(gravity);
                {
                    Assert.That(AssetDatabase.GetAssetPath(data.WorldPrefab), Is.EqualTo(expected.PrefabPath), expected.Name);
                    Assert.That(AssetDatabase.GetAssetPath(data.Icon), Is.EqualTo(expected.IconPath), expected.Name);
                    Assert.That(
                        pickupObject.FindProperty("m_itemData").objectReferenceValue,
                        Is.SameAs(data),
                        expected.Name);
                    Assert.That(
                        gravityObject.FindProperty("m_initialGravityScale").floatValue,
                        Is.EqualTo(expected.Gravity).Within(0.0001f),
                        expected.Name);
                    Assert.That(collider.isTrigger, Is.EqualTo(!expected.Collision), expected.Name);
                }
            }
        }

        [Test]
        public void LabKeys_HaveNineUniqueIdentitiesAndCannotStoreOrBreak()
        {
            LabItemData[] keys = s_expected.Where(item => item.Key != LabKeyIdentity.None)
                .Select(RequireData)
                .ToArray();
            Assert.That(keys, Has.Length.EqualTo(9));
            CollectionAssert.AllItemsAreUnique(keys.Select(item => item.LabKeyIdentity).ToArray());
            Assert.That(keys, Has.All.Matches<LabItemData>(item =>
                !item.CanStoreInBag
                && !item.IsDestructible
                && item.SellPrice == 0
                && item.DropCount == 0));
        }

        [Test]
        public void LabCrates_ShareEighteenCardWeightsWithCountsFourAndTwo()
        {
            LabItemData suspicious = RequireData(s_expected.Single(item => item.Id == 1141));
            LabItemData crate = RequireData(s_expected.Single(item => item.Id == 1142));
            WeightedEmojiDropTable table = AssetDatabase.LoadAssetAtPath<WeightedEmojiDropTable>(DropTablePath);
            Assert.That(table, Is.Not.Null);

            SerializedProperty entries = new SerializedObject(table).FindProperty("m_entries");
            {
                Assert.That(suspicious.DropTable, Is.SameAs(table));
                Assert.That(crate.DropTable, Is.SameAs(table));
                Assert.That(suspicious.DropCount, Is.EqualTo(4));
                Assert.That(crate.DropCount, Is.EqualTo(2));
                Assert.That(entries.arraySize, Is.EqualTo(18));
            }
            for (int index = 0; index < entries.arraySize; index++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(index);
                EmojiCardData card = entry.FindPropertyRelative("m_card").objectReferenceValue as EmojiCardData;
                Assert.That(card, Is.Not.Null, $"drop[{index}]");
                Assert.That(entry.FindPropertyRelative("m_weight").intValue, Is.EqualTo(card.Weight), $"drop[{index}]");
            }
            CollectionAssert.AreEquivalent(
                new[] { 200, 201, 202, 203, 204, 205, 206, 207, 208, 209, 210, 211, 212, 213, 214, 215, 216, 217 },
                Enumerable.Range(0, entries.arraySize)
                    .Select(index => (entries.GetArrayElementAtIndex(index)
                        .FindPropertyRelative("m_card").objectReferenceValue as EmojiCardData).ID)
                    .ToArray());
        }

        [Test]
        public void GraphicsCard_UsesNormalizedFbxTwoTexturesAndUrpMaterial()
        {
            string fbxPath = GraphicsFbxPath;
            string basePath = GraphicsRoot + "/LabGraphicsCard_BaseColor.png";
            string detailPath = GraphicsRoot + "/LabGraphicsCard_Detail.png";
            string materialPath = GraphicsRoot + "/LabGraphicsCard.mat";
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            Texture2D baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath);
            Texture2D detailMap = AssetDatabase.LoadAssetAtPath<Texture2D>(detailPath);
            Material[] materials = AssetDatabase.LoadAllAssetsAtPath(materialPath).OfType<Material>().ToArray();
            GameObject graphicsPrefab = RequirePrefab(s_expected.Single(item => item.Id == 1157));
            Renderer[] graphicsRenderers = graphicsPrefab.GetComponentsInChildren<Renderer>(true);
            Material[] usedMaterials = graphicsRenderers.SelectMany(renderer => renderer.sharedMaterials)
                .Where(material => material != null)
                .Distinct()
                .ToArray();
            Mesh[] usedMeshes = graphicsPrefab.GetComponentsInChildren<MeshFilter>(true)
                .Select(filter => filter.sharedMesh)
                .Where(mesh => mesh != null)
                .Concat(graphicsPrefab.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .Select(renderer => renderer.sharedMesh)
                    .Where(mesh => mesh != null))
                .Distinct()
                .ToArray();

            {
                Assert.That(fbx, Is.Not.Null);
                Assert.That(baseMap, Is.Not.Null);
                Assert.That(detailMap, Is.Not.Null);
                Assert.That(materials, Has.Length.EqualTo(9));
                CollectionAssert.AreEquivalent(s_graphicsMaterialTextureGuids.Keys, materials.Select(material => material.name));
                foreach (Material material in materials)
                {
                    string expectedTextureGuid = s_graphicsMaterialTextureGuids[material.name];
                    Texture expectedTexture = AssetDatabase.LoadAssetAtPath<Texture>(
                        AssetDatabase.GUIDToAssetPath(expectedTextureGuid));
                    Assert.That(material.shader, Is.Not.Null, material.name);
                    Assert.That(material.shader.name, Is.EqualTo("Universal Render Pipeline/Lit"), material.name);
                    Assert.That(material.GetTexture("_BaseMap"), Is.SameAs(expectedTexture), material.name);
                    Assert.That(material.GetTexture("_DetailAlbedoMap"), Is.Null, material.name);
                    Assert.That(
                        AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(material.GetTexture("_BaseMap"))),
                        Is.EqualTo(expectedTextureGuid),
                        material.name);
                }
                CollectionAssert.AreEquivalent(materials, usedMaterials);
                Assert.That(usedMaterials, Has.All.Matches<Material>(
                    material => AssetDatabase.GetAssetPath(material) == materialPath));
                Assert.That(usedMeshes, Is.Not.Empty);
                Assert.That(usedMeshes, Has.All.Matches<Mesh>(
                    mesh => AssetDatabase.GetAssetPath(mesh) == GraphicsFbxPath));
            }
        }

        [Test]
        public void LabIcons_AreTwentyOneSpritesWithTransparentPaddedPixels()
        {
            List<float> longAxisFills = new List<float>(s_expected.Length);
            foreach (ExpectedItem expected in s_expected)
            {
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(expected.IconPath);
                Assert.That(sprite, Is.Not.Null, expected.Name);
                Assert.That(sprite.texture.width, Is.EqualTo(sprite.texture.height), expected.Name);

                Texture2D decoded = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    Assert.That(decoded.LoadImage(File.ReadAllBytes(expected.IconPath)), Is.True, expected.Name);
                    Color32[] pixels = decoded.GetPixels32();
                    longAxisFills.Add(
                        ValidateIconContentBounds(pixels, decoded.width, decoded.height, expected.Name));
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(decoded);
                }
            }

            float[] sortedFills = longAxisFills.OrderBy(fill => fill).ToArray();
            float medianFill = sortedFills[sortedFills.Length / 2];
            // 승인 아이콘 실측은 min=0.434, max=0.664, median=0.535입니다.
            // ±0.15와 spread 0.25는 현재 외형 차이는 허용하되 20%/88% 혼재는 거부합니다.
            Assert.That(medianFill, Is.EqualTo(ApprovedMedianLongAxisFill).Within(0.05f));
            Assert.That(sortedFills[^1] - sortedFills[0], Is.LessThanOrEqualTo(0.25f));
            Assert.That(sortedFills, Has.All.InRange(medianFill - 0.15f, medianFill + 0.15f));
        }

        [Test]
        public void SourceAssets_RetainRecordedGuidsAndHaveNoProjectOwnedOverrides()
        {
            Assert.That(s_sources, Has.Length.EqualTo(21));
            CollectionAssert.AreEquivalent(s_expected.Select(item => item.Id), s_sources.Select(source => source.Id));
            foreach (ExpectedSource source in s_sources)
            {
                ExpectedItem expected = s_expected.Single(item => item.Id == source.Id);
                Assert.That(AssetDatabase.AssetPathToGUID(source.Path), Is.EqualTo(source.Guid), source.Path);
                string[] dependencies = AssetDatabase.GetDependencies(expected.PrefabPath, true);
                Assert.That(dependencies, Does.Contain(source.Path), expected.Name);
                AssertApprovedVisualSource(expected, source);
            }
        }

        private static LabItemData RequireData(ExpectedItem expected)
        {
            LabItemData data = AssetDatabase.LoadAssetAtPath<LabItemData>(expected.DataPath);
            Assert.That(data, Is.Not.Null, expected.DataPath);
            return data;
        }

        private static GameObject RequirePrefab(ExpectedItem expected)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(expected.PrefabPath);
            Assert.That(prefab, Is.Not.Null, expected.PrefabPath);
            return prefab;
        }

        private static ExpectedItem E(
            int id,
            string name,
            int price,
            int weight,
            float gravity,
            bool collision,
            bool destructible,
            int dropCount = 0,
            LabItemAvailability availability = LabItemAvailability.Default)
            => new ExpectedItem(
                id,
                name,
                price,
                weight,
                gravity,
                collision,
                destructible,
                dropCount,
                availability: availability);

        private static ExpectedItem K(int id, string name, LabKeyIdentity key)
            => new ExpectedItem(id, name, 0, 1, 1f, false, false, key: key);

        private static ExpectedSource S(int id, string path, string guid)
            => new ExpectedSource(id, path, guid);

        private static float ValidateIconContentBounds(Color32[] pixels, int width, int height, string name)
        {
            int minX = width;
            int minY = height;
            int maxX = -1;
            int maxY = -1;
            int opaqueCount = 0;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (pixels[y * width + x].a <= 16)
                    {
                        continue;
                    }
                    opaqueCount++;
                    minX = Math.Min(minX, x);
                    minY = Math.Min(minY, y);
                    maxX = Math.Max(maxX, x);
                    maxY = Math.Max(maxY, y);
                }
            }

            Assert.That(opaqueCount, Is.GreaterThanOrEqualTo(width * height * 0.02f), name);
            Assert.That(maxX, Is.GreaterThanOrEqualTo(minX), name);
            Assert.That(maxY, Is.GreaterThanOrEqualTo(minY), name);
            int contentWidth = maxX - minX + 1;
            int contentHeight = maxY - minY + 1;
            int minimumMargin = Mathf.CeilToInt(Mathf.Min(width, height) * 0.06f);
            Assert.That(minX, Is.GreaterThanOrEqualTo(minimumMargin), name);
            Assert.That(minY, Is.GreaterThanOrEqualTo(minimumMargin), name);
            Assert.That(width - 1 - maxX, Is.GreaterThanOrEqualTo(minimumMargin), name);
            Assert.That(height - 1 - maxY, Is.GreaterThanOrEqualTo(minimumMargin), name);
            Assert.That(contentWidth, Is.GreaterThanOrEqualTo(width * 0.20f), name);
            Assert.That(contentHeight, Is.GreaterThanOrEqualTo(height * 0.20f), name);
            Assert.That(contentWidth, Is.LessThanOrEqualTo(width * 0.88f), name);
            Assert.That(contentHeight, Is.LessThanOrEqualTo(height * 0.88f), name);
            return Mathf.Max((float)contentWidth / width, (float)contentHeight / height);
        }

        private static void AssertApprovedVisualSource(ExpectedItem expected, ExpectedSource source)
        {
            GameObject prefab = RequirePrefab(expected);
            Transform visual = prefab.transform.Find("Visual");
            Assert.That(visual, Is.Not.Null, expected.Name);
            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
            Assert.That(renderers, Is.Not.Empty, expected.Name);

            HashSet<string> allowedMeshPaths = new HashSet<string>(
                AssetDatabase.GetDependencies(source.Path, true),
                StringComparer.Ordinal)
            {
                source.Path,
            };
            Mesh[] meshes = renderers.Select(GetRendererMesh).Where(mesh => mesh != null).ToArray();
            Assert.That(meshes, Has.Length.EqualTo(renderers.Length), expected.Name);
            Assert.That(
                meshes,
                Has.All.Matches<Mesh>(mesh =>
                    allowedMeshPaths.Contains(AssetDatabase.GetAssetPath(mesh))),
                expected.Name);

            if (source.Path.EndsWith(".prefab", StringComparison.Ordinal))
            {
                GameObject nearestRoot = PrefabUtility.GetNearestPrefabInstanceRoot(visual.gameObject);
                GameObject corresponding = nearestRoot == null
                    ? null
                    : PrefabUtility.GetCorrespondingObjectFromSource(nearestRoot);
                Assert.That(corresponding, Is.Not.Null, expected.Name);
                Assert.That(AssetDatabase.GetAssetPath(corresponding), Is.EqualTo(source.Path), expected.Name);
            }

            if (expected.Id == 1153)
            {
                Assert.That(renderers, Has.Length.EqualTo(1), expected.Name);
                Assert.That(meshes[0].name, Is.EqualTo("mesh1357075594"), expected.Name);
                Assert.That(AssetDatabase.GetAssetPath(meshes[0]), Is.EqualTo(source.Path), expected.Name);
            }
            else if (expected.Id == 1157)
            {
                Assert.That(meshes, Has.All.Matches<Mesh>(
                    mesh => AssetDatabase.GetAssetPath(mesh) == GraphicsFbxPath), expected.Name);
            }
        }

        private static Mesh GetRendererMesh(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skinned)
            {
                return skinned.sharedMesh;
            }
            return renderer.GetComponent<MeshFilter>()?.sharedMesh;
        }

        private static Bounds CalculateRendererBounds(GameObject prefab)
        {
            Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
            Assert.That(renderers, Is.Not.Empty, prefab.name);
            Bounds bounds = renderers[0].bounds;
            for (int index = 1; index < renderers.Length; index++)
            {
                bounds.Encapsulate(renderers[index].bounds);
            }
            return bounds;
        }

        private static Bounds CalculateRootLocalRendererBounds(GameObject prefab)
        {
            Renderer[] renderers = prefab.GetComponentsInChildren<Renderer>(true);
            Vector3 first = prefab.transform.InverseTransformPoint(renderers[0].bounds.min);
            Bounds bounds = new Bounds(first, Vector3.zero);
            foreach (Renderer renderer in renderers)
            {
                Bounds rendererBounds = renderer.bounds;
                for (int x = 0; x <= 1; x++)
                for (int y = 0; y <= 1; y++)
                for (int z = 0; z <= 1; z++)
                {
                    Vector3 corner = new Vector3(
                        x == 0 ? rendererBounds.min.x : rendererBounds.max.x,
                        y == 0 ? rendererBounds.min.y : rendererBounds.max.y,
                        z == 0 ? rendererBounds.min.z : rendererBounds.max.z);
                    bounds.Encapsulate(prefab.transform.InverseTransformPoint(corner));
                }
            }
            return bounds;
        }

        private static void AssertColliderContains(BoxCollider collider, Bounds renderedBounds, string name)
        {
            const float tolerance = 0.001f;
            Vector3 colliderMin = collider.center - collider.size * 0.5f;
            Vector3 colliderMax = collider.center + collider.size * 0.5f;
            Assert.That(colliderMin.x, Is.LessThanOrEqualTo(renderedBounds.min.x + tolerance), name);
            Assert.That(colliderMin.y, Is.LessThanOrEqualTo(renderedBounds.min.y + tolerance), name);
            Assert.That(colliderMin.z, Is.LessThanOrEqualTo(renderedBounds.min.z + tolerance), name);
            Assert.That(colliderMax.x, Is.GreaterThanOrEqualTo(renderedBounds.max.x - tolerance), name);
            Assert.That(colliderMax.y, Is.GreaterThanOrEqualTo(renderedBounds.max.y - tolerance), name);
            Assert.That(colliderMax.z, Is.GreaterThanOrEqualTo(renderedBounds.max.z - tolerance), name);
        }

        private static float ExpectedDimension(int id)
        {
            if (id is 1101 or 1102) return 0.45f;
            if (id is >= 1111 and <= 1133) return 0.12f;
            if (id is 1141 or 1142) return 0.65f;
            return id switch
            {
                1151 => 0.35f,
                1152 => 0.30f,
                1153 => 0.45f,
                1154 => 0.40f,
                1155 => 0.40f,
                1156 => 0.55f,
                1157 => 0.35f,
                1158 => 0.18f,
                _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
            };
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fusion;
using GW_Devpirot.Editor.Items;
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
            E(1142, "LabCrate", 0, 1, 0.7f, true, true, 2),
            E(1151, "LabRadio", 40, 40, 1f, true, true),
            E(1152, "LabPistol", 500, 10, 1f, false, false),
            E(1153, "LabRobotHead", 3000, 200, 1.3f, true, true),
            E(1154, "LabFryingPan", 10, 20, 1f, true, false),
            E(1155, "LabDeskLight", 20, 10, 1f, true, true),
            E(1156, "LabRadar", 3000, 600, 1f, true, false),
            E(1157, "LabGraphicsCard", 3000, 100, 1f, true, true, availability: LabItemAvailability.AfterVaultOpened),
            E(1158, "LabDDR5Ram", 2000, 20, 1f, true, true, availability: LabItemAvailability.AfterVaultOpened),
        };

        [Test]
        public void LabData_HasTwentyOneApprovedUniqueEntries()
        {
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
                    Assert.That(data.SellPrice, Is.EqualTo(expected.Price), expected.Name);
                    Assert.That(data.BagCapacityCost, Is.EqualTo(expected.Weight), expected.Name);
                    Assert.That(data.MaxStack, Is.EqualTo(1), expected.Name);
                    Assert.That(data.CanStoreInBag, Is.EqualTo(expected.Storable), expected.Name);
                    Assert.That(data.GravityScale, Is.EqualTo(expected.Gravity).Within(0.0001f), expected.Name);
                    Assert.That(data.UsesCollision, Is.EqualTo(expected.Collision), expected.Name);
                    Assert.That(data.IsPickable, Is.True, expected.Name);
                    Assert.That(data.IsDestructible, Is.EqualTo(expected.Destructible), expected.Name);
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
                {
                    Assert.That(prefab.activeSelf, Is.True, expected.Name);
                    Assert.That(prefab.transform.localScale, Is.EqualTo(Vector3.one), expected.Name);
                    Assert.That(prefab.GetComponent<NetworkObject>(), Is.Not.Null, expected.Name);
                    Assert.That(prefab.GetComponent<Rigidbody>(), Is.Not.Null, expected.Name);
                    Assert.That(prefab.GetComponent("NetworkRigidbody3D"), Is.Not.Null, expected.Name);
                    Assert.That(prefab.GetComponent<NetworkObjectGravity>(), Is.Not.Null, expected.Name);
                    Assert.That(prefab.GetComponent<ItemPickup>(), Is.Not.Null, expected.Name);
                    Assert.That(prefab.GetComponent<Collider>(), Is.Not.Null, expected.Name);
                    Assert.That(boxCollider, Is.Not.Null, expected.Name);
                    Assert.That(AssetDatabase.GetLabels(prefab), Does.Contain("FusionPrefab"), expected.Name);
                    Assert.That(actualDimension, Is.EqualTo(targetDimension).Within(0.01f), expected.Name);
                    Assert.That(
                        prefab.transform.InverseTransformPoint(bounds.center).magnitude,
                        Is.LessThanOrEqualTo(centerTolerance),
                        expected.Name);
                    Assert.That(boxCollider.center.magnitude, Is.LessThanOrEqualTo(centerTolerance), expected.Name);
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
                    Assert.That(data.WorldPrefab, Is.SameAs(prefab), expected.Name);
                    Assert.That(data.Icon, Is.SameAs(AssetDatabase.LoadAssetAtPath<Sprite>(expected.IconPath)), expected.Name);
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
        public void LabCrates_ShareFourteenEqualWeightEmojiTableWithCountsFourAndTwo()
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
                Assert.That(entries.arraySize, Is.EqualTo(14));
            }
            for (int index = 0; index < entries.arraySize; index++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(index);
                Assert.That(entry.FindPropertyRelative("m_card").objectReferenceValue, Is.Not.Null, $"drop[{index}]");
                Assert.That(entry.FindPropertyRelative("m_weight").intValue, Is.EqualTo(1), $"drop[{index}]");
            }
        }

        [Test]
        public void GraphicsCard_UsesNormalizedFbxTwoTexturesAndUrpMaterial()
        {
            string fbxPath = GraphicsRoot + "/LabGraphicsCard.fbx";
            string basePath = GraphicsRoot + "/LabGraphicsCard_BaseColor.png";
            string detailPath = GraphicsRoot + "/LabGraphicsCard_Detail.png";
            string materialPath = GraphicsRoot + "/LabGraphicsCard.mat";
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            Texture2D baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath);
            Texture2D detailMap = AssetDatabase.LoadAssetAtPath<Texture2D>(detailPath);
            Material[] materials = AssetDatabase.LoadAllAssetsAtPath(materialPath).OfType<Material>().ToArray();

            {
                Assert.That(fbx, Is.Not.Null);
                Assert.That(baseMap, Is.Not.Null);
                Assert.That(detailMap, Is.Not.Null);
                Assert.That(materials, Has.Length.EqualTo(9));
                Assert.That(materials, Has.All.Matches<Material>(material =>
                    material.shader != null
                    && material.shader.name == "Universal Render Pipeline/Lit"
                    && (material.GetTexture("_BaseMap") == baseMap
                        || material.GetTexture("_BaseMap") == detailMap)));
            }
        }

        [Test]
        public void LabIcons_AreTwentyOneSpritesWithTransparentPaddedPixels()
        {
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
                    Assert.That(pixels.Any(pixel => pixel.a > 16), Is.True, expected.Name);
                    Assert.That(pixels.Any(pixel => pixel.a <= 16), Is.True, expected.Name);
                    Assert.That(HasOpaqueBorder(pixels, decoded.width, decoded.height), Is.False, expected.Name);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(decoded);
                }
            }
        }

        [Test]
        public void SourceAssets_RetainRecordedGuidsAndHaveNoProjectOwnedOverrides()
        {
            IReadOnlyDictionary<string, string> recorded = new Dictionary<string, string>
            {
                ["Assets/Akduman/ToonTastic - Electronic Devices/Prefabs/Prop_Notebook_00.prefab"] =
                    "15bec516aabad7c4c847a9331244343b",
                ["Assets/HorrorPuzzleItems/Card/Prefabs/Card_GateRed.prefab"] =
                    "5bbc0ec83dface3418b0ae505a847eb0",
                ["Assets/HorrorPuzzleItems/Floppy/Prefabs/Floppy_Blue.prefab"] =
                    "e708374af0de9e14da7554eeda144fb0",
                ["Assets/HorrorPuzzleItems/SmallKey/Prefabs/SmallKey_Rusty.prefab"] =
                    "05e314c9e067138498f7c1e1f6aca83d",
                ["Assets/_Game/_DesignSource/stuff/box_A.fbx"] =
                    "afb4ec52e783544288b8904c43bed1b6",
                ["Assets/_Game/_DesignSource/stuff/43--winrar-3.rar"] =
                    "105abe106f18f4a21ac20514e7c2e726",
                ["Assets/_Game/_DesignSource/stuff/RAM by iPoly3D - obBMPOGYvy/RAM.fbx"] =
                    "f3029ca4bcf4549cea2e83cd6bf2f6ab",
            };

            foreach (KeyValuePair<string, string> pair in recorded)
            {
                Assert.That(AssetDatabase.AssetPathToGUID(pair.Key), Is.EqualTo(pair.Value), pair.Key);
            }

            string[] ownedRoots = { DataRoot, PrefabRoot, IconRoot, "Assets/_Game/Art_3D/Items/Lab" };
            Assert.That(ownedRoots, Has.All.StartsWith("Assets/_Game/"));
            Assert.That(ownedRoots, Has.None.StartsWith("Assets/_Game/_DesignSource"));
            Assert.That(ownedRoots, Has.None.StartsWith("Assets/Akduman"));
            Assert.That(ownedRoots, Has.None.StartsWith("Assets/HorrorPuzzleItems"));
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

        private static bool HasOpaqueBorder(Color32[] pixels, int width, int height)
        {
            for (int x = 0; x < width; x++)
            {
                if (pixels[x].a > 16 || pixels[(height - 1) * width + x].a > 16)
                {
                    return true;
                }
            }
            for (int y = 0; y < height; y++)
            {
                if (pixels[y * width].a > 16 || pixels[y * width + width - 1].a > 16)
                {
                    return true;
                }
            }
            return false;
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

using GW_Devpirot.Editor.Items;
using GW_Devpirot.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    public class TemporaryHighValueLootContractTests
    {
        private const string ItemPath = "Assets/_Game/Data/Items/Temporary/TemporaryHighValueLoot.asset";
        private const string IconPath = "Assets/_Game/Art_2D/ItemIcons/wooden-crate-temp.png";
        private const string SourcePrefabPath = "Assets/_Game/Prefabs/world_card.prefab";
        private const string WorldPrefabPath = "Assets/_Game/Prefabs/Items/TemporaryHighValueLoot.prefab";

        [Test]
        public void TemporaryHighValueLoot_HasExpectedEconomyAndAssetReferences()
        {
            ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(ItemPath);
            Assert.That(item, Is.Not.Null);
            Assert.That(item.GetType(), Is.EqualTo(typeof(ItemData)));
            Assert.That(item.ID, Is.EqualTo(1001));
            Assert.That(item.MaxStack, Is.EqualTo(1));
            Assert.That(item.CanStoreInBag, Is.True);
            Assert.That(item.BagCapacityCost, Is.EqualTo(100));
            Assert.That(item.SellPrice, Is.EqualTo(1000));
            Assert.That(item.Icon, Is.SameAs(AssetDatabase.LoadAssetAtPath<Sprite>(IconPath)));
            Assert.That(item.WorldPrefab, Is.SameAs(AssetDatabase.LoadAssetAtPath<GameObject>(WorldPrefabPath)));
            Assert.That(item.EquipPrefab, Is.Null);
        }

        [Test]
        public void TemporaryHighValueLootPrefab_HasDedicatedNetworkPickupContract()
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePrefabPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WorldPrefabPath);

            Assert.That(source, Is.Not.Null);
            Assert.That(prefab, Is.Not.Null);
            Assert.That(AssetDatabase.AssetPathToGUID(SourcePrefabPath), Is.Not.EqualTo(AssetDatabase.AssetPathToGUID(WorldPrefabPath)));
            Assert.That(prefab.GetComponent("NetworkObject"), Is.Not.Null);
            Assert.That(prefab.GetComponent("NetworkRigidbody3D"), Is.Not.Null);
            Assert.That(prefab.GetComponent<Rigidbody>(), Is.Not.Null);
            Assert.That(prefab.GetComponent<Collider>(), Is.Not.Null);
            Assert.That(prefab.transform.localScale, Is.EqualTo(Vector3.one));
            Assert.That(prefab.activeSelf, Is.True);

            ItemPickup pickup = prefab.GetComponent<ItemPickup>();
            Assert.That(pickup, Is.Not.Null);
            var serializedPickup = new SerializedObject(pickup);
            Assert.That(
                serializedPickup.FindProperty("m_itemData").objectReferenceValue,
                Is.SameAs(AssetDatabase.LoadAssetAtPath<ItemData>(ItemPath)));
            CollectionAssert.Contains(AssetDatabase.GetLabels(prefab), "FusionPrefab");
        }

        [Test]
        public void TemporaryHighValueLoot_IsRegisteredForFutureStageUse()
        {
            ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(ItemPath);
            Assert.That(item, Is.Not.Null);

            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(ItemDatabaseEditorSynchronizer.DatabasePath);
            CollectionAssert.Contains(ItemDatabaseEditorSynchronizer.ReadDatabaseItems(database), item);
        }
    }
}

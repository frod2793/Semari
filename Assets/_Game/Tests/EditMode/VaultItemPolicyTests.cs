using System.Collections.Generic;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 금고 열쇠와 기존 아이템의 가방 저장 정책을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class VaultItemPolicyTests
    {
        [Test]
        public void ItemData_DefaultsToStorable()
        {
            ItemData item = ScriptableObject.CreateInstance<ItemData>();

            try
            {
                Assert.That(item.CanStoreInBag, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(item);
            }
        }

        [Test]
        public void VaultKeyData_ExposesSerializedColorAndNonStorablePolicy()
        {
            VaultKeyData key = ScriptableObject.CreateInstance<VaultKeyData>();
            SerializedObject serializedKey = new SerializedObject(key);
            serializedKey.FindProperty("m_color").enumValueIndex = (int)VaultKeyColor.Green - 1;
            serializedKey.FindProperty("m_canStoreInBag").boolValue = false;
            serializedKey.ApplyModifiedPropertiesWithoutUndo();

            try
            {
                Assert.That(key.Color, Is.EqualTo(VaultKeyColor.Green));
                Assert.That(key.CanStoreInBag, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(key);
            }
        }

        [Test]
        public void ExistingNonKeyItemAssets_RemainStorable()
        {
            string[] itemGuids = AssetDatabase.FindAssets("t:ItemData", new[] { "Assets/_Game" });
            List<string> nonStorablePaths = new List<string>();

            for (int index = 0; index < itemGuids.Length; index++)
            {
                string path = AssetDatabase.GUIDToAssetPath(itemGuids[index]);
                ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(path);
                SerializedObject serializedItem = item != null ? new SerializedObject(item) : null;
                SerializedProperty canStoreInBag = serializedItem?.FindProperty("m_canStoreInBag");
                if (item != null && item.GetType() == typeof(ItemData)
                    && (canStoreInBag == null || !canStoreInBag.boolValue))
                {
                    nonStorablePaths.Add(path);
                }
            }

            Assert.That(nonStorablePaths, Is.Empty,
                $"기존 비열쇠 ItemData 에셋은 저장 가능해야 합니다: {string.Join(", ", nonStorablePaths)}");
        }
    }
}

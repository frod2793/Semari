using System.Collections.Generic;
using System.Reflection;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Items.Lab;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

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
        public void VaultKeyData_OnValidate_LogsErrorWithoutChangingStorablePolicy()
        {
            VaultKeyData key = ScriptableObject.CreateInstance<VaultKeyData>();
            MethodInfo onValidate = typeof(VaultKeyData).GetMethod(
                "OnValidate",
                BindingFlags.Instance | BindingFlags.NonPublic);

            try
            {
                Assert.That(onValidate, Is.Not.Null);
                Assert.That(key.CanStoreInBag, Is.True);
                LogAssert.Expect(LogType.Error, "[VaultKeyData] 금고 열쇠는 가방 저장 불가로 설정해야 합니다.");

                onValidate.Invoke(key, null);

                Assert.That(key.CanStoreInBag, Is.True,
                    "OnValidate는 잘못된 설정을 알리기만 하고 직렬화 필드를 강제로 변경하지 않아야 합니다.");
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
                if (item != null
                    && !(item is VaultKeyData)
                    && !(item is EmojiCardData)
                    && !IsExplicitlyNonStorableLabItem(item)
                    && !item.CanStoreInBag)
                {
                    nonStorablePaths.Add(path);
                }
            }

            Assert.That(nonStorablePaths, Is.Empty,
                $"금고 열쇠와 이모지 카드를 제외한 ItemData 에셋은 저장 가능해야 합니다: {string.Join(", ", nonStorablePaths)}");
        }

        private static bool IsExplicitlyNonStorableLabItem(ItemData item)
            => item is LabItemData labItem
               && (labItem.LabKeyIdentity != LabKeyIdentity.None || labItem.DropCount > 0);
    }
}

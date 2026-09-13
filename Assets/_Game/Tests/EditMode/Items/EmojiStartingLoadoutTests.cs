using GW_Devpirot.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: EmojiStartingLoadoutData 및 에셋 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class EmojiStartingLoadoutTests
    {
        private const string AssetPath = "Assets/_Game/Data/Items/EmojiStartingLoadout.asset";

        /// <summary>
        /// [기능]: 프로젝트에 생성된 EmojiStartingLoadout.asset이 존재하며 유효성 검증을 통과하는지 확인합니다.
        /// </summary>
        [Test]
        public void EmojiStartingLoadoutAsset_ExistsAndIsValid()
        {
            var loadout = AssetDatabase.LoadAssetAtPath<EmojiStartingLoadoutData>(AssetPath);
            Assert.IsNotNull(loadout, $"[EmojiStartingLoadoutTests] {AssetPath} 에셋을 로드할 수 없습니다.");

            bool isValid = loadout.ValidateLoadout(out string errorMessage);
            Assert.IsTrue(isValid, $"[EmojiStartingLoadoutTests] 시작 로드아웃 에셋 유효성 검증 실패: {errorMessage}");

            Assert.IsNotNull(loadout.Card1);
            Assert.IsNotNull(loadout.Card2);
            Assert.IsNotNull(loadout.Card3);

            Assert.AreEqual(217, loadout.Card1.ID);
            Assert.AreEqual("느낌표", loadout.Card1.ItemName);
            Assert.AreEqual(214, loadout.Card2.ID);
            Assert.AreEqual("오른쪽", loadout.Card2.ItemName);
            Assert.AreEqual(202, loadout.Card3.ID);
            Assert.AreEqual("확인", loadout.Card3.ItemName);

            Assert.AreEqual(5, loadout.Card1Count);
            Assert.AreEqual(5, loadout.Card2Count);
            Assert.AreEqual(5, loadout.Card3Count);
        }

        /// <summary>
        /// [기능]: 카드 누락 시 ValidateLoadout이 false를 반환하는지 검증합니다.
        /// </summary>
        [Test]
        public void ValidateLoadout_WithNullCard_ReturnsFalse()
        {
            var loadout = ScriptableObject.CreateInstance<EmojiStartingLoadoutData>();
            bool isValid = loadout.ValidateLoadout(out string errorMessage);

            Assert.IsFalse(isValid);
            Assert.IsTrue(errorMessage.Contains("누락"));
            Object.DestroyImmediate(loadout);
        }

        /// <summary>
        /// [기능]: 중복 카드 ID가 포함된 경우 ValidateLoadout이 false를 반환하는지 검증합니다.
        /// </summary>
        [Test]
        public void ValidateLoadout_WithDuplicateCards_ReturnsFalse()
        {
            var loadout = AssetDatabase.LoadAssetAtPath<EmojiStartingLoadoutData>(AssetPath);
            Assert.IsNotNull(loadout);

            var duplicateInstance = ScriptableObject.CreateInstance<EmojiStartingLoadoutData>();
            // Use SerializedObject to assign fields for runtime instance testing
            var serializedObject = new SerializedObject(duplicateInstance);
            serializedObject.FindProperty("m_card1").objectReferenceValue = loadout.Card1;
            serializedObject.FindProperty("m_card2").objectReferenceValue = loadout.Card1; // duplicate
            serializedObject.FindProperty("m_card3").objectReferenceValue = loadout.Card3;
            serializedObject.ApplyModifiedProperties();

            bool isValid = duplicateInstance.ValidateLoadout(out string errorMessage);
            Assert.IsFalse(isValid);
            Assert.IsTrue(errorMessage.Contains("중복"));
            Object.DestroyImmediate(duplicateInstance);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(4)]
        [TestCase(6)]
        public void ValidateLoadout_CountOtherThanFive_ReturnsFalse(int count)
        {
            var source = AssetDatabase.LoadAssetAtPath<EmojiStartingLoadoutData>(AssetPath);
            Assert.IsNotNull(source);
            var loadout = Object.Instantiate(source);
            try
            {
                var serialized = new SerializedObject(loadout);
                serialized.FindProperty("m_card3Count").intValue = count;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Assert.IsFalse(loadout.ValidateLoadout(out string error));
                Assert.That(error, Does.Contain("5개"));
            }
            finally
            {
                Object.DestroyImmediate(loadout);
            }
        }

        [Test]
        public void EmojiStartingLoadoutAsset_ConfiguresThreeCardTypesWithFiveCardsEach()
        {
            var loadout = AssetDatabase.LoadAssetAtPath<EmojiStartingLoadoutData>(AssetPath);
            Assert.IsNotNull(loadout);

            Assert.That(loadout.Card1Count, Is.EqualTo(5));
            Assert.That(loadout.Card2Count, Is.EqualTo(5));
            Assert.That(loadout.Card3Count, Is.EqualTo(5));

            var cardIds = new System.Collections.Generic.HashSet<int> { loadout.Card1.ID, loadout.Card2.ID, loadout.Card3.ID };
            Assert.That(cardIds.Count, Is.EqualTo(3));
        }
    }
}

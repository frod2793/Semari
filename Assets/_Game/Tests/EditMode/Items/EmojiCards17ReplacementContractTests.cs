using System.Collections.Generic;
using System.IO;
using System.Linq;
using GW_Devpirot.Editor.Items;
using GW_Devpirot.Items;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 현행 17종과 복원된 !217의 18종 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class EmojiCards17ReplacementContractTests
    {
        private const string PngRoot = "Assets/_Game/Art_2D/emoji_cards_17_assets";
        private const string DatabasePath = "Assets/_Game/Data/Items/ItemDatabase.asset";
        private const string CardRoot = "Assets/_Game/Data/Items/EmojiCards";
        private const string WorldCardPath = "Assets/_Game/Prefabs/world_card.prefab";
        private const string GameScenePath = "Assets/_Game/Scenes/GameScene.unity";

        private static readonly CardContract[] Contracts =
        {
            new(200, "Bad", "bad.png", 3, 45, 225),
            new(201, "Bell", "bell.png", 1, 60, 300),
            new(202, "Check", "check.png", 3, 85, 425),
            new(203, "ColorBlue", "color-blue.png", 1, 1, 10),
            new(204, "ColorRed", "color-red.png", 1, 1, 10),
            new(205, "ColorYellow", "color-yellow.png", 1, 1, 10),
            new(206, "Downward", "downward.png", 7, 70, 350),
            new(207, "Good", "good.png", 3, 40, 200),
            new(208, "Hmm", "hmm.png", 3, 50, 250),
            new(209, "Num1", "num_1.png", 1, 1, 10),
            new(210, "Num2", "num_2.png", 1, 1, 10),
            new(211, "Num3", "num_3.png", 1, 1, 10),
            new(212, "Num4", "num_4.png", 1, 1, 10),
            new(213, "Police", "police.png", 2, 1, 10),
            new(214, "Right", "right.png", 7, 80, 400),
            new(215, "Upward", "upward.png", 7, 65, 325),
            new(216, "Watch", "watch.png", 2, 55, 275),
            new(217, "Exclamation", null, 3, 20, 100),
        };

        private static readonly ScenePickupContract[] SceneContracts =
        {
            new("EmojiCard_Bell_01", 201),
            new("EmojiCard_Bell_02", 201),
            new("EmojiCard_Bell_03", 201),
            new("EmojiCard_Num1_01", 209),
            new("EmojiCard_Num2_01", 210),
            new("EmojiCard_Num3_01", 211),
            new("EmojiCard_Right_01", 214),
            new("EmojiCard_Right_02", 214),
            new("EmojiCard_Right_03", 214),
            new("EmojiCard_Check_01", 202),
            new("EmojiCard_Check_02", 202),
            new("EmojiCard_Check_03", 202),
            new("EmojiCard_Hmm_01", 208),
        };

        private static readonly string[] LegacyEmojiCardGuids =
        {
            "cd04193a242dd493aadde6c3d185c148", // Emoji_00_Exclamation
            "19dbe892b944c442faa143ad06f38b2a", // Emoji_01_Question
            "9c9788373b0df46268cab35daf33806d", // Emoji_02_ExcQue
            "b9b55ceb420a3460986c7165122b7f65", // Emoji_03_QueExc
            "512eb4cfbf23849d5a43de886477c2c5", // Emoji_04_Good
            "b7eaea0483f494d63a229d7748734cb4", // Emoji_05_Bad
            "2826df93252704dcfa3e0218c3c3df07", // Emoji_06_Hmm
            "0105a6e203a7945408ea98e49ae94250", // Emoji_07_Watch
            "c79fc5d02e5194e8ba7cdde729e4ea4d", // Emoji_08_Bell
            "3fe36f785124c4b8380873f4aee1e830", // Emoji_09_Upward
            "5616392fff9f5444fa9baff925b0a249", // Emoji_10_Downward
            "e7d2b84c3cb644a1d88e0da2fa5f37d0", // Emoji_11_Left
            "17046006801294b83a2aeca7981f7fe5", // Emoji_12_Right
            "3a8256f8ef6249c4b2dda7c8e59ba54f", // Emoji_13_Confirm
        };

        [Test]
        public void SourcePngImporters_MatchSpriteContract()
        {
            string[] pngs = AssetDatabase.FindAssets("t:Texture2D", new[] { PngRoot })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path)
                .ToArray();

            Assert.AreEqual(17, pngs.Length);

            foreach (string pngPath in pngs)
            {
                TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(pngPath);
                Assert.IsNotNull(importer, $"TextureImporter 로드 실패: {pngPath}");
                Assert.AreEqual(TextureImporterType.Sprite, importer.textureType);
                Assert.AreEqual(SpriteImportMode.Single, importer.spriteImportMode);
                Assert.AreEqual(TextureImporterAlphaSource.FromInput, importer.alphaSource);
                Assert.IsTrue(importer.alphaIsTransparency);
                Assert.IsFalse(importer.isReadable);
                Assert.IsFalse(importer.mipmapEnabled);
            }
        }

        [Test]
        public void EmojiCardAssets_MatchApprovedEighteenCardContract()
        {
            Assert.AreEqual(18, AssetDatabase.FindAssets("t:EmojiCardData", new[] { CardRoot }).Length);
            foreach (CardContract contract in Contracts)
            {
                string expectedPath = contract.Id == 217
                    ? $"{CardRoot}/Emoji_00_Exclamation.asset"
                    : $"{CardRoot}/Emoji_{contract.Id:000}_{contract.Name}.asset";
                EmojiCardData cardData = AssetDatabase.LoadAssetAtPath<EmojiCardData>(expectedPath);
                Assert.IsNotNull(cardData, $"에셋 누락: {expectedPath}");

                Assert.AreEqual(contract.Id, cardData.ID);
                string[] koreanNames = { "안좋아요", "종", "확인", "파란색", "빨간색", "노란색", "아래", "좋아요", "흠..", "숫자1", "숫자2", "숫자3", "숫자4", "경찰", "오른쪽", "위", "시계", "느낌표" };
                Assert.AreEqual(koreanNames[contract.Id - 200], cardData.ItemName);
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<KoreanItemNameTable>("Assets/_Game/Data/Items/KoreanItemNames.asset"));
                var nameProperties = new SerializedObject(cardData);
                Assert.AreEqual($"item.{contract.Id}.name", nameProperties.FindProperty("m_itemNameKey").stringValue);
                Assert.AreSame(AssetDatabase.LoadAssetAtPath<KoreanItemNameTable>("Assets/_Game/Data/Items/KoreanItemNames.asset"),
                    nameProperties.FindProperty("m_itemNameTable").objectReferenceValue);
                var clone = UnityEngine.Object.Instantiate(cardData);
                try
                {
                    var cloneProperties = new SerializedObject(clone);
                    cloneProperties.FindProperty("m_itemNameTable").objectReferenceValue = null;
                    cloneProperties.ApplyModifiedPropertiesWithoutUndo();
                    Assert.AreEqual(koreanNames[contract.Id - 200], clone.ItemName);
                }
                finally { UnityEngine.Object.DestroyImmediate(clone); }
                Assert.AreEqual(contract.MaxStack, cardData.MaxStack);
                Assert.AreEqual(contract.Weight, cardData.Weight);
                Assert.AreEqual(contract.BagCapacityCost, cardData.BagCapacityCost);
                Assert.AreEqual(contract.SellPrice, cardData.SellPrice);
                Assert.AreEqual(5, cardData.MaxRecoveryCount);
                Assert.IsFalse(cardData.CanStoreInBag);

                string spritePath = contract.Id == 217
                    ? AssetDatabase.GUIDToAssetPath("dcde657e9065c496fad105d2094a885b")
                    : $"{PngRoot}/{contract.Png}";
                Sprite expectedSprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
                Assert.IsNotNull(expectedSprite, $"PNG 누락: {contract.Png}");
                Assert.AreSame(expectedSprite, cardData.Icon);
                Assert.AreSame(expectedSprite, cardData.DecalSprite);
                Assert.IsNotNull(cardData.WorldItemPrefab);
                Assert.IsNotNull(cardData.EquipPrefab);
                Assert.IsNotNull(cardData.ProjectilePrefab);
                Assert.IsNotNull(cardData.CardMeshMaterial);
                Assert.IsNotNull(cardData.DecalPrefab);
            }
        }

        [Test]
        public void ItemDatabase_ContainsExactlyApprovedEighteenEmojiCardsInIdOrder()
        {
            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(DatabasePath);
            Assert.IsNotNull(database, $"ItemDatabase 누락: {DatabasePath}");

            var emojiCards = ItemDatabaseEditorSynchronizer.ReadDatabaseItems(database)
                .OfType<EmojiCardData>()
                .ToArray();

                CollectionAssert.AreEqual(Contracts.Select(contract => contract.Id), emojiCards.Select(card => card.ID));
        }

        [Test]
        public void WorldCardPrefab_DefaultsToNewBadCard()
        {
            var prefabContents = PrefabUtility.LoadPrefabContents(WorldCardPath);
            try
            {
                ItemPickup pickup = prefabContents.GetComponentInChildren<ItemPickup>(true);
                Assert.IsNotNull(pickup, "world_card.prefab 내부 ItemPickup 컴포넌트가 없습니다");

                SerializedObject serializedPickup = new SerializedObject(pickup);
                var itemData = serializedPickup.FindProperty("m_itemData").objectReferenceValue;
                var expected = AssetDatabase.LoadAssetAtPath<EmojiCardData>("Assets/_Game/Data/Items/EmojiCards/Emoji_200_Bad.asset");

                Assert.IsNotNull(expected);
                Assert.AreSame(expected, itemData);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabContents);
            }
        }

        [Test]
        public void GameScene_ContainsExactThirteenApprovedEmojiPickupMappings()
        {
            SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
                (GameObject gameObject, EmojiCardData cardData)[] emojiPickups = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<ItemPickup>(true))
                    .Where(pickup => pickup != null)
                    .Select(pickup => (gameObject: pickup.gameObject, cardData: GetSceneEmojiCardData(pickup)))
                    .Where(pair => pair.cardData != null)
                    .ToArray();

                Assert.AreEqual(13, emojiPickups.Length,
                    $"GameScene의 EmojiCardData 픽업은 정확히 13개여야 합니다: " +
                    string.Join(", ", emojiPickups.Select(pair => pair.gameObject.name)));

                string[] actual = emojiPickups
                    .Select(pair => $"{pair.gameObject.name}:{pair.cardData.ID}")
                    .OrderBy(value => value, System.StringComparer.Ordinal)
                    .ToArray();
                string[] expected = SceneContracts
                    .Select(contract => $"{contract.SceneName}:{contract.Id}")
                    .OrderBy(value => value, System.StringComparer.Ordinal)
                    .ToArray();

                CollectionAssert.AreEqual(expected, actual);
            }
            finally
            {
                if (setup != null && setup.Length > 0)
                {
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
                }
            }
        }

        private static EmojiCardData GetSceneEmojiCardData(ItemPickup pickup)
        {
            var serializedPickup = new SerializedObject(pickup);
            return serializedPickup.FindProperty("m_itemData").objectReferenceValue as EmojiCardData;
        }

        [Test]
        public void ProjectOwnedConsumers_OnlyApprovedExclamationMayReferenceLegacyGuid()
        {
            string[] legacyGuids = LegacyEmojiCardGuids;

            Assert.AreEqual(14, legacyGuids.Length, "legacy GUID 개수는 14개여야 합니다.");
            Assert.AreEqual(legacyGuids.Distinct().Count(), legacyGuids.Length, "legacy GUID은 모두 서로 달라야 합니다.");

            string[] candidatePaths = AssetDatabase
                .GetAllAssetPaths()
                .Where(path => path.StartsWith("Assets/_Game/", System.StringComparison.Ordinal))
                .Where(path => path.EndsWith(".asset", System.StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".prefab", System.StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".unity", System.StringComparison.OrdinalIgnoreCase))
                .ToArray();

            foreach (string guid in legacyGuids)
            {
                string[] referencedFiles = candidatePaths
                    .Where(path =>
                    {
                        string absolutePath = ToAbsoluteProjectAssetPath(path);
                        string text = File.ReadAllText(absolutePath);
                        return text.Contains(guid);
                    })
                    .ToArray();

                if (guid == "cd04193a242dd493aadde6c3d185c148")
                {
                    Assert.AreEqual($"{CardRoot}/Emoji_00_Exclamation.asset", AssetDatabase.GUIDToAssetPath(guid));
                    CollectionAssert.AreEquivalent(new[]
                    {
                        DatabasePath,
                        "Assets/_Game/Data/Items/EmojiStartingLoadout.asset",
                        "Assets/_Game/Data/Items/Lab/LabEmojiDropTable.asset"
                    }, referencedFiles, "복원된 ! GUID 소비자는 승인된 세 에셋으로 제한합니다.");
                    continue;
                }

                Assert.IsEmpty(referencedFiles,
                    $"레거시 GUID가 살아있습니다: {guid}, 참조 경로: {string.Join(", ", referencedFiles)}");
            }
        }

        private static string ToAbsoluteProjectAssetPath(string assetPath)
        {
            const string assetsPrefix = "Assets/";
            Assert.That(assetPath, Does.StartWith(assetsPrefix));
            return Path.GetFullPath(Path.Combine(Application.dataPath, assetPath[assetsPrefix.Length..]));
        }

        private readonly struct CardContract
        {
            public CardContract(int id, string name, string png, int weight, int bagCapacityCost, int sellPrice)
            {
                Id = id;
                Name = name;
                Png = png;
                Weight = weight;
                MaxStack = 9;
                BagCapacityCost = bagCapacityCost;
                SellPrice = sellPrice;
            }

            public int Id { get; }
            public string Name { get; }
            public string Png { get; }
            public int MaxStack { get; }
            public int Weight { get; }
            public int BagCapacityCost { get; }
            public int SellPrice { get; }
        }

        private readonly struct ScenePickupContract
        {
            public ScenePickupContract(string sceneName, int id)
            {
                SceneName = sceneName;
                Id = id;
            }

            public string SceneName { get; }
            public int Id { get; }
        }
    }
}

using System;
using System.IO;
using GW_Devpirot.Data;
using GW_Devpirot.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 미니맵 베이크 출력 트랜잭션의 기존 자산 복원과 신규 자산 삭제를 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class MinimapBakeOutputTransactionTests
    {
        /// <summary>
        /// [기능]: 기존 PNG/importer/Definition/Sprite 참조가 스냅샷 상태로 복원되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 명시적 필드와 Sprite localFileId 롤백 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void Restore_ExistingOutputs_RestoresImageImporterDefinitionAndSpriteIdentity()
        {
            string folderPath = CreateTemporaryFolder();
            string imagePath = $"{folderPath}/Map.png";
            string definitionPath = $"{folderPath}/Definition.asset";

            try
            {
                WritePng(imagePath, 4, Color.red);
                ConfigureSpriteImporter(imagePath, false);
                Sprite originalSprite = AssetDatabase.LoadAssetAtPath<Sprite>(imagePath);
                Assert.IsNotNull(originalSprite);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(originalSprite, out string originalSpriteGuid, out long originalSpriteLocalId);

                MinimapMapDefinition definition = ScriptableObject.CreateInstance<MinimapMapDefinition>();
                AssetDatabase.CreateAsset(definition, definitionPath);
                SetDefinition(definition, originalSprite, new Vector2(3.0f, 5.0f), new Vector2(20.0f, 20.0f), 7.0f, 7.25f);
                string originalImageGuid = AssetDatabase.AssetPathToGUID(imagePath);
                string originalDefinitionGuid = AssetDatabase.AssetPathToGUID(definitionPath);
                byte[] originalBytes = File.ReadAllBytes(imagePath);

                MinimapMapBaker.OutputTransaction transaction = new MinimapMapBaker.OutputTransaction(imagePath, definitionPath);
                MinimapMapBaker.OutputTransaction.Snapshot snapshot = transaction.Capture();

                WritePng(imagePath, 8, Color.blue);
                ConfigureSpriteImporter(imagePath, true);
                SetDefinition(definition, null, Vector2.zero, Vector2.one, 90.0f, 1.0f);
                transaction.Restore(snapshot);

                CollectionAssert.AreEqual(originalBytes, File.ReadAllBytes(imagePath));
                Assert.AreEqual(originalImageGuid, AssetDatabase.AssetPathToGUID(imagePath));
                Assert.AreEqual(originalDefinitionGuid, AssetDatabase.AssetPathToGUID(definitionPath));
                TextureImporter importer = AssetImporter.GetAtPath(imagePath) as TextureImporter;
                Assert.IsNotNull(importer);
                Assert.IsFalse(importer.mipmapEnabled);

                MinimapMapDefinition restored = AssetDatabase.LoadAssetAtPath<MinimapMapDefinition>(definitionPath);
                Assert.AreEqual(new Vector2(3.0f, 5.0f), restored.WorldCenter);
                Assert.AreEqual(new Vector2(20.0f, 20.0f), restored.WorldSize);
                Assert.AreEqual(7.0f, restored.NorthRotation);
                Assert.That(restored.DefaultZoom, Is.EqualTo(7.25f).Within(0.001f));
                Assert.IsNotNull(restored.MapSprite);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(restored.MapSprite, out string restoredGuid, out long restoredLocalId);
                Assert.AreEqual(originalSpriteGuid, restoredGuid);
                Assert.AreEqual(originalSpriteLocalId, restoredLocalId);
            }
            finally
            {
                AssetDatabase.DeleteAsset(folderPath);
            }
        }

        /// <summary>
        /// [기능]: 스냅샷 이후 생성된 신규 출력 자산과 meta가 모두 삭제되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 신규 출력 롤백 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void Restore_NewOutputs_DeletesAssetsAndMetaFiles()
        {
            string folderPath = CreateTemporaryFolder();
            string imagePath = $"{folderPath}/Map.png";
            string definitionPath = $"{folderPath}/Definition.asset";

            try
            {
                MinimapMapBaker.OutputTransaction transaction = new MinimapMapBaker.OutputTransaction(imagePath, definitionPath);
                MinimapMapBaker.OutputTransaction.Snapshot snapshot = transaction.Capture();
                WritePng(imagePath, 4, Color.green);
                ConfigureSpriteImporter(imagePath, false);
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<MinimapMapDefinition>(), definitionPath);

                transaction.Restore(snapshot);

                Assert.IsFalse(File.Exists(imagePath));
                Assert.IsFalse(File.Exists($"{imagePath}.meta"));
                Assert.IsFalse(File.Exists(definitionPath));
                Assert.IsFalse(File.Exists($"{definitionPath}.meta"));
            }
            finally
            {
                AssetDatabase.DeleteAsset(folderPath);
            }
        }

        /// <summary>
        /// [기능]: 이미지 복원이 실패해도 신규 Definition 자산과 meta를 정리하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이미지와 Definition 롤백 단계의 독립성 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Restore_WhenImageRestoreFails_StillDeletesNewDefinition()
        {
            string folderPath = CreateTemporaryFolder();
            string definitionPath = $"{folderPath}/Definition.asset";
            string imagePath = Path.Combine(Path.GetTempPath(), $"MinimapRollback_{Guid.NewGuid():N}.png");

            try
            {
                File.WriteAllBytes(imagePath, new byte[] { 1, 2, 3 });
                MinimapMapBaker.OutputTransaction transaction = new MinimapMapBaker.OutputTransaction(imagePath, definitionPath);
                MinimapMapBaker.OutputTransaction.Snapshot snapshot = transaction.Capture();

                File.Delete(imagePath);
                Directory.CreateDirectory(imagePath);
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<MinimapMapDefinition>(), definitionPath);

                Assert.Throws<AggregateException>(() => transaction.Restore(snapshot));
                Assert.IsFalse(File.Exists(definitionPath));
                Assert.IsFalse(File.Exists($"{definitionPath}.meta"));
            }
            finally
            {
                AssetDatabase.DeleteAsset(folderPath);
                if (Directory.Exists(imagePath))
                {
                    Directory.Delete(imagePath);
                }
                else if (File.Exists(imagePath))
                {
                    File.Delete(imagePath);
                }
            }
        }

        /// <summary>
        /// [기능]: AssetDatabase 아래에 테스트 전용 폴더를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 테스트별 격리 경로를 추가했습니다.
        /// </summary>
        private static string CreateTemporaryFolder()
        {
            string folderName = $"__MinimapBakeTransactionTests_{Guid.NewGuid():N}";
            AssetDatabase.CreateFolder("Assets", folderName);
            return $"Assets/{folderName}";
        }

        /// <summary>
        /// [기능]: 지정 크기와 색상의 PNG 테스트 자산을 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이미지 bytes 및 importer 롤백 입력을 생성합니다.
        /// </summary>
        private static void WritePng(string path, int size, Color color)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            try
            {
                Color[] pixels = new Color[size * size];
                for (int index = 0; index < pixels.Length; index++)
                {
                    pixels[index] = color;
                }

                texture.SetPixels(pixels);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        /// <summary>
        /// [기능]: 테스트 PNG를 Sprite로 설정하고 mipmap 변형 여부를 적용합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: importer 롤백 전후 상태를 구성합니다.
        /// </summary>
        private static void ConfigureSpriteImporter(string path, bool mipmapEnabled)
        {
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Assert.IsNotNull(importer);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = mipmapEnabled;
            importer.SaveAndReimport();
        }

        /// <summary>
        /// [기능]: MinimapMapDefinition의 비공개 직렬화 필드를 테스트 값으로 설정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 명시적 필드 롤백 입력을 구성합니다.
        /// </summary>
        private static void SetDefinition(
            MinimapMapDefinition definition,
            Sprite sprite,
            Vector2 center,
            Vector2 size,
            float northRotation,
            float defaultZoom)
        {
            SerializedObject serializedDefinition = new SerializedObject(definition);
            serializedDefinition.FindProperty("m_mapSprite").objectReferenceValue = sprite;
            serializedDefinition.FindProperty("m_worldCenter").vector2Value = center;
            serializedDefinition.FindProperty("m_worldSize").vector2Value = size;
            serializedDefinition.FindProperty("m_northRotation").floatValue = northRotation;
            serializedDefinition.FindProperty("m_defaultZoom").floatValue = defaultZoom;
            serializedDefinition.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
        }
    }
}

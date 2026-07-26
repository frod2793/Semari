using System;
using System.IO;
using System.Reflection;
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
        /// [기능]: 커밋된 미니맵 PNG가 1024×1024 RGBA이며 투명/비투명 픽셀을 모두 갖는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 빈 캡처와 완전 불투명 캡처를 거부하는 실제 출력 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void GameSceneMinimapPng_Is1024RgbaWithTransparentAndVisiblePixels()
        {
            const string imagePath = "Assets/_Game/Art_2D/Minimap/GameSceneMinimap.png";
            MethodInfo validateMethod = typeof(MinimapMapBaker).GetMethod(
                "ValidateCapturedTexture",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(validateMethod, "베이커가 캡처 픽셀 유효성 검사를 제공해야 합니다.");

            byte[] committedPngBytes = File.ReadAllBytes(imagePath);
            Texture2D committedTexture = LoadPng(imagePath);
            Texture2D committedRgbaTexture = CreateTextureFromPixels(
                committedTexture.width,
                committedTexture.GetPixels32());
            Texture2D transparentTexture = CreateSolidTexture(1024, new Color32(0, 0, 0, 0));
            Texture2D opaqueTexture = CreateSolidTexture(1024, new Color32(255, 255, 255, 255));
            try
            {
                Assert.AreEqual(1024, committedTexture.width);
                Assert.AreEqual(1024, committedTexture.height);
                Assert.That(committedPngBytes.Length, Is.GreaterThan(25));
                Assert.AreEqual(6, committedPngBytes[25], "PNG IHDR color type이 RGBA(6)여야 합니다.");
                Assert.DoesNotThrow(() => validateMethod.Invoke(null, new object[] { committedRgbaTexture }));
                Assert.That(
                    Assert.Throws<TargetInvocationException>(
                        () => validateMethod.Invoke(null, new object[] { transparentTexture })).InnerException,
                    Is.TypeOf<InvalidOperationException>());
                Assert.That(
                    Assert.Throws<TargetInvocationException>(
                        () => validateMethod.Invoke(null, new object[] { opaqueTexture })).InnerException,
                    Is.TypeOf<InvalidOperationException>());
            }
            finally
            {
                Object.DestroyImmediate(committedTexture);
                Object.DestroyImmediate(committedRgbaTexture);
                Object.DestroyImmediate(transparentTexture);
                Object.DestroyImmediate(opaqueTexture);
            }
        }

        /// <summary>
        /// [기능]: 두 번째 또는 세 번째 마커 기록 실패 시 세 PNG의 bytes, GUID, importer가 모두 복원되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 마커 묶음 출력의 중간 실패 원자성 계약을 추가했습니다.
        /// </summary>
        [TestCase(2)]
        [TestCase(3)]
        public void MarkerOutputTransaction_WhenWriterFails_RestoresAllMarkers(int failureIndex)
        {
            MethodInfo executeMethod = typeof(MinimapMapBaker).GetMethod(
                "GenerateMarkerAssetsAtomically",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(executeMethod, "마커 출력 전용 원자적 생성 메서드가 필요합니다.");

            string folderPath = CreateTemporaryFolder();
            string[] paths =
            {
                $"{folderPath}/Local.png",
                $"{folderPath}/Remote.png",
                $"{folderPath}/Exit.png"
            };

            try
            {
                byte[][] originalBytes = new byte[paths.Length][];
                byte[][] originalMetaBytes = new byte[paths.Length][];
                string[] originalGuids = new string[paths.Length];
                for (int index = 0; index < paths.Length; index++)
                {
                    WritePng(paths[index], 4, new Color(index * 0.2f, 0.3f, 0.4f, 1.0f));
                    ConfigureSpriteImporter(paths[index], false);
                    originalBytes[index] = File.ReadAllBytes(paths[index]);
                    originalMetaBytes[index] = File.ReadAllBytes($"{paths[index]}.meta");
                    originalGuids[index] = AssetDatabase.AssetPathToGUID(paths[index]);
                }

                int writeCount = 0;
                Action<string> writer = path =>
                {
                    writeCount++;
                    WritePng(path, 8, Color.magenta);
                    ConfigureSpriteImporter(path, true);
                    if (writeCount == failureIndex)
                    {
                        throw new InvalidOperationException("주입된 마커 기록 실패");
                    }
                };

                TargetInvocationException invocationException = Assert.Throws<TargetInvocationException>(
                    () => executeMethod.Invoke(null, new object[] { paths, writer }));
                Assert.That(invocationException.InnerException, Is.TypeOf<InvalidOperationException>());

                for (int index = 0; index < paths.Length; index++)
                {
                    CollectionAssert.AreEqual(originalBytes[index], File.ReadAllBytes(paths[index]));
                    CollectionAssert.AreEqual(originalMetaBytes[index], File.ReadAllBytes($"{paths[index]}.meta"));
                    Assert.AreEqual(originalGuids[index], AssetDatabase.AssetPathToGUID(paths[index]));
                    TextureImporter importer = AssetImporter.GetAtPath(paths[index]) as TextureImporter;
                    Assert.IsNotNull(importer);
                    Assert.IsFalse(importer.mipmapEnabled);
                }
            }
            finally
            {
                AssetDatabase.DeleteAsset(folderPath);
            }
        }

        /// <summary>
        /// [기능]: 지도 갱신 뒤 마커 생성이 실패하면 지도, Definition과 세 마커가 모두 이전 상태로 복원되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 베이크 최상위 전체 출력 원자성의 실패 주입 계약을 추가했습니다.
        /// </summary>
        [TestCase(2)]
        [TestCase(3)]
        public void ExecuteBakeOutputsAtomically_WhenMarkerWriterFails_RestoresMapDefinitionAndMarkers(
            int failureIndex)
        {
            MethodInfo executeBakeMethod = typeof(MinimapMapBaker).GetMethod(
                "ExecuteBakeOutputsAtomically",
                BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo executeMarkersMethod = typeof(MinimapMapBaker).GetMethod(
                "GenerateMarkerAssetsAtomically",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(executeBakeMethod, "지도와 마커 전체를 묶는 최상위 출력 트랜잭션이 필요합니다.");
            Assert.IsNotNull(executeMarkersMethod);

            string folderPath = CreateTemporaryFolder();
            string mapPath = $"{folderPath}/Map.png";
            string definitionPath = $"{folderPath}/Definition.asset";
            string[] markerPaths =
            {
                $"{folderPath}/Local.png",
                $"{folderPath}/Remote.png",
                $"{folderPath}/Exit.png"
            };

            try
            {
                WritePng(mapPath, 4, Color.red);
                ConfigureSpriteImporter(mapPath, false);
                Sprite originalSprite = AssetDatabase.LoadAssetAtPath<Sprite>(mapPath);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(
                    originalSprite,
                    out string originalSpriteGuid,
                    out long originalSpriteLocalId);
                MinimapMapDefinition definition = ScriptableObject.CreateInstance<MinimapMapDefinition>();
                AssetDatabase.CreateAsset(definition, definitionPath);
                SetDefinition(definition, originalSprite, Vector2.one, new Vector2(20.0f, 20.0f), 0.0f, 3.0f);

                byte[] originalMapBytes = File.ReadAllBytes(mapPath);
                byte[] originalDefinitionBytes = File.ReadAllBytes(definitionPath);
                string originalMapGuid = AssetDatabase.AssetPathToGUID(mapPath);
                string originalDefinitionGuid = AssetDatabase.AssetPathToGUID(definitionPath);
                byte[][] originalMarkerBytes = new byte[markerPaths.Length][];
                string[] originalMarkerGuids = new string[markerPaths.Length];
                for (int index = 0; index < markerPaths.Length; index++)
                {
                    WritePng(markerPaths[index], 4, Color.white);
                    ConfigureSpriteImporter(markerPaths[index], false);
                    originalMarkerBytes[index] = File.ReadAllBytes(markerPaths[index]);
                    originalMarkerGuids[index] = AssetDatabase.AssetPathToGUID(markerPaths[index]);
                }

                MinimapMapBaker.OutputTransaction transaction =
                    new MinimapMapBaker.OutputTransaction(mapPath, definitionPath);
                Action writeMap = () =>
                {
                    WritePng(mapPath, 8, Color.blue);
                    ConfigureSpriteImporter(mapPath, true);
                    SetDefinition(definition, null, Vector2.zero, Vector2.one, 90.0f, 9.0f);
                };
                Action writeMarkers = () =>
                {
                    int writeCount = 0;
                    Action<string> writer = path =>
                    {
                        writeCount++;
                        WritePng(path, 8, Color.green);
                        ConfigureSpriteImporter(path, true);
                        if (writeCount == failureIndex)
                        {
                            throw new InvalidOperationException("주입된 통합 마커 기록 실패");
                        }
                    };
                    executeMarkersMethod.Invoke(null, new object[] { markerPaths, writer });
                };

                Assert.Throws<TargetInvocationException>(
                    () => executeBakeMethod.Invoke(null, new object[] { transaction, writeMap, writeMarkers }));

                CollectionAssert.AreEqual(originalMapBytes, File.ReadAllBytes(mapPath));
                CollectionAssert.AreEqual(originalDefinitionBytes, File.ReadAllBytes(definitionPath));
                Assert.AreEqual(originalMapGuid, AssetDatabase.AssetPathToGUID(mapPath));
                Assert.AreEqual(originalDefinitionGuid, AssetDatabase.AssetPathToGUID(definitionPath));
                TextureImporter mapImporter = AssetImporter.GetAtPath(mapPath) as TextureImporter;
                Assert.IsNotNull(mapImporter);
                Assert.IsFalse(mapImporter.mipmapEnabled);
                MinimapMapDefinition restoredDefinition =
                    AssetDatabase.LoadAssetAtPath<MinimapMapDefinition>(definitionPath);
                Assert.IsNotNull(restoredDefinition.MapSprite);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(
                    restoredDefinition.MapSprite,
                    out string restoredSpriteGuid,
                    out long restoredSpriteLocalId);
                Assert.AreEqual(originalSpriteGuid, restoredSpriteGuid);
                Assert.AreEqual(originalSpriteLocalId, restoredSpriteLocalId);

                for (int index = 0; index < markerPaths.Length; index++)
                {
                    CollectionAssert.AreEqual(originalMarkerBytes[index], File.ReadAllBytes(markerPaths[index]));
                    Assert.AreEqual(originalMarkerGuids[index], AssetDatabase.AssetPathToGUID(markerPaths[index]));
                    TextureImporter markerImporter =
                        AssetImporter.GetAtPath(markerPaths[index]) as TextureImporter;
                    Assert.IsNotNull(markerImporter);
                    Assert.IsFalse(markerImporter.mipmapEnabled);
                }
            }
            finally
            {
                AssetDatabase.DeleteAsset(folderPath);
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
        /// [기능]: PNG 원본 bytes를 RGBA32 Texture2D로 읽습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: importer readable 설정과 무관한 실제 출력 픽셀 검사를 지원합니다.
        /// </summary>
        private static Texture2D LoadPng(string path)
        {
            Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(texture.LoadImage(File.ReadAllBytes(path), false), $"{path} PNG를 읽을 수 없습니다.");
            return texture;
        }

        /// <summary>
        /// [기능]: 픽셀 유효성 회귀 입력용 단색 RGBA32 텍스처를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 완전 투명/불투명 캡처 실패 입력을 생성합니다.
        /// </summary>
        private static Texture2D CreateSolidTexture(int size, Color32 color)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color32[] pixels = new Color32[size * size];
            for (int index = 0; index < pixels.Length; index++)
            {
                pixels[index] = color;
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        /// <summary>
        /// [기능]: 지정 RGBA 픽셀로 검증용 Texture2D를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 플랫폼별 PNG 디코더 포맷과 무관한 RGBA32 검증 입력을 만듭니다.
        /// </summary>
        private static Texture2D CreateTextureFromPixels(int size, Color32[] pixels)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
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

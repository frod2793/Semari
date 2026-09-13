using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Fusion;
using GW_Devpirot.Items;
using GW_Devpirot.Items.Lab;
using GW_Devpirot.Props;
using GW_Devpirot.Systems;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace GW_Devpirot.Editor.Items.Lab
{
    /// <summary>
    /// [기능]: 연구소 가치 아이템 데이터, 래퍼 프리팹, 아이콘과 파생 그래픽 자산을 원자적으로 생성합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class LabItemAssetBuilder
    {
        private const string MenuPath = "GW_Devpirot/Items/Lab/Build All Lab Items";
        private const string DropTablePath = "Assets/_Game/Data/Items/Lab/LabEmojiDropTable.asset";
        private const string GraphicsRoot = "Assets/_Game/Art_3D/Items/Lab/GraphicsCard";
        private const string GraphicsFbxPath = GraphicsRoot + "/LabGraphicsCard.fbx";
        private const string GraphicsBasePath = GraphicsRoot + "/LabGraphicsCard_BaseColor.png";
        private const string GraphicsDetailPath = GraphicsRoot + "/LabGraphicsCard_Detail.png";
        private const string GraphicsMaterialPath = GraphicsRoot + "/LabGraphicsCard.mat";
        private const string KeyMaterialRoot = "Assets/_Game/Art_3D/Items/Lab/Materials/Keys";
        private const string NotebookMaterialRoot = "Assets/_Game/Art_3D/Items/Lab/Materials/Notebooks";

        public sealed class BuildPaths
        {
            public enum FailurePoint
            {
                None,
                AfterFolders,
                AfterFirstAsset,
                BeforeDatabaseSave,
                AfterDatabaseSynchronization,
            }

            public static BuildPaths Project { get; } = new BuildPaths(
                "Assets/_Game/Data/Items/Lab",
                "Assets/_Game/Prefabs/Items/Lab",
                "Assets/_Game/Art_2D/ItemIcons/Lab",
                GraphicsRoot,
                KeyMaterialRoot,
                NotebookMaterialRoot,
                ItemDatabaseEditorSynchronizer.DatabasePath,
                null,
                FailurePoint.None);

            public string DataRoot { get; }
            public string PrefabRoot { get; }
            public string IconRoot { get; }
            public string GraphicsRootPath { get; }
            public string KeyMaterialRootPath { get; }
            public string NotebookMaterialRootPath { get; }
            public string DatabasePath { get; }
            public string SourceOverride { get; }
            public FailurePoint InjectFailureAt { get; }
            public string DropTablePath => DataRoot + "/LabEmojiDropTable.asset";
            public string GraphicsFbxPath => GraphicsRootPath + "/LabGraphicsCard.fbx";
            public string GraphicsBasePath => GraphicsRootPath + "/LabGraphicsCard_BaseColor.png";
            public string GraphicsDetailPath => GraphicsRootPath + "/LabGraphicsCard_Detail.png";
            public string GraphicsMaterialPath => GraphicsRootPath + "/LabGraphicsCard.mat";
            public string[] WritableRoots => new[]
                { DataRoot, PrefabRoot, IconRoot, GraphicsRootPath, KeyMaterialRootPath, NotebookMaterialRootPath };

            private BuildPaths(
                string dataRoot,
                string prefabRoot,
                string iconRoot,
                string graphicsRoot,
                string keyMaterialRoot,
                string notebookMaterialRoot,
                string databasePath,
                string sourceOverride,
                FailurePoint injectFailureAt)
            {
                DataRoot = dataRoot;
                PrefabRoot = prefabRoot;
                IconRoot = iconRoot;
                GraphicsRootPath = graphicsRoot;
                KeyMaterialRootPath = keyMaterialRoot;
                NotebookMaterialRootPath = notebookMaterialRoot;
                DatabasePath = databasePath;
                SourceOverride = sourceOverride;
                InjectFailureAt = injectFailureAt;
            }

            public static BuildPaths ForTests(
                string root,
                string sourceOverride = null,
                FailurePoint injectFailureAt = FailurePoint.None)
                => new BuildPaths(
                    root + "/Data",
                    root + "/Prefabs",
                    root + "/Icons",
                    root + "/Graphics",
                    root + "/Keys",
                    root + "/Notebooks",
                    root + "/Data/ItemDatabase.asset",
                    sourceOverride,
                    injectFailureAt);
        }

        public const string KoreanNamesPath = "Assets/_Game/Data/Items/KoreanItemNames.asset";

        private static BuildPaths s_activePaths = BuildPaths.Project;

        public readonly struct BuildResult
        {
            public bool Success { get; }
            public string Error { get; }

            public BuildResult(bool success, string error)
            {
                Success = success;
                Error = error;
            }
        }

        [MenuItem(MenuPath)]
        public static void BuildAll()
        {
            BuildResult result = Build(BuildPaths.Project);
            if (!result.Success)
            {
                Debug.LogError($"[LabItemAssetBuilder] 빌드 실패: {result.Error}");
                return;
            }

            Debug.Log("[LabItemAssetBuilder] 연구소 가치 아이템 21종 생성과 ItemDatabase 동기화를 완료했습니다.");
        }

        /// <summary>
        /// [기능]: 공유 한국어 이름 테이블과 원본을 쓰기 전에 확인한 뒤 기존 롤백 경계에서 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public static BuildResult Build(BuildPaths paths)
        {
            if (paths == null)
            {
                return new BuildResult(false, "출력 경로가 null입니다.");
            }

            if (AssetDatabase.LoadAssetAtPath<KoreanItemNameTable>(KoreanNamesPath) == null)
            {
                return new BuildResult(false, $"한국어 이름 테이블이 누락되었습니다: {KoreanNamesPath}");
            }

            string sourceError = ValidateSources(paths);
            if (!string.IsNullOrEmpty(sourceError))
            {
                return new BuildResult(false, sourceError);
            }

            AssetSnapshot snapshot = AssetSnapshot.Capture(paths);
            BuildPaths previousPaths = s_activePaths;
            s_activePaths = paths;
            try
            {
                EnsureFolders(paths.WritableRoots);
                ThrowIfInjected(paths, BuildPaths.FailurePoint.AfterFolders);
                ExtractGraphicsCard();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                Material[] graphicsMaterials = BuildGraphicsMaterials();
                ConfigureGraphicsCardMaterialRemaps(graphicsMaterials);
                ValidateGraphicsCardSource(graphicsMaterials);
                Dictionary<LabKeyIdentity, Material> keyMaterials = BuildKeyMaterials();
                Dictionary<int, Material> notebookMaterials = BuildNotebookMaterials();
                WeightedEmojiDropTable dropTable = BuildDropTable();

                int entryIndex = 0;
                foreach (LabItemAssetManifest.Entry entry in LabItemAssetManifest.Entries)
                {
                    LabItemData data = BuildData(entry, dropTable);
                    GameObject prefab = BuildPrefab(
                        entry, data, graphicsMaterials, keyMaterials, notebookMaterials);
                    Sprite icon = BuildIcon(entry, prefab);
                    SetReference(data, "m_icon", icon);
                    SetReference(data, "m_worldItemPrefab", prefab);
                    EditorUtility.SetDirty(data);
                    if (entryIndex++ == 0)
                    {
                        ThrowIfInjected(paths, BuildPaths.FailurePoint.AfterFirstAsset);
                    }
                }

                ValidateGeneratedAssets();
                if (ReferenceEquals(paths, BuildPaths.Project))
                {
                    ValidateOwnedRoots();
                }
                ThrowIfInjected(paths, BuildPaths.FailurePoint.BeforeDatabaseSave);
                ItemDatabaseSyncResult databaseResult = SynchronizeDatabase(paths);
                if (!databaseResult.IsValid)
                {
                    throw new InvalidOperationException(databaseResult.Error);
                }
                ThrowIfInjected(paths, BuildPaths.FailurePoint.AfterDatabaseSynchronization);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                return new BuildResult(true, string.Empty);
            }
            catch (Exception exception)
            {
                snapshot.Restore(paths);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                return new BuildResult(false, exception.ToString());
            }
            finally
            {
                s_activePaths = previousPaths;
            }
        }

        private static void ThrowIfInjected(BuildPaths paths, BuildPaths.FailurePoint point)
        {
            if (paths.InjectFailureAt == point)
            {
                throw new InvalidOperationException($"Lab builder injected failure: {point}");
            }
        }

        private static ItemDatabaseSyncResult SynchronizeDatabase(BuildPaths paths)
        {
            if (ReferenceEquals(paths, BuildPaths.Project))
            {
                return ItemDatabaseEditorSynchronizer.SynchronizeProjectDatabase();
            }

            List<ItemData> items = LabItemAssetManifest.Entries
                .Select(entry => AssetDatabase.LoadAssetAtPath<ItemData>(entry.DataPathFor(paths)))
                .ToList();
            ItemDatabaseSyncResult result =
                ItemDatabaseEditorSynchronizer.BuildSynchronizedList(items, AssetDatabase.GetAssetPath);
            if (!result.IsValid)
            {
                return result;
            }
            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(paths.DatabasePath);
            if (database == null)
            {
                database = ScriptableObject.CreateInstance<ItemDatabase>();
                AssetDatabase.CreateAsset(database, paths.DatabasePath);
            }
            SerializedObject serialized = new SerializedObject(database);
            SerializedProperty list = serialized.FindProperty("m_allItemData");
            list.arraySize = result.Items.Count;
            for (int index = 0; index < result.Items.Count; index++)
            {
                list.GetArrayElementAtIndex(index).objectReferenceValue = result.Items[index];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(database);
            return result;
        }

        private static string ValidateSources(BuildPaths paths)
        {
            IEnumerable<string> sources = paths.SourceOverride == null
                ? LabItemAssetManifest.Entries.Select(entry => entry.SourceAssetPath)
                : new[] { paths.SourceOverride };
            string missing = sources.FirstOrDefault(path => !File.Exists(path) && !Directory.Exists(path));
            return missing == null ? string.Empty : $"원본 자산을 찾을 수 없습니다: {missing}";
        }

        private static void ExtractGraphicsCard()
        {
            string archivePath = LabItemAssetManifest.Entries.Single(entry => entry.Id == 1157).SourceAssetPath;
            string approvedSourceRoot = Path.GetFullPath("Assets/_Game/_DesignSource/stuff");
            string absoluteArchivePath = Path.GetFullPath(archivePath);
            if (!absoluteArchivePath.StartsWith(
                    approvedSourceRoot + Path.DirectorySeparatorChar,
                    StringComparison.Ordinal)
                || (File.GetAttributes(absoluteArchivePath) & FileAttributes.ReparsePoint) != 0
                || !string.Equals(
                    ComputeSha256(absoluteArchivePath),
                    LabItemAssetManifest.GraphicsArchiveSha256,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException("승인되지 않은 GPU RAR 원본입니다.");
            }

            string tempRoot = Path.Combine(Path.GetTempPath(), "GW_Devpirot_LabGpu_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);
            try
            {
                ProcessStartInfo info = new ProcessStartInfo
                {
                    FileName = Environment.OSVersion.Platform == PlatformID.Win32NT
                        ? "tar.exe"
                        : "/usr/bin/bsdtar",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                info.ArgumentList.Add("-xf");
                info.ArgumentList.Add(absoluteArchivePath);
                info.ArgumentList.Add("-C");
                info.ArgumentList.Add(tempRoot);
                using Process process = Process.Start(info);
                Task<string> stdout = process.StandardOutput.ReadToEndAsync();
                Task<string> stderr = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(30_000))
                {
                    process.Kill();
                    Task.WaitAll(stdout, stderr);
                    throw new TimeoutException("GPU RAR 압축 해제가 30초를 초과했습니다.");
                }
                Task.WaitAll(stdout, stderr);
                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException(
                        $"GPU RAR 압축 해제 실패({process.ExitCode}): {stderr.Result}");
                }

                Dictionary<string, string> approvedFiles = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [LabItemAssetManifest.GraphicsArchiveBlendName] =
                        LabItemAssetManifest.GraphicsArchiveBlendSha256,
                    [LabItemAssetManifest.GraphicsArchiveFbxName] =
                        LabItemAssetManifest.GraphicsCardNormalizedFbxSha256,
                    [LabItemAssetManifest.GraphicsArchiveBaseMapName] =
                        LabItemAssetManifest.GraphicsArchiveBaseMapSha256,
                    [LabItemAssetManifest.GraphicsArchiveDetailMapName] =
                        LabItemAssetManifest.GraphicsArchiveDetailMapSha256,
                };
                string canonicalTempRoot = Path.GetFullPath(tempRoot) + Path.DirectorySeparatorChar;
                string[] extractedFiles = Directory.GetFiles(tempRoot, "*", SearchOption.AllDirectories);
                if (extractedFiles.Length != approvedFiles.Count
                    || Directory.GetDirectories(tempRoot, "*", SearchOption.AllDirectories).Length != 0)
                {
                    throw new InvalidOperationException(
                        $"GPU RAR 승인 항목 수 불일치: files={extractedFiles.Length}");
                }

                foreach (string extractedPath in extractedFiles)
                {
                    string canonicalPath = Path.GetFullPath(extractedPath);
                    FileAttributes attributes = File.GetAttributes(canonicalPath);
                    string fileName = Path.GetFileName(canonicalPath);
                    if (!canonicalPath.StartsWith(canonicalTempRoot, StringComparison.Ordinal)
                        || (attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0
                        || !approvedFiles.TryGetValue(fileName, out string approvedHash)
                        || !string.Equals(ComputeSha256(canonicalPath), approvedHash, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException($"GPU RAR 비승인 항목입니다: {fileName}");
                    }
                }

                File.Copy(Path.Combine(tempRoot, LabItemAssetManifest.GraphicsArchiveFbxName), s_activePaths.GraphicsFbxPath, true);
                File.Copy(
                    Path.Combine(tempRoot, LabItemAssetManifest.GraphicsArchiveBaseMapName),
                    s_activePaths.GraphicsBasePath,
                    true);
                File.Copy(
                    Path.Combine(tempRoot, LabItemAssetManifest.GraphicsArchiveDetailMapName),
                    s_activePaths.GraphicsDetailPath,
                    true);
            }
            finally
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, true);
                }
            }
        }

        private static string ComputeSha256(string path)
        {
            using SHA256 sha256 = SHA256.Create();
            return BitConverter.ToString(sha256.ComputeHash(File.ReadAllBytes(path)))
                .Replace("-", string.Empty)
                .ToLowerInvariant();
        }

        private static Material[] BuildGraphicsMaterials()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                throw new InvalidOperationException("Universal Render Pipeline/Lit 셰이더를 찾을 수 없습니다.");
            }

            Texture2D baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(s_activePaths.GraphicsBasePath);
            Texture2D detailMap = AssetDatabase.LoadAssetAtPath<Texture2D>(s_activePaths.GraphicsDetailPath);
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(s_activePaths.GraphicsFbxPath);
            if (baseMap == null || detailMap == null || fbx == null)
            {
                throw new InvalidOperationException("GPU FBX 또는 두 텍스처 임포트에 실패했습니다.");
            }

            if (LabItemAssetManifest.GraphicsCardMaterialSlots.Count != 9)
            {
                throw new InvalidOperationException("GPU material slot manifest는 정확히 9개여야 합니다.");
            }

            Material[] materials = new Material[9];
            for (int index = 1; index < materials.Length; index++)
            {
                string stalePath = $"{s_activePaths.GraphicsRootPath}/LabGraphicsCard_Slot{index:00}.mat";
                if (AssetDatabase.LoadMainAssetAtPath(stalePath) != null)
                {
                    AssetDatabase.DeleteAsset(stalePath);
                }
            }
            Material[] existingMaterials = AssetDatabase.LoadAllAssetsAtPath(s_activePaths.GraphicsMaterialPath)
                .OfType<Material>()
                .ToArray();
            for (int index = 0; index < materials.Length; index++)
            {
                string materialName =
                    $"LabGraphicsCard_{LabItemAssetManifest.GraphicsCardMaterialSlots[index]}";
                Material material = existingMaterials.FirstOrDefault(item => item.name == materialName);
                if (material == null)
                {
                    material = new Material(shader);
                    material.name = materialName;
                    if (index == 0 && AssetDatabase.LoadMainAssetAtPath(s_activePaths.GraphicsMaterialPath) == null)
                    {
                        AssetDatabase.CreateAsset(material, s_activePaths.GraphicsMaterialPath);
                    }
                    else
                    {
                        AssetDatabase.AddObjectToAsset(material, s_activePaths.GraphicsMaterialPath);
                    }
                }
                material.shader = shader;
                if (!material.HasProperty("_BaseMap") || !material.HasProperty("_DetailAlbedoMap"))
                {
                    throw new InvalidOperationException($"GPU slot {index} 두 텍스처 입력을 찾을 수 없습니다.");
                }
                material.name = materialName;
                string sourceMaterialName = LabItemAssetManifest.GraphicsCardMaterialSlots[index];
                bool usesContactAtlas =
                    LabItemAssetManifest.GraphicsCardUsesContactAtlas[sourceMaterialName];
                // Archive naming is historical: DetailPath is the RGBA body atlas,
                // BasePath is the RGB emissive/contact atlas.
                material.SetTexture("_BaseMap", usesContactAtlas ? baseMap : detailMap);
                material.SetTexture("_DetailAlbedoMap", null);
                material.SetColor("_BaseColor", Color.white);
                material.DisableKeyword("_DETAIL_MULX2");
                EditorUtility.SetDirty(material);
                materials[index] = material;
            }
            return materials;
        }

        private static void ConfigureGraphicsCardMaterialRemaps(IReadOnlyList<Material> materials)
        {
            ModelImporter importer = AssetImporter.GetAtPath(s_activePaths.GraphicsFbxPath) as ModelImporter
                ?? throw new InvalidOperationException("GPU ModelImporter를 찾을 수 없습니다.");
            HashSet<string> approvedNames = new HashSet<string>(
                LabItemAssetManifest.GraphicsCardMaterialSlots,
                StringComparer.Ordinal);
            IReadOnlyDictionary<AssetImporter.SourceAssetIdentifier, Object> existing =
                importer.GetExternalObjectMap();
            AssetImporter.SourceAssetIdentifier unexpected = existing.Keys.FirstOrDefault(
                identifier => identifier.type != typeof(Material) || !approvedNames.Contains(identifier.name));
            if (unexpected.type != null)
            {
                throw new InvalidOperationException(
                    $"GPU ModelImporter 비승인 external remap: {unexpected.type}:{unexpected.name}");
            }
            foreach (AssetImporter.SourceAssetIdentifier identifier in existing.Keys.ToArray())
            {
                importer.RemoveRemap(identifier);
            }
            for (int index = 0; index < LabItemAssetManifest.GraphicsCardMaterialSlots.Count; index++)
            {
                importer.AddRemap(
                    new AssetImporter.SourceAssetIdentifier(
                        typeof(Material),
                        LabItemAssetManifest.GraphicsCardMaterialSlots[index]),
                    materials[index]);
            }
            importer.SaveAndReimport();
        }

        private static void ValidateGraphicsCardSource(IReadOnlyList<Material> materials)
        {
            string absolutePath = Path.GetFullPath(s_activePaths.GraphicsFbxPath);
            byte[] bytes = File.ReadAllBytes(absolutePath);
            string hash = ComputeSha256(absolutePath);
            if (!string.Equals(
                    hash,
                    LabItemAssetManifest.GraphicsCardNormalizedFbxSha256,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"승인되지 않은 GPU FBX SHA-256입니다: {hash}");
            }

            MatchCollection rawMatches = Regex.Matches(
                Encoding.ASCII.GetString(bytes),
                @"(?<![A-Za-z0-9_.])Material(?:\.\d{3})?(?![A-Za-z0-9_.])");
            string[] rawMaterialNames = rawMatches.Cast<Match>().Select(match => match.Value).ToArray();
            string[] approvedNames = LabItemAssetManifest.GraphicsCardMaterialSlots.ToArray();
            if (rawMaterialNames.Length != approvedNames.Length
                || rawMaterialNames.Distinct(StringComparer.Ordinal).Count() != approvedNames.Length
                || !rawMaterialNames.OrderBy(name => name, StringComparer.Ordinal)
                    .SequenceEqual(approvedNames.OrderBy(name => name, StringComparer.Ordinal)))
            {
                throw new InvalidOperationException(
                    $"GPU raw material 9종 계약 실패: [{string.Join(", ", rawMaterialNames)}]");
            }

            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(s_activePaths.GraphicsFbxPath);
            ModelImporter importer = AssetImporter.GetAtPath(s_activePaths.GraphicsFbxPath) as ModelImporter;
            IReadOnlyDictionary<AssetImporter.SourceAssetIdentifier, Object> externalMap =
                importer?.GetExternalObjectMap();
            if (externalMap == null || externalMap.Count != approvedNames.Length)
            {
                throw new InvalidOperationException(
                    $"GPU external material map 계약 실패: {externalMap?.Count ?? 0}");
            }
            for (int index = 0; index < approvedNames.Length; index++)
            {
                AssetImporter.SourceAssetIdentifier identifier =
                    new AssetImporter.SourceAssetIdentifier(typeof(Material), approvedNames[index]);
                if (!externalMap.TryGetValue(identifier, out Object mapped) || mapped != materials[index])
                {
                    throw new InvalidOperationException($"GPU SourceAssetIdentifier remap 실패: {approvedNames[index]}");
                }
            }

            Renderer[] renderers = source == null
                ? Array.Empty<Renderer>()
                : source.GetComponentsInChildren<Renderer>(true);
            IReadOnlyList<LabItemAssetManifest.GraphicsCardSlotMapping> mappings =
                LabItemAssetManifest.GraphicsCardSlotMappings;
            if (renderers.Length != 85 || mappings.Count != 85)
            {
                throw new InvalidOperationException(
                    $"GPU renderer/mapping count 계약 실패: renderers={renderers.Length}, mappings={mappings.Count}");
            }

            int mappingIndex = 0;
            foreach (Renderer renderer in renderers)
            {
                string rendererPath = GetRelativePath(source.transform, renderer.transform);
                for (int slot = 0; slot < renderer.sharedMaterials.Length; slot++)
                {
                    if (mappingIndex >= mappings.Count)
                    {
                        throw new InvalidOperationException("GPU imported slot 수가 승인된 85개를 초과했습니다.");
                    }
                    LabItemAssetManifest.GraphicsCardSlotMapping mapping = mappings[mappingIndex];
                    Material importedMaterial = renderer.sharedMaterials[slot];
                    string originalName;
                    if (importedMaterial == materials[0])
                    {
                        originalName = approvedNames[0];
                    }
                    else
                    {
                        int remappedGroup = Array.IndexOf(materials.ToArray(), importedMaterial);
                        if (remappedGroup > 0)
                        {
                            originalName = approvedNames[remappedGroup];
                        }
                        else if (string.Equals(
                                     AssetDatabase.GetAssetPath(importedMaterial),
                                     LabItemAssetManifest.GraphicsDefaultImportedMaterialPath,
                                     StringComparison.Ordinal))
                        {
                            originalName = LabItemAssetManifest.GraphicsDefaultImportedMaterialName;
                        }
                        else
                        {
                            originalName = string.Empty;
                        }
                    }
                    if (!string.Equals(rendererPath, mapping.RendererPath, StringComparison.Ordinal)
                        || slot != mapping.RendererSlot
                        || !string.Equals(originalName, mapping.OriginalMaterialName, StringComparison.Ordinal)
                        || mapping.MaterialGroup < 0
                        || mapping.MaterialGroup >= approvedNames.Length)
                    {
                        throw new InvalidOperationException(
                            $"GPU import signature 불일치 #{mappingIndex}: {rendererPath}|{slot}");
                    }
                    mappingIndex++;
                }
            }
            if (mappingIndex != mappings.Count)
            {
                throw new InvalidOperationException(
                    $"GPU imported slot 수 계약 실패: slots={mappingIndex}, mappings={mappings.Count}");
            }
        }

        private static string GetRelativePath(Transform root, Transform target)
        {
            List<string> names = new List<string>();
            for (Transform current = target; current != null && current != root; current = current.parent)
            {
                names.Insert(0, current.name);
            }
            return string.Join("/", names);
        }

        private static Dictionary<int, Material> BuildNotebookMaterials()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                ?? throw new InvalidOperationException("노트북용 URP Lit 셰이더를 찾을 수 없습니다.");
            Dictionary<int, Color> colors = new Dictionary<int, Color>
            {
                [1101] = new Color(0.025f, 0.025f, 0.035f),
                [1102] = new Color(0.035f, 0.18f, 0.72f),
            };
            Dictionary<int, Material> result = new Dictionary<int, Material>();
            foreach (KeyValuePair<int, Color> pair in colors)
            {
                string path = $"{s_activePaths.NotebookMaterialRootPath}/LabNotebook{(pair.Key == 1101 ? "Black" : "Blue")}.mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader);
                    AssetDatabase.CreateAsset(material, path);
                }
                material.shader = shader;
                material.SetColor("_BaseColor", pair.Value);
                EditorUtility.SetDirty(material);
                result.Add(pair.Key, material);
            }
            return result;
        }

        private static Dictionary<LabKeyIdentity, Material> BuildKeyMaterials()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                throw new InvalidOperationException("작은 키용 URP Lit 셰이더를 찾을 수 없습니다.");
            }

            Dictionary<LabKeyIdentity, Color> colors = new Dictionary<LabKeyIdentity, Color>
            {
                [LabKeyIdentity.SmallKeyRed] = new Color(0.75f, 0.08f, 0.06f),
                [LabKeyIdentity.SmallKeyBlue] = new Color(0.05f, 0.25f, 0.85f),
                [LabKeyIdentity.SmallKeyYellow] = new Color(0.95f, 0.65f, 0.05f),
            };
            Dictionary<LabKeyIdentity, Material> result = new Dictionary<LabKeyIdentity, Material>();
            foreach (KeyValuePair<LabKeyIdentity, Color> pair in colors)
            {
                string path = $"{s_activePaths.KeyMaterialRootPath}/Lab{pair.Key}.mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader);
                    AssetDatabase.CreateAsset(material, path);
                }

                material.shader = shader;
                material.SetColor("_BaseColor", pair.Value);
                EditorUtility.SetDirty(material);
                result.Add(pair.Key, material);
            }

            return result;
        }

        /// <summary>
        /// [기능]: 승인된 이모지 18종 전체와 각 카드의 기획 가중치로 기존 드롭 테이블을 구성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static WeightedEmojiDropTable BuildDropTable()
        {
            WeightedEmojiDropTable table = AssetDatabase.LoadAssetAtPath<WeightedEmojiDropTable>(s_activePaths.DropTablePath);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<WeightedEmojiDropTable>();
                AssetDatabase.CreateAsset(table, s_activePaths.DropTablePath);
            }

            int[] catalogIds = { 200, 201, 202, 203, 204, 205, 206, 207, 208, 209, 210, 211, 212, 213, 214, 215, 216, 217 };
            EmojiCardData[] cards = AssetDatabase.FindAssets("t:EmojiCardData", new[] { ItemDatabaseEditorSynchronizer.DataRoot })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<EmojiCardData>)
                .Where(card => card != null)
                .OrderBy(card => card.ID)
                .ToArray();
            if (!cards.Select(card => card.ID).SequenceEqual(catalogIds) || cards.Any(card => card.Weight <= 0))
            {
                throw new InvalidOperationException($"이모지 18종 카탈로그 또는 양수 가중치 계약 불일치: {cards.Length}개");
            }

            SerializedObject serialized = new SerializedObject(table);
            SerializedProperty entries = serialized.FindProperty("m_entries");
            entries.arraySize = cards.Length;
            for (int index = 0; index < cards.Length; index++)
            {
                SerializedProperty element = entries.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("m_card").objectReferenceValue = cards[index];
                element.FindPropertyRelative("m_weight").intValue = cards[index].Weight;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(table);
            return table;
        }

        /// <summary>
        /// [기능]: 기존 이름 fallback과 공통 이름 키, 연구소 물리 및 파괴 설정을 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static LabItemData BuildData(LabItemAssetManifest.Entry entry, WeightedEmojiDropTable dropTable)
        {
            string path = entry.DataPathFor(s_activePaths);
            LabItemData data = AssetDatabase.LoadAssetAtPath<LabItemData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<LabItemData>();
                AssetDatabase.CreateAsset(data, path);
            }

            SerializedObject serialized = new SerializedObject(data);
            serialized.FindProperty("m_id").intValue = entry.Id;
            serialized.FindProperty("m_itemName").stringValue = entry.DisplayName;
            serialized.FindProperty("m_itemNameKey").stringValue = $"item.{entry.Id}.name";
            serialized.FindProperty("m_itemNameTable").objectReferenceValue = AssetDatabase.LoadAssetAtPath<KoreanItemNameTable>(KoreanNamesPath);
            serialized.FindProperty("m_maxStack").intValue = 1;
            serialized.FindProperty("m_canStoreInBag").boolValue = entry.CanStoreInBag;
            serialized.FindProperty("m_bagCapacityCost").intValue = entry.CanStoreInBag ? entry.BagCapacityCost : 1;
            serialized.FindProperty("m_sellPrice").intValue = entry.CanStoreInBag ? entry.SellPrice : 0;
            serialized.FindProperty("m_gravityScale").floatValue = entry.GravityScale;
            serialized.FindProperty("m_usesCollision").boolValue = entry.UsesCollision;
            serialized.FindProperty("m_isPickable").boolValue = entry.IsPickable;
            serialized.FindProperty("m_isDestructible").boolValue = entry.IsDestructible;
            serialized.FindProperty("m_maxHealth").intValue = entry.MaxHealth;
            serialized.FindProperty("m_dropTable").objectReferenceValue = entry.DropCount > 0 ? dropTable : null;
            serialized.FindProperty("m_dropCount").intValue = entry.DropCount;
            serialized.FindProperty("m_labKeyIdentity").enumValueIndex = (int)entry.LabKeyIdentity;
            serialized.FindProperty("m_availability").enumValueIndex = (int)entry.Availability;
            serialized.FindProperty("m_isVaultReward").boolValue = entry.Availability == LabItemAvailability.AfterVaultOpened;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
            return data;
        }

        /// <summary>
        /// [기능]: ItemPickup과 파괴 가능 여부에 따른 단일 LabItemDestructible로 월드 프리팹을 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static GameObject BuildPrefab(
            LabItemAssetManifest.Entry entry,
            LabItemData data,
            Material[] graphicsMaterials,
            IReadOnlyDictionary<LabKeyIdentity, Material> keyMaterials,
            IReadOnlyDictionary<int, Material> notebookMaterials)
        {
            string sourcePath = entry.Id == 1157 ? s_activePaths.GraphicsFbxPath : entry.SourceAssetPath;
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (source == null)
            {
                throw new InvalidOperationException($"시각 원본을 GameObject로 불러올 수 없습니다: {sourcePath}");
            }

            GameObject root = new GameObject(entry.AssetName);
            try
            {
                root.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                root.transform.localScale = Vector3.one;
                root.AddComponent<NetworkObject>();
                Rigidbody body = root.AddComponent<Rigidbody>();
                body.useGravity = false;
                Type networkRigidbodyType = Type.GetType(
                    "Fusion.Addons.Physics.NetworkRigidbody3D, Fusion.Addons.Physics");
                if (networkRigidbodyType == null)
                {
                    throw new InvalidOperationException("Fusion NetworkRigidbody3D 타입을 찾을 수 없습니다.");
                }
                Component networkRigidbody = root.AddComponent(networkRigidbodyType);
                NetworkObjectGravity gravity = root.AddComponent<NetworkObjectGravity>();
                SetSerialized(gravity, "m_initialGravityScale", entry.GravityScale);
                ItemPickup pickup = root.AddComponent<ItemPickup>();
                SetReference(pickup, "m_itemData", data);

                if (entry.IsDestructible)
                {
                    root.AddComponent<LabItemDestructible>();
                }

                GameObject visual = PrefabUtility.InstantiatePrefab(source) as GameObject;
                if (visual == null)
                {
                    throw new InvalidOperationException($"시각 원본 인스턴스 생성 실패: {sourcePath}");
                }

                visual.name = "Visual";
                visual.transform.SetParent(root.transform, false);
                visual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                visual.transform.localScale = Vector3.one;
                visual.SetActive(true);
                SetReference(networkRigidbody, "_interpolationTarget", visual.transform);
                if (entry.Id == 1153)
                {
                    visual = SelectRobotHeadOnly(root.transform, visual);
                    SetReference(networkRigidbody, "_interpolationTarget", visual.transform);
                }
                RemoveSourceBehaviours(visual);
                ApplyOwnedMaterials(entry, visual, graphicsMaterials, keyMaterials, notebookMaterials);

                Bounds bounds = CalculateBounds(visual);
                float maxDimension = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                if (maxDimension <= Mathf.Epsilon)
                {
                    throw new InvalidOperationException($"시각 원본 크기가 0입니다: {entry.AssetName}");
                }
                float scaleMultiplier = entry.TargetMaxDimension / maxDimension;
                if (!float.IsFinite(entry.TargetMaxDimension)
                    || entry.TargetMaxDimension <= 0f
                    || !float.IsFinite(scaleMultiplier)
                    || scaleMultiplier < 0.01f
                    || scaleMultiplier > 100f)
                {
                    throw new InvalidOperationException(
                        $"프리팹 스케일 계약 실패: {entry.AssetName} "
                        + $"(source={maxDimension:F4}, target={entry.TargetMaxDimension:F4}, "
                        + $"multiplier={scaleMultiplier:F4})");
                }
                visual.transform.localScale *= scaleMultiplier;
                bounds = CalculateBounds(visual);
                Vector3 localBoundsCenter = root.transform.InverseTransformPoint(bounds.center);
                visual.transform.localPosition -= localBoundsCenter;
                bounds = CalculateBounds(visual);
                BoxCollider collider = root.AddComponent<BoxCollider>();
                collider.center = root.transform.InverseTransformPoint(bounds.center);
                collider.size = Vector3.Max(bounds.size, Vector3.one * 0.01f);
                collider.isTrigger = !entry.UsesCollision;

                string path = entry.PrefabPathFor(s_activePaths);
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                if (prefab == null)
                {
                    throw new InvalidOperationException($"프리팹 저장 실패: {path}");
                }

                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    throw new InvalidOperationException($"저장된 프리팹 로드 실패: {path}");
                }

                AssetDatabase.SetLabels(prefab, new[] { "FusionPrefab" });
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static GameObject SelectRobotHeadOnly(Transform wrapper, GameObject fullKit)
        {
            Transform sourceHead = fullKit.transform.Find(LabItemAssetManifest.RobotHeadChildPath);
            if (sourceHead == null || sourceHead.GetComponentsInChildren<Renderer>(true).Length != 1)
            {
                throw new InvalidOperationException(
                    $"RobotHead exact child 계약 실패: {LabItemAssetManifest.RobotHeadChildPath}");
            }
            Renderer sourceRenderer = sourceHead.GetComponentInChildren<Renderer>(true);
            if (sourceRenderer.sharedMaterials.Length != 1
                || sourceRenderer.sharedMaterials[0] == null
                || sourceRenderer.sharedMaterials[0].name != "mat13")
            {
                throw new InvalidOperationException("RobotHead는 노란 mat13 단일 renderer여야 합니다.");
            }
            GameObject head = Object.Instantiate(sourceHead.gameObject);
            head.name = "Visual";
            head.transform.SetParent(wrapper, false);
            head.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            head.transform.localScale = Vector3.one;
            Object.DestroyImmediate(fullKit);
            return head;
        }

        private static void RemoveSourceBehaviours(GameObject visual)
        {
            foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(collider);
            }
            foreach (Rigidbody body in visual.GetComponentsInChildren<Rigidbody>(true))
            {
                Object.DestroyImmediate(body);
            }
            foreach (Camera camera in visual.GetComponentsInChildren<Camera>(true))
            {
                Object.DestroyImmediate(camera.gameObject);
            }
            foreach (Light light in visual.GetComponentsInChildren<Light>(true))
            {
                Object.DestroyImmediate(light.gameObject);
            }
            foreach (MonoBehaviour behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
            {
                Object.DestroyImmediate(behaviour);
            }
        }

        private static void ApplyOwnedMaterials(
            LabItemAssetManifest.Entry entry,
            GameObject visual,
            Material[] graphicsMaterials,
            IReadOnlyDictionary<LabKeyIdentity, Material> keyMaterials,
            IReadOnlyDictionary<int, Material> notebookMaterials)
        {
            if (entry.Id == 1157)
            {
                Renderer[] gpuRenderers = visual.GetComponentsInChildren<Renderer>(true);
                IReadOnlyList<LabItemAssetManifest.GraphicsCardSlotMapping> mappings =
                    LabItemAssetManifest.GraphicsCardSlotMappings;
                HashSet<int> observedGroups = new HashSet<int>();
                int mappingIndex = 0;
                foreach (Renderer renderer in gpuRenderers)
                {
                    string rendererPath = GetRelativePath(visual.transform, renderer.transform);
                    Material[] sourceSlots = renderer.sharedMaterials;
                    Material[] mappedSlots = new Material[sourceSlots.Length];
                    for (int index = 0; index < sourceSlots.Length; index++)
                    {
                        if (mappingIndex >= mappings.Count)
                        {
                            throw new InvalidOperationException("GPU prefab slot 수가 승인된 mapping을 초과했습니다.");
                        }
                        LabItemAssetManifest.GraphicsCardSlotMapping mapping = mappings[mappingIndex];
                        if (!string.Equals(rendererPath, mapping.RendererPath, StringComparison.Ordinal)
                            || index != mapping.RendererSlot)
                        {
                            throw new InvalidOperationException(
                                $"GPU prefab signature 불일치 #{mappingIndex}: {rendererPath}|{index}");
                        }
                        mappedSlots[index] = graphicsMaterials[mapping.MaterialGroup];
                        observedGroups.Add(mapping.MaterialGroup);
                        mappingIndex++;
                    }
                    renderer.sharedMaterials = mappedSlots;
                }
                if (gpuRenderers.Length != 85 || mappingIndex != mappings.Count || observedGroups.Count != 9)
                {
                    throw new InvalidOperationException(
                        $"GPU explicit mapping 계약 실패: renderers={gpuRenderers.Length}, " +
                        $"slots={mappingIndex}, groups={observedGroups.Count}");
                }
                return;
            }

            Material owned = notebookMaterials.TryGetValue(entry.Id, out Material notebookMaterial)
                ? notebookMaterial
                : keyMaterials.TryGetValue(entry.LabKeyIdentity, out Material keyMaterial) ? keyMaterial : null;
            if (owned == null)
            {
                return;
            }

            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                throw new InvalidOperationException($"재질을 적용할 Renderer가 없습니다: {entry.AssetName}");
            }
            foreach (Renderer renderer in renderers)
            {
                renderer.sharedMaterials = Enumerable.Repeat(owned, Math.Max(1, renderer.sharedMaterials.Length)).ToArray();
            }
        }

        private static Sprite BuildIcon(LabItemAssetManifest.Entry entry, GameObject prefab)
        {
            const int size = 256;
            PreviewRenderUtility preview = new PreviewRenderUtility();
            Texture2D texture = null;
            GameObject instance = null;
            try
            {
                instance = Object.Instantiate(prefab);
                foreach (MonoBehaviour behaviour in instance.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    behaviour.enabled = false;
                }

                Bounds bounds = CalculateBounds(instance);
                instance.transform.position -= bounds.center;
                preview.AddSingleGO(instance);
                preview.ambientColor = new Color(0.45f, 0.45f, 0.45f, 1f);
                Camera camera = preview.camera;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0f, 1f, 0f, 1f);
                camera.orthographic = true;
                camera.orthographicSize = Mathf.Max(0.05f, bounds.extents.magnitude * 1.5f);
                camera.nearClipPlane = 0.01f;
                camera.farClipPlane = 1000f;
                Vector3 direction = new Vector3(1f, 0.75f, -1f).normalized;
                camera.transform.position = direction * Mathf.Max(2f, bounds.extents.magnitude * 4f);
                camera.transform.LookAt(Vector3.zero);

                preview.lights[0].intensity = 1.2f;
                preview.lights[0].transform.rotation = Quaternion.Euler(40f, -35f, 0f);
                preview.lights[1].intensity = 0.35f;
                preview.BeginStaticPreview(new Rect(0, 0, size, size));
                preview.Render(true, false);
                texture = preview.EndStaticPreview();
                Texture2D transparentTexture = MakeChromaBackgroundTransparent(texture);
                Object.DestroyImmediate(texture);
                texture = transparentTexture;
                ValidateIconPixels(texture, entry.AssetName);

                string iconPath = entry.IconPathFor(s_activePaths);
                File.WriteAllBytes(iconPath, texture.EncodeToPNG());
                AssetDatabase.ImportAsset(iconPath, ImportAssetOptions.ForceSynchronousImport);
                TextureImporter importer = AssetImporter.GetAtPath(iconPath) as TextureImporter;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
                Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(iconPath).OfType<Sprite>().FirstOrDefault();
                if (sprite == null)
                {
                    throw new InvalidOperationException($"아이콘 Sprite 임포트 실패: {iconPath}");
                }
                return sprite;
            }
            finally
            {
                preview.Cleanup();
                if (texture != null) Object.DestroyImmediate(texture);
            }
        }

        private static void QueueMeshesForPreview(PreviewRenderUtility preview, GameObject instance, Vector3 center)
        {
            Matrix4x4 centerAtOrigin = Matrix4x4.Translate(-center);
            int meshCount = 0;
            foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>(true))
            {
                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                if (filter.sharedMesh == null || renderer == null || renderer.sharedMaterials.Length == 0)
                {
                    continue;
                }
                Material[] materials = renderer.sharedMaterials;
                for (int subMesh = 0; subMesh < filter.sharedMesh.subMeshCount; subMesh++)
                {
                    Material material = materials[Math.Min(subMesh, materials.Length - 1)];
                    if (material != null)
                    {
                        preview.DrawMesh(
                            filter.sharedMesh,
                            centerAtOrigin * filter.transform.localToWorldMatrix,
                            material,
                            subMesh);
                    }
                }
                meshCount++;
            }
            foreach (SkinnedMeshRenderer renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.sharedMesh == null || renderer.sharedMaterials.Length == 0)
                {
                    continue;
                }
                Material[] materials = renderer.sharedMaterials;
                for (int subMesh = 0; subMesh < renderer.sharedMesh.subMeshCount; subMesh++)
                {
                    Material material = materials[Math.Min(subMesh, materials.Length - 1)];
                    if (material != null)
                    {
                        preview.DrawMesh(
                            renderer.sharedMesh,
                            centerAtOrigin * renderer.transform.localToWorldMatrix,
                            material,
                            subMesh);
                    }
                }
                meshCount++;
            }
            if (meshCount == 0)
            {
                throw new InvalidOperationException($"아이콘 렌더 메시가 없습니다: {instance.name}");
            }
        }

        private static Texture2D MakeChromaBackgroundTransparent(Texture2D texture)
        {
            Color32[] pixels = texture.GetPixels32();
            int width = texture.width;
            int height = texture.height;
            Color32 background = pixels[0];
            bool[] visited = new bool[pixels.Length];
            Queue<int> pending = new Queue<int>();
            for (int x = 0; x < width; x++)
            {
                pending.Enqueue(x);
                pending.Enqueue((height - 1) * width + x);
            }
            for (int y = 0; y < height; y++)
            {
                pending.Enqueue(y * width);
                pending.Enqueue(y * width + width - 1);
            }

            while (pending.Count > 0)
            {
                int index = pending.Dequeue();
                if (index < 0 || index >= pixels.Length || visited[index])
                {
                    continue;
                }
                visited[index] = true;
                Color32 pixel = pixels[index];
                if (Math.Abs(pixel.r - background.r) > 12
                    || Math.Abs(pixel.g - background.g) > 12
                    || Math.Abs(pixel.b - background.b) > 12)
                {
                    continue;
                }

                pixel.a = 0;
                pixels[index] = pixel;
                int x = index % width;
                int y = index / width;
                if (x > 0) pending.Enqueue(index - 1);
                if (x + 1 < width) pending.Enqueue(index + 1);
                if (y > 0) pending.Enqueue(index - width);
                if (y + 1 < height) pending.Enqueue(index + width);
            }
            Texture2D result = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            result.SetPixels32(pixels);
            result.Apply(false, false);
            return result;
        }

        private static void ValidateIconPixels(Texture2D texture, string assetName)
        {
            Color32[] pixels = texture.GetPixels32();
            bool anyOpaque = pixels.Any(pixel => pixel.a > 16);
            bool anyTransparent = pixels.Any(pixel => pixel.a < 240);
            int opaqueCount = pixels.Count(pixel => pixel.a > 16);
            int transparentCount = pixels.Count(pixel => pixel.a < 240);
            bool edgeOpaque = false;
            int size = texture.width;
            for (int index = 0; index < size; index++)
            {
                edgeOpaque |= pixels[index].a > 16;
                edgeOpaque |= pixels[(size - 1) * size + index].a > 16;
                edgeOpaque |= pixels[index * size].a > 16;
                edgeOpaque |= pixels[index * size + size - 1].a > 16;
            }
            if (!anyOpaque || !anyTransparent || edgeOpaque)
            {
                Color32 first = pixels[0];
                Color32 center = pixels[pixels.Length / 2];
                throw new InvalidOperationException(
                    $"아이콘 픽셀 계약 실패: {assetName} (opaque={opaqueCount}, transparent={transparentCount}, edge={edgeOpaque}, first={first}, center={center})");
            }
        }

        private static Bounds CalculateBounds(GameObject target)
        {
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                throw new InvalidOperationException($"Renderer bounds를 계산할 수 없습니다: {target.name}");
            }
            Bounds bounds = renderers[0].bounds;
            for (int index = 1; index < renderers.Length; index++)
            {
                bounds.Encapsulate(renderers[index].bounds);
            }
            return bounds;
        }

        /// <summary>
        /// [기능]: 생성 자산의 단일 파괴 인터페이스, 공격 횟수 및 기존 시각 계약을 확인합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void ValidateGeneratedAssets()
        {
            HashSet<int> ids = new HashSet<int>();
            foreach (LabItemAssetManifest.Entry entry in LabItemAssetManifest.Entries)
            {
                LabItemData data = AssetDatabase.LoadAssetAtPath<LabItemData>(entry.DataPathFor(s_activePaths));
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(entry.PrefabPathFor(s_activePaths));
                Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>(entry.IconPathFor(s_activePaths));
                if (data == null || prefab == null || icon == null || !ids.Add(data.ID))
                {
                    throw new InvalidOperationException(
                        $"생성 자산 또는 ID 계약 실패: {entry.AssetName} "
                        + $"(data={data != null}, prefab={prefab != null}, icon={icon != null}, id={(data == null ? -1 : data.ID)})");
                }
                int destructibleCount = prefab.GetComponentsInChildren<MonoBehaviour>(true).Count(component => component is IDestructible);
                if (data.WorldPrefab != prefab || data.Icon != icon
                    || prefab.GetComponent<NetworkObject>() == null
                    || prefab.GetComponent<Rigidbody>() == null
                    || prefab.GetComponent("NetworkRigidbody3D") == null
                    || prefab.GetComponent<NetworkObjectGravity>() == null
                    || prefab.GetComponent<ItemPickup>() == null
                    || prefab.GetComponent<InteractableProp>() != null
                    || destructibleCount != (entry.IsDestructible ? 1 : 0)
                    || (entry.IsDestructible && prefab.GetComponent<LabItemDestructible>() == null)
                    || prefab.GetComponent<Collider>() == null
                    || !AssetDatabase.GetLabels(prefab).Contains("FusionPrefab"))
                {
                    throw new InvalidOperationException($"프리팹 계약 실패: {entry.AssetName}");
                }
                if (data.HitsToDestroy != entry.HitsToDestroy)
                {
                    throw new InvalidOperationException($"공격 횟수 계약 실패: {entry.AssetName}");
                }
                Bounds bounds = CalculateBounds(prefab);
                float maxDimension = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                if (Mathf.Abs(maxDimension - entry.TargetMaxDimension) > 0.01f)
                {
                    throw new InvalidOperationException(
                        $"프리팹 목표 크기 계약 실패: {entry.AssetName} "
                        + $"(actual={maxDimension:F4}, target={entry.TargetMaxDimension:F4})");
                }
                BoxCollider boxCollider = prefab.GetComponent<BoxCollider>();
                float centerTolerance = Mathf.Max(0.01f, entry.TargetMaxDimension * 0.05f);
                Vector3 localBoundsCenter = prefab.transform.InverseTransformPoint(bounds.center);
                if (localBoundsCenter.magnitude > centerTolerance
                    || boxCollider.center.magnitude > centerTolerance)
                {
                    throw new InvalidOperationException(
                        $"프리팹 원점 중심 계약 실패: {entry.AssetName} "
                        + $"(bounds={localBoundsCenter.magnitude:F4}, "
                        + $"collider={boxCollider.center.magnitude:F4}, tolerance={centerTolerance:F4})");
                }
            }

            Material[] graphicsMaterials = AssetDatabase.LoadAllAssetsAtPath(s_activePaths.GraphicsMaterialPath)
                .OfType<Material>()
                .ToArray();
            string[] expectedMaterialNames = LabItemAssetManifest.GraphicsCardMaterialSlots
                .Select(name => $"LabGraphicsCard_{name}")
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
            if (graphicsMaterials.Length != 9
                || !graphicsMaterials.Select(material => material.name)
                    .OrderBy(name => name, StringComparer.Ordinal)
                    .SequenceEqual(expectedMaterialNames))
            {
                throw new InvalidOperationException(
                    $"GPU 단일 material asset/subasset 계약 실패: {graphicsMaterials.Length}");
            }
        }

        private static void ValidateOwnedRoots()
        {
            HashSet<string> expected = new HashSet<string>(
                LabItemAssetManifest.Entries.Select(entry => entry.DataPath)
                    .Concat(LabItemAssetManifest.Entries.Select(entry => entry.PrefabPath))
                    .Concat(LabItemAssetManifest.Entries.Select(entry => entry.IconPath))
                    .Concat(new[]
                    {
                        DropTablePath,
                        GraphicsFbxPath,
                        GraphicsBasePath,
                        GraphicsDetailPath,
                        GraphicsMaterialPath,
                        $"{KeyMaterialRoot}/LabSmallKeyRed.mat",
                        $"{KeyMaterialRoot}/LabSmallKeyBlue.mat",
                        $"{KeyMaterialRoot}/LabSmallKeyYellow.mat",
                        $"{NotebookMaterialRoot}/LabNotebookBlack.mat",
                        $"{NotebookMaterialRoot}/LabNotebookBlue.mat",
                    }),
                StringComparer.Ordinal);
            string[] actual = BuildPaths.Project.WritableRoots
                .Where(Directory.Exists)
                .SelectMany(root => Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                .Select(path => path.Replace('\\', '/'))
                .Where(path => !path.EndsWith(".meta", StringComparison.Ordinal))
                .ToArray();
            string[] unexpected = actual.Where(path => !expected.Contains(path)).OrderBy(path => path).ToArray();
            string[] missing = expected.Where(path => !File.Exists(path)).OrderBy(path => path).ToArray();
            if (unexpected.Length != 0 || missing.Length != 0)
            {
                throw new InvalidOperationException(
                    $"연구소 owned root stale asset 계약 실패. unexpected=[{string.Join(", ", unexpected)}], " +
                    $"missing=[{string.Join(", ", missing)}]");
            }
        }

        private static void SetSerialized(Object target, string field, float value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field)
                ?? throw new InvalidOperationException($"직렬화 필드를 찾을 수 없습니다: {target.GetType().Name}.{field}");
            property.floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerialized(Object target, string field, bool value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field)
                ?? throw new InvalidOperationException($"직렬화 필드를 찾을 수 없습니다: {target.GetType().Name}.{field}");
            property.boolValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerialized(Object target, string field, string value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field)
                ?? throw new InvalidOperationException($"직렬화 필드를 찾을 수 없습니다: {target.GetType().Name}.{field}");
            property.stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetReference(Object target, string field, Object value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field)
                ?? throw new InvalidOperationException($"직렬화 필드를 찾을 수 없습니다: {target.GetType().Name}.{field}");
            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolders(IEnumerable<string> folders)
        {
            foreach (string folder in folders)
            {
                string current = "Assets";
                foreach (string segment in folder.Substring("Assets/".Length).Split('/'))
                {
                    string next = current + "/" + segment;
                    if (!AssetDatabase.IsValidFolder(next))
                    {
                        AssetDatabase.CreateFolder(current, segment);
                    }
                    current = next;
                }
            }
        }

        private sealed class AssetSnapshot
        {
            private readonly Dictionary<string, byte[]> m_files;
            private readonly HashSet<string> m_existingFolders;
            private readonly string[] m_targets;

            private AssetSnapshot(
                Dictionary<string, byte[]> files,
                HashSet<string> existingFolders,
                string[] targets)
            {
                m_files = files;
                m_existingFolders = existingFolders;
                m_targets = targets;
            }

            public static AssetSnapshot Capture(BuildPaths paths)
            {
                string[] targets = paths.WritableRoots
                    .Concat(new[] { paths.DatabasePath })
                    .ToArray();
                Dictionary<string, byte[]> files = new Dictionary<string, byte[]>();
                HashSet<string> existingFolders = new HashSet<string>();
                foreach (string root in paths.WritableRoots)
                {
                    string folder = root;
                    while (!string.IsNullOrEmpty(folder) && folder.StartsWith("Assets", StringComparison.Ordinal))
                    {
                        if (Directory.Exists(folder))
                        {
                            existingFolders.Add(folder);
                            CaptureFile(folder + ".meta", files);
                        }
                        folder = Path.GetDirectoryName(folder)?.Replace('\\', '/');
                    }
                }
                foreach (string target in targets)
                {
                    if (File.Exists(target))
                    {
                        CaptureFile(target, files);
                        CaptureFile(target + ".meta", files);
                    }
                    else if (Directory.Exists(target))
                    {
                        foreach (string file in Directory.GetFiles(target, "*", SearchOption.AllDirectories))
                        {
                            CaptureFile(file, files);
                        }
                        CaptureFile(target + ".meta", files);
                    }
                }
                return new AssetSnapshot(files, existingFolders, targets);
            }

            public void Restore(BuildPaths paths)
            {
                AssetDatabase.StartAssetEditing();
                try
                {
                    foreach (string target in m_targets.OrderByDescending(path => path.Length))
                    {
                        if (AssetDatabase.IsValidFolder(target)
                            || File.Exists(target)
                            || File.Exists(target + ".meta"))
                        {
                            AssetDatabase.DeleteAsset(target);
                        }
                    }

                    foreach (KeyValuePair<string, byte[]> file in m_files)
                    {
                        string parent = Path.GetDirectoryName(file.Key);
                        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                        File.WriteAllBytes(file.Key, file.Value);
                    }

                    IEnumerable<string> parents = paths.WritableRoots
                        .SelectMany(root => EnumerateParents(root))
                        .Distinct()
                        .OrderByDescending(path => path.Count(character => character == '/'));
                    foreach (string folder in parents)
                    {
                        if (!m_existingFolders.Contains(folder) && AssetDatabase.IsValidFolder(folder))
                        {
                            AssetDatabase.DeleteAsset(folder);
                        }
                    }
                }
                finally
                {
                    AssetDatabase.StopAssetEditing();
                }
            }

            private static void CaptureFile(string path, IDictionary<string, byte[]> files)
            {
                if (File.Exists(path))
                {
                    files[path] = File.ReadAllBytes(path);
                }
            }

            private static IEnumerable<string> EnumerateParents(string path)
            {
                string current = path;
                while (!string.IsNullOrEmpty(current) && current != "Assets")
                {
                    yield return current;
                    current = Path.GetDirectoryName(current)?.Replace('\\', '/');
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Fusion;
using GW_Devpirot.Items;
using GW_Devpirot.Items.Lab;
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
            }

            public static BuildPaths Project { get; } = new BuildPaths(
                "Assets/_Game/Data/Items/Lab",
                "Assets/_Game/Prefabs/Items/Lab",
                "Assets/_Game/Art_2D/ItemIcons/Lab",
                GraphicsRoot,
                KeyMaterialRoot,
                NotebookMaterialRoot,
                null,
                FailurePoint.None);

            public string DataRoot { get; }
            public string PrefabRoot { get; }
            public string IconRoot { get; }
            public string GraphicsRootPath { get; }
            public string KeyMaterialRootPath { get; }
            public string NotebookMaterialRootPath { get; }
            public string SourceOverride { get; }
            public FailurePoint InjectFailureAt { get; }
            public string[] WritableRoots => new[]
                { DataRoot, PrefabRoot, IconRoot, GraphicsRootPath, KeyMaterialRootPath, NotebookMaterialRootPath };

            private BuildPaths(
                string dataRoot,
                string prefabRoot,
                string iconRoot,
                string graphicsRoot,
                string keyMaterialRoot,
                string notebookMaterialRoot,
                string sourceOverride,
                FailurePoint injectFailureAt)
            {
                DataRoot = dataRoot;
                PrefabRoot = prefabRoot;
                IconRoot = iconRoot;
                GraphicsRootPath = graphicsRoot;
                KeyMaterialRootPath = keyMaterialRoot;
                NotebookMaterialRootPath = notebookMaterialRoot;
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
                    sourceOverride,
                    injectFailureAt);
        }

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

        public static BuildResult Build(BuildPaths paths)
        {
            if (paths == null)
            {
                return new BuildResult(false, "출력 경로가 null입니다.");
            }

            string sourceError = ValidateSources(paths);
            if (!string.IsNullOrEmpty(sourceError))
            {
                return new BuildResult(false, sourceError);
            }

            AssetSnapshot snapshot = AssetSnapshot.Capture(paths);
            try
            {
                EnsureFolders(paths.WritableRoots);
                ThrowIfInjected(paths, BuildPaths.FailurePoint.AfterFolders);
                if (!ReferenceEquals(paths, BuildPaths.Project))
                {
                    BuildIsolatedContract(paths);
                    return new BuildResult(true, string.Empty);
                }
                ExtractGraphicsCard();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                ValidateGraphicsCardSource();

                Material[] graphicsMaterials = BuildGraphicsMaterials();
                Dictionary<LabKeyIdentity, Material> keyMaterials = BuildKeyMaterials();
                Dictionary<int, Material> notebookMaterials = BuildNotebookMaterials();
                WeightedEmojiDropTable dropTable = BuildDropTable();

                foreach (LabItemAssetManifest.Entry entry in LabItemAssetManifest.Entries)
                {
                    LabItemData data = BuildData(entry, dropTable);
                    GameObject prefab = BuildPrefab(
                        entry, data, graphicsMaterials, keyMaterials, notebookMaterials);
                    Sprite icon = BuildIcon(entry, prefab);
                    SetReference(data, "m_icon", icon);
                    SetReference(data, "m_worldItemPrefab", prefab);
                    EditorUtility.SetDirty(data);
                }

                ValidateGeneratedAssets();
                ItemDatabaseSyncResult databaseResult = ItemDatabaseEditorSynchronizer.SynchronizeProjectDatabase();
                if (!databaseResult.IsValid)
                {
                    throw new InvalidOperationException(databaseResult.Error);
                }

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
        }

        private static void BuildIsolatedContract(BuildPaths paths)
        {
            string manifestPath = paths.DataRoot + "/LabBuilderManifest.txt";
            WriteDeterministicAsset(
                manifestPath,
                string.Join("\n", LabItemAssetManifest.Entries.Select(entry => $"{entry.Id}:{entry.AssetName}")));
            ThrowIfInjected(paths, BuildPaths.FailurePoint.AfterFirstAsset);
            WriteDeterministicAsset(
                paths.PrefabRoot + "/LabBuilderPrefabPaths.txt",
                string.Join("\n", LabItemAssetManifest.Entries.Select(entry => entry.PrefabPath)));
            WriteDeterministicAsset(
                paths.IconRoot + "/LabBuilderIconPaths.txt",
                string.Join("\n", LabItemAssetManifest.Entries.Select(entry => entry.IconPath)));
            ThrowIfInjected(paths, BuildPaths.FailurePoint.BeforeDatabaseSave);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        private static void WriteDeterministicAsset(string path, string contents)
        {
            if (File.Exists(path) && File.ReadAllText(path) == contents)
            {
                return;
            }
            File.WriteAllText(path, contents);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        private static void ThrowIfInjected(BuildPaths paths, BuildPaths.FailurePoint point)
        {
            if (paths.InjectFailureAt == point)
            {
                throw new InvalidOperationException($"Lab builder injected failure: {point}");
            }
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
            string tempRoot = Path.Combine(Path.GetTempPath(), "GW_Devpirot_LabGpu_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);
            try
            {
                ProcessStartInfo info = new ProcessStartInfo
                {
                    FileName = "/usr/bin/bsdtar",
                    Arguments = $"-xf \"{Path.GetFullPath(archivePath)}\" -C \"{tempRoot}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                };
                using Process process = Process.Start(info);
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException($"GPU RAR 압축 해제 실패: {process.StandardError.ReadToEnd()}");
                }

                string[] fbxFiles = Directory.GetFiles(tempRoot, "*.fbx", SearchOption.AllDirectories);
                string[] pngFiles = Directory.GetFiles(tempRoot, "*.png", SearchOption.AllDirectories);
                if (fbxFiles.Length != 1 || pngFiles.Length != 2)
                {
                    throw new InvalidOperationException($"GPU RAR 구성 오류: FBX {fbxFiles.Length}, PNG {pngFiles.Length}");
                }

                pngFiles = pngFiles.OrderBy(path => new FileInfo(path).Length).ToArray();
                File.Copy(fbxFiles[0], GraphicsFbxPath, true);
                File.Copy(pngFiles[1], GraphicsBasePath, true);
                File.Copy(pngFiles[0], GraphicsDetailPath, true);
            }
            finally
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, true);
                }
            }
        }

        private static Material[] BuildGraphicsMaterials()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                throw new InvalidOperationException("Universal Render Pipeline/Lit 셰이더를 찾을 수 없습니다.");
            }

            Texture2D baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(GraphicsBasePath);
            Texture2D detailMap = AssetDatabase.LoadAssetAtPath<Texture2D>(GraphicsDetailPath);
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(GraphicsFbxPath);
            if (baseMap == null || detailMap == null || fbx == null)
            {
                throw new InvalidOperationException("GPU FBX 또는 두 텍스처 임포트에 실패했습니다.");
            }

            if (LabItemAssetManifest.GraphicsCardMaterialSlots.Count != 9)
            {
                throw new InvalidOperationException("GPU material slot manifest는 정확히 9개여야 합니다.");
            }

            Material[] materials = new Material[9];
            for (int index = 0; index < materials.Length; index++)
            {
                string path = index == 0
                    ? GraphicsMaterialPath
                    : $"{GraphicsRoot}/LabGraphicsCard_Slot{index:00}.mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader);
                    AssetDatabase.CreateAsset(material, path);
                }
                material.shader = shader;
                if (!material.HasProperty("_BaseMap") || !material.HasProperty("_DetailAlbedoMap"))
                {
                    throw new InvalidOperationException($"GPU slot {index} 두 텍스처 입력을 찾을 수 없습니다.");
                }
                material.name = $"LabGraphicsCard_{LabItemAssetManifest.GraphicsCardMaterialSlots[index]}";
                material.SetTexture("_BaseMap", baseMap);
                material.SetTexture("_DetailAlbedoMap", detailMap);
                material.SetColor("_BaseColor", index % 3 == 0
                    ? Color.white
                    : index % 3 == 1 ? new Color(0.35f, 0.38f, 0.42f) : new Color(0.08f, 0.1f, 0.12f));
                material.EnableKeyword("_DETAIL_MULX2");
                EditorUtility.SetDirty(material);
                materials[index] = material;
            }
            return materials;
        }

        private static void ValidateGraphicsCardSource()
        {
            string absolutePath = Path.GetFullPath(GraphicsFbxPath);
            byte[] bytes = File.ReadAllBytes(absolutePath);
            string hash;
            using (SHA256 sha256 = SHA256.Create())
            {
                hash = BitConverter.ToString(sha256.ComputeHash(bytes))
                    .Replace("-", string.Empty)
                    .ToLowerInvariant();
            }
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

            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(GraphicsFbxPath);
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
                    if (!string.Equals(rendererPath, mapping.RendererPath, StringComparison.Ordinal)
                        || slot != mapping.RendererSlot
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
                string path = $"{NotebookMaterialRoot}/LabNotebook{(pair.Key == 1101 ? "Black" : "Blue")}.mat";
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
                string path = $"{KeyMaterialRoot}/Lab{pair.Key}.mat";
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

        private static WeightedEmojiDropTable BuildDropTable()
        {
            WeightedEmojiDropTable table = AssetDatabase.LoadAssetAtPath<WeightedEmojiDropTable>(DropTablePath);
            if (table == null)
            {
                table = ScriptableObject.CreateInstance<WeightedEmojiDropTable>();
                AssetDatabase.CreateAsset(table, DropTablePath);
            }

            EmojiCardData[] cards = AssetDatabase.FindAssets("t:EmojiCardData", new[] { ItemDatabaseEditorSynchronizer.DataRoot })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<EmojiCardData>)
                .Where(card => card != null && card.ID >= 200 && card.ID <= 213)
                .OrderBy(card => card.ID)
                .ToArray();
            if (cards.Length != 14 || cards.Select(card => card.ID).Distinct().Count() != 14)
            {
                throw new InvalidOperationException($"이모지 카드 ID 200~213 계약 불일치: {cards.Length}개");
            }

            SerializedObject serialized = new SerializedObject(table);
            SerializedProperty entries = serialized.FindProperty("m_entries");
            entries.arraySize = cards.Length;
            for (int index = 0; index < cards.Length; index++)
            {
                SerializedProperty element = entries.GetArrayElementAtIndex(index);
                element.FindPropertyRelative("m_card").objectReferenceValue = cards[index];
                element.FindPropertyRelative("m_weight").intValue = 1;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(table);
            return table;
        }

        private static LabItemData BuildData(LabItemAssetManifest.Entry entry, WeightedEmojiDropTable dropTable)
        {
            string path = $"{BuildPaths.Project.DataRoot}/{entry.AssetName}.asset";
            LabItemData data = AssetDatabase.LoadAssetAtPath<LabItemData>(path);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<LabItemData>();
                AssetDatabase.CreateAsset(data, path);
            }

            SerializedObject serialized = new SerializedObject(data);
            serialized.FindProperty("m_id").intValue = entry.Id;
            serialized.FindProperty("m_itemName").stringValue = entry.DisplayName;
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

        private static GameObject BuildPrefab(
            LabItemAssetManifest.Entry entry,
            LabItemData data,
            Material[] graphicsMaterials,
            IReadOnlyDictionary<LabKeyIdentity, Material> keyMaterials,
            IReadOnlyDictionary<int, Material> notebookMaterials)
        {
            string sourcePath = entry.Id == 1157 ? GraphicsFbxPath : entry.SourceAssetPath;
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
                root.AddComponent(networkRigidbodyType);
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
                if (entry.Id == 1153)
                {
                    visual = SelectRobotHeadOnly(root.transform, visual);
                }
                RemoveSourceBehaviours(visual);
                ApplyOwnedMaterials(entry, visual, graphicsMaterials, keyMaterials, notebookMaterials);

                Bounds bounds = CalculateBounds(visual);
                BoxCollider collider = root.AddComponent<BoxCollider>();
                collider.center = root.transform.InverseTransformPoint(bounds.center);
                collider.size = Vector3.Max(bounds.size, Vector3.one * 0.01f);
                collider.isTrigger = !entry.UsesCollision;

                string path = $"{BuildPaths.Project.PrefabRoot}/{entry.AssetName}.prefab";
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
                if (prefab == null)
                {
                    throw new InvalidOperationException($"프리팹 저장 실패: {path}");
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

                string iconPath = $"{BuildPaths.Project.IconRoot}/{entry.AssetName}.png";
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

        private static void ValidateGeneratedAssets()
        {
            HashSet<int> ids = new HashSet<int>();
            foreach (LabItemAssetManifest.Entry entry in LabItemAssetManifest.Entries)
            {
                LabItemData data = AssetDatabase.LoadAssetAtPath<LabItemData>(entry.DataPath);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(entry.PrefabPath);
                Sprite icon = AssetDatabase.LoadAssetAtPath<Sprite>(entry.IconPath);
                if (data == null || prefab == null || icon == null || !ids.Add(data.ID))
                {
                    throw new InvalidOperationException(
                        $"생성 자산 또는 ID 계약 실패: {entry.AssetName} "
                        + $"(data={data != null}, prefab={prefab != null}, icon={icon != null}, id={(data == null ? -1 : data.ID)})");
                }
                if (data.WorldPrefab != prefab || data.Icon != icon
                    || prefab.GetComponent<NetworkObject>() == null
                    || prefab.GetComponent<Rigidbody>() == null
                    || prefab.GetComponent("NetworkRigidbody3D") == null
                    || prefab.GetComponent<NetworkObjectGravity>() == null
                    || prefab.GetComponent<ItemPickup>() == null
                    || prefab.GetComponent<Collider>() == null
                    || !AssetDatabase.GetLabels(prefab).Contains("FusionPrefab"))
                {
                    throw new InvalidOperationException($"프리팹 계약 실패: {entry.AssetName}");
                }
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

            private AssetSnapshot(Dictionary<string, byte[]> files, HashSet<string> existingFolders)
            {
                m_files = files;
                m_existingFolders = existingFolders;
            }

            public static AssetSnapshot Capture(BuildPaths paths)
            {
                string[] targets = paths.WritableRoots
                    .Concat(new[] { ItemDatabaseEditorSynchronizer.DatabasePath })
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
                        }
                        folder = Path.GetDirectoryName(folder)?.Replace('\\', '/');
                    }
                }
                foreach (string target in targets)
                {
                    if (File.Exists(target))
                    {
                        files[target] = File.ReadAllBytes(target);
                        if (File.Exists(target + ".meta")) files[target + ".meta"] = File.ReadAllBytes(target + ".meta");
                    }
                    else if (Directory.Exists(target))
                    {
                        foreach (string file in Directory.GetFiles(target, "*", SearchOption.AllDirectories))
                        {
                            files[file] = File.ReadAllBytes(file);
                        }
                        if (File.Exists(target + ".meta")) files[target + ".meta"] = File.ReadAllBytes(target + ".meta");
                    }
                }
                return new AssetSnapshot(files, existingFolders);
            }

            public void Restore(BuildPaths paths)
            {
                foreach (string root in paths.WritableRoots.OrderByDescending(path => path.Length))
                {
                    if (AssetDatabase.IsValidFolder(root))
                    {
                        AssetDatabase.DeleteAsset(root);
                    }
                    else if (File.Exists(root))
                    {
                        AssetDatabase.DeleteAsset(root);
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

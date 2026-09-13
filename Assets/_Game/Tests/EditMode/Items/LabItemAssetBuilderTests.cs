using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GW_Devpirot.Editor.Items;
using GW_Devpirot.Editor.Items.Lab;
using GW_Devpirot.Items;
using GW_Devpirot.Items.Lab;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GW_Devpirot.Tests.Items
{
    public sealed class LabItemAssetBuilderTests
    {
        [Test]
        public void Manifest_HasTwentyOneUniqueIdsAndPaths()
        {
            Assert.That(LabItemAssetManifest.Entries.Count, Is.EqualTo(21));
            Assert.That(LabItemAssetManifest.Entries.Select(entry => entry.Id).Distinct().Count(), Is.EqualTo(21));
            Assert.That(LabItemAssetManifest.Entries.Select(entry => entry.DataPath).Distinct().Count(), Is.EqualTo(21));
            Assert.That(LabItemAssetManifest.Entries.Select(entry => entry.PrefabPath).Distinct().Count(), Is.EqualTo(21));
            Assert.That(LabItemAssetManifest.Entries.Select(entry => entry.IconPath).Distinct().Count(), Is.EqualTo(21));
            Assert.That(
                LabItemAssetManifest.Entries,
                Has.All.Matches<LabItemAssetManifest.Entry>(
                    entry => float.IsFinite(entry.TargetMaxDimension) && entry.TargetMaxDimension > 0f));
        }

        [Test]
        public void Manifest_MatchesApprovedEconomyPhysicsAndIdentityTable()
        {
            AssertEntry(1101, 2000, 100, true, 1f, true, true, LabKeyIdentity.None, LabItemAvailability.Default);
            AssertEntry(1111, 0, 1, false, 1f, false, false, LabKeyIdentity.CardRed, LabItemAvailability.Default);
            AssertEntry(1141, 0, 1, false, 1f, true, true, LabKeyIdentity.None, LabItemAvailability.Default, 4);
            AssertEntry(1142, 0, 1, false, 1f, true, true, LabKeyIdentity.None, LabItemAvailability.Default, 2);
            AssertEntry(1153, 3000, 200, true, 1.3f, true, true, LabKeyIdentity.None, LabItemAvailability.Default);
            AssertEntry(1155, 20, 10, true, 1f, true, true, LabKeyIdentity.None, LabItemAvailability.Default);
            AssertEntry(1157, 3000, 100, true, 1f, true, true, LabKeyIdentity.None, LabItemAvailability.AfterVaultOpened);
            AssertEntry(1158, 2000, 20, true, 1f, true, true, LabKeyIdentity.None, LabItemAvailability.AfterVaultOpened);
        }

        [Test]
        public void Preflight_MissingSource_ReturnsFailureWithoutWrites()
        {
            string root = $"Assets/__LabItemBuilderTests_{Guid.NewGuid():N}";
            LabItemAssetBuilder.BuildResult result = LabItemAssetBuilder.Build(
                LabItemAssetBuilder.BuildPaths.ForTests(root, "Assets/__missing_lab_source.prefab"));
            Assert.That(result.Success, Is.False);
            Assert.That(AssetDatabase.IsValidFolder(root), Is.False);
        }

        [TestCase(LabItemAssetBuilder.BuildPaths.FailurePoint.AfterFirstAsset)]
        [TestCase(LabItemAssetBuilder.BuildPaths.FailurePoint.BeforeDatabaseSave)]
        [TestCase(LabItemAssetBuilder.BuildPaths.FailurePoint.AfterDatabaseSynchronization)]
        public void Build_FailureRestoresExistingBytesMetaAndGuids(
            LabItemAssetBuilder.BuildPaths.FailurePoint failurePoint)
        {
            string root = $"Assets/__LabItemBuilderTests_{Guid.NewGuid():N}";
            Directory.CreateDirectory(root);
            string sentinel = $"{root}/sentinel.txt";
            File.WriteAllText(sentinel, "before");
            AssetDatabase.ImportAsset(sentinel, ImportAssetOptions.ForceSynchronousImport);
            Dictionary<string, byte[]> beforeBytes = CaptureBytes(root);
            Dictionary<string, string> beforeGuids = CaptureGuids(root);
            try
            {
                LabItemAssetBuilder.BuildResult result = LabItemAssetBuilder.Build(
                    LabItemAssetBuilder.BuildPaths.ForTests(
                        root,
                        injectFailureAt: failurePoint));
                Assert.That(result.Success, Is.False);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                CollectionAssert.AreEquivalent(beforeBytes.Keys, CaptureBytes(root).Keys);
                foreach (KeyValuePair<string, byte[]> pair in beforeBytes)
                {
                    Assert.That(File.ReadAllBytes(pair.Key), Is.EqualTo(pair.Value), pair.Key);
                }
                CollectionAssert.AreEquivalent(beforeGuids, CaptureGuids(root));
                Assert.That(AssetDatabase.IsValidFolder($"{root}/Data"), Is.False);
            }
            finally
            {
                AssetDatabase.DeleteAsset(root);
            }
        }

        [Test]
        public void Build_AfterDatabaseSynchronizationFailureRestoresTempDatabaseBytesMetaGuid()
        {
            string root = $"Assets/__LabItemBuilderTests_{Guid.NewGuid():N}";
            LabItemAssetBuilder.BuildPaths paths = LabItemAssetBuilder.BuildPaths.ForTests(
                root,
                injectFailureAt: LabItemAssetBuilder.BuildPaths.FailurePoint.AfterDatabaseSynchronization);
            Directory.CreateDirectory(Path.GetDirectoryName(paths.DatabasePath));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ItemDatabase database = ScriptableObject.CreateInstance<ItemDatabase>();
            AssetDatabase.CreateAsset(database, paths.DatabasePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            byte[] beforeBytes = File.ReadAllBytes(paths.DatabasePath);
            byte[] beforeMeta = File.ReadAllBytes(paths.DatabasePath + ".meta");
            string beforeGuid = AssetDatabase.AssetPathToGUID(paths.DatabasePath);
            try
            {
                LabItemAssetBuilder.BuildResult result = LabItemAssetBuilder.Build(paths);
                Assert.That(result.Success, Is.False);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Assert.That(File.ReadAllBytes(paths.DatabasePath), Is.EqualTo(beforeBytes));
                Assert.That(File.ReadAllBytes(paths.DatabasePath + ".meta"), Is.EqualTo(beforeMeta));
                Assert.That(AssetDatabase.AssetPathToGUID(paths.DatabasePath), Is.EqualTo(beforeGuid));
                Assert.That(
                    LabItemAssetBuilder.BuildPaths.Project.DatabasePath,
                    Is.EqualTo(ItemDatabaseEditorSynchronizer.DatabasePath));
            }
            finally
            {
                AssetDatabase.DeleteAsset(root);
            }
        }

        [Test]
        public void Build_FailureRemovesNewAncestorsAndFolderMetas()
        {
            string parent = $"Assets/__LabItemBuilderTests_{Guid.NewGuid():N}";
            string root = $"{parent}/Nested/Root";
            LabItemAssetBuilder.BuildResult result = LabItemAssetBuilder.Build(
                LabItemAssetBuilder.BuildPaths.ForTests(
                    root,
                    injectFailureAt: LabItemAssetBuilder.BuildPaths.FailurePoint.AfterFirstAsset));
            Assert.That(result.Success, Is.False);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Assert.That(AssetDatabase.IsValidFolder(parent), Is.False);
            Assert.That(File.Exists(parent + ".meta"), Is.False);
        }

        [Test]
        public void Build_Twice_PreservesGeneratedGuids()
        {
            string root = $"Assets/__LabItemBuilderTests_{Guid.NewGuid():N}";
            LabItemAssetBuilder.BuildPaths paths = LabItemAssetBuilder.BuildPaths.ForTests(root);
            byte[] namesBefore = File.ReadAllBytes(LabItemAssetBuilder.KoreanNamesPath);
            byte[] namesMetaBefore = File.ReadAllBytes(LabItemAssetBuilder.KoreanNamesPath + ".meta");
            try
            {
                LabItemAssetBuilder.BuildResult firstBuild = LabItemAssetBuilder.Build(paths);
                Assert.That(firstBuild.Success, Is.True, firstBuild.Error);
                foreach (var entry in LabItemAssetManifest.Entries)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(entry.PrefabPathFor(paths));
                    Assert.That(prefab.GetComponentsInChildren<MonoBehaviour>(true).Count(component => component is IDestructible),
                        Is.EqualTo(entry.IsDestructible ? 1 : 0), entry.AssetName);
                    Assert.That(prefab.GetComponent<GW_Devpirot.Props.InteractableProp>(), Is.Null);
                    var data = AssetDatabase.LoadAssetAtPath<LabItemData>(entry.DataPathFor(paths));
                    Assert.That(data.HitsToDestroy, Is.EqualTo(entry.Id is 1141 or 1142 ? 3 : 0));
                    Assert.That(data.ItemName, Is.EqualTo(entry.DisplayName));
                }
                Dictionary<string, string> firstGuids = CaptureGuids(root);
                Dictionary<string, byte[]> firstBytes = CaptureBytes(root);

                LabItemAssetBuilder.BuildResult secondBuild = LabItemAssetBuilder.Build(paths);
                Assert.That(secondBuild.Success, Is.True, secondBuild.Error);
                Assert.That(File.ReadAllBytes(LabItemAssetBuilder.KoreanNamesPath), Is.EqualTo(namesBefore));
                Assert.That(File.ReadAllBytes(LabItemAssetBuilder.KoreanNamesPath + ".meta"), Is.EqualTo(namesMetaBefore));
                CollectionAssert.AreEquivalent(firstGuids, CaptureGuids(root));
                CollectionAssert.AreEquivalent(firstBytes.Keys, CaptureBytes(root).Keys);
                foreach (KeyValuePair<string, byte[]> pair in firstBytes)
                {
                    if (Path.GetExtension(pair.Key) == ".mat")
                    {
                        // Unity may normalize material serialization during the second import.
                        continue;
                    }

                    Assert.That(File.ReadAllBytes(pair.Key), Is.EqualTo(pair.Value), pair.Key);
                }
            }
            finally
            {
                AssetDatabase.DeleteAsset(root);
            }
        }

        private static Dictionary<string, byte[]> CaptureBytes(string root)
            => Directory.GetFiles(root, "*", SearchOption.AllDirectories)
                .Concat(File.Exists(root + ".meta") ? new[] { root + ".meta" } : Array.Empty<string>())
                .ToDictionary(path => path, File.ReadAllBytes, StringComparer.Ordinal);

        private static Dictionary<string, string> CaptureGuids(string root)
            => Directory.GetFiles(root, "*", SearchOption.AllDirectories)
                .Where(path => !path.EndsWith(".meta", StringComparison.Ordinal))
                .ToDictionary(path => path, AssetDatabase.AssetPathToGUID, StringComparer.Ordinal);

        [Test]
        public void Build_DoesNotWriteThirdPartyOrDesignSourceRoots()
        {
            string[] roots = LabItemAssetBuilder.BuildPaths.Project.WritableRoots;
            Assert.That(roots, Has.All.StartsWith("Assets/_Game/"));
            Assert.That(roots, Has.None.StartsWith("Assets/_Game/_DesignSource"));
            Assert.That(roots, Has.None.StartsWith("Assets/Akduman"));
            Assert.That(roots, Has.None.StartsWith("Assets/HorrorPuzzleItems"));
        }

        private static void AssertEntry(
            int id,
            int price,
            int weight,
            bool storable,
            float gravity,
            bool collision,
            bool destructible,
            LabKeyIdentity key,
            LabItemAvailability availability,
            int dropCount = 0)
        {
            LabItemAssetManifest.Entry entry = LabItemAssetManifest.Entries.Single(item => item.Id == id);
            Assert.That(entry.SellPrice, Is.EqualTo(price));
            Assert.That(entry.BagCapacityCost, Is.EqualTo(weight));
            Assert.That(entry.CanStoreInBag, Is.EqualTo(storable));
            Assert.That(entry.GravityScale, Is.EqualTo(gravity));
            Assert.That(entry.UsesCollision, Is.EqualTo(collision));
            Assert.That(entry.IsDestructible, Is.EqualTo(destructible));
            Assert.That(entry.LabKeyIdentity, Is.EqualTo(key));
            Assert.That(entry.Availability, Is.EqualTo(availability));
            Assert.That(entry.DropCount, Is.EqualTo(dropCount));
        }
    }
}

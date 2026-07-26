using System;
using System.IO;
using System.Linq;
using GW_Devpirot.Editor.Items.Lab;
using GW_Devpirot.Items.Lab;
using NUnit.Framework;
using UnityEditor;

namespace GW_Devpirot.Tests.Items
{
    public sealed class LabItemAssetBuilderTests
    {
        [Test]
        public void Manifest_HasTwentyOneUniqueIdsAndPaths()
        {
            Assert.That(LabItemAssetManifest.Entries, Has.Count.EqualTo(21));
            Assert.That(LabItemAssetManifest.Entries.Select(entry => entry.Id).Distinct().Count(), Is.EqualTo(21));
            Assert.That(LabItemAssetManifest.Entries.Select(entry => entry.DataPath).Distinct().Count(), Is.EqualTo(21));
            Assert.That(LabItemAssetManifest.Entries.Select(entry => entry.PrefabPath).Distinct().Count(), Is.EqualTo(21));
            Assert.That(LabItemAssetManifest.Entries.Select(entry => entry.IconPath).Distinct().Count(), Is.EqualTo(21));
        }

        [Test]
        public void Manifest_MatchesApprovedEconomyPhysicsAndIdentityTable()
        {
            AssertEntry(1101, 2000, 100, true, 1f, true, true, LabKeyIdentity.None, LabItemAvailability.Default);
            AssertEntry(1111, 0, 1, false, 1f, false, false, LabKeyIdentity.CardRed, LabItemAvailability.Default);
            AssertEntry(1141, 0, 1, false, 1f, true, true, LabKeyIdentity.None, LabItemAvailability.Default, 4);
            AssertEntry(1142, 0, 1, false, 0.7f, true, true, LabKeyIdentity.None, LabItemAvailability.Default, 2);
            AssertEntry(1153, 3000, 200, true, 1.3f, true, true, LabKeyIdentity.None, LabItemAvailability.Default);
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

        [Test]
        public void Build_FailureRestoresExistingBytesMetaAndGuids()
        {
            string root = $"Assets/__LabItemBuilderTests_{Guid.NewGuid():N}";
            Directory.CreateDirectory(root);
            string sentinel = $"{root}/sentinel.txt";
            File.WriteAllText(sentinel, "before");
            AssetDatabase.ImportAsset(sentinel, ImportAssetOptions.ForceSynchronousImport);
            string guid = AssetDatabase.AssetPathToGUID(sentinel);
            try
            {
                LabItemAssetBuilder.BuildResult result = LabItemAssetBuilder.Build(
                    LabItemAssetBuilder.BuildPaths.ForTests(
                        root,
                        injectFailureAt: LabItemAssetBuilder.BuildPaths.FailurePoint.AfterFirstAsset));
                Assert.That(result.Success, Is.False);
                Assert.That(File.ReadAllText(sentinel), Is.EqualTo("before"));
                Assert.That(AssetDatabase.AssetPathToGUID(sentinel), Is.EqualTo(guid));
                Assert.That(AssetDatabase.IsValidFolder($"{root}/Data"), Is.False);
            }
            finally
            {
                AssetDatabase.DeleteAsset(root);
            }
        }

        [Test]
        public void Build_Twice_PreservesGeneratedGuids()
        {
            string root = $"Assets/__LabItemBuilderTests_{Guid.NewGuid():N}";
            LabItemAssetBuilder.BuildPaths paths = LabItemAssetBuilder.BuildPaths.ForTests(root);
            try
            {
                Assert.That(LabItemAssetBuilder.Build(paths).Success, Is.True);
                string assetPath = $"{root}/Data/LabBuilderManifest.txt";
                string firstGuid = AssetDatabase.AssetPathToGUID(assetPath);
                byte[] firstBytes = File.ReadAllBytes(assetPath);

                Assert.That(LabItemAssetBuilder.Build(paths).Success, Is.True);
                Assert.That(AssetDatabase.AssetPathToGUID(assetPath), Is.EqualTo(firstGuid));
                Assert.That(File.ReadAllBytes(assetPath), Is.EqualTo(firstBytes));
            }
            finally
            {
                AssetDatabase.DeleteAsset(root);
            }
        }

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

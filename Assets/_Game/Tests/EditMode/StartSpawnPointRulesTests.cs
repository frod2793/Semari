using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GW_Devpirot.Network;

namespace GW_Devpirot.Tests.EditMode
{
    [TestFixture]
    public class StartSpawnPointRulesTests
    {
        [Test]
        public void ResolveIndex_UsesDedicatedPointBeforeFallback()
        {
            Assert.That(StartSpawnPointRules.ResolveIndex(1, pointCount: 4), Is.EqualTo(1));
            Assert.That(StartSpawnPointRules.ResolveIndex(4, pointCount: 4), Is.EqualTo(-1));
        }

        [Test]
        public void ValidateLayout_RejectsFarOrOverlappingPoints()
        {
            Vector3 exit = Vector3.zero;
            Assert.That(StartSpawnPointRules.ValidateLayout(
                new[] { Vector3.right, Vector3.right * 1.1f }, exit,
                maxExitDistance: 10f, minSpacing: 1f, out string error), Is.False);
            StringAssert.Contains("간격", error);
        }

        [Test]
        public void StartSpawnPointSet_GameSceneLayout_IsValid()
        {
            const string gameScenePath = "Assets/_Game/Scenes/GameScene.unity";
            Scene scene = SceneManager.GetSceneByPath(gameScenePath);
            bool openedByTest = !scene.isLoaded;
            if (openedByTest)
            {
                scene = EditorSceneManager.OpenScene(gameScenePath, OpenSceneMode.Additive);
            }

            try
            {
                StartSpawnPointSet spawnPointSet = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    spawnPointSet = root.GetComponentInChildren<StartSpawnPointSet>(true);
                    if (spawnPointSet != null) break;
                }

                Assert.That(spawnPointSet, Is.Not.Null, "GameScene에 StartSpawnPointSet이 필요합니다.");
                Assert.That(spawnPointSet.Points, Is.Not.Null);
                Assert.That(spawnPointSet.Points.Length, Is.GreaterThanOrEqualTo(4));
                Assert.That(spawnPointSet.ExitAnchor, Is.Not.Null);

                var positions = new List<Vector3>();
                foreach (var pt in spawnPointSet.Points)
                {
                    if (pt != null) positions.Add(pt.position);
                }
                bool valid = StartSpawnPointRules.ValidateLayout(
                    positions,
                    spawnPointSet.ExitAnchor.position,
                    spawnPointSet.MaxExitDistance,
                    spawnPointSet.MinPointSpacing,
                    out string error);
                Assert.That(valid, Is.True, error);
            }
            finally
            {
                if (openedByTest)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }
    }
}

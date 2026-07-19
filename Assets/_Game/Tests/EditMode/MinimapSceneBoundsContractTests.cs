using GW_Devpirot.Data;
using GW_Devpirot.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GW_Devpirot.Tests
{
    public sealed class MinimapSceneBoundsContractTests
    {
        [Test]
        public void GameSceneMapBounds_MatchBakedDefinition()
        {
            const string scenePath = "Assets/_Game/Scenes/GameScene.unity";
            const string definitionPath = "Assets/_Game/Data/Minimap/GameSceneMinimapDefinition.asset";
            MinimapMapDefinition definition = AssetDatabase.LoadAssetAtPath<MinimapMapDefinition>(definitionPath);
            Assert.IsNotNull(definition);

            Scene previousActiveScene = SceneManager.GetActiveScene();
            bool previousWasDirty = previousActiveScene.IsValid() && previousActiveScene.isDirty;
            Scene gameScene = SceneManager.GetSceneByPath(scenePath);
            bool openedScene = !gameScene.IsValid() || !gameScene.isLoaded;

            try
            {
                if (openedScene)
                {
                    gameScene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                }

                GameObject mapRoot = null;
                foreach (GameObject root in gameScene.GetRootGameObjects())
                {
                    foreach (Transform candidate in root.GetComponentsInChildren<Transform>(true))
                    {
                        if (candidate.name != "Map_OBJ")
                        {
                            continue;
                        }

                        Assert.IsNull(mapRoot, "GameScene에 Map_OBJ가 하나만 있어야 합니다.");
                        mapRoot = candidate.gameObject;
                    }
                }

                Assert.IsNotNull(mapRoot);
                Renderer[] renderers = mapRoot.GetComponentsInChildren<Renderer>(false);
                bool hasBounds = false;
                Bounds combinedBounds = default;
                foreach (Renderer renderer in renderers)
                {
                    if (!renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                        renderer.GetComponentInParent<MinimapBakeExclude>(true) != null)
                    {
                        continue;
                    }

                    if (hasBounds)
                    {
                        combinedBounds.Encapsulate(renderer.bounds);
                    }
                    else
                    {
                        combinedBounds = renderer.bounds;
                        hasBounds = true;
                    }
                }

                Assert.IsTrue(hasBounds);
                float expectedSize = Mathf.Max(combinedBounds.size.x + 4.0f, combinedBounds.size.z + 4.0f);
                Assert.That(definition.WorldCenter.x, Is.EqualTo(combinedBounds.center.x).Within(0.01f));
                Assert.That(definition.WorldCenter.y, Is.EqualTo(combinedBounds.center.z).Within(0.01f));
                Assert.That(definition.WorldSize.x, Is.EqualTo(expectedSize).Within(0.01f));
                Assert.That(definition.WorldSize.y, Is.EqualTo(expectedSize).Within(0.01f));
            }
            finally
            {
                if (openedScene && gameScene.IsValid() && gameScene.isLoaded)
                {
                    EditorSceneManager.CloseScene(gameScene, true);
                }

                if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                {
                    SceneManager.SetActiveScene(previousActiveScene);
                    Assert.AreEqual(previousWasDirty, previousActiveScene.isDirty, "기존 활성 씬의 dirty 상태를 바꾸면 안 됩니다.");
                }
            }
        }
    }
}

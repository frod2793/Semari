using System.Reflection;
using GW_Devpirot.Items;
using GW_Devpirot.Managers;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: GameManager의 정적 ItemPickup 수집 범위를 현재 게임 씬으로 제한하는 계약 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class GameManagerItemPickupSceneScopeTests
    {
        private const BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;

        [Test]
        public void CollectSceneItemPickups_IncludesActiveAndInactivePickupsInTargetScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject root = new GameObject("TargetRoot");
            SceneManager.MoveGameObjectToScene(root, scene);
            ItemPickup activePickup = new GameObject("ActivePickup").AddComponent<ItemPickup>();
            activePickup.transform.SetParent(root.transform);
            ItemPickup inactivePickup = new GameObject("InactivePickup").AddComponent<ItemPickup>();
            inactivePickup.transform.SetParent(root.transform);
            inactivePickup.gameObject.SetActive(false);

            try
            {
                ItemPickup[] result = InvokeCollectSceneItemPickups(scene, out string error);

                Assert.IsEmpty(error);
                CollectionAssert.AreEquivalent(
                    new[] { activePickup, inactivePickup },
                    result);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void CollectSceneItemPickups_ExcludesPickupFromAnotherLoadedScene()
        {
            Scene targetScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Scene otherScene = EditorSceneManager.NewPreviewScene();
            GameObject targetRoot = new GameObject("TargetRoot");
            GameObject otherRoot = new GameObject("OtherRoot");
            SceneManager.MoveGameObjectToScene(targetRoot, targetScene);
            SceneManager.MoveGameObjectToScene(otherRoot, otherScene);
            ItemPickup targetPickup = targetRoot.AddComponent<ItemPickup>();
            ItemPickup otherPickup = otherRoot.AddComponent<ItemPickup>();

            try
            {
                ItemPickup[] result = InvokeCollectSceneItemPickups(targetScene, out string error);

                Assert.IsEmpty(error);
                CollectionAssert.AreEquivalent(new[] { targetPickup }, result);
                CollectionAssert.DoesNotContain(result, otherPickup);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(otherScene);
                Object.DestroyImmediate(targetRoot);
            }
        }

        [Test]
        public void CollectSceneItemPickups_InvalidScene_ReturnsError()
        {
            ItemPickup[] result = InvokeCollectSceneItemPickups(default, out string error);

            Assert.IsEmpty(result);
            StringAssert.Contains("검증 대상 씬", error);
        }

        private static ItemPickup[] InvokeCollectSceneItemPickups(Scene scene, out string error)
        {
            MethodInfo method = typeof(GameManager).GetMethod(
                "CollectSceneItemPickups",
                StaticPrivate);
            Assert.IsNotNull(method, "GameManager.CollectSceneItemPickups가 존재해야 합니다.");

            object[] arguments = { scene, string.Empty };
            var result = (ItemPickup[])method.Invoke(null, arguments);
            error = (string)arguments[1];
            return result;
        }
    }
}

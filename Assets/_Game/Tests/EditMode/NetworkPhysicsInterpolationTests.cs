using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GW_Devpirot.Network;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: Fusion 네트워크 물리 오브젝트의 시각 보간 대상과 Rigidbody 설정을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class NetworkPhysicsInterpolationTests
    {
        #region 내부 상수 (Private Constants)

        private const string k_GameScenePath = "Assets/_Game/Scenes/GameScene.unity";

        #endregion

        #region 프리팹 검증 (Prefab Validation)

        /// <summary>
        /// [기능]: 네트워크 물리 프리팹이 렌더러를 포함한 자식 Transform을 보간 대상으로 사용하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 프롭과 이모지 카드 프리팹의 Fusion 보간 설정 회귀 테스트를 추가했습니다.
        /// </summary>
        [TestCase("Assets/_Game/Prefabs/Props/NetworkCrate.prefab", "InterpolationTarget")]
        [TestCase("Assets/_Game/Prefabs/Props/NetworkBarrel.prefab", "InterpolationTarget")]
        [TestCase("Assets/_Game/Prefabs/Throw_Card.prefab", "FlyingMeshObject")]
        [TestCase("Assets/_Game/Prefabs/world_card.prefab", "InterpolationTarget")]
        public void NetworkPhysicsPrefab_HasVisualInterpolationTarget(string prefabPath, string expectedTargetName)
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            Assert.IsNotNull(root, $"프리팹을 찾을 수 없습니다: {prefabPath}");

            MonoBehaviour networkRigidbody = FindNetworkRigidbody(root);
            Assert.IsNotNull(networkRigidbody, $"NetworkRigidbody3D가 없습니다: {prefabPath}");

            SerializedObject serializedObject = new SerializedObject(networkRigidbody);
            SerializedProperty interpolationTargetProperty = serializedObject.FindProperty("_interpolationTarget");
            Assert.IsNotNull(interpolationTargetProperty, $"보간 대상 필드가 없습니다: {prefabPath}");

            Transform interpolationTarget = interpolationTargetProperty.objectReferenceValue as Transform;
            Assert.IsNotNull(interpolationTarget, $"보간 대상이 할당되지 않았습니다: {prefabPath}");
            Assert.AreEqual(expectedTargetName, interpolationTarget.name);
            Assert.IsTrue(interpolationTarget.IsChildOf(root.transform));
            Assert.Greater(interpolationTarget.GetComponentsInChildren<Renderer>(true).Length, 0);
            Assert.IsNull(root.GetComponent<Renderer>(), $"물리 루트에 렌더러가 남아 있습니다: {prefabPath}");

            Rigidbody rigidbody = root.GetComponent<Rigidbody>();
            Assert.IsNotNull(rigidbody, $"Rigidbody가 없습니다: {prefabPath}");
            Assert.AreEqual(RigidbodyInterpolation.None, rigidbody.interpolation);
        }

        /// <summary>
        /// [기능]: 네트워크 시스템 프리팹에 실제 Runner와 분리된 물리 시뮬레이션 컴포넌트가 남지 않았는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 런타임 Runner 생성 코드와 충돌하는 미사용 물리 컴포넌트의 재추가를 방지합니다.
        /// </summary>
        [Test]
        public void NetworkSystemPrefab_DoesNotContainDetachedPhysicsRunner()
        {
            const string networkSystemPath = "Assets/_Game/Prefabs/[NetworkSystem].prefab";
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(networkSystemPath);

            Assert.IsNotNull(root, $"네트워크 시스템 프리팹을 찾을 수 없습니다: {networkSystemPath}");

            MonoBehaviour[] behaviours = root.GetComponentsInChildren<MonoBehaviour>(true);
            for (int index = 0; index < behaviours.Length; index++)
            {
                MonoBehaviour behaviour = behaviours[index];
                if (behaviour != null && behaviour.GetType().FullName.Contains("RunnerSimulatePhysics3D"))
                {
                    Assert.Fail("실제 NetworkRunner와 분리된 RunnerSimulatePhysics3D가 프리팹에 존재합니다.");
                }
            }
        }

        #endregion

        #region 씬 검증 (Scene Validation)

        /// <summary>
        /// [기능]: GameScene에 직접 배치된 모든 NetworkRigidbody3D가 유효한 시각 보간 대상을 가지는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 배치 파괴 가능 사물의 보간 대상 누락 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void GameScene_AllNetworkRigidbodiesHaveVisualInterpolationTarget()
        {
            Scene scene = SceneManager.GetSceneByPath(k_GameScenePath);
            bool didOpenScene = !scene.isLoaded;
            if (didOpenScene)
            {
                scene = EditorSceneManager.OpenScene(k_GameScenePath, OpenSceneMode.Additive);
            }

            try
            {
                List<MonoBehaviour> networkRigidbodies = CollectNetworkRigidbodies(scene);
                Assert.Greater(networkRigidbodies.Count, 0, "GameScene에서 NetworkRigidbody3D를 찾지 못했습니다.");

                for (int index = 0; index < networkRigidbodies.Count; index++)
                {
                    MonoBehaviour networkRigidbody = networkRigidbodies[index];
                    SerializedObject serializedObject = new SerializedObject(networkRigidbody);
                    SerializedProperty interpolationTargetProperty = serializedObject.FindProperty("_interpolationTarget");
                    Transform interpolationTarget = interpolationTargetProperty.objectReferenceValue as Transform;

                    Assert.IsNotNull(interpolationTarget, $"보간 대상이 비어 있습니다: {networkRigidbody.gameObject.name}");
                    Assert.IsTrue(interpolationTarget.IsChildOf(networkRigidbody.transform));
                    Assert.Greater(interpolationTarget.GetComponentsInChildren<Renderer>(true).Length, 0);

                    Rigidbody rigidbody = networkRigidbody.GetComponent<Rigidbody>();
                    Assert.IsNotNull(rigidbody, $"Rigidbody가 없습니다: {networkRigidbody.gameObject.name}");
                    Assert.AreEqual(RigidbodyInterpolation.None, rigidbody.interpolation);
                }
            }
            finally
            {
                if (didOpenScene && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        /// <summary>
        /// [기능]: GameScene의 플레이어 스포너가 기본적으로 게임 진행 중 지연 참가를 차단하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 인게임 중 신규 참가자의 상태 및 위치 불일치 회귀를 방지합니다.
        /// </summary>
        [Test]
        public void GameScene_PlayerSpawnerDisablesLateJoin()
        {
            Scene scene = SceneManager.GetSceneByPath(k_GameScenePath);
            bool didOpenScene = !scene.isLoaded;
            if (didOpenScene)
            {
                scene = EditorSceneManager.OpenScene(k_GameScenePath, OpenSceneMode.Additive);
            }

            try
            {
                PlayerSpawner playerSpawner = null;
                GameObject[] rootObjects = scene.GetRootGameObjects();
                for (int index = 0; index < rootObjects.Length && playerSpawner == null; index++)
                {
                    playerSpawner = rootObjects[index].GetComponentInChildren<PlayerSpawner>(true);
                }

                Assert.IsNotNull(playerSpawner, "GameScene에서 PlayerSpawner를 찾지 못했습니다.");
                SerializedObject serializedObject = new SerializedObject(playerSpawner);
                SerializedProperty allowLateJoin = serializedObject.FindProperty("m_allowLateJoin");
                Assert.IsNotNull(allowLateJoin);
                Assert.IsFalse(allowLateJoin.boolValue);
            }
            finally
            {
                if (didOpenScene && scene.isLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        #endregion

        #region 내부 메서드 (Private Methods)

        /// <summary>
        /// [기능]: 프리팹 루트에서 NetworkRigidbody3D 컴포넌트를 찾습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Fusion Addon 어셈블리에 대한 테스트 의존성을 만들지 않는 탐색 로직을 추가했습니다.
        /// </summary>
        private static MonoBehaviour FindNetworkRigidbody(GameObject root)
        {
            MonoBehaviour[] behaviours = root.GetComponents<MonoBehaviour>();
            for (int index = 0; index < behaviours.Length; index++)
            {
                MonoBehaviour behaviour = behaviours[index];
                if (behaviour != null && behaviour.GetType().FullName.Contains("NetworkRigidbody3D"))
                {
                    return behaviour;
                }
            }

            return null;
        }

        /// <summary>
        /// [기능]: 지정한 씬의 루트부터 모든 NetworkRigidbody3D 컴포넌트를 수집합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 배치 네트워크 물리 오브젝트 전수 검사를 추가했습니다.
        /// </summary>
        private static List<MonoBehaviour> CollectNetworkRigidbodies(Scene scene)
        {
            List<MonoBehaviour> result = new List<MonoBehaviour>();
            GameObject[] rootObjects = scene.GetRootGameObjects();
            for (int rootIndex = 0; rootIndex < rootObjects.Length; rootIndex++)
            {
                MonoBehaviour[] behaviours = rootObjects[rootIndex].GetComponentsInChildren<MonoBehaviour>(true);
                for (int behaviourIndex = 0; behaviourIndex < behaviours.Length; behaviourIndex++)
                {
                    MonoBehaviour behaviour = behaviours[behaviourIndex];
                    if (behaviour != null && behaviour.GetType().FullName.Contains("NetworkRigidbody3D"))
                    {
                        result.Add(behaviour);
                    }
                }
            }

            return result;
        }

        #endregion
    }
}

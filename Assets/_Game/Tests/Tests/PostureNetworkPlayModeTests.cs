using System.Collections;
using System.Reflection;
using System.Linq;
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;
using GW_Devpirot.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Assert = NUnit.Framework.Assert;

namespace GW_Devpirot.Tests
{
    public sealed class PostureNetworkPlayModeTests
    {
        private GameObject m_environment;
        private NetworkRunner m_runner;
        private NetworkManager m_manager;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            m_environment = new GameObject("PostureNetworkTest");
            var managerGo = new GameObject("Manager");
            managerGo.transform.SetParent(m_environment.transform);
            m_manager = managerGo.AddComponent<NetworkManager>();
            m_manager.IsTestMode = true;
            m_runner = m_environment.AddComponent<NetworkRunner>();
            m_runner.ProvideInput = true;
            typeof(NetworkManager).GetField("m_runner", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(m_manager, m_runner);
            var start = m_runner.StartGame(new StartGameArgs { GameMode = GameMode.Single,
                SceneManager = m_environment.AddComponent<NetworkSceneManagerDefault>() });
            while (!start.IsCompleted) yield return null;
            Assert.That(start.Result.Ok, Is.True);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (m_runner != null)
            {
                var shutdown = m_runner.Shutdown();
                while (!shutdown.IsCompleted) yield return null;
            }
            Object.Destroy(m_environment);
            yield return null;
        }

        [UnityTest]
        public IEnumerator UnreadyHost_StartRequestShowsReadyMessage()
        {
            var go = new GameObject("WaitingRoom", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(m_environment.transform);
            var model = new RoomWaitingPanelViewModel(m_manager, new SessionContextService());
            try
            {
                var view = go.AddComponent<RoomWaitingPanelView>();
                view.Construct(model);
                view.Initialize(null);
                view.func_OnStartGameButtonClick();
                yield return new WaitForSecondsRealtime(0.25f);
                var message = go.transform.Find("StartReadyMessage");
                Assert.That(message, Is.Not.Null, "An unready host's actual start request must reach the view.");
                Assert.That(message.GetComponent<CanvasGroup>().alpha, Is.GreaterThan(0.9f));
                Assert.That(message.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("레디하세요"));
            }
            finally { Object.DestroyImmediate(go); model.Dispose(); }
        }

        [UnityTest]
        public IEnumerator Walking_AllCharactersMaintainSpeedAndBoundedCadence()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(m_environment.transform);
            floor.transform.position = new Vector3(1000f, -0.1f, 1000f);
            floor.transform.localScale = new Vector3(20f, 0.2f, 20f);
            var inputGo = new GameObject("WalkingInput");
            inputGo.transform.SetParent(m_environment.transform);
            var input = inputGo.AddComponent<PlayerInputHandler>();
            input.enabled = false;
            m_manager.LocalInput = input;
            m_runner.AddCallbacks(m_manager);
            foreach (string character in new[] { "Dog", "Cat", "Monkey" })
            {
                string path = character == "Monkey" ? "Assets/_Game/Prefabs/Player.prefab"
                    : "Assets/_Game/Prefabs/Players/Player_" + character + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var spawned = m_runner.Spawn(prefab.GetComponent<NetworkObject>(), new Vector3(1000f, 0.01f, 1000f),
                    Quaternion.identity, m_runner.LocalPlayer, (runner, obj) => {
                        foreach (var behaviour in obj.GetComponentsInChildren<MonoBehaviour>(true))
                            if (!(behaviour is SimpleNetworkPlayerController) && !(behaviour is PlayerAnimationView)) behaviour.enabled = false;
                    });
                SetInput(input, "MoveInput", Vector2.up);
                yield return new WaitForSeconds(0.35f);
                var animator = spawned.GetComponentInChildren<Animator>();
                float phase = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                float simulationTime = (float)m_runner.SimulationTime;
                float renderTime = Time.time;
                int frame = Time.frameCount;
                Vector3 before = spawned.transform.position;
                yield return new WaitForSeconds(0.9f);
                float actualSpeed = (spawned.transform.position - before).magnitude / ((float)m_runner.SimulationTime - simulationTime);
                float cadence = (animator.GetCurrentAnimatorStateInfo(0).normalizedTime - phase) / (Time.time - renderTime);
                Assert.That(Time.frameCount, Is.GreaterThan(frame + 5), "The live game must advance frames.");
                Assert.That(actualSpeed, Is.EqualTo(4f).Within(0.2f), character + " walking speed changed.");
                Assert.That(cadence, Is.InRange(1f, 4f), character + " gait is too slow or excessively fast.");
                Assert.That(animator.GetCurrentAnimatorClipInfo(0).Any(info => info.clip.name == "Walk_" + character), Is.True);
                SetInput(input, "MoveInput", Vector2.zero);
                m_runner.Despawn(spawned);
                yield return null;
            }
            m_runner.RemoveCallbacks(m_manager);
        }

        [UnityTest]
        public IEnumerator SeatedMovement_InputMovesPlayerAndUsesMovingClip()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(m_environment.transform);
            floor.transform.position = new Vector3(1000f, -0.1f, 1000f);
            floor.transform.localScale = new Vector3(20f, 0.2f, 20f);
            var inputGo = new GameObject("SeatedInput");
            inputGo.transform.SetParent(m_environment.transform);
            var input = inputGo.AddComponent<PlayerInputHandler>();
            input.enabled = false;
            m_manager.LocalInput = input;
            m_runner.AddCallbacks(m_manager);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Players/Player_Dog.prefab");
            var spawned = m_runner.Spawn(prefab.GetComponent<NetworkObject>(), new Vector3(1000f, 0.01f, 1000f),
                Quaternion.identity, m_runner.LocalPlayer, (runner, obj) => {
                    foreach (var behaviour in obj.GetComponentsInChildren<MonoBehaviour>(true))
                        if (!(behaviour is SimpleNetworkPlayerController) && !(behaviour is PlayerAnimationView)) behaviour.enabled = false;
                });
            var player = spawned.GetComponent<SimpleNetworkPlayerController>();
            yield return new WaitForSeconds(0.3f);
            SetInput(input, "SitInput", true);
            yield return new WaitForSeconds(0.3f);
            SetInput(input, "SitInput", false);
            Assert.That(player.Posture, Is.EqualTo(PlayerPosture.Sitting));
            Vector3 before = spawned.transform.position;
            SetInput(input, "MoveInput", Vector2.up);
            yield return new WaitForSeconds(0.6f);
            Assert.That(Vector3.Distance(before, spawned.transform.position), Is.GreaterThan(0.05f), "Seated input must produce actual movement.");
            var animator = spawned.GetComponentInChildren<Animator>();
            Assert.That(animator.GetCurrentAnimatorClipInfo(0).Any(info => info.clip.name.StartsWith("SitMove")), Is.True);
            m_runner.Despawn(spawned);
            m_runner.RemoveCallbacks(m_manager);
        }

        [UnityTest]
        public IEnumerator NetworkInput_TogglesSitProneAndCrawl()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(m_environment.transform);
            floor.transform.position = new Vector3(1000f, -0.1f, 1000f);
            floor.transform.localScale = new Vector3(20f, 0.2f, 20f);
            var inputGo = new GameObject("LocalPostureInput");
            inputGo.transform.SetParent(m_environment.transform);
            var input = inputGo.AddComponent<PlayerInputHandler>();
            input.enabled = false;
            m_manager.LocalInput = input;
            m_runner.AddCallbacks(m_manager);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Players/Player_Dog.prefab");
            var spawned = m_runner.Spawn(prefab.GetComponent<NetworkObject>(), new Vector3(1000f, 0.01f, 1000f),
                Quaternion.identity, m_runner.LocalPlayer, (runner, obj) => {
                    foreach (var behaviour in obj.GetComponentsInChildren<MonoBehaviour>(true))
                        if (!(behaviour is SimpleNetworkPlayerController) && !(behaviour is PlayerAnimationView)) behaviour.enabled = false;
                });
            var player = spawned.GetComponent<SimpleNetworkPlayerController>();
            yield return new WaitForSeconds(0.3f);
            SetInput(input, "SitInput", true);
            yield return new WaitForSeconds(0.3f);
            Assert.That(player.Posture, Is.EqualTo(PlayerPosture.Sitting));
            SetInput(input, "SitInput", false);
            yield return new WaitForSeconds(0.1f);
            SetInput(input, "ProneInput", true);
            yield return new WaitForSeconds(0.3f);
            Assert.That(player.Posture, Is.EqualTo(PlayerPosture.Prone));
            SetInput(input, "ProneInput", false);
            Vector3 before = spawned.transform.position;
            SetInput(input, "MoveInput", Vector2.up);
            yield return new WaitForSeconds(0.4f);
            Assert.That(Vector3.Distance(before, spawned.transform.position), Is.GreaterThan(0.05f));
            Assert.That(spawned.GetComponentInChildren<Animator>().GetInteger("Posture"), Is.EqualTo(3));
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetParent(m_environment.transform);
            wall.transform.position = spawned.transform.position + new Vector3(0f, 1f, 0.8f);
            wall.transform.localScale = new Vector3(4f, 2f, 0.2f);
            yield return new WaitForSeconds(1f);
            Assert.That(spawned.GetComponentInChildren<Animator>().GetFloat("Speed"), Is.LessThan(0.05f),
                "A character blocked by a wall must stop its travel animation.");
            Object.DestroyImmediate(wall);
            SetInput(input, "MoveInput", Vector2.zero);
            SetInput(input, "ProneInput", true);
            yield return new WaitForSeconds(0.3f);
            Assert.That(player.Posture, Is.EqualTo(PlayerPosture.Standing));
            m_runner.Despawn(spawned);
            m_runner.RemoveCallbacks(m_manager);
        }

        private static void SetInput(PlayerInputHandler input, string property, object value)
            => typeof(PlayerInputHandler).GetProperty(property).SetValue(input, value);

        [UnityTest]
        public IEnumerator SpawnedPosture_CapsuleHeightAndCeilingClearance()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Players/Player_Dog.prefab");
            var spawned = m_runner.Spawn(prefab.GetComponent<NetworkObject>(), new Vector3(1000f, 0f, 1000f), Quaternion.identity,
                onBeforeSpawned: (runner, obj) => {
                    foreach (var behaviour in obj.GetComponentsInChildren<MonoBehaviour>(true))
                        if (!(behaviour is SimpleNetworkPlayerController) && !(behaviour is PlayerAnimationView)) behaviour.enabled = false;
                });
            var player = spawned.GetComponent<SimpleNetworkPlayerController>();
            var capsule = spawned.GetComponent<CharacterController>();
            player.Posture = PlayerPosture.Prone;
            yield return null;
            Assert.That(capsule.height, Is.EqualTo(0.55f).Within(0.01f));
            Assert.That(capsule.radius * 2f, Is.LessThanOrEqualTo(capsule.height));
            var ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceiling.transform.SetParent(m_environment.transform);
            ceiling.transform.position = spawned.transform.position + Vector3.up * 1f;
            ceiling.transform.localScale = new Vector3(3f, 0.2f, 3f);
            Physics.SyncTransforms();
            var canRaise = typeof(SimpleNetworkPlayerController).GetMethod("CanRaiseTo", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That((bool)canRaise.Invoke(player, new object[] { 1.8f }), Is.False);
            Object.DestroyImmediate(ceiling);
            Physics.SyncTransforms();
            Assert.That((bool)canRaise.Invoke(player, new object[] { 1.8f }), Is.True);
            m_runner.Despawn(spawned);
        }
    }
}

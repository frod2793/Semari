using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cysharp.Threading.Tasks;
using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Managers;
using GW_Devpirot.Player;
using GW_Devpirot.Props;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Assert = NUnit.Framework.Assert;
using LogType = UnityEngine.LogType;

namespace GW_Devpirot.Tests
{
    public sealed class RoundObjectivePlayModeTests
    {
        private NetworkRunner m_runner;
        private readonly List<ScriptableObject> m_runtimeAssets = new List<ScriptableObject>();

        [UnityTearDown]
        public IEnumerator TearDown() => UniTask.ToCoroutine(async () =>
        {
            if (m_runner != null && m_runner.IsRunning)
            {
                await m_runner.Shutdown();
            }

            if (m_runner != null)
            {
                Object.DestroyImmediate(m_runner.gameObject);
                m_runner = null;
            }

            for (int index = 0; index < m_runtimeAssets.Count; index++)
            {
                Object.DestroyImmediate(m_runtimeAssets[index]);
            }

            m_runtimeAssets.Clear();
            Scene titleScene = SceneManager.GetSceneByBuildIndex(0);
            if (!titleScene.isLoaded)
            {
                await SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
                titleScene = SceneManager.GetSceneByBuildIndex(0);
            }

            SceneManager.SetActiveScene(titleScene);
            Scene gameScene = SceneManager.GetSceneByBuildIndex(1);
            if (gameScene.isLoaded)
            {
                await SceneManager.UnloadSceneAsync(gameScene);
            }
        });

        [UnityTest]
        public IEnumerator CorrectKey_OpensVaultDisablesDoorAndDespawnsKeyOnce() => UniTask.ToCoroutine(async () =>
        {
            GameManager gameManager = await StartGameSceneAsync();
            VaultController vault = CreateVault(gameManager, true);
            int originalDeadline = gameManager.ArrestDeadlineElapsedMinutes;
            NetworkObject keyObject = SpawnKey(gameManager.CorrectKeyColor);

            InvokeTrigger(vault, keyObject.GetComponent<Collider>());
            InvokeTrigger(vault, keyObject.GetComponent<Collider>());
            await UniTask.DelayFrame(3);

            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.VaultOpened));
            Assert.That(gameManager.ArrestDeadlineElapsedMinutes,
                Is.EqualTo(System.Math.Min(originalDeadline, gameManager.ElapsedGameMinutes + 30)));
            Assert.That(vault.IsOpen, Is.True);
            Assert.That(vault.GetComponent<Collider>().enabled, Is.False);
            Assert.That(keyObject == null || !keyObject.IsValid, Is.True, "처리된 열쇠는 한 번만 despawn돼야 합니다.");
        });

        [UnityTest]
        public IEnumerator TrapKey_AppliesSinglePenaltyKeepsDoorAndDespawnsKey() => UniTask.ToCoroutine(async () =>
        {
            GameManager gameManager = await StartGameSceneAsync();
            VaultController vault = CreateVault(gameManager, true);
            int originalDeadline = gameManager.ArrestDeadlineElapsedMinutes;
            NetworkObject keyObject = SpawnKey(gameManager.TrapKeyColor);
            Collider keyCollider = keyObject.GetComponent<Collider>();

            InvokeTrigger(vault, keyCollider);
            InvokeTrigger(vault, keyCollider);
            await UniTask.DelayFrame(3);

            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.Locked));
            Assert.That(gameManager.ArrestDeadlineElapsedMinutes, Is.EqualTo(originalDeadline - 30));
            Assert.That(vault.GetComponent<Collider>().enabled, Is.True);
            Assert.That(keyObject == null || !keyObject.IsValid, Is.True);
        });

        [UnityTest]
        public IEnumerator UnrelatedKeyAndAlreadyOpenVault_IgnoreContactAndKeepKeys() => UniTask.ToCoroutine(async () =>
        {
            GameManager gameManager = await StartGameSceneAsync();
            VaultController vault = CreateVault(gameManager, true);
            VaultKeyColor unrelatedColor = FindUnrelatedColor(gameManager);
            NetworkObject unrelatedKey = SpawnKey(unrelatedColor);
            int deadline = gameManager.ArrestDeadlineElapsedMinutes;

            InvokeTrigger(vault, unrelatedKey.GetComponent<Collider>());
            await UniTask.DelayFrame(1);

            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.Locked));
            Assert.That(gameManager.ArrestDeadlineElapsedMinutes, Is.EqualTo(deadline));
            Assert.That(unrelatedKey.IsValid, Is.True);

            Assert.That(gameManager.TryOpenVault(gameManager.CorrectKeyColor), Is.True);
            NetworkObject lateKey = SpawnKey(gameManager.TrapKeyColor);
            InvokeTrigger(vault, lateKey.GetComponent<Collider>());
            await UniTask.DelayFrame(1);

            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.VaultOpened));
            Assert.That(lateKey.IsValid, Is.True);
        });

        [UnityTest]
        public IEnumerator SpawnedAndChangedVisuals_OpenWithoutAnimatorAndPreserveChildLootIds() => UniTask.ToCoroutine(async () =>
        {
            GameManager gameManager = await StartGameSceneAsync();
            VaultController vault = CreateVault(gameManager, false);
            NetworkObject firstLoot = SpawnKey(FindUnrelatedColor(gameManager));
            NetworkObject secondLoot = SpawnKey(FindUnrelatedColor(gameManager));
            firstLoot.transform.SetParent(vault.transform, true);
            secondLoot.transform.SetParent(vault.transform, true);
            HashSet<NetworkId> before = CaptureChildLootIds(vault);
            Assert.That(before.Count, Is.EqualTo(2));

            Assert.That(gameManager.TryOpenVault(gameManager.CorrectKeyColor), Is.True);
            vault.Spawned();
            vault.OpenVisuals();
            HashSet<NetworkId> after = CaptureChildLootIds(vault);

            Assert.That(vault.IsOpen, Is.True);
            Assert.That(vault.GetComponent<Collider>().enabled, Is.False, "Animator가 없어도 문 collider는 열려야 합니다.");
            CollectionAssert.AreEquivalent(before, after, "개방은 기존 자식 전리품을 누락하거나 새로 생성하면 안 됩니다.");
            Assert.That(firstLoot.IsValid, Is.True);
            Assert.That(secondLoot.IsValid, Is.True);
        });

        [Test]
        public void VaultController_RequiresColliderAndRecoversMissingSerializedReference()
        {
            RequireComponent attribute = typeof(VaultController).GetCustomAttribute<RequireComponent>();
            Assert.That(attribute, Is.Not.Null);
            Assert.That(attribute.m_Type0, Is.EqualTo(typeof(Collider)));

            GameObject vaultObject = new GameObject("VaultColliderContract", typeof(BoxCollider));
            try
            {
                VaultController vault = vaultObject.AddComponent<VaultController>();
                SetPrivateField(vault, "m_doorCollider", null);

                vault.OpenVisuals();

                Assert.That(vaultObject.GetComponent<Collider>(), Is.Not.Null);
                Assert.That(GetPrivateField<Collider>(vault, "m_doorCollider"), Is.SameAs(vaultObject.GetComponent<Collider>()));
            }
            finally
            {
                Object.DestroyImmediate(vaultObject);
            }
        }

        [Test]
        public void EscapeZone_RequiresTriggerColliderAndStartsInactive()
        {
            RequireComponent attribute = typeof(EscapeZone).GetCustomAttribute<RequireComponent>();
            Assert.That(attribute, Is.Not.Null);
            Assert.That(attribute.m_Type0, Is.EqualTo(typeof(Collider)));

            GameObject zoneObject = new GameObject("EscapeZoneContract", typeof(BoxCollider));
            GameObject marker = new GameObject("EscapeMarker");
            try
            {
                EscapeZone zone = zoneObject.AddComponent<EscapeZone>();
                SetPrivateField(zone, "m_marker", marker);
                InvokePrivate(zone, "Awake");

                Assert.That(zone.IsActive, Is.False);
                Assert.That(zoneObject.GetComponent<Collider>().isTrigger, Is.True);
                Assert.That(zoneObject.GetComponent<Collider>().enabled, Is.False);
                Assert.That(marker.activeSelf, Is.False);
                Assert.That(zone.PlayersInside, Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(zoneObject);
                Object.DestroyImmediate(marker);
            }
        }

        [Test]
        public void EscapeZone_MissingGameManager_ReportsOnceWithoutRepeatedSearch()
        {
            GameObject zoneObject = new GameObject("EscapeZoneMissingManager", typeof(BoxCollider));
            try
            {
                EscapeZone zone = zoneObject.AddComponent<EscapeZone>();
                LogAssert.Expect(LogType.Error, "[EscapeZone] GameManager를 찾을 수 없어 탈출 판정을 비활성화합니다.");

                zone.Spawned();
                zone.Spawned();

                Assert.That(zone.IsActive, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(zoneObject);
            }
        }

        [UnityTest]
        public IEnumerator EscapeZone_ActualPlayerBridge_DuplicateCollidersExitAndFixedTickComplete() => UniTask.ToCoroutine(async () =>
        {
            GameManager gameManager = await StartGameSceneAsync();
            NetworkObject playerObject = await WaitForPlayerObjectAsync(m_runner.LocalPlayer);
            NetworkCharacterBridge bridge = playerObject.GetComponentInChildren<NetworkCharacterBridge>();
            Assert.That(bridge, Is.Not.Null);
            Assert.That(bridge.Object.InputAuthority, Is.EqualTo(m_runner.LocalPlayer));

            BoxCollider zoneCollider = gameManager.gameObject.AddComponent<BoxCollider>();
            zoneCollider.isTrigger = true;
            EscapeZone zone = gameManager.gameObject.AddComponent<EscapeZone>();
            SetPrivateField(zone, "m_triggerCollider", zoneCollider);
            OwnSimulationBehaviourForTest(zone, m_runner, gameManager.Object);
            Assert.That(gameManager.TryOpenVault(gameManager.CorrectKeyColor), Is.True);
            zone.Spawned();
            Assert.That(zone.Object, Is.SameAs(gameManager.Object), "EscapeZone은 GameManager의 실제 NetworkObject/Runner 경계를 공유해야 합니다.");

            GameObject firstContact = new GameObject("FirstPlayerContact", typeof(BoxCollider));
            GameObject secondContact = new GameObject("SecondPlayerContact", typeof(BoxCollider));
            firstContact.transform.SetParent(bridge.transform, false);
            secondContact.transform.SetParent(bridge.transform, false);
            Collider firstCollider = firstContact.GetComponent<Collider>();
            Collider secondCollider = secondContact.GetComponent<Collider>();

            InvokeEscapeTrigger(zone, "OnTriggerEnter", firstCollider);
            InvokeEscapeTrigger(zone, "OnTriggerEnter", secondCollider);
            CollectionAssert.AreEquivalent(new[] { m_runner.LocalPlayer.RawEncoded }, zone.PlayersInside);

            InvokeEscapeTrigger(zone, "OnTriggerExit", firstCollider);
            CollectionAssert.AreEquivalent(new[] { m_runner.LocalPlayer.RawEncoded }, zone.PlayersInside,
                "같은 플레이어의 collider 하나만 이탈하면 내부 상태를 유지해야 합니다.");

            InvokeEscapeTrigger(zone, "OnTriggerExit", secondCollider);
            Assert.That(zone.PlayersInside, Is.Empty);
            zone.FixedUpdateNetwork();
            Assert.That(zone.IsEscapeCountdownActive, Is.False);
            Assert.That(zone.EscapeCountdownRemainingSeconds, Is.EqualTo(0));
            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.VaultOpened), "이탈 후에는 완료되지 않아야 합니다.");

            InvokeEscapeTrigger(zone, "OnTriggerEnter", firstCollider);
            zone.FixedUpdateNetwork();
            Assert.That(zone.IsEscapeCountdownActive, Is.True);
            Assert.That(zone.EscapeCountdownRemainingSeconds, Is.GreaterThan(0));
            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.VaultOpened), "집결 직후에는 10초 카운트다운이 시작되고 즉시 완료되지 않아야 합니다.");

            await UniTask.WaitUntil(() =>
                {
                    zone.FixedUpdateNetwork();
                    return gameManager.ObjectivePhase == RoundObjectivePhase.Cleared;
                })
                .Timeout(System.TimeSpan.FromSeconds(12));
            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.Cleared));
        });

        [UnityTest]
        public IEnumerator EscapeZone_DedicatedServerWithZeroActivePlayers_DoesNotComplete() => UniTask.ToCoroutine(async () =>
        {
            GameManager gameManager = await StartGameSceneAsync(GameMode.Server);
            Assert.That(m_runner.ActivePlayers.Count(), Is.Zero);
            BoxCollider zoneCollider = gameManager.gameObject.AddComponent<BoxCollider>();
            EscapeZone zone = gameManager.gameObject.AddComponent<EscapeZone>();
            SetPrivateField(zone, "m_triggerCollider", zoneCollider);
            OwnSimulationBehaviourForTest(zone, m_runner, gameManager.Object);
            Assert.That(gameManager.TryOpenVault(gameManager.CorrectKeyColor), Is.True);
            zone.Spawned();

            zone.FixedUpdateNetwork();

            Assert.That(zone.PlayersInside, Is.Empty);
            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.VaultOpened));
        });

        [UnityTest]
        public IEnumerator EscapeZone_VaultOpenedLateState_ActivatesColliderAndMarker() => UniTask.ToCoroutine(async () =>
        {
            GameManager gameManager = await StartGameSceneAsync();
            GameObject zoneObject = new GameObject("EscapeZoneLateState", typeof(BoxCollider));
            GameObject marker = new GameObject("EscapeMarker");
            zoneObject.transform.SetParent(gameManager.transform, false);
            EscapeZone zone = zoneObject.AddComponent<EscapeZone>();
            SetPrivateField(zone, "m_marker", marker);

            Assert.That(gameManager.TryOpenVault(gameManager.CorrectKeyColor), Is.True);
            zone.Spawned();

            Assert.That(zone.IsActive, Is.True);
            Assert.That(zoneObject.GetComponent<Collider>().enabled, Is.True);
            Assert.That(marker.activeSelf, Is.True);
        });

        [UnityTest]
        public IEnumerator EscapeCompletion_OnArrestDeadlineTick_EndsArrested() => UniTask.ToCoroutine(async () =>
        {
            GameManager gameManager = await StartGameSceneAsync();
            Assert.That(gameManager.TryOpenVault(gameManager.CorrectKeyColor), Is.True);
            gameManager.ElapsedGameMinutes = gameManager.ArrestDeadlineElapsedMinutes;
            var activePlayerIds = new HashSet<int>();
            foreach (PlayerRef player in m_runner.ActivePlayers)
            {
                activePlayerIds.Add(player.RawEncoded);
            }

            Assert.That(gameManager.TryCompleteEscape(activePlayerIds), Is.False);
            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.Arrested));
        });

        private async UniTask<GameManager> StartGameSceneAsync(GameMode gameMode = GameMode.Single)
        {
            if (SceneManager.GetActiveScene().buildIndex == 1)
            {
                await SceneManager.LoadSceneAsync(0);
            }

            GameObject runnerObject = new GameObject("RoundObjectiveRunner");
            m_runner = runnerObject.AddComponent<NetworkRunner>();
            StartGameResult result = await m_runner.StartGame(new StartGameArgs
            {
                GameMode = gameMode,
                Scene = SceneRef.FromIndex(1),
                SceneManager = runnerObject.AddComponent<NetworkSceneManagerDefault>(),
                SessionProperties = new Dictionary<string, SessionProperty> { { "TestMode", (SessionProperty)0 } }
            });
            Assert.That(result.Ok, Is.True, result.ShutdownReason.ToString());
            await UniTask.WaitUntil(() => SceneManager.GetActiveScene().buildIndex == 1).Timeout(System.TimeSpan.FromSeconds(10));
            GameManager gameManager = Object.FindFirstObjectByType<GameManager>();
            await UniTask.WaitUntil(() => gameManager != null && gameManager.Object != null && gameManager.CurrentState == GameState.Playing)
                .Timeout(System.TimeSpan.FromSeconds(10));

            EscapeZone[] sceneEscapeZones = Object.FindObjectsByType<EscapeZone>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int index = 0; index < sceneEscapeZones.Length; index++)
            {
                if (sceneEscapeZones[index].gameObject.scene == SceneManager.GetActiveScene())
                {
                    Object.DestroyImmediate(sceneEscapeZones[index]);
                }
            }

            return gameManager;
        }

        private VaultController CreateVault(GameManager gameManager, bool withAnimator)
        {
            GameObject vaultObject = new GameObject("Vault", typeof(BoxCollider));
            vaultObject.transform.SetParent(gameManager.transform, false);
            if (withAnimator)
            {
                vaultObject.AddComponent<Animator>();
            }

            VaultController vault = vaultObject.AddComponent<VaultController>();
            vault.Spawned();
            return vault;
        }

        private NetworkObject SpawnKey(VaultKeyColor color)
        {
            NetworkObject prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Game/Prefabs/Player.prefab");
            NetworkObject keyObject = m_runner.Spawn(prefab, Vector3.zero, Quaternion.identity);
            ItemPickup pickup = keyObject.gameObject.AddComponent<ItemPickup>();
            VaultKeyData keyData = ScriptableObject.CreateInstance<VaultKeyData>();
            m_runtimeAssets.Add(keyData);
            SetPrivateField(keyData, "m_color", color);
            SetPrivateField(pickup, "m_itemData", keyData);
            Collider collider = keyObject.GetComponent<Collider>();
            if (collider == null)
            {
                collider = keyObject.gameObject.AddComponent<BoxCollider>();
            }

            return keyObject;
        }

        private async UniTask<NetworkObject> WaitForPlayerObjectAsync(PlayerRef player)
        {
            NetworkObject playerObject = null;
            await UniTask.WaitUntil(() => (playerObject = m_runner.GetPlayerObject(player)) != null)
                .Timeout(System.TimeSpan.FromSeconds(10));
            return playerObject;
        }

        private static void InvokeEscapeTrigger(EscapeZone zone, string methodName, Collider other)
        {
            MethodInfo trigger = typeof(EscapeZone).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(trigger, Is.Not.Null);
            trigger.Invoke(zone, new object[] { other });
        }

        private static void OwnSimulationBehaviourForTest(
            SimulationBehaviour behaviour,
            NetworkRunner runner,
            NetworkObject networkObject)
        {
            MethodInfo makeOwned = typeof(SimulationBehaviour).GetMethod(
                "MakeOwned",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(makeOwned, Is.Not.Null);
            makeOwned.Invoke(behaviour, new object[] { runner, networkObject });
        }

        private static void InvokeTrigger(VaultController vault, Collider other)
        {
            MethodInfo trigger = typeof(VaultController).GetMethod("OnTriggerEnter", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(trigger, Is.Not.Null);
            trigger.Invoke(vault, new object[] { other });
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(target, value);
        }

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(target);
        }

        private static object InvokePrivate(object target, string methodName, params object[] arguments)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            return method.Invoke(target, arguments);
        }

        private static HashSet<NetworkId> CaptureChildLootIds(VaultController vault)
        {
            return vault.GetComponentsInChildren<ItemPickup>(true)
                .Select(pickup => pickup.GetComponentInParent<NetworkObject>())
                .Where(networkObject => networkObject != null && networkObject.IsValid)
                .Select(networkObject => networkObject.Id)
                .ToHashSet();
        }

        private static VaultKeyColor FindUnrelatedColor(GameManager gameManager)
        {
            foreach (VaultKeyColor color in System.Enum.GetValues(typeof(VaultKeyColor)))
            {
                if (color != gameManager.CorrectKeyColor && color != gameManager.TrapKeyColor)
                {
                    return color;
                }
            }

            Assert.Fail("정답과 함정이 아닌 열쇠 색상이 필요합니다.");
            return default;
        }
    }
}

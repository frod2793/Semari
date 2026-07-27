using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Cysharp.Threading.Tasks;
using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Items.Lab;
using GW_Devpirot.Managers;
using GW_Devpirot.Props;
using GW_Devpirot.Systems;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Assert = NUnit.Framework.Assert;
using LogType = UnityEngine.LogType;

namespace GW_Devpirot.Tests
{
    public sealed class LabItemRuntimePlayModeTests
    {
        private const string k_ItemFixturePath = "Assets/_Game/Tests/Fixtures/LabItemRuntimeFixture.prefab";
        private const string k_ItemWithGravityFixturePath =
            "Assets/_Game/Tests/Fixtures/LabItemRuntimeWithGravityFixture.prefab";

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
        public IEnumerator OnDropped_WithNetworkObjectGravity_KeepsBuiltInGravityDisabled() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            NetworkObject itemObject = SpawnItemObject(withGravity: true);
            Rigidbody rigidbody = itemObject.GetComponent<Rigidbody>();
            ItemPickup pickup = itemObject.GetComponent<ItemPickup>();

            pickup.OnDropped(Vector3.zero);

            Assert.That(rigidbody.useGravity, Is.False);
        });

        [UnityTest]
        public IEnumerator OnDropped_WithoutNetworkObjectGravity_EnablesBuiltInGravity() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            NetworkObject itemObject = SpawnItemObject();
            Rigidbody rigidbody = itemObject.GetComponent<Rigidbody>();
            ItemPickup pickup = itemObject.GetComponent<ItemPickup>();

            pickup.OnDropped(Vector3.zero);

            Assert.That(rigidbody.useGravity, Is.True);
        });

        [Test]
        public void ApplyDamage_WithoutStateAuthority_DoesNotChangeHealth()
        {
            GameObject itemObject = new GameObject("NoAuthorityLabItem", typeof(Rigidbody), typeof(ItemPickup));
            try
            {
                LabItemDestructible destructible = itemObject.AddComponent<LabItemDestructible>();

                Assert.That(destructible.ApplyDamage(1f), Is.False);
                Assert.That(destructible.CurrentHealth, Is.EqualTo(0f));
            }
            finally
            {
                Object.DestroyImmediate(itemObject);
            }
        }

        [UnityTest]
        public IEnumerator ApplyDamage_LethalTwice_ProcessesDestructionOnce() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            LabItemDestructible destructible = CreateDestructible(dropCount: 2, out _);
            int before = CountSpawnedObjects();

            Assert.That(destructible.ApplyDamage(10f), Is.True);
            Assert.That(destructible.ApplyDamage(10f), Is.False);

            Assert.That(CountSpawnedObjects() - before, Is.EqualTo(2));
        });

        [UnityTest]
        public IEnumerator ApplyDamage_NonFiniteDamage_DoesNotChangeHealth() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            LabItemDestructible destructible = CreateDestructible(dropCount: 0, out _);

            Assert.That(destructible.ApplyDamage(float.NaN), Is.False);
            Assert.That(destructible.ApplyDamage(float.PositiveInfinity), Is.False);
            Assert.That(destructible.ApplyDamage(float.NegativeInfinity), Is.False);
            Assert.That(destructible.CurrentHealth, Is.EqualTo(10f));
            Assert.That((bool)destructible.IsDestroyed, Is.False);
        });

        [UnityTest]
        public IEnumerator PlayerKickContract_IDestructibleCall_ReachesLabItemDestructible() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            LabItemDestructible destructible = CreateDestructible(dropCount: 0, out _);
            IDestructible kickTarget = destructible;

            kickTarget.OnDamage(4f, Vector3.one, Vector3.forward);

            Assert.That(destructible.CurrentHealth, Is.EqualTo(6f));
        });

        [UnityTest]
        public IEnumerator DestroySuspiciousCrate_SpawnsExactlyFourCards() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            LabItemDestructible destructible = CreateDestructible(dropCount: 4, out _);
            int before = CountSpawnedObjects();

            Assert.That(destructible.ApplyDamage(10f), Is.True);

            Assert.That(CountSpawnedObjects() - before, Is.EqualTo(4));
        });

        [UnityTest]
        public IEnumerator DestroyCrate_SpawnsExactlyTwoCards() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            LabItemDestructible destructible = CreateDestructible(dropCount: 2, out _);
            int before = CountSpawnedObjects();

            Assert.That(destructible.ApplyDamage(10f), Is.True);

            Assert.That(CountSpawnedObjects() - before, Is.EqualTo(2));
        });

        [UnityTest]
        public IEnumerator DestroyNonCrate_SpawnsNoCards() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            LabItemDestructible destructible = CreateDestructible(dropCount: 0, out _);
            int before = CountSpawnedObjects();

            Assert.That(destructible.ApplyDamage(10f), Is.True);

            Assert.That(CountSpawnedObjects() - before, Is.EqualTo(0));
        });

        [UnityTest]
        public IEnumerator DestroyCrate_WithAnyMissingWorldPrefab_SpawnsNothingAndLogsOnce() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            LabItemDestructible destructible = CreateDestructible(dropCount: 2, out _, includeMissingWorldPrefab: true);
            int before = CountSpawnedObjects();
            LogAssert.Expect(
                LogType.Error,
                $"[LabItemDestructible] {destructible.name}의 카드 월드 프리팹이 누락되었습니다.");
            Random.State originalState = Random.state;
            try
            {
                Random.InitState(3);
                Assert.That(destructible.ApplyDamage(10f), Is.True);
                Assert.That(CountSpawnedObjects() - before, Is.EqualTo(0));
            }
            finally
            {
                Random.state = originalState;
            }
        });

        [UnityTest]
        public IEnumerator SmallKeyRed_OpensVaultAndDespawnsOnlyThatKey() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            GameManager gameManager = await WaitForGameManagerAsync();
            VaultController vault = CreateVault(gameManager);
            NetworkObject keyObject = SpawnLabKey(LabKeyIdentity.SmallKeyRed);

            Assert.That(gameManager.CorrectLabKeyIdentity, Is.EqualTo(LabKeyIdentity.SmallKeyRed));
            InvokeVaultTrigger(vault, keyObject.GetComponent<Collider>());
            await UniTask.DelayFrame(3);

            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.VaultOpened));
            Assert.That(keyObject == null || !keyObject.IsValid, Is.True);
        });

        [UnityTest]
        public IEnumerator OtherEightLabKeys_DoNotOpenOrDespawn() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            GameManager gameManager = await WaitForGameManagerAsync();
            VaultController vault = CreateVault(gameManager);
            LabKeyIdentity[] wrongIdentities = LabKeyRules.All
                .Where(identity => identity != LabKeyIdentity.SmallKeyRed)
                .ToArray();

            Assert.That(wrongIdentities, Has.Length.EqualTo(8));
            for (int index = 0; index < wrongIdentities.Length; index++)
            {
                NetworkObject keyObject = SpawnLabKey(wrongIdentities[index]);
                InvokeVaultTrigger(vault, keyObject.GetComponent<Collider>());
                await UniTask.DelayFrame(1);

                Assert.That(
                    gameManager.ObjectivePhase,
                    Is.EqualTo(RoundObjectivePhase.Locked),
                    wrongIdentities[index].ToString());
                Assert.That(keyObject.IsValid, Is.True, wrongIdentities[index].ToString());
            }
        });

        [UnityTest]
        public IEnumerator LegacyVaultKey_NonTrap_DoesNotOpenOrDespawn() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            GameManager gameManager = await WaitForGameManagerAsync();
            VaultController vault = CreateVault(gameManager);
            VaultKeyColor nonTrapColor = System.Enum.GetValues(typeof(VaultKeyColor))
                .Cast<VaultKeyColor>()
                .First(color => color != gameManager.TrapKeyColor);
            NetworkObject keyObject = SpawnLegacyKey(nonTrapColor);

            InvokeVaultTrigger(vault, keyObject.GetComponent<Collider>());
            await UniTask.DelayFrame(1);

            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.Locked));
            Assert.That(keyObject.IsValid, Is.True);
        });

        [UnityTest]
        public IEnumerator LegacyVaultKey_Trap_AppliesPenaltyAndDespawnsOnce() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            GameManager gameManager = await WaitForGameManagerAsync();
            VaultController vault = CreateVault(gameManager);
            int originalDeadline = gameManager.ArrestDeadlineElapsedMinutes;
            NetworkObject keyObject = SpawnLegacyKey(gameManager.TrapKeyColor);
            Collider collider = keyObject.GetComponent<Collider>();

            InvokeVaultTrigger(vault, collider);
            InvokeVaultTrigger(vault, collider);
            await UniTask.DelayFrame(3);

            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.Locked));
            Assert.That(
                gameManager.ArrestDeadlineElapsedMinutes,
                Is.EqualTo(RoundClockRules.ApplyTrapPenalty(
                    originalDeadline,
                    gameManager.ElapsedGameMinutes)));
            Assert.That(keyObject == null || !keyObject.IsValid, Is.True);
        });

        [UnityTest]
        public IEnumerator InitializeRound_KeepsSmallKeyRedAcrossTicks() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync(true);
            GameManager gameManager = await WaitForGameManagerAsync();

            Assert.That(gameManager.CorrectLabKeyIdentity, Is.EqualTo(LabKeyIdentity.SmallKeyRed));
            await UniTask.DelayFrame(3);
            Assert.That(gameManager.CorrectLabKeyIdentity, Is.EqualTo(LabKeyIdentity.SmallKeyRed));
        });

        [Test]
        public void NewLockedRound_ClearsHandledKeyIds()
        {
            GameObject vaultObject = new GameObject("VaultRoundReset", typeof(BoxCollider));
            try
            {
                VaultController vault = vaultObject.AddComponent<VaultController>();
                HashSet<NetworkId> handledIds = GetPrivateField<HashSet<NetworkId>>(
                    vault,
                    "m_handledKeyIds");
                handledIds.Add(default);

                InvokePrivate(vault, "HandleObjectivePhaseChanged", RoundObjectivePhase.Locked);

                Assert.That(handledIds, Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(vaultObject);
            }
        }

        private async UniTask StartRunnerAsync(bool testMode = false)
        {
            if (SceneManager.GetActiveScene().buildIndex == 1)
            {
                await SceneManager.LoadSceneAsync(0);
            }

            GameObject runnerObject = new GameObject("LabItemRuntimeRunner");
            m_runner = runnerObject.AddComponent<NetworkRunner>();
            StartGameResult result = await m_runner.StartGame(new StartGameArgs
            {
                GameMode = GameMode.Single,
                Scene = SceneRef.FromIndex(1),
                SceneManager = runnerObject.AddComponent<NetworkSceneManagerDefault>(),
                SessionProperties = new Dictionary<string, SessionProperty>
                {
                    { "TestMode", (SessionProperty)(testMode ? 1 : 0) }
                }
            });
            Assert.That(result.Ok, Is.True, result.ShutdownReason.ToString());
            await UniTask.WaitUntil(() => SceneManager.GetActiveScene().buildIndex == 1)
                .Timeout(System.TimeSpan.FromSeconds(10));
        }

        private async UniTask<GameManager> WaitForGameManagerAsync()
        {
            GameManager gameManager = null;
            await UniTask.WaitUntil(() =>
                    (gameManager = Object.FindFirstObjectByType<GameManager>()) != null
                    && gameManager.Object != null
                    && gameManager.Object.IsValid
                    && gameManager.CurrentState == GameState.Playing)
                .Timeout(System.TimeSpan.FromSeconds(10));
            return gameManager;
        }

        private static VaultController CreateVault(GameManager gameManager)
        {
            GameObject vaultObject = new GameObject("LabVault", typeof(BoxCollider));
            vaultObject.transform.SetParent(gameManager.transform, false);
            VaultController vault = vaultObject.AddComponent<VaultController>();
            vault.Spawned();
            return vault;
        }

        private NetworkObject SpawnLabKey(LabKeyIdentity identity)
        {
            LabItemData itemData = ScriptableObject.CreateInstance<LabItemData>();
            m_runtimeAssets.Add(itemData);
            SetPrivateField(itemData, "m_labKeyIdentity", identity);
            return SpawnKeyObject(itemData);
        }

        private NetworkObject SpawnLegacyKey(VaultKeyColor color)
        {
            VaultKeyData itemData = ScriptableObject.CreateInstance<VaultKeyData>();
            m_runtimeAssets.Add(itemData);
            SetPrivateField(itemData, "m_color", color);
            return SpawnKeyObject(itemData);
        }

        private NetworkObject SpawnKeyObject(ItemData itemData)
        {
            NetworkObject prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(k_ItemFixturePath);
            Assert.That(prefab, Is.Not.Null);
            return m_runner.Spawn(
                prefab,
                Vector3.zero,
                Quaternion.identity,
                null,
                (runner, networkObject) => networkObject.GetComponent<ItemPickup>().SetItemData(itemData));
        }

        private static void InvokeVaultTrigger(VaultController vault, Collider other)
        {
            MethodInfo trigger = typeof(VaultController).GetMethod(
                "OnTriggerEnter",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(trigger, Is.Not.Null);
            trigger.Invoke(vault, new object[] { other });
        }

        private static T GetPrivateField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(target);
        }

        private static object InvokePrivate(object target, string methodName, params object[] arguments)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            return method.Invoke(target, arguments);
        }

        private LabItemDestructible CreateDestructible(
            int dropCount,
            out NetworkObject itemObject,
            bool includeMissingWorldPrefab = false)
        {
            LabItemData itemData = CreateLabItemData(dropCount, includeMissingWorldPrefab);
            itemObject = SpawnItemObject(itemData);
            return itemObject.GetComponent<LabItemDestructible>();
        }

        private LabItemData CreateLabItemData(int dropCount, bool includeMissingWorldPrefab)
        {
            LabItemData itemData = ScriptableObject.CreateInstance<LabItemData>();
            m_runtimeAssets.Add(itemData);
            SetPrivateField(itemData, "m_isDestructible", true);
            SetPrivateField(itemData, "m_maxHealth", 10);
            SetPrivateField(itemData, "m_dropCount", dropCount);
            if (dropCount == 0)
            {
                return itemData;
            }

            EmojiCardData card = ScriptableObject.CreateInstance<EmojiCardData>();
            m_runtimeAssets.Add(card);
            SetPrivateField(card, "m_id", 777);
            SetPrivateField(card, "m_worldItemPrefab",
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Player.prefab"));

            WeightedEmojiDropTable table = ScriptableObject.CreateInstance<WeightedEmojiDropTable>();
            m_runtimeAssets.Add(table);
            if (includeMissingWorldPrefab)
            {
                EmojiCardData missingPrefabCard = ScriptableObject.CreateInstance<EmojiCardData>();
                m_runtimeAssets.Add(missingPrefabCard);
                SetPrivateField(missingPrefabCard, "m_id", 778);
                SetPrivateField(
                    table,
                    "m_entries",
                    new[]
                    {
                        new WeightedEmojiDropTable.Entry(card, 1),
                        new WeightedEmojiDropTable.Entry(missingPrefabCard, 1)
                    });
            }
            else
            {
                SetPrivateField(table, "m_entries",
                    new[] { new WeightedEmojiDropTable.Entry(card, 1) });
            }

            SetPrivateField(itemData, "m_dropTable", table);
            return itemData;
        }

        private NetworkObject SpawnItemObject(ItemData itemData = null, bool withGravity = false)
        {
            string fixturePath = withGravity ? k_ItemWithGravityFixturePath : k_ItemFixturePath;
            NetworkObject prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(fixturePath);
            Assert.That(prefab, Is.Not.Null, fixturePath);
            return m_runner.Spawn(
                prefab,
                Vector3.zero,
                Quaternion.identity,
                null,
                itemData == null
                    ? null
                    : (runner, networkObject) => networkObject.GetComponent<ItemPickup>().SetItemData(itemData));
        }

        private int CountSpawnedObjects()
        {
            int count = 0;
            foreach (NetworkObject ignored in m_runner.GetAllNetworkObjects())
            {
                count++;
            }

            return count;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = null;
            for (System.Type type = target.GetType(); type != null && field == null; type = type.BaseType)
            {
                field = type.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            }

            Assert.That(field, Is.Not.Null, fieldName);
            field.SetValue(target, value);
        }
    }
}

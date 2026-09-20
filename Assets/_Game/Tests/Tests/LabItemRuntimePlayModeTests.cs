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
            NetworkObject itemObject = await SpawnItemObjectAsync(withGravity: true);
            Rigidbody rigidbody = itemObject.GetComponent<Rigidbody>();
            ItemPickup pickup = itemObject.GetComponent<ItemPickup>();

            pickup.OnDropped(Vector3.zero);

            Assert.That(rigidbody.useGravity, Is.False);
        });

        [UnityTest]
        public IEnumerator OnDropped_WithoutNetworkObjectGravity_EnablesBuiltInGravity() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            NetworkObject itemObject = await SpawnItemObjectAsync();
            Rigidbody rigidbody = itemObject.GetComponent<Rigidbody>();
            ItemPickup pickup = itemObject.GetComponent<ItemPickup>();

            pickup.OnDropped(Vector3.zero);

            Assert.That(rigidbody.useGravity, Is.True);
        });

        [Test]
        public void ApplyDamage_UnspawnedObject_IsRejectedWithoutNetworkReads()
        {
            GameObject itemObject = new GameObject("NoAuthorityLabItem", typeof(Rigidbody), typeof(ItemPickup));
            try
            {
                LabItemDestructible destructible = itemObject.AddComponent<LabItemDestructible>();

                Assert.That(destructible.ApplyDamage(1f), Is.False);
                Assert.DoesNotThrow(() => destructible.OnDamage(100f, Vector3.zero, Vector3.forward));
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
            (LabItemDestructible destructible, _) = await CreateDestructibleAsync(dropCount: 2);
            int before = CountSpawnedObjects();

            Assert.That(destructible.ApplyDamage(0.01f), Is.True);
            Assert.That(destructible.ApplyDamage(10000f), Is.True);
            Assert.That((bool)destructible.IsDestroyed, Is.False);
            Assert.That(destructible.ApplyDamage(10f), Is.True);
            Assert.That(destructible.ApplyDamage(10f), Is.False);

            Assert.That(CountSpawnedObjects() - before, Is.EqualTo(2));
        });

        [UnityTest]
        public IEnumerator Crates_CountOnlyValidAttacksAndResetOnSpawn() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            foreach (int id in new[] { 1141, 1142 })
            {
                LabItemData data = CreateLabItemData(0, false);
                SetPrivateField(data, "m_id", id);
                SetPrivateField(data, "m_maxHealth", id == 1141 ? 1 : 10000);
                NetworkObject itemObject = await SpawnItemObjectAsync(data);
                var destructible = itemObject.GetComponent<LabItemDestructible>();
                Assert.That(destructible.CurrentHealth, Is.EqualTo(3f));
                foreach (float invalid in new[] { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                {
                    Assert.That(destructible.ApplyDamage(invalid), Is.False);
                }
                SetPrivateField(data, "m_isDestructible", false);
                Assert.That(destructible.ApplyDamage(1f), Is.False);
                SetPrivateField(data, "m_isDestructible", true);
                Assert.That(destructible.CurrentHealth, Is.EqualTo(3f));
                ((IDestructible)destructible).OnDamage(0.01f, Vector3.zero, Vector3.forward);
                Assert.That(destructible.CurrentHealth, Is.EqualTo(2f));
                Assert.That((bool)destructible.IsDestroyed, Is.False);
                ((IDestructible)destructible).OnDamage(10000f, Vector3.zero, Vector3.forward);
                Assert.That(destructible.CurrentHealth, Is.EqualTo(1f));
                Assert.That((bool)destructible.IsDestroyed, Is.False);
                Assert.That(destructible.ApplyDamage(25f), Is.True);
                Assert.That((bool)destructible.IsDestroyed, Is.True);
                Assert.That(destructible.ApplyDamage(25f), Is.False);
                await UniTask.WaitUntil(() => itemObject == null || !itemObject.IsValid)
                    .Timeout(System.TimeSpan.FromSeconds(3));
                itemObject = await SpawnItemObjectAsync(data);
                destructible = itemObject.GetComponent<LabItemDestructible>();
                Assert.That(destructible.CurrentHealth, Is.EqualTo(3f));
                Assert.That((bool)destructible.IsDestroyed, Is.False);
                m_runner.Despawn(itemObject);
            }
        });

        [UnityTest]
        public IEnumerator ApplyDamage_NonFiniteDamage_DoesNotChangeHealth() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            (LabItemDestructible destructible, _) = await CreateDestructibleAsync(dropCount: 0);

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
            (LabItemDestructible destructible, _) = await CreateDestructibleAsync(dropCount: 0);
            IDestructible kickTarget = destructible;

            kickTarget.OnDamage(4f, Vector3.one, Vector3.forward);

            Assert.That(destructible.CurrentHealth, Is.EqualTo(6f));
        });

        [UnityTest]
        public IEnumerator DestroySuspiciousCrate_SpawnsExactlyFourCards() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            (LabItemDestructible destructible, _) = await CreateDestructibleAsync(dropCount: 4);
            int before = CountSpawnedObjects();

            Assert.That(destructible.ApplyDamage(0.01f), Is.True);
            Assert.That(destructible.ApplyDamage(10000f), Is.True);
            Assert.That((bool)destructible.IsDestroyed, Is.False);
            Assert.That(destructible.ApplyDamage(10f), Is.True);

            Assert.That(CountSpawnedObjects() - before, Is.EqualTo(4));
        });

        [UnityTest]
        public IEnumerator DestroyCrate_SpawnsExactlyTwoCards() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            (LabItemDestructible destructible, _) = await CreateDestructibleAsync(dropCount: 2);
            int before = CountSpawnedObjects();

            Assert.That(destructible.ApplyDamage(0.01f), Is.True);
            Assert.That(destructible.ApplyDamage(10000f), Is.True);
            Assert.That((bool)destructible.IsDestroyed, Is.False);
            Assert.That(destructible.ApplyDamage(10f), Is.True);

            Assert.That(CountSpawnedObjects() - before, Is.EqualTo(2));
        });

        [UnityTest]
        public IEnumerator DestroyNonCrate_SpawnsNoCards() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            (LabItemDestructible destructible, _) = await CreateDestructibleAsync(dropCount: 0);
            int before = CountSpawnedObjects();

            Assert.That(destructible.ApplyDamage(10f), Is.True);

            Assert.That(CountSpawnedObjects() - before, Is.EqualTo(0));
        });

        [UnityTest]
        public IEnumerator DestroyCrate_WithAnyMissingWorldPrefab_SpawnsNothingAndLogsOnce() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            (LabItemDestructible destructible, _) = await CreateDestructibleAsync(
                dropCount: 2,
                includeMissingWorldPrefab: true);
            int before = CountSpawnedObjects();
            LogAssert.Expect(
                LogType.Error,
                $"[LabItemDestructible] {destructible.name}의 카드 월드 프리팹이 누락되었습니다.");
            Random.State originalState = Random.state;
            try
            {
                Random.InitState(3);
                Assert.That(destructible.ApplyDamage(0.01f), Is.True);
                Assert.That(destructible.ApplyDamage(10000f), Is.True);
                Assert.That((bool)destructible.IsDestroyed, Is.False);
                Assert.That(destructible.ApplyDamage(10f), Is.True);
                Assert.That(CountSpawnedObjects() - before, Is.EqualTo(0));
            }
            finally
            {
                Random.state = originalState;
            }
        });

        [UnityTest]
        public IEnumerator CorrectLabKey_OpensVaultAndDespawnsOnlyThatKey() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            GameManager gameManager = await WaitForGameManagerAsync();
            VaultController vault = CreateVault(gameManager);
            NetworkObject keyObject = await SpawnLabKeyAsync(gameManager.CorrectLabKeyIdentity);
            ItemPickup keyPickup = keyObject.GetComponent<ItemPickup>();
            Assert.That(keyPickup.ItemData, Is.TypeOf<LabItemData>());
            Assert.That(((LabItemData)keyPickup.ItemData).LabKeyIdentity, Is.EqualTo(gameManager.CorrectLabKeyIdentity));
            Assert.That(keyObject.GetComponent<Collider>(), Is.Not.Null);

            InvokeVaultTrigger(vault, keyObject.GetComponent<Collider>());
            await UniTask.DelayFrame(3);

            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.VaultOpened));
            Assert.That(keyObject == null || !keyObject.IsValid, Is.True);
        });

        [UnityTest]
        public IEnumerator WrongLabKey_DoesNotOpenOrDespawn() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            GameManager gameManager = await WaitForGameManagerAsync();
            VaultController vault = CreateVault(gameManager);
            LabKeyIdentity wrongIdentity = LabKeyRules.All.First(identity =>
                identity != LabKeyIdentity.None
                && identity != gameManager.CorrectLabKeyIdentity
                && identity != gameManager.TrapLabKeyIdentity);
            NetworkObject keyObject = await SpawnLabKeyAsync(wrongIdentity);

            InvokeVaultTrigger(vault, keyObject.GetComponent<Collider>());
            await UniTask.DelayFrame(1);

            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.Locked));
            Assert.That(keyObject.IsValid, Is.True);
        });

        [UnityTest]
        public IEnumerator LegacyVaultKey_DoesNotOpenVaultOrDespawnKey() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            GameManager gameManager = await WaitForGameManagerAsync();
            VaultController vault = CreateVault(gameManager);
            NetworkObject keyObject = await SpawnLegacyKeyAsync(gameManager.CorrectKeyColor);

            InvokeVaultTrigger(vault, keyObject.GetComponent<Collider>());
            await UniTask.DelayFrame(3);

            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.Locked));
            Assert.That(keyObject.IsValid, Is.True);
        });

        [UnityTest]
        public IEnumerator InitializeRound_SelectsOneNonNoneLabKeyOnce() => UniTask.ToCoroutine(async () =>
        {
            await StartRunnerAsync();
            GameManager gameManager = await WaitForGameManagerAsync();
            LabKeyIdentity selectedIdentity = gameManager.CorrectLabKeyIdentity;

            await UniTask.DelayFrame(3);

            Assert.That(selectedIdentity, Is.Not.EqualTo(LabKeyIdentity.None));
            Assert.That(gameManager.CorrectLabKeyIdentity, Is.EqualTo(selectedIdentity));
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

        private async UniTask StartRunnerAsync()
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
                SessionProperties = new Dictionary<string, SessionProperty> { { "TestMode", (SessionProperty)0 } }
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

        private async UniTask<NetworkObject> SpawnLabKeyAsync(LabKeyIdentity identity)
        {
            LabItemData itemData = ScriptableObject.CreateInstance<LabItemData>();
            m_runtimeAssets.Add(itemData);
            SetPrivateField(itemData, "m_labKeyIdentity", identity);
            return await SpawnKeyObjectAsync(itemData);
        }

        private async UniTask<NetworkObject> SpawnLegacyKeyAsync(VaultKeyColor color)
        {
            VaultKeyData itemData = ScriptableObject.CreateInstance<VaultKeyData>();
            m_runtimeAssets.Add(itemData);
            SetPrivateField(itemData, "m_color", color);
            return await SpawnKeyObjectAsync(itemData);
        }

        private async UniTask<NetworkObject> SpawnKeyObjectAsync(ItemData itemData)
        {
            NetworkObject prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(k_ItemFixturePath);
            Assert.That(prefab, Is.Not.Null);
            NetworkObject keyObject = await m_runner.SpawnAsync(
                prefab,
                Vector3.zero,
                Quaternion.identity,
                null,
                (runner, networkObject) => networkObject.GetComponent<ItemPickup>().SetItemData(itemData));
            if (keyObject.GetComponent<Collider>() == null)
            {
                keyObject.gameObject.AddComponent<BoxCollider>();
            }

            return keyObject;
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

        private async UniTask<(LabItemDestructible Destructible, NetworkObject ItemObject)> CreateDestructibleAsync(
            int dropCount,
            bool includeMissingWorldPrefab = false)
        {
            LabItemData itemData = CreateLabItemData(dropCount, includeMissingWorldPrefab);
            NetworkObject itemObject = await SpawnItemObjectAsync(itemData);
            return (itemObject.GetComponent<LabItemDestructible>(), itemObject);
        }

        private LabItemData CreateLabItemData(int dropCount, bool includeMissingWorldPrefab)
        {
            LabItemData itemData = ScriptableObject.CreateInstance<LabItemData>();
            m_runtimeAssets.Add(itemData);
            SetPrivateField(itemData, "m_isDestructible", true);
            SetPrivateField(itemData, "m_maxHealth", 10);
            SetPrivateField(itemData, "m_dropCount", dropCount);
            if (dropCount > 0)
            {
                SetPrivateField(itemData, "m_id", dropCount == 4 ? 1141 : 1142);
            }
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

        private async UniTask<NetworkObject> SpawnItemObjectAsync(ItemData itemData = null, bool withGravity = false)
        {
            string fixturePath = withGravity ? k_ItemWithGravityFixturePath : k_ItemFixturePath;
            NetworkObject prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>(fixturePath);
            Assert.That(prefab, Is.Not.Null, fixturePath);
            return await m_runner.SpawnAsync(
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
            var roots = new HashSet<GameObject>();
            foreach (NetworkObject networkObject in m_runner.GetAllNetworkObjects())
            {
                if (networkObject != null)
                {
                    roots.Add(networkObject.transform.root.gameObject);
                }
            }

            return roots.Count;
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

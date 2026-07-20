using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Data;
using GW_Devpirot.Managers;
using GW_Devpirot.Network;
using GW_Devpirot.Player;
using NUnit.Framework;
using Assert = NUnit.Framework.Assert;
using GW_Devpirot.Projectiles;
using GW_Devpirot.Systems;
using GW_Devpirot.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

using VContainer;
using VContainer.Unity;
#if UNITY_EDITOR
using UnityEditor;
#endif
namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 인벤토리의 핵심 비즈니스 로직(우선순위, 스택, 순환 탐색)을 정밀하게 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InventoryLogicPrecisionTest
    {
        private const float k_NetworkConditionTimeoutSeconds = 10.0f;
        private const float k_PhysicsConditionTimeoutSeconds = 2.0f;

        private NetworkRunner m_runner;
        private PlayerInventory m_inventory;
        private NetworkManager m_networkManager;
        private IObjectResolver m_container;
        private GameObject m_env;
        private readonly List<ScriptableObject> m_createdScriptableObjects = new List<ScriptableObject>();

        [UnitySetUp]
        public IEnumerator SetUp() => UniTask.ToCoroutine(async () =>
        {
            m_env = new GameObject("TestEnv");
            
            // 1. Mock NetworkManager & VContainer Setup
            var nmGO = new GameObject("NetworkManager");
            nmGO.transform.SetParent(m_env.transform);
            m_networkManager = nmGO.AddComponent<NetworkManager>();
            m_networkManager.IsTestMode = true; // [New]: 테스트 모드 지정
            
            var builder = new ContainerBuilder();
            builder.RegisterInstance(new SessionContextService()); // 세션 서비스 추가
            builder.Register<LinearBagCapacityPolicy>(Lifetime.Singleton).As<IBagCapacityPolicy>();
            builder.RegisterComponent(m_networkManager);
            m_container = builder.Build();
            m_container.Inject(m_networkManager); // 의존성 주입 (Construct 호출)

            // 2. NetworkRunner 시작 (Single 모드)
            m_runner = m_env.AddComponent<NetworkRunner>();
            VContainerNetworkObjectProvider provider = m_env.AddComponent<VContainerNetworkObjectProvider>();
            m_container.Inject(provider);
            var result = await m_runner.StartGame(new StartGameArgs
            {
                GameMode = GameMode.Single,
                SceneManager = m_env.AddComponent<NetworkSceneManagerDefault>()
            });

            if (!result.Ok)
            {
                NUnit.Framework.Assert.Fail($"Runner 시작 실패: {result.ShutdownReason}");
            }

            // 3. Player 프리팹 로드 및 스폰
            NetworkObject playerPrefab = null;
#if UNITY_EDITOR
            playerPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Game/Prefabs/Player.prefab");
#endif
            if (playerPrefab == null)
            {
                NUnit.Framework.Assert.Fail("Player 프리팹을 로드할 수 없습니다. 경로를 확인하세요: Assets/_Game/Prefabs/Player.prefab");
            }

            var obj = m_runner.Spawn(playerPrefab);
            m_inventory = obj.GetComponentInChildren<PlayerInventory>();
            
            // 의존성 주입 (NetworkManager 등)
            m_container.Inject(m_inventory);

            // 초기화 대기
            await UniTask.DelayFrame(1);
        });

        [UnityTearDown]
        public IEnumerator TearDown() => UniTask.ToCoroutine(async () =>
        {
            if (m_runner != null)
            {
                await m_runner.Shutdown();
            }

            if (m_env != null) Object.DestroyImmediate(m_env);

            for (int index = 0; index < m_createdScriptableObjects.Count; index++)
            {
                if (m_createdScriptableObjects[index] != null)
                {
                    Object.DestroyImmediate(m_createdScriptableObjects[index]);
                }
            }

            m_createdScriptableObjects.Clear();
        });

        [UnityTest]
        public IEnumerator Test_08_01_StoreInBag_CommitsCapacityWalletAndStackAtomically() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8101, 125, 300);
            InstallItemDatabase(item);

            bool stored = m_inventory.Internal_TryStoreInBag(item.ID, 2);
            await UniTask.DelayFrame(1);

            Assert.IsTrue(stored);
            Assert.AreEqual(250, m_inventory.UsedBagCapacity);
            Assert.AreEqual(600, m_inventory.Wallet);
            Assert.AreEqual(item.ID, m_inventory.BagItems[0].ItemID);
            Assert.AreEqual(2, m_inventory.BagItems[0].Amount);
        });

        [UnityTest]
        public IEnumerator Test_08_01A_StoreInBag_RejectsNonStorableItemWithoutMutation() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8111, 25, 40);
            JsonUtility.FromJsonOverwrite("{\"m_canStoreInBag\":false}", item);
            InstallItemDatabase(item);
            m_inventory.UsedBagCapacity = 10;
            m_inventory.Wallet = 20;
            InventoryItem[] before = CaptureBagItems();

            bool stored = m_inventory.Internal_TryStoreInBag(item.ID, 1);
            await UniTask.DelayFrame(1);

            Assert.IsFalse(stored);
            AssertBagUnchanged(before, 10, 20);
        });

        [UnityTest]
        public IEnumerator Test_08_01B_StoreInBag_RejectsEmojiCardWithoutMutation() => UniTask.ToCoroutine(async () =>
        {
            EmojiCardData emojiCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_00_Exclamation.asset");
            Assert.IsNotNull(emojiCard);
            InstallItemDatabase(emojiCard);
            m_inventory.UsedBagCapacity = 10;
            m_inventory.Wallet = 20;
            InventoryItem[] before = CaptureBagItems();

            bool stored = m_inventory.Internal_TryStoreInBag(emojiCard.ID, 1);
            await UniTask.DelayFrame(1);

            Assert.IsFalse(stored);
            AssertBagUnchanged(before, 10, 20);
        });

        [UnityTest]
        public IEnumerator Test_08_02_StoreInBag_RejectsCapacityOverflowWithoutMutation() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8102, 101, 300);
            InstallItemDatabase(item);
            m_inventory.UsedBagCapacity = 900;
            m_inventory.Wallet = 45;
            InventoryItem[] before = CaptureBagItems();

            bool stored = m_inventory.Internal_TryStoreInBag(item.ID, 1);
            await UniTask.DelayFrame(1);

            Assert.IsFalse(stored);
            AssertBagUnchanged(before, 900, 45);
        });

        [UnityTest]
        public IEnumerator Test_08_03_StoreInBag_RejectsFullBagWithoutMutation() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8103, 1, 5);
            InstallItemDatabase(item);
            for (int index = 0; index < m_inventory.BagItems.Length; index++)
            {
                m_inventory.BagItems.Set(index, new InventoryItem { ItemID = 9000 + index, Amount = 1 });
            }

            m_inventory.UsedBagCapacity = 20;
            m_inventory.Wallet = 77;
            InventoryItem[] before = CaptureBagItems();

            bool stored = m_inventory.Internal_TryStoreInBag(item.ID, 1);
            await UniTask.DelayFrame(1);

            Assert.IsFalse(stored);
            AssertBagUnchanged(before, 20, 77);
        });

        [UnityTest]
        public IEnumerator Test_08_04_StoreInBag_RejectsInvalidInputsAndMissingItemWithoutMutation() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8104, 10, 20);
            InstallItemDatabase(item);
            m_inventory.UsedBagCapacity = 12;
            m_inventory.Wallet = 34;
            InventoryItem[] before = CaptureBagItems();

            Assert.IsFalse(m_inventory.Internal_TryStoreInBag(0, 1));
            Assert.IsFalse(m_inventory.Internal_TryStoreInBag(item.ID, 0));
            Assert.IsFalse(m_inventory.Internal_TryStoreInBag(item.ID, -1));
            Assert.IsFalse(m_inventory.Internal_TryStoreInBag(999999, 1));
            await UniTask.DelayFrame(1);

            AssertBagUnchanged(before, 12, 34);
        });

        [UnityTest]
        public IEnumerator Test_08_05_StoreInBag_RejectsIntegerOverflowWithoutMutation() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8105, 2, 2);
            InstallItemDatabase(item);
            m_inventory.Wallet = int.MaxValue - 1;
            InventoryItem[] before = CaptureBagItems();

            bool stored = m_inventory.Internal_TryStoreInBag(item.ID, int.MaxValue);
            await UniTask.DelayFrame(1);

            Assert.IsFalse(stored);
            AssertBagUnchanged(before, 0, int.MaxValue - 1);
        });

        [UnityTest]
        public IEnumerator Test_08_06_BagMutations_RejectWithoutStateAuthority() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8106, 1, 1);
            InstallItemDatabase(item);
            GameObject authorityEnvironment = new GameObject("AuthorityProxyTest");
            NetworkRunner authorityRunner = authorityEnvironment.AddComponent<NetworkRunner>();
            VContainerNetworkObjectProvider authorityProvider = authorityEnvironment.AddComponent<VContainerNetworkObjectProvider>();
            m_container.Inject(authorityProvider);
            GameObject proxyEnvironment = new GameObject("ProxyRunner");
            NetworkRunner proxyRunner = proxyEnvironment.AddComponent<NetworkRunner>();
            VContainerNetworkObjectProvider proxyProvider = proxyEnvironment.AddComponent<VContainerNetworkObjectProvider>();
            m_container.Inject(proxyProvider);
            string sessionName = $"BagAuthority_{System.Guid.NewGuid():N}";

            try
            {
                StartGameResult authorityStart = await authorityRunner.StartGame(new StartGameArgs
                {
                    GameMode = GameMode.Shared,
                    SessionName = sessionName,
                    PlayerCount = 2,
                    SceneManager = authorityRunner.gameObject.AddComponent<NetworkSceneManagerDefault>()
                });
                StartGameResult proxyStart = await proxyRunner.StartGame(new StartGameArgs
                {
                    GameMode = GameMode.Shared,
                    SessionName = sessionName,
                    PlayerCount = 2,
                    SceneManager = proxyRunner.gameObject.AddComponent<NetworkSceneManagerDefault>()
                });
                Assert.IsTrue(authorityStart.Ok, authorityStart.ShutdownReason.ToString());
                Assert.IsTrue(proxyStart.Ok, proxyStart.ShutdownReason.ToString());

                NetworkObject playerPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Game/Prefabs/Player.prefab");
                NetworkObject authorityObject = authorityRunner.Spawn(playerPrefab);
                authorityRunner.SetPlayerObject(authorityObject.StateAuthority, authorityObject);
                NetworkObject proxyObject = await WaitForNetworkObjectAsync(
                    proxyRunner,
                    authorityObject.Id,
                    "Remote runner did not receive the spawned inventory proxy.");
                PlayerInventory proxyInventory = proxyObject.GetComponentInChildren<PlayerInventory>();
                proxyInventory.NetworkManagerInjected = m_networkManager;
                proxyInventory.BagCapacityPolicy = new LinearBagCapacityPolicy();
                Assert.IsFalse(proxyInventory.HasStateAuthority);
                Assert.IsFalse(proxyInventory.Internal_TryStoreInBag(item.ID, 1));
                Assert.AreEqual(0, proxyInventory.UsedBagCapacity);
                Assert.AreEqual(0, proxyInventory.Wallet);
                for (int index = 0; index < proxyInventory.BagItems.Length; index++)
                {
                    Assert.IsTrue(proxyInventory.BagItems[index].IsEmpty);
                }

                PlayerInventory authorityInventory = authorityObject.GetComponentInChildren<PlayerInventory>();
                authorityInventory.BagItems.Set(0, new InventoryItem { ItemID = item.ID, Amount = 1 });
                authorityInventory.UsedBagCapacity = 1;
                authorityInventory.Wallet = 77;
                await WaitForReplicatedBagCapacityAsync(
                    proxyInventory,
                    1,
                    "Remote inventory did not receive authoritative bag state.");

                Assert.AreEqual(1, proxyInventory.UsedBagCapacity, "Remote inventory did not receive authoritative bag state.");
                proxyInventory.ClearBagForStageEnd();
                await UniTask.DelayFrame(3);

                Assert.AreEqual(item.ID, authorityInventory.BagItems[0].ItemID);
                Assert.AreEqual(1, authorityInventory.UsedBagCapacity);
                Assert.AreEqual(77, authorityInventory.Wallet);

                authorityRunner.SetPlayerObject(authorityObject.StateAuthority, authorityObject);
                Assert.AreEqual(authorityObject, authorityRunner.GetPlayerObject(authorityObject.StateAuthority), "Authority runner lost its registered player object.");
                Assert.IsTrue(authorityInventory.HasStateAuthority, "Spawn owner must retain state authority before stage-end clearing.");
                int authorityActivePlayerCount = 0;
                foreach (PlayerRef activePlayer in authorityRunner.ActivePlayers)
                {
                    authorityActivePlayerCount++;
                }

                Assert.GreaterOrEqual(authorityActivePlayerCount, 1, "Authority runner must expose its local player through ActivePlayers.");
                StageEndBagClearer.ClearAll(authorityRunner);
                await WaitForReplicatedBagCapacityAsync(
                    proxyInventory,
                    0,
                    "Proxy did not receive the authoritative stage-end capacity reset.");

                Assert.AreEqual(0, authorityInventory.UsedBagCapacity, "Authoritative stage-end clear did not reset the owned inventory.");
                Assert.AreEqual(77, authorityInventory.Wallet);
                Assert.AreEqual(0, proxyInventory.UsedBagCapacity, "Proxy did not receive the authoritative stage-end capacity reset.");
                Assert.AreEqual(77, proxyInventory.Wallet, "Proxy wallet changed during authoritative stage-end clearing.");
                for (int index = 0; index < proxyInventory.BagItems.Length; index++)
                {
                    Assert.IsTrue(proxyInventory.BagItems[index].IsEmpty, $"Replicated bag slot {index} should be empty after stage end.");
                }

                StageEndBagClearer.ClearAll(authorityRunner);
                await UniTask.DelayFrame(3);
                Assert.AreEqual(0, proxyInventory.UsedBagCapacity);
                Assert.AreEqual(77, proxyInventory.Wallet, "Repeated stage-end clear must not alter wallet cash.");
            }
            finally
            {
                if (proxyRunner != null && proxyRunner.IsRunning)
                {
                    await proxyRunner.Shutdown();
                }

                if (authorityRunner != null && authorityRunner.IsRunning)
                {
                    await authorityRunner.Shutdown();
                }

                Object.DestroyImmediate(authorityEnvironment);
                Object.DestroyImmediate(proxyEnvironment);
            }
        });

        [UnityTest]
        public IEnumerator Test_08_07_ClearBagForStageEnd_ClearsBagAndCapacityButPreservesWallet() => UniTask.ToCoroutine(async () =>
        {
            m_inventory.BagItems.Set(0, new InventoryItem { ItemID = 8107, Amount = 3 });
            m_inventory.BagItems.Set(1, new InventoryItem { ItemID = 8108, Amount = 4 });
            m_inventory.UsedBagCapacity = 700;
            m_inventory.Wallet = 1234;

            m_inventory.ClearBagForStageEnd();
            await UniTask.DelayFrame(1);

            AssertBagEmpty();
            Assert.AreEqual(0, m_inventory.UsedBagCapacity);
            Assert.AreEqual(1234, m_inventory.Wallet);
        });

        [UnityTest]
        public IEnumerator Test_08_08_StageEndBagClearer_ClearsActivePlayerAndIsIdempotent() => UniTask.ToCoroutine(async () =>
        {
            m_inventory.BagItems.Set(0, new InventoryItem { ItemID = 8109, Amount = 3 });
            m_inventory.UsedBagCapacity = 375;
            m_inventory.Wallet = 444;
            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);

            StageEndBagClearer.ClearAll(m_runner);
            StageEndBagClearer.ClearAll(m_runner);
            await UniTask.DelayFrame(1);

            AssertBagEmpty();
            Assert.AreEqual(0, m_inventory.UsedBagCapacity);
            Assert.AreEqual(444, m_inventory.Wallet);
            Assert.IsNull(typeof(PlayerInventory).GetMethod("SettleBag"), "Stage end must not use the legacy delayed-settlement API.");
        });

        [Test]
        public void Test_08_09_BagCapacityProperties_UseCapacityPolicyAndSafeMinimums()
        {
            ItemData item = CreateBagItem(8110, 0, 0);

            Assert.AreEqual(1, item.BagCapacityCost);
            Assert.AreEqual(1000, m_inventory.MaxBagCapacity);
            m_inventory.UsedBagCapacity = 500;
            Assert.AreEqual(0.5f, m_inventory.BagUsageRatio, 0.0001f);
            Assert.AreEqual(0.8f, m_inventory.BagSpeedMultiplier, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Test_08_10_StoreInBag_RejectsFinalWalletOverflowWithoutMutation() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8111, 1, 10);
            InstallItemDatabase(item);
            m_inventory.Wallet = int.MaxValue - 5;
            InventoryItem[] before = CaptureBagItems();

            bool stored = m_inventory.Internal_TryStoreInBag(item.ID, 1);
            await UniTask.DelayFrame(1);

            Assert.IsFalse(stored);
            AssertBagUnchanged(before, 0, int.MaxValue - 5);
        });

        [UnityTest]
        public IEnumerator Test_08_11_StoreInBag_AllowsZeroPriceItem() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8112, 1, 0);
            InstallItemDatabase(item);
            m_inventory.Wallet = 9;

            bool stored = m_inventory.Internal_TryStoreInBag(item.ID, 1);
            await UniTask.DelayFrame(1);

            Assert.IsTrue(stored);
            Assert.AreEqual(1, m_inventory.UsedBagCapacity);
            Assert.AreEqual(9, m_inventory.Wallet);
            Assert.AreEqual(item.ID, m_inventory.BagItems[0].ItemID);
        });

        [Test]
        public void Test_08_12_StageEndTransition_EndsPlayingStageAndClearsExactlyOnce()
        {
            GameState state = GameState.Playing;
            int clearCount = 0;
            var objective = new RoundObjectiveState(RoundObjectivePhase.VaultOpened, 30, 30);

            RoundObjectiveTransition.ResolveTick(ref objective, true);
            Assert.AreEqual(RoundObjectivePhase.Arrested, objective.Phase, "The arrest deadline must win over escape completion in the same tick.");

            Assert.IsTrue(StageEndTransition.TryEnd(true, ref state, () => clearCount++));
            Assert.AreEqual(GameState.Ending, state);
            Assert.AreEqual(1, clearCount);

            Assert.IsFalse(StageEndTransition.TryEnd(true, ref state, () => clearCount++));
            Assert.AreEqual(GameState.Ending, state);
            Assert.AreEqual(1, clearCount);

            state = GameState.Playing;
            Assert.IsFalse(StageEndTransition.TryEnd(false, ref state, () => clearCount++));
            Assert.AreEqual(GameState.Playing, state);
            Assert.AreEqual(1, clearCount);
        }

        /// <summary>
        /// [기능]: 로비 복귀 요청이 거절되면 시도 횟수를 기록하고 다음 시도를 허용하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 거절 결과를 cooldown 뒤 재시도할 수 있도록 시도 횟수와 허용 상태를 검증합니다.
        /// </summary>
        [Test]
        public void Test_08_12_01_LobbyReturnRequestState_RecordsRejectedAttemptAndAllowsRetry()
        {
            var state = new LobbyReturnRequestState();

            Assert.IsFalse(state.RecordResult(NetworkOperationResult.Rejected("씬 전환 진행 중")));
            Assert.AreEqual(1, state.AttemptCount);
            Assert.IsTrue(state.CanAttempt);
            Assert.IsFalse(state.HasAcceptedRequest);

            Assert.IsTrue(state.RecordResult(NetworkOperationResult.Success("로비 복귀 시작")));
            Assert.AreEqual(2, state.AttemptCount);
            Assert.IsTrue(state.HasAcceptedRequest);
            Assert.IsFalse(state.CanAttempt);
        }

        /// <summary>
        /// [기능]: 로비 복귀 성공 결과가 한 번 수락되면 후속 결과를 중복 기록하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 성공 요청의 수락 상태와 멱등성을 검증합니다.
        /// </summary>
        [Test]
        public void Test_08_12_02_LobbyReturnRequestState_AcceptsSuccessOnlyOnce()
        {
            var state = new LobbyReturnRequestState();

            Assert.IsTrue(state.RecordResult(NetworkOperationResult.Success("첫 요청")));
            Assert.IsFalse(state.RecordResult(NetworkOperationResult.Success("중복 요청")));
            Assert.AreEqual(1, state.AttemptCount);
            Assert.IsTrue(state.HasAcceptedRequest);
            Assert.IsFalse(state.CanAttempt);
        }

        /// <summary>
        /// [기능]: 로비 복귀 요청이 연속 실패하면 최대 다섯 번 뒤 추가 시도를 차단하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 구조화된 영구 오류 구분이 없어 실패와 거절 모두 동일한 최대 시도 제한을 적용합니다.
        /// </summary>
        [Test]
        public void Test_08_12_03_LobbyReturnRequestState_ExhaustsAfterFiveFailures()
        {
            var state = new LobbyReturnRequestState();

            for (int attempt = 0; attempt < LobbyReturnRequestState.MaxAttempts; attempt++)
            {
                Assert.IsFalse(state.RecordResult(NetworkOperationResult.Failed("씬 전환 실패")));
            }

            Assert.AreEqual(5, state.AttemptCount);
            Assert.IsFalse(state.HasAcceptedRequest);
            Assert.IsFalse(state.CanAttempt);
            Assert.IsFalse(state.RecordResult(NetworkOperationResult.Rejected("추가 요청")));
            Assert.AreEqual(5, state.AttemptCount);
        }

        /// <summary>
        /// [기능]: 새 라운드 초기화가 로비 복귀 수락 및 시도 횟수를 모두 제거하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 재사용되는 요청 상태의 초기화 계약을 검증합니다.
        /// </summary>
        [Test]
        public void Test_08_12_04_LobbyReturnRequestState_ResetClearsAttemptsAndAcceptance()
        {
            var state = new LobbyReturnRequestState();
            state.RecordResult(NetworkOperationResult.Success("첫 요청"));

            state.Reset();

            Assert.AreEqual(0, state.AttemptCount);
            Assert.IsFalse(state.HasAcceptedRequest);
            Assert.IsTrue(state.CanAttempt);
        }

        /// <summary>
        /// [기능]: 실제 Single runner의 타이머 만료부터 스테이지 정리와 로비 복귀 요청 수락까지 핵심 라운드 계약을 연결해 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실제 GameScene baked GameManager와 권위 타이머, 가방 정리, 지갑 보존 및 거절 후 수락 흐름을 통합했습니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_08_12_05_CoreRoundLifecycle_ExpiresClearsBagAndAcceptsLobbyRetry() => UniTask.ToCoroutine(async () =>
        {
            Object.DontDestroyOnLoad(m_env);
            m_runner.SetPlayerObject(m_runner.LocalPlayer, m_inventory.GetComponentInParent<NetworkObject>());
            SetPrivateField(m_networkManager, "m_runner", m_runner);
            NetworkSceneAsyncOp gameSceneLoad = m_runner.LoadScene(
                SceneRef.FromIndex(m_networkManager.GameSceneIndex),
                LoadSceneMode.Additive,
                LocalPhysicsMode.None,
                true);
            await gameSceneLoad;

            GameManager gameManager = Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
            Assert.IsNotNull(gameManager, "GameScene의 baked GameManager를 찾지 못했습니다.");
            Assert.IsNotNull(gameManager.Object, "GameManager의 baked NetworkObject가 Runner에 등록되지 않았습니다.");
            Assert.IsTrue(gameManager.Object.IsValid, "GameManager의 baked NetworkObject가 유효하지 않습니다.");
            gameManager.NetworkManagerInjected = m_networkManager;
            SetPrivateField(gameManager, "m_roundTime", 0.05f);
            SetPrivateField(gameManager, "m_endingDuration", 0.05f);
            SetPrivateField(gameManager, "m_lobbyReturnRetryDelaySeconds", 0.05f);

            m_inventory.BagItems.Set(0, new InventoryItem { ItemID = 8112, Amount = 3 });
            m_inventory.UsedBagCapacity = 375;
            m_inventory.Wallet = 444;
            SetPrivateField(m_networkManager, "m_gameStartOperationState", 1);

            gameManager.StartGame();
            Assert.AreEqual(GameState.Playing, gameManager.CurrentState);
            await WaitForGameStateAsync(gameManager, GameState.Ending, "GameManager가 라운드 타이머 만료 뒤 Ending으로 전환되지 않았습니다.");

            AssertBagEmpty();
            Assert.AreEqual(0, m_inventory.UsedBagCapacity);
            Assert.AreEqual(444, m_inventory.Wallet);

            m_inventory.BagItems.Set(0, new InventoryItem { ItemID = 8113, Amount = 1 });
            m_inventory.UsedBagCapacity = 1;
            await WaitForLobbyReturnAttemptAsync(gameManager, 1, false);
            Assert.AreEqual(8113, m_inventory.BagItems[0].ItemID, "Ending 반복 갱신이 가방 정리를 두 번 실행했습니다.");
            Assert.AreEqual(1, m_inventory.UsedBagCapacity);
            Assert.AreEqual(444, m_inventory.Wallet);

            bool didCaptureLoadingGame = false;
            bool wasGateAcquiredAtLoadingGame = false;
            bool didCaptureLobbyCompletion = false;
            System.Action<NetworkConnectionState, NetworkConnectionState> captureAcceptedTransition = (_, nextState) =>
            {
                if (nextState == NetworkConnectionState.LoadingGame)
                {
                    didCaptureLoadingGame = true;
                    wasGateAcquiredAtLoadingGame = GetPrivateField<int>(
                        m_networkManager,
                        "m_gameStartOperationState") == 1;
                }
            };
            System.Action<NetworkRunner> captureLobbyCompletion = completedRunner =>
            {
                if (completedRunner == m_runner && didCaptureLoadingGame)
                {
                    didCaptureLobbyCompletion = true;
                }
            };
            try
            {
                m_networkManager.OnSceneLoadDone(m_runner);
                m_networkManager.ConnectionState.OnStateChanged += captureAcceptedTransition;
                m_networkManager.OnSceneLoadDoneEvent += captureLobbyCompletion;
                await WaitForAcceptedLobbyTransitionAsync(
                    () => didCaptureLoadingGame && didCaptureLobbyCompletion);
                Assert.IsTrue(
                    wasGateAcquiredAtLoadingGame,
                    "LoadingGame 이벤트 발행 시점에 씬 전환 게이트가 획득되어 있어야 합니다.");
                Assert.AreEqual(
                    NetworkConnectionState.RoomWaiting,
                    m_networkManager.ConnectionState.CurrentState,
                    "후속 로비 씬 완료 콜백이 RoomWaiting 상태를 적용해야 합니다.");
                Assert.AreEqual(
                    0,
                    GetPrivateField<int>(m_networkManager, "m_gameStartOperationState"),
                    "후속 로비 씬 완료 콜백이 씬 전환 게이트를 해제해야 합니다.");
            }
            finally
            {
                if (m_networkManager != null && m_networkManager.ConnectionState != null)
                {
                    m_networkManager.ConnectionState.OnStateChanged -= captureAcceptedTransition;
                }

                if (m_networkManager != null)
                {
                    m_networkManager.OnSceneLoadDoneEvent -= captureLobbyCompletion;
                }
            }
        });

        /// <summary>
        /// [기능]: 실제 baked MissionManager가 부분 플레이어 준비를 기다린 뒤 전원 준비 시 한 번만 미션을 분배하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Single runner의 ActivePlayers, PlayerObject 등록, 실제 PlayerMissionHandler RPC를 연결해 준비 장벽을 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_08_12_06_MissionManager_WaitsForPlayerObjectThenDistributesExactlyOnce() => UniTask.ToCoroutine(async () =>
        {
            Object.DontDestroyOnLoad(m_env);
            SetPrivateField(m_networkManager, "m_runner", m_runner);
            NetworkObject originalPlayerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.Despawn(originalPlayerObject);
            NetworkObject playerPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Game/Prefabs/Player.prefab");
            Assert.IsNotNull(playerPrefab);
            Assert.IsNull(
                m_runner.GetPlayerObject(m_runner.LocalPlayer),
                "부분 준비 단계에서는 ActivePlayer의 PlayerObject가 아직 등록되지 않아야 합니다.");

            Random.State previousRandomState = Random.state;
            bool previousUseScenePlayer = DevelopmentBootstrap.UseScenePlayer;
            Random.InitState(20260719);
            try
            {
                UnityEngine.Events.UnityAction<Scene, LoadSceneMode> suppressAutomaticPlayerSpawn = (loadedScene, _) =>
                {
                    if (loadedScene.buildIndex != m_networkManager.GameSceneIndex)
                    {
                        return;
                    }

                    PlayerSpawner playerSpawner = Object.FindFirstObjectByType<PlayerSpawner>(FindObjectsInactive.Include);
                    Assert.IsNotNull(playerSpawner, "GameScene의 baked PlayerSpawner가 필요합니다.");
                    SetPrivateField(playerSpawner, "m_playerPrefab", default(NetworkPrefabRef));
                    SetStaticPrivateField(
                        typeof(DevelopmentBootstrap),
                        "<UseScenePlayer>k__BackingField",
                        false);
                };
                SceneManager.sceneLoaded += suppressAutomaticPlayerSpawn;
                try
                {
                    NetworkSceneAsyncOp gameSceneLoad = m_runner.LoadScene(
                        SceneRef.FromIndex(m_networkManager.GameSceneIndex),
                        LoadSceneMode.Additive,
                        LocalPhysicsMode.None,
                        true);
                    await gameSceneLoad;
                }
                finally
                {
                    SceneManager.sceneLoaded -= suppressAutomaticPlayerSpawn;
                }

                GameManager gameManager = Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
                MissionManager missionManager = Object.FindFirstObjectByType<MissionManager>(FindObjectsInactive.Include);
                Assert.IsNotNull(gameManager, "GameScene의 baked GameManager가 필요합니다.");
                Assert.IsNotNull(missionManager, "GameScene의 baked MissionManager가 필요합니다.");
                Assert.IsTrue(missionManager.Object != null && missionManager.Object.IsValid);
                missionManager.GameManagerInjected = gameManager;
                SetPrivateField(gameManager, "m_roundTime", 30.0f);
                gameManager.StartGame();

                await WaitForFixedFramesAsync(3);

                Assert.IsFalse(GetPrivateField<bool>(missionManager, "m_hasGeneratedCurrentMission"));
                Assert.AreEqual(
                    MissionDistributionReadinessFailure.PlayerObjectNotReady,
                    GetPrivateField<MissionDistributionReadinessFailure>(missionManager, "m_lastReadinessFailure"));

                NetworkObject readyPlayerObject = m_runner.Spawn(
                    playerPrefab,
                    Vector3.zero,
                    Quaternion.identity,
                    m_runner.LocalPlayer);
                PlayerMissionHandler missionHandler = readyPlayerObject.GetComponentInChildren<PlayerMissionHandler>();
                Assert.IsNotNull(missionHandler);
                Assert.AreEqual(m_runner.LocalPlayer, readyPlayerObject.InputAuthority);
                NetworkObject registeredPlayerObject = m_runner.GetPlayerObject(m_runner.LocalPlayer);
                Assert.IsTrue(
                    registeredPlayerObject == null || registeredPlayerObject == readyPlayerObject,
                    "PlayerSpawner가 테스트에서 준비한 객체와 다른 PlayerObject를 등록하면 안 됩니다.");
                Assert.AreEqual(0, missionHandler.RevealedConditions.Count);

                int clearEventCount = 0;
                int revealedEventCount = 0;
                System.Action captureClear = () => clearEventCount++;
                System.Action<GW_Devpirot.Data.MissionComponentDTO> captureReveal = _ => revealedEventCount++;
                missionHandler.OnConditionsCleared += captureClear;
                missionHandler.OnConditionRevealed += captureReveal;
                try
                {
                    m_runner.SetPlayerObject(m_runner.LocalPlayer, readyPlayerObject);
                    await WaitForMissionGeneratedAsync(missionManager, missionHandler);

                    int revealedConditionCount = missionHandler.RevealedConditions.Count;
                    int clearCountAfterGeneration = clearEventCount;
                    int revealCountAfterGeneration = revealedEventCount;
                    Assert.Greater(revealedConditionCount, 0, "준비 완료 플레이어가 미션 RPC를 수신해야 합니다.");
                    Assert.Greater(clearCountAfterGeneration, 0, "새 미션 분배 전에 실제 handler clear 경로가 호출되어야 합니다.");
                    Assert.AreEqual(revealedConditionCount, revealCountAfterGeneration);

                    await WaitForFixedFramesAsync(5);

                    Assert.IsTrue(GetPrivateField<bool>(missionManager, "m_hasGeneratedCurrentMission"));
                    Assert.AreEqual(revealedConditionCount, missionHandler.RevealedConditions.Count);
                    Assert.AreEqual(clearCountAfterGeneration, clearEventCount, "후속 틱이 미션을 다시 초기화하면 안 됩니다.");
                    Assert.AreEqual(revealCountAfterGeneration, revealedEventCount, "후속 틱이 미션 RPC를 다시 보내면 안 됩니다.");
                }
                finally
                {
                    if (missionHandler != null)
                    {
                        missionHandler.OnConditionsCleared -= captureClear;
                        missionHandler.OnConditionRevealed -= captureReveal;
                    }
                }
            }
            finally
            {
                Random.state = previousRandomState;
                SetStaticPrivateField(
                    typeof(DevelopmentBootstrap),
                    "<UseScenePlayer>k__BackingField",
                    previousUseScenePlayer);
            }
        });

        [UnityTest]
        public IEnumerator Test_08_13_BagHudViewModel_BindsLocalReplicatedInventoryAndEmitsVisualOnlyState() => UniTask.ToCoroutine(async () =>
        {
            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);
            SetPrivateField(m_networkManager, "m_runner", m_runner);

            var viewModel = new InGameHUDViewModel(
                m_networkManager,
                null,
                null,
                new InGameClockLogic(),
                new LinearBagCapacityPolicy());
            BagCapacityHudState latestState = default;
            int changeCount = 0;
            viewModel.OnBagChanged += state =>
            {
                latestState = state;
                changeCount++;
            };

            try
            {
                viewModel.Tick();
                Assert.AreEqual(1, changeCount, "The HUD must bind the runner's local player inventory on its first update.");
                Assert.AreEqual(0.0f, latestState.FillAmount, 0.0001f);
                Assert.IsFalse(latestState.IsWarning);

                m_inventory.UsedBagCapacity = 800;
                await UniTask.DelayFrame(1);
                SetPrivateField(viewModel, "m_nextUpdateTime", 0.0f);
                viewModel.Tick();

                Assert.AreEqual(2, changeCount, "A replicated capacity change must emit one visual-state update.");
                Assert.AreEqual(0.8f, latestState.FillAmount, 0.0001f);
                Assert.IsTrue(latestState.IsWarning);

                SetPrivateField(viewModel, "m_nextUpdateTime", 0.0f);
                viewModel.Tick();
                Assert.AreEqual(2, changeCount, "Unchanged capacity must not cause repeated Canvas updates.");
            }
            finally
            {
                viewModel.Dispose();
            }
        });

        [UnityTest]
        public IEnumerator Test_08_14_MinimapView_LocalOffsetYaw90_ComposesRuntimeRectTransforms()
        {
            GameObject hudRoot = new GameObject("MinimapRuntimeHUD", typeof(RectTransform), typeof(InGameHUDView));
            hudRoot.transform.SetParent(m_env.transform, false);
            InGameHUDView view = hudRoot.GetComponent<InGameHUDView>();
            RectTransform viewport = CreateMinimapRect("Viewport", hudRoot.transform, new Vector2(200.0f, 200.0f));
            RectTransform content = CreateMinimapRect("Content", viewport, new Vector2(200.0f, 200.0f));
            Image mapImage = CreateMinimapRect("Map", content, new Vector2(200.0f, 200.0f)).gameObject.AddComponent<Image>();
            RectTransform localMarker = CreateMinimapRect("Local", viewport, new Vector2(16.0f, 16.0f));
            RectTransform remoteMarker = CreateMinimapRect("Remote", viewport, new Vector2(16.0f, 16.0f));
            RectTransform emojiMarker = CreateMinimapRect("Emoji", viewport, new Vector2(16.0f, 16.0f));
            Texture2D texture = new Texture2D(2, 2);
            Sprite sprite = Sprite.Create(texture, new Rect(0.0f, 0.0f, 2.0f, 2.0f), Vector2.one * 0.5f);
            MinimapMapDefinition definition = ScriptableObject.CreateInstance<MinimapMapDefinition>();

            try
            {
                SetPrivateField(definition, "m_mapSprite", sprite);
                SetPrivateField(definition, "m_worldCenter", Vector2.zero);
                SetPrivateField(definition, "m_worldSize", Vector2.one * 100.0f);
                SetPrivateField(definition, "m_northRotation", 0.0f);
                SetPrivateField(definition, "m_defaultZoom", 1.0f);
                SetPrivateField(view, "m_minimapDefinition", definition);
                SetPrivateField(view, "m_minimapMapImage", mapImage);
                SetPrivateField(view, "m_minimapViewport", viewport);
                SetPrivateField(view, "m_minimapContent", content);
                SetPrivateField(view, "m_localPlayerMarker", localMarker);
                SetPrivateField(view, "m_playerMarkers", new[] { remoteMarker });
                SetPrivateField(view, "m_emojiMapMarker", emojiMarker);

                yield return null;
                Canvas.ForceUpdateCanvases();

                var markers = new[]
                {
                    new MinimapMarkerDTO { WorldX = 35.0f, WorldZ = 5.0f, IsActive = true }
                };
                var frame = new MinimapFrameDTO
                {
                    HasLocalPlayer = true,
                    LocalWorldX = 10.0f,
                    LocalWorldZ = 5.0f,
                    LocalHeadingDegrees = 90.0f
                };
                System.Reflection.MethodInfo handler = typeof(InGameHUDView).GetMethod(
                    "HandleMinimapFrameChanged",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.IsNotNull(handler,
                    "Fusion authority를 별도 구성하지 않고 View의 런타임 프레임 소비 경로를 직접 검증합니다.");

                handler.Invoke(view, new object[] { markers, 1, frame });
                yield return null;
                Canvas.ForceUpdateCanvases();

                Assert.That(localMarker.anchoredPosition.x, Is.EqualTo(0.0f).Within(0.01f));
                Assert.That(localMarker.anchoredPosition.y, Is.EqualTo(0.0f).Within(0.01f));
                Assert.That(Mathf.DeltaAngle(content.localEulerAngles.z, 90.0f), Is.EqualTo(0.0f).Within(0.5f));
                Vector2 mapLocalPoint = new Vector2(20.0f, 10.0f);
                Vector2 composedLocalPoint = content.anchoredPosition
                    + (Vector2)(content.localRotation * (Vector3)mapLocalPoint);
                Assert.That(composedLocalPoint.x, Is.EqualTo(0.0f).Within(0.01f));
                Assert.That(composedLocalPoint.y, Is.EqualTo(0.0f).Within(0.01f));
                Assert.IsTrue(remoteMarker.gameObject.activeSelf);
                Assert.That(remoteMarker.anchoredPosition.x, Is.EqualTo(0.0f).Within(0.01f));
                Assert.That(remoteMarker.anchoredPosition.y, Is.EqualTo(50.0f).Within(0.01f));
            }
            finally
            {
                Object.DestroyImmediate(definition);
                Object.DestroyImmediate(sprite);
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(hudRoot);
            }
        }

        [UnityTest]
        public IEnumerator Test_09_01_StoreInBag_RejectsUnheldWorldItem() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8201, 25, 40);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            NetworkObject pickupObject = SpawnBagPickup(item, interaction.transform.position + interaction.transform.forward);

            bool stored = InvokeTryStoreHeldItemInBag(interaction);
            await UniTask.DelayFrame(1);

            Assert.IsFalse(stored);
            Assert.AreEqual(0, m_inventory.UsedBagCapacity);
            Assert.AreEqual(0, m_inventory.Wallet);
            Assert.IsTrue(pickupObject != null && pickupObject.IsValid);
        });

        [UnityTest]
        public IEnumerator Test_09_02_StoreInBag_StoresHeldItemOnceAndClearsHeldState() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8202, 125, 300);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            NetworkObject pickupObject = SpawnBagPickup(item, Vector3.up * 4.0f);
            SetHeldObjectId(interaction, pickupObject.Id);

            bool stored = InvokeTryStoreHeldItemInBag(interaction);
            await UniTask.DelayFrame(1);

            Assert.IsTrue(stored);
            Assert.AreEqual(125, m_inventory.UsedBagCapacity);
            Assert.AreEqual(300, m_inventory.Wallet);
            Assert.IsFalse(GetHeldObjectId(interaction).IsValid);
            Assert.IsTrue(pickupObject == null || !pickupObject.IsValid);
        });

        [UnityTest]
        public IEnumerator Test_09_03_StoreInBag_OverCapacityKeepsHeldItem() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8203, 11, 50);
            InstallItemDatabase(item);
            m_inventory.UsedBagCapacity = 990;
            m_inventory.Wallet = 70;
            PlayerInteractionController interaction = GetInteractionController();
            NetworkObject pickupObject = SpawnBagPickup(item, Vector3.up * 4.0f);
            SetHeldObjectId(interaction, pickupObject.Id);

            bool stored = InvokeTryStoreHeldItemInBag(interaction);
            await UniTask.DelayFrame(1);

            Assert.IsFalse(stored);
            Assert.AreEqual(990, m_inventory.UsedBagCapacity);
            Assert.AreEqual(70, m_inventory.Wallet);
            Assert.AreEqual(pickupObject.Id, GetHeldObjectId(interaction));
            Assert.IsTrue(pickupObject != null && pickupObject.IsValid);
        });

        [UnityTest]
        public IEnumerator Test_09_03A_StoreInBag_NonStorableItemKeepsHeldItem() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8213, 11, 50);
            JsonUtility.FromJsonOverwrite("{\"m_canStoreInBag\":false}", item);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            NetworkObject pickupObject = SpawnBagPickup(item, Vector3.up * 4.0f);
            SetHeldObjectId(interaction, pickupObject.Id);

            bool stored = InvokeTryStoreHeldItemInBag(interaction);
            await UniTask.DelayFrame(1);

            Assert.IsFalse(stored);
            Assert.AreEqual(pickupObject.Id, GetHeldObjectId(interaction));
            Assert.IsTrue(pickupObject != null && pickupObject.IsValid);
            Assert.AreEqual(0, m_inventory.UsedBagCapacity);
            Assert.AreEqual(0, m_inventory.Wallet);
        });

        [UnityTest]
        public IEnumerator Test_09_04_StoreInBag_RepeatedRequestDoesNotCreditTwice() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8204, 75, 120);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            NetworkObject pickupObject = SpawnBagPickup(item, Vector3.up * 4.0f);
            SetHeldObjectId(interaction, pickupObject.Id);

            Assert.IsTrue(InvokeTryStoreHeldItemInBag(interaction));
            Assert.IsFalse(InvokeTryStoreHeldItemInBag(interaction));
            await UniTask.DelayFrame(1);

            Assert.AreEqual(75, m_inventory.UsedBagCapacity);
            Assert.AreEqual(120, m_inventory.Wallet);
            Assert.AreEqual(1, m_inventory.BagItems[0].Amount);
        });

        [UnityTest]
        public IEnumerator Test_09_05_UnheldItemPromptDoesNotAdvertiseBagAndDirectRpcIsAbsent() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8205, 1, 1);
            InstallItemDatabase(item);
            NetworkObject pickupObject = SpawnBagPickup(item, Vector3.up * 4.0f);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);

            Assert.IsFalse(pickup.GetInteractText().Contains("[B]"));
            Assert.IsNull(typeof(ItemPickup).GetMethod("RPC_StoreInBag"));
            await UniTask.CompletedTask;
        });

        [UnityTest]
        public IEnumerator Test_09_06_InteractThenStoreInBag_UsesActualHeldPath() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8206, 90, 150);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(item, interactionOrigin + Vector3.forward * 1.25f);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);
            Physics.SyncTransforms();

            InvokeInteractionHandler(interaction, "HandleInteract", default);
            await UniTask.DelayFrame(1);

            IPickable pickable = pickup as IPickable;
            Assert.IsNotNull(pickable, "A production ItemPickup must be pickable through the E interaction path.");
            Assert.IsTrue(pickable.IsPicked);
            Assert.AreEqual(pickupObject.Id, GetHeldObjectId(interaction));
            Assert.IsTrue(pickupObject.IsValid, "Picking up must not collect or despawn the world item.");

            InvokeInteractionHandler(interaction, "HandleStoreInBag", default);
            await UniTask.DelayFrame(1);

            Assert.AreEqual(90, m_inventory.UsedBagCapacity);
            Assert.AreEqual(150, m_inventory.Wallet);
            Assert.IsFalse(GetHeldObjectId(interaction).IsValid);
            Assert.IsTrue(pickupObject == null || !pickupObject.IsValid);
        });

        [UnityTest]
        public IEnumerator Test_09_07_ItemPickup_InteractThenThrowRestoresPhysics() => UniTask.ToCoroutine(async () =>
        {
            ItemData item = CreateBagItem(8207, 10, 10);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(item, interactionOrigin + Vector3.forward * 1.25f);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);
            Rigidbody pickupBody = pickupObject.GetComponentInChildren<Rigidbody>(true);
            Collider[] pickupColliders = pickupObject.GetComponentsInChildren<Collider>(true);
            Physics.SyncTransforms();

            InvokeInteractionHandler(interaction, "HandleInteract", default);
            await UniTask.DelayFrame(1);

            Assert.IsTrue(((IPickable)pickup).IsPicked);
            Assert.IsTrue(pickupBody.isKinematic);
            for (int index = 0; index < pickupColliders.Length; index++)
            {
                Assert.IsFalse(pickupColliders[index].enabled);
            }

            InvokeInteractionHandler(interaction, "HandleThrow", default);
            await WaitForThrownPhysicsAsync(pickupBody);

            Assert.IsFalse(((IPickable)pickup).IsPicked);
            Assert.IsFalse(GetHeldObjectId(interaction).IsValid);
            Assert.IsTrue(pickupObject.IsValid);
            Assert.IsFalse(pickupBody.isKinematic);
            Assert.IsTrue(pickupBody.useGravity, "Thrown ItemPickup must restore Rigidbody gravity after being held.");
            Assert.Greater(pickupBody.linearVelocity.sqrMagnitude, 0.0f);
            for (int index = 0; index < pickupColliders.Length; index++)
            {
                Assert.IsTrue(pickupColliders[index].enabled);
            }
        });

        [UnityTest]
        public IEnumerator Test_09_08_EmojiCardInteractCollectsIntoHotbarInsteadOfHoldingWorldObject() => UniTask.ToCoroutine(async () =>
        {
            EmojiCardData emojiCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_04_Good.asset");
            Assert.IsNotNull(emojiCard, "GameScene emoji interaction test requires Emoji_04_Good.asset.");
            InstallItemDatabase(emojiCard);
            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);
            m_inventory.Items.Set(1, new InventoryItem { ItemID = 999999, Amount = 1 });
            m_inventory.Items.Set(4, new InventoryItem { ItemID = emojiCard.ID, Amount = 1, RecoveryCount = 1 });
            m_inventory.SelectedSlotIndex = 1;

            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(emojiCard, interactionOrigin + Vector3.forward * 1.25f);
            Physics.SyncTransforms();

            InvokeInteractionHandler(interaction, "HandleInteract", default);
            await UniTask.DelayFrame(1);

            Assert.AreEqual(emojiCard.ID, m_inventory.Items[4].ItemID,
                "E interaction must register an emoji card in the hotbar inventory.");
            Assert.AreEqual(2, m_inventory.Items[4].Amount,
                "The collected emoji card must stack into its matching hotbar slot.");
            Assert.AreEqual(4, m_inventory.SelectedSlotIndex,
                "Collecting an emoji card must select the slot that actually received the card.");
            Assert.IsFalse(GetHeldObjectId(interaction).IsValid,
                "An emoji card must not occupy the generic held-world-object path.");
            Assert.IsTrue(pickupObject == null || !pickupObject.IsValid,
                "The collected emoji world object must despawn after entering the hotbar.");
        });

        [UnityTest]
        public IEnumerator Test_09_09_EmojiCardWorldVisuals_AppliesSelectedSpriteAtlasUv()
        {
            EmojiCardData emojiCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_04_Good.asset");
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/world_card.prefab");
            Assert.IsNotNull(emojiCard);
            Assert.IsNotNull(prefab);

            GameObject instance = Object.Instantiate(prefab);
            try
            {
                ItemPickup pickup = instance.GetComponent<ItemPickup>();
                EmojiCardWorldVisuals visuals = instance.GetComponent<EmojiCardWorldVisuals>();
                MeshRenderer renderer = instance.GetComponentInChildren<MeshRenderer>(true);
                Assert.IsNotNull(pickup);
                Assert.IsNotNull(visuals);
                Assert.IsNotNull(renderer);

                pickup.SetItemData(emojiCard);
                visuals.UpdateVisuals();

                Assert.AreSame(emojiCard.CardMeshMaterial, renderer.sharedMaterial,
                    "Held emoji cards must replace the world prefab's default URP Lit material.");

                MaterialPropertyBlock propertyBlock = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(propertyBlock);
                Vector4 atlasTransform = propertyBlock.GetVector("_MainTex_ST");
                Rect rect = emojiCard.Icon.textureRect;
                Texture texture = emojiCard.Icon.texture;
                Vector4 expected = new Vector4(
                    rect.width / texture.width,
                    rect.height / texture.height,
                    rect.x / texture.width,
                    rect.y / texture.height);

                Assert.That(atlasTransform.x, Is.EqualTo(expected.x).Within(0.0001f));
                Assert.That(atlasTransform.y, Is.EqualTo(expected.y).Within(0.0001f));
                Assert.That(atlasTransform.z, Is.EqualTo(expected.z).Within(0.0001f));
                Assert.That(atlasTransform.w, Is.EqualTo(expected.w).Within(0.0001f));
            }
            finally
            {
                Object.Destroy(instance);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator Test_09_10_PlayerEquipment_RenderSynchronizesSelectedEmojiCard() => UniTask.ToCoroutine(async () =>
        {
            EmojiCardData firstCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_04_Good.asset");
            EmojiCardData secondCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_05_Bad.asset");
            Assert.IsNotNull(firstCard);
            Assert.IsNotNull(secondCard);
            InstallItemDatabase(firstCard, secondCard);

            PlayerEquipment equipment = m_inventory.GetComponent<PlayerEquipment>();
            Assert.IsNotNull(equipment);
            equipment.NetworkManagerInjected = m_networkManager;
            m_inventory.Items.Set(0, new InventoryItem { ItemID = firstCard.ID, Amount = 1 });
            m_inventory.Items.Set(1, new InventoryItem { ItemID = secondCard.ID, Amount = 1 });

            m_inventory.SelectedSlotIndex = 0;
            equipment.Render();
            await UniTask.DelayFrame(1);
            m_inventory.SelectedSlotIndex = 1;
            equipment.Render();
            await UniTask.DelayFrame(1);

            GameObject equippedModel = GetPrivateField<GameObject>(equipment, "m_currentEquippedModel");
            Assert.IsNotNull(equippedModel, "Selected emoji card must create a held equipment model.");
            ItemPickup equippedPickup = equippedModel.GetComponentInChildren<ItemPickup>(true);
            Assert.IsNotNull(equippedPickup);
            Assert.AreSame(secondCard, equippedPickup.ItemData,
                "The held model must match the currently selected hotbar emoji card.");
        });

        private ItemData CreateBagItem(int itemId, int bagCapacityCost, int sellPrice)
        {
            ItemData item = ScriptableObject.CreateInstance<ItemData>();
            SetPrivateField(item, "m_id", itemId);
            SetPrivateField(item, "m_bagCapacityCost", bagCapacityCost);
            SetPrivateField(item, "m_sellPrice", sellPrice);
            m_createdScriptableObjects.Add(item);
            return item;
        }

        private void InstallItemDatabase(params ItemData[] items)
        {
            ItemDatabase database = ScriptableObject.CreateInstance<ItemDatabase>();
            SetPrivateField(database, "m_allItemData", new List<ItemData>(items));
            SetPrivateField(m_networkManager, "m_itemDatabase", database);
            m_createdScriptableObjects.Add(database);
        }

        private PlayerInteractionController GetInteractionController()
        {
            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            Assert.IsNotNull(playerObject);
            PlayerInteractionController interaction = playerObject.GetComponentInChildren<PlayerInteractionController>(true);
            Assert.IsNotNull(interaction, "Player prefab must contain PlayerInteractionController.");
            Assert.IsTrue(interaction.HasStateAuthority);
            return interaction;
        }

        private NetworkObject SpawnBagPickup(ItemData item, Vector3 position)
        {
            NetworkObject prefab = AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Game/Prefabs/world_card.prefab");
            Assert.IsNotNull(prefab, "Bag interaction tests require the networked world_card prefab.");
            NetworkObject pickupObject = m_runner.Spawn(prefab, position, Quaternion.identity);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);
            Assert.IsNotNull(pickup);
            pickup.NetworkManagerInjected = m_networkManager;
            pickup.SetItemID(item.ID);
            return pickupObject;
        }

        private static bool InvokeTryStoreHeldItemInBag(PlayerInteractionController interaction)
        {
            System.Reflection.MethodInfo method = typeof(PlayerInteractionController).GetMethod(
                "TryStoreHeldItemInBag",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(method, "PlayerInteractionController must expose its held-only server transaction internally.");
            return (bool)method.Invoke(interaction, null);
        }

        private static Vector3 InvokeGetInteractionOrigin(PlayerInteractionController interaction)
        {
            System.Reflection.MethodInfo method = typeof(PlayerInteractionController).GetMethod(
                "GetInteractionOrigin",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(method, "PlayerInteractionController must expose its production interaction origin internally.");
            return (Vector3)method.Invoke(interaction, null);
        }

        private static void InvokeInteractionHandler(
            PlayerInteractionController interaction,
            string methodName,
            NetworkInputData input)
        {
            System.Reflection.MethodInfo method = typeof(PlayerInteractionController).GetMethod(
                methodName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(method, $"Expected interaction handler {methodName}.");
            method.Invoke(interaction, new object[] { input });
        }

        private static void SetHeldObjectId(PlayerInteractionController interaction, NetworkId heldObjectId)
        {
            System.Reflection.PropertyInfo property = typeof(PlayerInteractionController).GetProperty(
                "m_heldObjectId",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(property);
            property.SetValue(interaction, heldObjectId);
        }

        private static NetworkId GetHeldObjectId(PlayerInteractionController interaction)
        {
            System.Reflection.PropertyInfo property = typeof(PlayerInteractionController).GetProperty(
                "m_heldObjectId",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(property);
            return (NetworkId)property.GetValue(interaction);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            System.Reflection.FieldInfo field = target.GetType().GetField(
                fieldName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Expected private field {fieldName} on {target.GetType().Name}.");
            field.SetValue(target, value);
        }

        private static RectTransform CreateMinimapRect(string name, Transform parent, Vector2 size)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>
        /// [기능]: 테스트 대상의 지정한 private 필드 값을 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: GameManager의 실제 로비 복귀 상태를 제품 API 추가 없이 관찰합니다.
        /// </summary>
        private static T GetPrivateField<T>(object target, string fieldName)
        {
            System.Reflection.FieldInfo field = target.GetType().GetField(
                fieldName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Expected private field {fieldName} on {target.GetType().Name}.");
            return (T)field.GetValue(target);
        }

        /// <summary>
        /// [기능]: 테스트 fixture 구성을 위해 지정한 타입의 private static 필드를 설정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: GameScene 자동 플레이어 연결을 끄고 부분 준비 상태를 실제 Runner에서 재현합니다.
        /// </summary>
        private static void SetStaticPrivateField(System.Type targetType, string fieldName, object value)
        {
            System.Reflection.FieldInfo field = targetType.GetField(
                fieldName,
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Expected private static field {fieldName} on {targetType.Name}.");
            field.SetValue(null, value);
        }

        private InventoryItem[] CaptureBagItems()
        {
            InventoryItem[] result = new InventoryItem[m_inventory.BagItems.Length];
            for (int index = 0; index < result.Length; index++)
            {
                result[index] = m_inventory.BagItems[index];
            }

            return result;
        }

        private void AssertBagUnchanged(InventoryItem[] expectedItems, int expectedCapacity, int expectedWallet)
        {
            Assert.AreEqual(expectedCapacity, m_inventory.UsedBagCapacity);
            Assert.AreEqual(expectedWallet, m_inventory.Wallet);
            Assert.AreEqual(expectedItems.Length, m_inventory.BagItems.Length);
            for (int index = 0; index < expectedItems.Length; index++)
            {
                Assert.AreEqual(expectedItems[index].ItemID, m_inventory.BagItems[index].ItemID, $"Bag item ID changed at slot {index}.");
                Assert.AreEqual(expectedItems[index].Amount, m_inventory.BagItems[index].Amount, $"Bag amount changed at slot {index}.");
            }
        }

        private void AssertBagEmpty()
        {
            for (int index = 0; index < m_inventory.BagItems.Length; index++)
            {
                Assert.IsTrue(m_inventory.BagItems[index].IsEmpty, $"Bag slot {index} should be empty.");
            }
        }

        /// <summary>
        /// [시나리오]: 인벤토리가 비어있을 때, 현재 선택된 슬롯에 아이템이 우선적으로 들어가는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_01_Priority_Slot_Assignment() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
            int selectedSlot = 3;
            m_inventory.SelectedSlotIndex = selectedSlot;
            await UniTask.DelayFrame(1); // 동기화 대기

            // [Act]
            m_inventory.Internal_AddItem(200, 1);

            // [Assert]
            NUnit.Framework.Assert.AreEqual(200, m_inventory.Items[selectedSlot].ItemID, 
                $"슬롯 {selectedSlot}에 아이템이 우선적으로 추가되어야 합니다.");
        });

        /// <summary>
        /// [시나리오]: 동일한 ID의 아이템을 추가할 때, 기존 슬롯에 수량이 합산되는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_02_Stacking_Logic() => UniTask.ToCoroutine(async () =>
        {
            await UniTask.CompletedTask;
            // [Arrange]
            int itemId = 200;
            m_inventory.Internal_AddItem(itemId, 5);
            
            // [Act]
            m_inventory.Internal_AddItem(itemId, 10);

            // [Assert]
            NUnit.Framework.Assert.AreEqual(15, m_inventory.Items[0].Amount, 
                "동일 아이템은 새 슬롯을 차지하지 않고 기존 슬롯에 합산되어야 합니다.");
            NUnit.Framework.Assert.IsTrue(m_inventory.Items[1].IsEmpty, "두 번째 슬롯은 비어있어야 합니다.");
        });

        /// <summary>
        /// [시나리오]: 선택된 슬롯 이후에 빈자리가 없을 경우, 인덱스 0부터 다시 탐색(순환)하여 빈자리를 찾는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_03_WrapAround_Search() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
            // 슬롯 1번만 비우고 나머지 0, 2~19번 슬롯을 모두 채움
            for (int i = 0; i < 20; i++)
            {
                if (i == 1) continue;
                m_inventory.Items.Set(i, new InventoryItem { ItemID = 999, Amount = 1 });
            }
            
            // 15번 슬롯 선택 (이후 16~19번은 이미 가득 찬 상태)
            m_inventory.SelectedSlotIndex = 15;
            await UniTask.DelayFrame(1);

            // [Act]
            m_inventory.Internal_AddItem(200, 1);

            // [Assert]
            NUnit.Framework.Assert.AreEqual(200, m_inventory.Items[1].ItemID, 
                "15~19번 슬롯이 가득 찼으므로 다시 앞쪽의 1번 슬롯을 찾아야 합니다.");
        });

        /// <summary>
        /// [시나리오]: ItemID가 같더라도 RecoveryCount가 다르면 별도의 아이템 스택으로 취급되는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_04_Recovery_Count_Isolation() => UniTask.ToCoroutine(async () =>
        {
            await UniTask.CompletedTask;
            // [Arrange]
            int itemId = 200;
            m_inventory.Internal_AddItem(itemId, 1, recoveryCount: 0);
            
            // [Act]
            m_inventory.Internal_AddItem(itemId, 1, recoveryCount: 1);

            // [Assert]
            NUnit.Framework.Assert.AreEqual(0, m_inventory.Items[0].RecoveryCount);
            NUnit.Framework.Assert.AreEqual(1, m_inventory.Items[1].RecoveryCount, 
                "RecoveryCount가 다르면 별개의 슬롯을 점유해야 합니다.");
        });

        /// <summary>
        /// [시나리오]: 인벤토리가 완전히 가득 찼을 때, 아이템 추가가 무시되고 기존 상태가 유지되는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_05_Full_Inventory_Boundary() => UniTask.ToCoroutine(async () =>
        {
            await UniTask.CompletedTask;
            // [Arrange]
            for (int i = 0; i < 20; i++)
            {
                m_inventory.Items.Set(i, new InventoryItem { ItemID = i + 1, Amount = 1 });
            }

            // [Act]
            m_inventory.Internal_AddItem(999, 1);

            // [Assert]
            for (int i = 0; i < 20; i++)
            {
                NUnit.Framework.Assert.AreNotEqual(999, m_inventory.Items[i].ItemID, "가득 찬 인벤토리에는 새로운 아이템이 추가되어서는 안 됩니다.");
            }
        });

        /// <summary>
        /// [시나리오]: 월드에 스폰된 ItemPickup 객체의 RPC_Collect가 실행되었을 때, 
        /// 플레이어 프리팹이 분할된 구조에서도 GetComponentInChildren을 통해 인벤토리를 성공적으로 탐색하고 아이템을 습득하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 아이템 픽업 획득 통합 테스트 시나리오 구현 및 널 안정성 강화
        /// </summary>
        [UnityTest]
        public IEnumerator Test_06_ItemPickup_RPC_Collect_Success() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
            NUnit.Framework.Assert.IsNotNull(m_networkManager, "NetworkManager 필드가 Setup에서 할당되지 않았습니다.");
            NUnit.Framework.Assert.IsNotNull(m_inventory, "m_inventory가 Setup에서 할당되지 않았습니다.");

            var dbField = typeof(NetworkManager).GetField("m_itemDatabase", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var db = UnityEditor.AssetDatabase.LoadAssetAtPath<GW_Devpirot.Items.ItemDatabase>("Assets/_Game/Data/Items/ItemDatabase.asset");
            NUnit.Framework.Assert.IsNotNull(db, "ItemDatabase 에셋을 로드하지 못했습니다.");

            if (dbField != null)
            {
                dbField.SetValue(m_networkManager, db);
            }

            // 플레이어 인스턴스를 러너의 LocalPlayer 오브젝트로 등록하여 GetPlayerObject 탐색이 가능하도록 보완
            var playerObj = m_inventory.GetComponentInParent<NetworkObject>();
            NUnit.Framework.Assert.IsNotNull(playerObj, "플레이어 NetworkObject를 찾을 수 없습니다.");
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObj);

            // ItemDatabase에서 첫 번째 실물 아이템 데이터를 동적으로 획득
            var allItemsField = typeof(GW_Devpirot.Items.ItemDatabase).GetField("m_allItemData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var allItems = allItemsField?.GetValue(db) as List<GW_Devpirot.Items.ItemData>;
            NUnit.Framework.Assert.IsNotNull(allItems, "ItemData 목록을 가져올 수 없습니다.");
            NUnit.Framework.Assert.IsTrue(allItems.Count > 0, "ItemDatabase에 등록된 아이템이 없습니다.");

            var itemData = allItems[0];
            NUnit.Framework.Assert.IsNotNull(itemData, "첫 번째 아이템 데이터가 null입니다.");
            int targetItemId = itemData.ID;
            NUnit.Framework.Assert.IsNotNull(itemData.WorldPrefab, "아이템 WorldPrefab이 누락되었습니다.");

            // 월드 프리팹 스폰
            var pickupObj = m_runner.Spawn(itemData.WorldPrefab, new Vector3(0, 5, 0), Quaternion.identity);
            var pickup = pickupObj != null ? pickupObj.GetComponent<ItemPickup>() : null;
            NUnit.Framework.Assert.IsNotNull(pickup, "스폰된 프리팹에 ItemPickup 컴포넌트가 없습니다.");

            // 의존성 수동 주입
            pickup.NetworkManagerInjected = m_networkManager;
            pickup.SetItemID(targetItemId);
            
            // 동기화 대기
            await UniTask.DelayFrame(2);

            // [Act]
            // 로컬 플레이어 권한으로 RPC_Collect 직접 실행
            pickup.RPC_Collect(m_runner.LocalPlayer);

            // RPC 호출 및 제거 완료 대기
            await UniTask.Delay(500);

            // [Assert]
            // 인벤토리의 특정 슬롯에 해당 아이템 ID가 등록되었는지 확인
            bool found = false;
            for (int i = 0; i < m_inventory.Items.Length; i++)
            {
                if (m_inventory.Items[i].ItemID == targetItemId)
                {
                    found = true;
                    break;
                }
            }

            NUnit.Framework.Assert.IsTrue(found, $"인벤토리에서 획득한 아이템 ID {targetItemId}를 찾을 수 있어야 합니다.");
            NUnit.Framework.Assert.IsTrue(pickupObj == null || !pickupObj.IsValid, "수집된 아이템 월드 객체는 데스폰되어야 합니다.");
        });

        /// <summary>
        /// [기능]: 손 슬롯이 가득 찬 경우 획득 실패가 원자적으로 처리되고 월드 아이템이 유지되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 보상 실패에도 픽업이 소멸하던 회귀를 방지합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_06_02_FullInventory_PickupRemainsInWorld() => UniTask.ToCoroutine(async () =>
        {
            var databaseField = typeof(NetworkManager).GetField("m_itemDatabase", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var database = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/Items/ItemDatabase.asset");
            NUnit.Framework.Assert.IsNotNull(database, "ItemDatabase 에셋을 로드하지 못했습니다.");
            databaseField?.SetValue(m_networkManager, database);

            var allItemsField = typeof(ItemDatabase).GetField("m_allItemData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var allItems = allItemsField?.GetValue(database) as List<ItemData>;
            NUnit.Framework.Assert.IsNotNull(allItems, "ItemData 목록을 가져올 수 없습니다.");
            NUnit.Framework.Assert.IsTrue(allItems.Count > 0, "ItemDatabase에 등록된 아이템이 없습니다.");

            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);
            for (int i = 0; i < m_inventory.HandSlotCount; i++)
            {
                m_inventory.Items.Set(i, new InventoryItem { ItemID = 9000 + i, Amount = 1 });
            }

            ItemData itemData = allItems[0];
            NetworkObject pickupObject = m_runner.Spawn(itemData.WorldPrefab, Vector3.up * 5.0f, Quaternion.identity);
            ItemPickup pickup = pickupObject.GetComponent<ItemPickup>();
            pickup.NetworkManagerInjected = m_networkManager;
            pickup.SetItemID(itemData.ID);
            await UniTask.DelayFrame(2);

            pickup.RPC_Collect(m_runner.LocalPlayer);
            await UniTask.DelayFrame(2);

            NUnit.Framework.Assert.IsTrue(pickupObject != null && pickupObject.IsValid, "인벤토리 적재 실패 시 월드 아이템이 유지되어야 합니다.");
            for (int i = 0; i < m_inventory.HandSlotCount; i++)
            {
                NUnit.Framework.Assert.AreNotEqual(itemData.ID, m_inventory.Items[i].ItemID, "실패한 획득은 인벤토리를 부분 변경하면 안 됩니다.");
            }
        });

        /// <summary>
        /// [기능]: 클라이언트가 임의 수량을 요청할 수 있었던 공개 인벤토리 RPC가 제거되었는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: RpcSources.All 기반 치팅 표면의 재도입을 방지합니다.
        /// </summary>
        [Test]
        public void Test_06_03_InventoryMutationRpc_IsNotExposed()
        {
            System.Type inventoryType = typeof(PlayerInventory);
            NUnit.Framework.Assert.IsNull(inventoryType.GetMethod("RPC_AddItem"), "아이템 추가 RPC는 외부에 노출되면 안 됩니다.");
            NUnit.Framework.Assert.IsNull(inventoryType.GetMethod("RPC_RemoveItem"), "아이템 제거 RPC는 외부에 노출되면 안 됩니다.");
            NUnit.Framework.Assert.IsNull(inventoryType.GetMethod("RPC_ConsumeItem"), "아이템 소비 RPC는 외부에 노출되면 안 됩니다.");
        }

        /// <summary>
        /// [시나리오]: 월드에 스폰된 이모지 데칼 카드 아이템을 획득(RPC_Collect)하면, 인벤토리의 빈 슬롯에 정상 등록되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 데칼 라이프사이클 분할 검증 테스트 (1단계: 획득) 구현
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_01_DecalItem_Pickup_Success() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
            NUnit.Framework.Assert.IsNotNull(m_networkManager, "NetworkManager 필드가 Setup에서 누락되었습니다.");
            NUnit.Framework.Assert.IsNotNull(m_inventory, "m_inventory가 Setup에서 누락되었습니다.");

            var dbField = typeof(NetworkManager).GetField("m_itemDatabase", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var db = UnityEditor.AssetDatabase.LoadAssetAtPath<GW_Devpirot.Items.ItemDatabase>("Assets/_Game/Data/Items/ItemDatabase.asset");
            NUnit.Framework.Assert.IsNotNull(db, "ItemDatabase 에셋을 로드하지 못했습니다.");

            if (dbField != null)
            {
                dbField.SetValue(m_networkManager, db);
            }

            var playerObj = m_inventory.GetComponentInParent<NetworkObject>();
            NUnit.Framework.Assert.IsNotNull(playerObj, "플레이어 NetworkObject를 찾을 수 없습니다.");
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObj);

            // 이모지 카드 데이터 추출
            EmojiCardData emojiCard = null;
            var allItemsField = typeof(GW_Devpirot.Items.ItemDatabase).GetField("m_allItemData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var allItems = allItemsField?.GetValue(db) as List<GW_Devpirot.Items.ItemData>;
            NUnit.Framework.Assert.IsNotNull(allItems, "ItemData 목록을 가져올 수 없습니다.");

            for (int i = 0; i < allItems.Count; i++)
            {
                if (allItems[i] is EmojiCardData card && card.ProjectilePrefab != null)
                {
                    emojiCard = card;
                    break;
                }
            }
            NUnit.Framework.Assert.IsNotNull(emojiCard, "아이템 데이터베이스에서 유효한 데칼 EmojiCardData를 찾지 못했습니다.");

            // 월드 프리팹 스폰
            var pickupObj = m_runner.Spawn(emojiCard.WorldPrefab, playerObj.transform.position + Vector3.up * 0.5f, Quaternion.identity);
            var pickup = pickupObj != null ? pickupObj.GetComponent<ItemPickup>() : null;
            NUnit.Framework.Assert.IsNotNull(pickup, "스폰된 프리팹에 ItemPickup 컴포넌트가 없습니다.");

            pickup.NetworkManagerInjected = m_networkManager;
            pickup.SetItemID(emojiCard.ID);
            await UniTask.DelayFrame(2);

            // [Act] - RPC_Collect 호출로 아이템 획득
            pickup.RPC_Collect(m_runner.LocalPlayer);
            await UniTask.Delay(500); // 획득 대기

            // [Assert] - 인벤토리 슬롯 존재 여부 확인 및 픽업 소멸 확인
            bool found = false;
            for (int i = 0; i < m_inventory.Items.Length; i++)
            {
                if (m_inventory.Items[i].ItemID == emojiCard.ID)
                {
                    found = true;
                    break;
                }
            }

            NUnit.Framework.Assert.IsTrue(found, $"인벤토리에서 획득한 이모지 ID {emojiCard.ID}를 찾을 수 있어야 합니다.");
            NUnit.Framework.Assert.IsTrue(pickupObj == null || !pickupObj.IsValid, "수집된 아이템 월드 객체는 데스폰되어야 합니다.");
        });

        /// <summary>
        /// [시나리오]: 인벤토리에 이모지 카드가 들어있는 상태에서 슬롯을 선택(SelectedSlotIndex)하면 핫바 슬롯이 정상 변경되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 데칼 라이프사이클 분할 검증 테스트 (2단계: 핫바 선택) 구현
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_02_DecalItem_Hotbar_Selection() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
            int targetItemId = 200; // 가상 이모지 카드 ID
            m_inventory.Internal_AddItem(targetItemId, 1);
            int assignedSlot = -1;
            for (int i = 0; i < m_inventory.Items.Length; i++)
            {
                if (m_inventory.Items[i].ItemID == targetItemId)
                {
                    assignedSlot = i;
                    break;
                }
            }
            NUnit.Framework.Assert.AreNotEqual(-1, assignedSlot, "인벤토리에 이모지 아이템 등록을 실패했습니다.");

            // [Act] - 핫바 슬롯 선택
            m_inventory.SelectedSlotIndex = assignedSlot;
            await UniTask.DelayFrame(2);

            // [Assert] - 슬롯 매치 확인
            NUnit.Framework.Assert.AreEqual(assignedSlot, m_inventory.SelectedSlotIndex, "SelectedSlotIndex가 지정한 슬롯 인덱스로 올바르게 변경되어야 합니다.");
        });

        /// <summary>
        /// [기능]: 서로 다른 이모지 핫바 슬롯을 선택하면 손 장착 모델의 아이템 데이터도 선택 카드로 교체되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 핫바 인덱스만 변경되고 손 모델이 이전 이모지로 남는 회귀를 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_02A_EmojiHotbarSelection_UpdatesHeldModelItemData() => UniTask.ToCoroutine(async () =>
        {
            EmojiCardData firstCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_00_Exclamation.asset");
            EmojiCardData secondCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_01_Question.asset");
            Assert.IsNotNull(firstCard);
            Assert.IsNotNull(secondCard);
            InstallItemDatabase(firstCard, secondCard);

            Assert.IsTrue(m_inventory.Internal_TryAddItem(firstCard.ID, 1));
            Assert.IsTrue(m_inventory.Internal_TryAddItem(secondCard.ID, 1));

            int secondSlot = -1;
            for (int index = 0; index < m_inventory.HandSlotCount; index++)
            {
                if (m_inventory.Items[index].ItemID == secondCard.ID)
                {
                    secondSlot = index;
                    break;
                }
            }

            Assert.GreaterOrEqual(secondSlot, 0);
            PlayerEquipment equipment = m_inventory.GetComponentInParent<NetworkObject>()
                .GetComponentInChildren<PlayerEquipment>(true);
            Assert.IsNotNull(equipment);
            equipment.NetworkManagerInjected = m_networkManager;

            m_inventory.SelectedSlotIndex = secondSlot;
            m_inventory.OnSelectedSlotChanged();
            await UniTask.DelayFrame(2);

            GameObject equippedModel = GetPrivateField<GameObject>(equipment, "m_currentEquippedModel");
            Assert.IsNotNull(equippedModel, "선택한 이모지의 손 장착 모델이 생성되어야 합니다.");
            ItemPickup equippedPickup = equippedModel.GetComponentInChildren<ItemPickup>(true);
            Assert.IsNotNull(equippedPickup);
            Assert.AreSame(secondCard, equippedPickup.ItemData, "손 장착 모델은 현재 선택한 이모지 데이터를 사용해야 합니다.");
        });

        /// <summary>
        /// [시나리오]: 선택한 데칼 카드를 투척할 때, 슬롯에서 카드가 소모(차감)되고 월드에 EmojiProjectile 투사체가 생성되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 데칼 라이프사이클 분할 검증 테스트 (3단계: 투척 및 소모) 구현
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_03_DecalItem_Throw_ConsumesItemAndSpawns() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
            NUnit.Framework.Assert.IsNotNull(m_networkManager, "NetworkManager 필드가 Setup에서 누락되었습니다.");
            NUnit.Framework.Assert.IsNotNull(m_inventory, "m_inventory가 Setup에서 누락되었습니다.");

            var dbField = typeof(NetworkManager).GetField("m_itemDatabase", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var db = UnityEditor.AssetDatabase.LoadAssetAtPath<GW_Devpirot.Items.ItemDatabase>("Assets/_Game/Data/Items/ItemDatabase.asset");
            NUnit.Framework.Assert.IsNotNull(db, "ItemDatabase 에셋을 로드하지 못했습니다.");

            if (dbField != null)
            {
                dbField.SetValue(m_networkManager, db);
            }

            var playerObj = m_inventory.GetComponentInParent<NetworkObject>();
            NUnit.Framework.Assert.IsNotNull(playerObj, "플레이어 NetworkObject를 찾을 수 없습니다.");
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObj);

            EmojiCardData emojiCard = null;
            var allItemsField = typeof(GW_Devpirot.Items.ItemDatabase).GetField("m_allItemData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var allItems = allItemsField?.GetValue(db) as List<GW_Devpirot.Items.ItemData>;
            NUnit.Framework.Assert.IsNotNull(allItems, "ItemData 목록을 가져올 수 없습니다.");

            for (int i = 0; i < allItems.Count; i++)
            {
                if (allItems[i] is EmojiCardData card && card.ProjectilePrefab != null)
                {
                    emojiCard = card;
                    break;
                }
            }
            NUnit.Framework.Assert.IsNotNull(emojiCard, "아이템 데이터베이스에서 유효한 데칼 EmojiCardData를 찾지 못했습니다.");

            // 인벤토리에 수동 추가 및 핫바 지정
            m_inventory.Internal_AddItem(emojiCard.ID, 1);
            int assignedSlot = -1;
            for (int i = 0; i < m_inventory.Items.Length; i++)
            {
                if (m_inventory.Items[i].ItemID == emojiCard.ID)
                {
                    assignedSlot = i;
                    break;
                }
            }
            NUnit.Framework.Assert.AreNotEqual(-1, assignedSlot, "인벤토리 추가에 실패했습니다.");
            m_inventory.SelectedSlotIndex = assignedSlot;
            await UniTask.DelayFrame(2);

            // [Act] - 투사체 스폰 및 서버 내부 슬롯 아이템 소모 시뮬레이션
            Vector3 throwDir = playerObj.transform.forward;
            Vector3 spawnPos = playerObj.transform.position + playerObj.transform.forward * 0.5f + Vector3.up * 1.5f;

            EmojiProjectile thrownProj = null;
            m_runner.Spawn(emojiCard.ProjectilePrefab, spawnPos, Quaternion.identity, m_runner.LocalPlayer, (runner, obj) => 
            {
                if (obj.TryGetComponent(out EmojiProjectile projectile))
                {
                    projectile.Initialize(emojiCard.ID, throwDir, 0, 25.0f, 2.0f);
                    projectile.IgnoreOwnerCollisions(playerObj.transform);
                    projectile.NetworkManagerInjected = m_networkManager;
                    thrownProj = projectile;
                }
            });

            m_inventory.Internal_ConsumeItem(assignedSlot, 1);
            await UniTask.DelayFrame(2);

            // [Assert] - 월드 내 투사체 유효 여부 및 인벤토리 소모 확인
            NUnit.Framework.Assert.IsNotNull(thrownProj, "EmojiProjectile 투사체 스폰에 실패했습니다.");
            NUnit.Framework.Assert.IsTrue(m_inventory.Items[assignedSlot].IsEmpty, "투척 이후에는 인벤토리 슬롯에서 카드가 소모되어 비어있어야 합니다.");
        });

        /// <summary>
        /// [시나리오]: 생성된 EmojiProjectile이 전방의 벽면과 물리 충돌했을 때 정상적으로 IsStuck 상태가 활성화되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 데칼 라이프사이클 분할 검증 테스트 (4단계: 벽면 물리 스냅) 구현
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_04_DecalItem_Stick_To_Wall_Physics() => UniTask.ToCoroutine(async () =>
        {
            // [Arrange]
            NUnit.Framework.Assert.IsNotNull(m_networkManager, "NetworkManager 필드가 Setup에서 누락되었습니다.");
            NUnit.Framework.Assert.IsNotNull(m_inventory, "m_inventory가 Setup에서 누락되었습니다.");

            var dbField = typeof(NetworkManager).GetField("m_itemDatabase", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var db = UnityEditor.AssetDatabase.LoadAssetAtPath<GW_Devpirot.Items.ItemDatabase>("Assets/_Game/Data/Items/ItemDatabase.asset");
            NUnit.Framework.Assert.IsNotNull(db, "ItemDatabase 에셋을 로드하지 못했습니다.");

            if (dbField != null)
            {
                dbField.SetValue(m_networkManager, db);
            }

            var playerObj = m_inventory.GetComponentInParent<NetworkObject>();
            NUnit.Framework.Assert.IsNotNull(playerObj, "플레이어 NetworkObject를 찾을 수 없습니다.");
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObj);

            EmojiCardData emojiCard = null;
            var allItemsField = typeof(GW_Devpirot.Items.ItemDatabase).GetField("m_allItemData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var allItems = allItemsField?.GetValue(db) as List<GW_Devpirot.Items.ItemData>;
            NUnit.Framework.Assert.IsNotNull(allItems, "ItemData 목록을 가져올 수 없습니다.");

            for (int i = 0; i < allItems.Count; i++)
            {
                if (allItems[i] is EmojiCardData card && card.ProjectilePrefab != null)
                {
                    emojiCard = card;
                    break;
                }
            }

            // 물리 벽 오브젝트 배치
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "TestWall_Environment";
            wall.transform.position = playerObj.transform.position + playerObj.transform.forward * 2.5f + Vector3.up * 1.5f;
            wall.transform.localScale = new Vector3(4f, 4f, 4f);
            wall.layer = 0; // Default
            Physics.SyncTransforms();

            Vector3 throwDir = playerObj.transform.forward;
            Vector3 spawnPos = playerObj.transform.position + playerObj.transform.forward * 0.5f + Vector3.up * 1.5f;

            EmojiProjectile thrownProj = null;
            m_runner.Spawn(emojiCard.ProjectilePrefab, spawnPos, Quaternion.identity, m_runner.LocalPlayer, (runner, obj) => 
            {
                if (obj.TryGetComponent(out EmojiProjectile projectile))
                {
                    projectile.Initialize(emojiCard.ID, throwDir, 0, 25.0f, 2.0f);
                    projectile.IgnoreOwnerCollisions(playerObj.transform);
                    projectile.NetworkManagerInjected = m_networkManager;
                    thrownProj = projectile;
                }
            });

            NUnit.Framework.Assert.IsNotNull(thrownProj, "EmojiProjectile 스폰에 실패했습니다.");

            // [Act - 4] 투사체 스폰 및 벽 충돌 후 Stuck 상태 관측을 위해 대기
            // 유니티 플레이모드 테스트에서 물리 엔진이 확정적으로 구동되도록 프레임 양보 및 물리 강제 시뮬레이션 적용
            for (int i = 0; i < 90; i++)
            {
                Physics.Simulate(Time.fixedDeltaTime);
                await UniTask.DelayFrame(1);
            }

            // [Assert]
            NUnit.Framework.Assert.IsNotNull(thrownProj, "던져진 EmojiProjectile이 유효하지 않습니다.");
            var isStuckProp = typeof(EmojiProjectile).GetProperty("IsStuck", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            NUnit.Framework.Assert.IsNotNull(isStuckProp, "EmojiProjectile에서 IsStuck 프로퍼티를 찾지 못했습니다.");
            NetworkBool isStuckNetBool = (NetworkBool)isStuckProp.GetValue(thrownProj);
            bool isStuckValue = isStuckNetBool;
            NUnit.Framework.Assert.IsTrue(isStuckValue, "투사체가 벽과 부딪혀 Stuck(고정) 상태에 진입해야 합니다.");
            Rigidbody stuckBody = thrownProj.GetComponent<Rigidbody>();
            NUnit.Framework.Assert.IsNotNull(stuckBody, "EmojiProjectile의 Rigidbody를 찾지 못했습니다.");
            NUnit.Framework.Assert.Less(stuckBody.angularVelocity.sqrMagnitude, 0.0001f, "부착된 투사체의 회전은 정지해야 합니다.");
            Transform flyingGraphic = thrownProj.transform.Find("FlyingMeshObject");
            NUnit.Framework.Assert.IsNotNull(flyingGraphic, "EmojiProjectile의 비행 카드 그래픽을 찾지 못했습니다.");
            NUnit.Framework.Assert.IsFalse(flyingGraphic.gameObject.activeSelf,
                "부착 후 비행 카드 메시가 남아 데칼 위에 겹치면 안 됩니다.");
            SpriteRenderer decalSource = thrownProj.GetComponentInChildren<SpriteRenderer>(true);
            NUnit.Framework.Assert.IsNotNull(decalSource, "데칼 가상 메시의 SpriteRenderer 소스를 찾지 못했습니다.");
            NUnit.Framework.Assert.IsFalse(decalSource.enabled,
                "원본 SpriteRenderer가 활성 상태이면 벽 데칼 앞에 카드가 한 장 더 중복 표시됩니다.");
            NUnit.Framework.Assert.LessOrEqual(decalSource.color.a, 0.01f,
                "원본 SpriteRenderer는 데칼 메시와 중복 표시되지 않도록 투명해야 합니다.");
            NUnit.Framework.Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, decalSource.shadowCastingMode,
                "데칼 가상 메시 소스는 그림자를 투사하면 안 됩니다.");
            NUnit.Framework.Assert.IsFalse(decalSource.sharedMaterial.GetShaderPassEnabled("ShadowCaster"),
                "Graphics.DrawMesh로 그려지는 데칼 머티리얼의 ShadowCaster 패스는 비활성화되어야 합니다.");

            GameObject decalGraphic = GetPrivateField<GameObject>(thrownProj, "m_decalGraphic");
            NUnit.Framework.Assert.IsNotNull(decalGraphic, "투사체에 데칼 그래픽 참조가 필요합니다.");
            NUnit.Framework.Assert.IsTrue(decalGraphic.activeSelf, "충돌 후 데칼 그래픽이 활성화되어야 합니다.");
            SpriteRenderer decalSpriteRenderer = GetPrivateField<SpriteRenderer>(thrownProj, "m_decalSpriteRenderer");
            NUnit.Framework.Assert.IsNotNull(decalSpriteRenderer, "데칼 스프라이트 렌더러가 필요합니다.");
            NUnit.Framework.Assert.AreSame(emojiCard.DecalSprite, decalSpriteRenderer.sprite, "선택한 이모지 스프라이트가 데칼에 적용되어야 합니다.");
            DecalCollider.Runtime.DecalCollider decalCollider = decalGraphic.GetComponent<DecalCollider.Runtime.DecalCollider>();
            NUnit.Framework.Assert.IsNotNull(decalCollider, "데칼 그래픽에 DecalCollider가 필요합니다.");
            Mesh virtualMesh = GetPrivateField<Mesh>(decalCollider, "m_VirtualMesh");
            NUnit.Framework.Assert.IsNotNull(virtualMesh, "Sprite 모드에서 충돌 표면에 투영된 데칼 메시가 생성되어야 합니다.");
            NUnit.Framework.Assert.Greater(virtualMesh.vertexCount, 0, "생성된 데칼 메시에는 정점이 있어야 합니다.");

            // 5. CleanUp
            if (wall != null)
            {
                Object.DestroyImmediate(wall);
            }
        });

        /// <summary>
        /// [기능]: 투사체가 발사자 콜라이더를 물리적으로 무시하고 초기 조준 회전을 유지하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 발사 직후 플레이어 본체에 튕겨 투척 궤도가 이탈하는 회귀를 방지합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_05_Projectile_IgnoresOwnerCollisionAndKeepsAim() => UniTask.ToCoroutine(async () =>
        {
            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/Items/ItemDatabase.asset");
            NUnit.Framework.Assert.IsNotNull(database, "ItemDatabase 에셋을 로드하지 못했습니다.");

            var allItemsField = typeof(ItemDatabase).GetField("m_allItemData", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var allItems = allItemsField?.GetValue(database) as List<ItemData>;
            NUnit.Framework.Assert.IsNotNull(allItems, "ItemData 목록을 가져올 수 없습니다.");

            EmojiCardData emojiCard = null;
            for (int itemIndex = 0; itemIndex < allItems.Count; itemIndex++)
            {
                EmojiCardData candidate = allItems[itemIndex] as EmojiCardData;
                if (candidate != null && candidate.ProjectilePrefab != null)
                {
                    emojiCard = candidate;
                    break;
                }
            }
            NUnit.Framework.Assert.IsNotNull(emojiCard, "유효한 이모지 카드 데이터를 찾지 못했습니다.");

            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            Vector3 throwDirection = new Vector3(0.6f, -0.5f, 0.6245f).normalized;
            Quaternion throwRotation = Quaternion.LookRotation(throwDirection, Vector3.up);
            EmojiProjectile projectile = null;
            m_runner.Spawn(emojiCard.ProjectilePrefab, playerObject.transform.position, throwRotation, m_runner.LocalPlayer, (runner, spawnedObject) =>
            {
                if (spawnedObject.TryGetComponent(out EmojiProjectile spawnedProjectile))
                {
                    projectile = spawnedProjectile;
                    projectile.Initialize(emojiCard.ID, throwDirection, 0, 15.0f, 2.0f);
                    projectile.IgnoreOwnerCollisions(playerObject.transform);
                }
            });
            NUnit.Framework.Assert.IsNotNull(projectile, "EmojiProjectile 스폰에 실패했습니다.");
            NUnit.Framework.Assert.Greater(Vector3.Dot(projectile.transform.forward, throwDirection), 0.999f, "투사체 초기 회전은 조준 방향과 일치해야 합니다.");
            Rigidbody projectileBody = projectile.GetComponent<Rigidbody>();
            NUnit.Framework.Assert.IsNotNull(projectileBody, "EmojiProjectile의 Rigidbody를 찾지 못했습니다.");
            NUnit.Framework.Assert.Greater(projectileBody.angularVelocity.magnitude, 0.1f, "비행 중인 투사체에는 회전 각속도가 적용되어야 합니다.");
            NUnit.Framework.Assert.Greater(
                Mathf.Abs(Vector3.Dot(projectileBody.angularVelocity.normalized, projectile.transform.up)),
                0.999f,
                "투사체는 카드의 로컬 Y축을 기준으로 회전해야 합니다.");

            Collider[] projectileColliders = projectile.GetComponentsInChildren<Collider>(true);
            Collider[] ownerColliders = playerObject.GetComponentsInChildren<Collider>(true);
            for (int projectileIndex = 0; projectileIndex < projectileColliders.Length; projectileIndex++)
            {
                for (int ownerIndex = 0; ownerIndex < ownerColliders.Length; ownerIndex++)
                {
                    NUnit.Framework.Assert.IsTrue(
                        Physics.GetIgnoreCollision(projectileColliders[projectileIndex], ownerColliders[ownerIndex]),
                        "투사체와 발사자 콜라이더 조합은 모두 충돌 제외되어야 합니다.");
                }
            }

            await UniTask.CompletedTask;
        });

        /// <summary>
        /// [기능]: 이모지 투척이 네트워크 입력의 State Authority 단일 경로로만 제공되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 입력 처리와 별도 RPC가 동시에 실행되어 투사체가 중복 생성되는 회귀를 방지합니다.
        /// </summary>
        [Test]
        public void Test_07_06_ThrowRequestRpc_IsNotExposed()
        {
            System.Reflection.MethodInfo throwRpc = typeof(PlayerInteractionController).GetMethod("RPC_RequestThrowEmojiCard");
            NUnit.Framework.Assert.IsNull(throwRpc, "이모지 투척 요청 RPC가 재도입되면 중복 생성 위험이 발생합니다.");
        }

        /// <summary>
        /// [기능]: 부착된 이모지 카드를 회수하면 회수 횟수가 증가한 상태로 인벤토리에 들어오는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 카드 회수 횟수 증가 통합 테스트를 추가했습니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_07_StuckEmojiRecovery_IncrementsRecoveryCount() => UniTask.ToCoroutine(async () =>
        {
            EmojiCardData emojiCard = PrepareRecoverableEmojiCard();
            NetworkObject pickupObject = SpawnRecoveryPickup(emojiCard, emojiCard.MaxRecoveryCount - 1);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);

            pickup.RPC_Collect(m_runner.LocalPlayer);
            await UniTask.DelayFrame(2);

            bool foundRecoveredCard = false;
            for (int index = 0; index < m_inventory.Items.Length; index++)
            {
                InventoryItem item = m_inventory.Items[index];
                if (item.ItemID == emojiCard.ID && item.RecoveryCount == emojiCard.MaxRecoveryCount)
                {
                    foundRecoveredCard = true;
                    break;
                }
            }

            NUnit.Framework.Assert.IsTrue(foundRecoveredCard, "회수된 카드는 회수 횟수가 1 증가한 상태로 인벤토리에 들어와야 합니다.");
            NUnit.Framework.Assert.IsTrue(pickupObject == null || !pickupObject.IsValid, "회수에 성공한 월드 카드는 제거되어야 합니다.");
        });

        /// <summary>
        /// [기능]: 최대 회수 횟수를 넘긴 이모지 카드는 보상 없이 월드에서 제거되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 카드 회수 한도 초과 경계 테스트를 추가했습니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_08_RecoveryLimitExceeded_DespawnsWithoutInventoryReward() => UniTask.ToCoroutine(async () =>
        {
            EmojiCardData emojiCard = PrepareRecoverableEmojiCard();
            NetworkObject pickupObject = SpawnRecoveryPickup(emojiCard, emojiCard.MaxRecoveryCount);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);

            pickup.RPC_Collect(m_runner.LocalPlayer);
            await UniTask.DelayFrame(2);

            for (int index = 0; index < m_inventory.Items.Length; index++)
            {
                NUnit.Framework.Assert.AreNotEqual(emojiCard.ID, m_inventory.Items[index].ItemID,
                    "회수 한도를 넘긴 카드는 인벤토리에 지급되면 안 됩니다.");
            }

            NUnit.Framework.Assert.IsTrue(pickupObject == null || !pickupObject.IsValid,
                "회수 한도를 넘긴 카드는 월드에서 제거되어야 합니다.");
        });

        /// <summary>
        /// [기능]: 손 슬롯이 가득 찬 상태에서는 이모지 카드 회수가 실패하고 부착 카드가 유지되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 회수 실패의 원자성 테스트를 추가했습니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_09_FullInventory_StuckEmojiRemainsRecoverable() => UniTask.ToCoroutine(async () =>
        {
            EmojiCardData emojiCard = PrepareRecoverableEmojiCard();
            for (int index = 0; index < m_inventory.HandSlotCount; index++)
            {
                m_inventory.Items.Set(index, new InventoryItem { ItemID = 8000 + index, Amount = 1 });
            }

            NetworkObject pickupObject = SpawnRecoveryPickup(emojiCard, 0);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);

            pickup.RPC_Collect(m_runner.LocalPlayer);
            await UniTask.DelayFrame(2);

            NUnit.Framework.Assert.IsTrue(pickupObject != null && pickupObject.IsValid,
                "인벤토리가 가득 차 회수하지 못한 카드는 월드에 남아야 합니다.");
            for (int index = 0; index < m_inventory.HandSlotCount; index++)
            {
                NUnit.Framework.Assert.AreNotEqual(emojiCard.ID, m_inventory.Items[index].ItemID,
                    "실패한 회수는 인벤토리를 부분 변경하면 안 됩니다.");
            }
        });

        /// <summary>
        /// [기능]: 데이터베이스와 플레이어 등록을 준비하고 회수 제한이 있는 이모지 카드를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 회수 테스트 공통 준비 로직을 추가했습니다.
        /// </summary>
        private EmojiCardData PrepareRecoverableEmojiCard()
        {
            ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/Items/ItemDatabase.asset");
            NUnit.Framework.Assert.IsNotNull(database, "ItemDatabase 에셋을 로드하지 못했습니다.");
            System.Reflection.FieldInfo databaseField = typeof(NetworkManager).GetField(
                "m_itemDatabase",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            databaseField.SetValue(m_networkManager, database);

            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);

            System.Reflection.FieldInfo itemsField = typeof(ItemDatabase).GetField(
                "m_allItemData",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            List<ItemData> items = itemsField.GetValue(database) as List<ItemData>;
            for (int index = 0; index < items.Count; index++)
            {
                EmojiCardData emojiCard = items[index] as EmojiCardData;
                if (emojiCard != null && emojiCard.MaxRecoveryCount > 0 && emojiCard.WorldItemPrefab != null)
                {
                    return emojiCard;
                }
            }

            NUnit.Framework.Assert.Fail("회수 제한이 설정된 이모지 카드를 찾지 못했습니다.");
            return null;
        }

        /// <summary>
        /// [기능]: 지정된 회수 횟수를 가진 이모지 월드 픽업을 네트워크에 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 회수 테스트용 픽업 생성 로직을 추가했습니다.
        /// </summary>
        private NetworkObject SpawnRecoveryPickup(EmojiCardData emojiCard, int recoveryCount)
        {
            NetworkObject pickupObject = m_runner.Spawn(emojiCard.WorldItemPrefab, Vector3.up * 3.0f, Quaternion.identity);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);
            NUnit.Framework.Assert.IsNotNull(pickup, "이모지 월드 프리팹에 ItemPickup이 필요합니다.");
            pickup.NetworkManagerInjected = m_networkManager;
            pickup.SetItemID(emojiCard.ID);
            pickup.RecoveryCount = recoveryCount;
            return pickupObject;
        }

        private static async UniTask<NetworkObject> WaitForNetworkObjectAsync(
            NetworkRunner runner,
            NetworkId objectId,
            string timeoutMessage)
        {
            float timeoutAt = Time.realtimeSinceStartup + k_NetworkConditionTimeoutSeconds;
            while (Time.realtimeSinceStartup < timeoutAt)
            {
                if (runner != null
                    && runner.IsRunning
                    && runner.TryFindObject(objectId, out NetworkObject networkObject)
                    && networkObject != null)
                {
                    return networkObject;
                }

                await UniTask.Yield();
            }

            Assert.Fail(
                $"{timeoutMessage} ObjectId={objectId}, RunnerRunning={runner != null && runner.IsRunning}, "
                + $"TimeoutSeconds={k_NetworkConditionTimeoutSeconds:0.0}.");
            return null;
        }

        private static async UniTask WaitForReplicatedBagCapacityAsync(
            PlayerInventory inventory,
            int expectedCapacity,
            string timeoutMessage)
        {
            float timeoutAt = Time.realtimeSinceStartup + k_NetworkConditionTimeoutSeconds;
            while (Time.realtimeSinceStartup < timeoutAt)
            {
                if (inventory != null && inventory.UsedBagCapacity == expectedCapacity)
                {
                    return;
                }

                await UniTask.Yield();
            }

            Assert.Fail(
                $"{timeoutMessage} ExpectedCapacity={expectedCapacity}, "
                + $"ActualCapacity={(inventory != null ? inventory.UsedBagCapacity : -1)}, "
                + $"Wallet={(inventory != null ? inventory.Wallet : -1)}, "
                + $"TimeoutSeconds={k_NetworkConditionTimeoutSeconds:0.0}.");
        }

        /// <summary>
        /// [기능]: 실제 Runner가 GameManager의 기대 상태를 복제할 때까지 제한된 시간 동안 대기합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실제 FixedUpdateNetwork 전이 실패 시 무기한 대기하지 않도록 진단 가능한 제한을 추가했습니다.
        /// </summary>
        private static async UniTask WaitForGameStateAsync(
            GameManager gameManager,
            GameState expectedState,
            string timeoutMessage)
        {
            float timeoutAt = Time.realtimeSinceStartup + k_NetworkConditionTimeoutSeconds;
            while (Time.realtimeSinceStartup < timeoutAt)
            {
                if (gameManager != null && gameManager.CurrentState == expectedState)
                {
                    return;
                }

                await UniTask.Yield(PlayerLoopTiming.FixedUpdate);
            }

            Assert.Fail(
                $"{timeoutMessage} GameManagerPresent={gameManager != null}, "
                + $"TimeoutSeconds={k_NetworkConditionTimeoutSeconds:0.0}.");
        }

        /// <summary>
        /// [기능]: GameManager의 실제 로비 복귀 요청 상태가 지정한 시도 및 수락 상태가 될 때까지 제한 대기합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실제 FixedUpdateNetwork 재시도와 cooldown 결과를 private 상태에서 관찰합니다.
        /// </summary>
        private static async UniTask WaitForLobbyReturnAttemptAsync(
            GameManager gameManager,
            int expectedAttemptCount,
            bool expectedAccepted)
        {
            float timeoutAt = Time.realtimeSinceStartup + k_NetworkConditionTimeoutSeconds;
            while (Time.realtimeSinceStartup < timeoutAt)
            {
                if (gameManager != null)
                {
                    LobbyReturnRequestState state = GetPrivateField<LobbyReturnRequestState>(
                        gameManager,
                        "m_lobbyReturnRequestState");
                    if (state.AttemptCount == expectedAttemptCount
                        && state.HasAcceptedRequest == expectedAccepted)
                    {
                        return;
                    }
                }

                await UniTask.Yield(PlayerLoopTiming.FixedUpdate);
            }

            Assert.Fail(
                $"로비 복귀 요청 상태가 기대값에 도달하지 않았습니다. "
                + $"ExpectedAttempts={expectedAttemptCount}, ExpectedAccepted={expectedAccepted}, "
                + $"GameManagerPresent={gameManager != null}, TimeoutSeconds={k_NetworkConditionTimeoutSeconds:0.0}.");
        }

        /// <summary>
        /// [기능]: 로비 재시도의 LoadingGame 전이와 후속 씬 완료 이벤트가 영속 캡처될 때까지 제한 대기합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 동기 요청 상태와 비동기 씬 완료를 기존 제품 이벤트에서 저장한 뒤 함께 관찰합니다.
        /// </summary>
        private static async UniTask WaitForAcceptedLobbyTransitionAsync(System.Func<bool> wasCaptured)
        {
            float timeoutAt = Time.realtimeSinceStartup + k_NetworkConditionTimeoutSeconds;
            while (Time.realtimeSinceStartup < timeoutAt)
            {
                if (wasCaptured())
                {
                    return;
                }

                await UniTask.Yield(PlayerLoopTiming.FixedUpdate);
            }

            Assert.Fail(
                "로비 복귀 재시도의 LoadingGame 전이 또는 후속 씬 완료 이벤트가 관찰되지 않았습니다. "
                + $"TimeoutSeconds={k_NetworkConditionTimeoutSeconds:0.0}.");
        }

        /// <summary>
        /// [기능]: 실제 MissionManager가 준비 장벽을 통과해 현재 미션을 생성할 때까지 제한 대기합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실제 네트워크 틱 분배 실패 시 무기한 대기하지 않도록 제한과 진단을 제공합니다.
        /// </summary>
        private static async UniTask WaitForMissionGeneratedAsync(
            MissionManager missionManager,
            PlayerMissionHandler missionHandler)
        {
            float timeoutAt = Time.realtimeSinceStartup + k_NetworkConditionTimeoutSeconds;
            while (Time.realtimeSinceStartup < timeoutAt)
            {
                if (missionManager != null
                    && GetPrivateField<bool>(missionManager, "m_hasGeneratedCurrentMission")
                    && missionHandler != null
                    && missionHandler.RevealedConditions.Count > 0)
                {
                    return;
                }

                await UniTask.Yield(PlayerLoopTiming.FixedUpdate);
            }

            Assert.Fail(
                "MissionManager가 전원 준비 후 미션을 생성하지 않았습니다. "
                + $"MissionManagerPresent={missionManager != null}, TimeoutSeconds={k_NetworkConditionTimeoutSeconds:0.0}.");
        }

        /// <summary>
        /// [기능]: 지정한 횟수의 실제 Fusion FixedUpdate 이후까지 대기합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비 실패 및 생성 완료 후속 틱의 멱등성을 관찰합니다.
        /// </summary>
        private static async UniTask WaitForFixedFramesAsync(int frameCount)
        {
            for (int frame = 0; frame < frameCount; frame++)
            {
                await UniTask.Yield(PlayerLoopTiming.FixedUpdate);
            }
        }

        private static async UniTask WaitForThrownPhysicsAsync(Rigidbody body)
        {
            float timeoutAt = Time.realtimeSinceStartup + k_PhysicsConditionTimeoutSeconds;
            while (Time.realtimeSinceStartup < timeoutAt)
            {
                if (body != null && body.linearVelocity.sqrMagnitude > 0.0f)
                {
                    return;
                }

                await UniTask.Yield(PlayerLoopTiming.FixedUpdate);
            }

            Assert.Fail(
                $"Thrown ItemPickup did not receive velocity after a bounded physics wait. "
                + $"BodyPresent={body != null}, IsKinematic={(body != null && body.isKinematic)}, "
                + $"UseGravity={(body != null && body.useGravity)}, "
                + $"VelocitySquared={(body != null ? body.linearVelocity.sqrMagnitude : -1.0f)}, "
                + $"TimeoutSeconds={k_PhysicsConditionTimeoutSeconds:0.0}.");
        }
    }
}

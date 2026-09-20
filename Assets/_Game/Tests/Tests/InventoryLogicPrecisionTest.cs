using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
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

        /// <summary>
        /// [기능]: UniTask coroutine을 Unity Test Framework가 상태를 추적할 수 있는 C# iterator로 감쌉니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-27
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Unity Test Framework 1.6.0의 IEnumerator PC 추적 호환성을 보장합니다.
        /// </summary>
        private static IEnumerator RunUnityTestAsync(System.Func<UniTask> asyncAction)
        {
            IEnumerator coroutine = UniTask.ToCoroutine(asyncAction);
            while (coroutine.MoveNext())
            {
                yield return coroutine.Current;
            }
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return RunUnityTestAsync(async () =>
        {
            Scene gameScene = SceneManager.GetSceneByBuildIndex(1);
            if (gameScene.isLoaded)
            {
                Scene titleScene = SceneManager.GetSceneByBuildIndex(0);
                if (!titleScene.isLoaded)
                {
                    await SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
                    titleScene = SceneManager.GetSceneByBuildIndex(0);
                }

                SceneManager.SetActiveScene(titleScene);
                await SceneManager.UnloadSceneAsync(gameScene);
            }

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

            var obj = m_runner.Spawn(
                playerPrefab,
                Vector3.zero,
                Quaternion.identity,
                m_runner.LocalPlayer);
            m_inventory = obj.GetComponentInChildren<PlayerInventory>();
            
            // 의존성 주입 (NetworkManager 등)
            m_container.Inject(m_inventory);

            // 초기화 대기
            await UniTask.DelayFrame(1);
        });
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return RunUnityTestAsync(async () =>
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
        }

        [UnityTest]
        public IEnumerator Test_StartingLoadout_GrantsFifteenOnceAndPreservesBag()
        {
            yield return RunUnityTestAsync(async () =>
            {
                EmojiStartingLoadoutData loadout = AssetDatabase.LoadAssetAtPath<EmojiStartingLoadoutData>(
                    "Assets/_Game/Data/Items/EmojiStartingLoadout.asset");
                Assert.IsNotNull(loadout);
                for (int index = 0; index < m_inventory.HandSlotCount; index++)
                {
                    m_inventory.Items.Set(index, InventoryItem.Empty);
                }

                m_inventory.HasGrantedStartingLoadout = false;
                var bagItem = new InventoryItem { ItemID = 8107, Amount = 12 };
                m_inventory.BagItems.Set(0, bagItem);
                m_inventory.CurrentBagWeight = 120f;
                m_inventory.CurrentBagVolume = 240f;
                m_inventory.UsedBagCapacity = 240;
                m_inventory.StageCurrency = 123;
                Assert.IsTrue(m_inventory.Internal_CanGrantStartingLoadout(loadout));
                Assert.AreEqual(InventoryItem.Empty, m_inventory.Items[0]);
                Assert.IsTrue(m_inventory.Internal_TryGrantStartingLoadout(loadout));
                Assert.IsFalse(m_inventory.Internal_TryGrantStartingLoadout(loadout));
                m_inventory.Spawned();
                await UniTask.DelayFrame(1);

                int[] ids = { 217, 214, 202 };
                for (int index = 0; index < ids.Length; index++)
                {
                    InventoryItem item = m_inventory.Items[index];
                    Assert.AreEqual(ids[index], item.ItemID);
                    Assert.AreEqual(5, item.Amount);
                    for (int card = 0; card < item.Amount; card++)
                    {
                        Assert.AreEqual(0, item.GetRecoveryCount(card));
                    }
                }

                for (int index = ids.Length; index < m_inventory.HandSlotCount; index++)
                {
                    Assert.AreEqual(InventoryItem.Empty, m_inventory.Items[index]);
                }

                Assert.IsTrue(m_inventory.HasGrantedStartingLoadout);
                Assert.AreEqual(bagItem, m_inventory.BagItems[0]);
                Assert.AreEqual(120f, m_inventory.CurrentBagWeight);
                Assert.AreEqual(240f, m_inventory.CurrentBagVolume);
                Assert.AreEqual(240, m_inventory.UsedBagCapacity);
                Assert.AreEqual(123, m_inventory.StageCurrency);
            });
        }

        [UnityTest]
        public IEnumerator Test_StartingLoadout_LastCardOverflowIsAtomicAndRetryPreservesFifo()
        {
            yield return RunUnityTestAsync(async () =>
            {
                await UniTask.CompletedTask;
                EmojiStartingLoadoutData loadout = AssetDatabase.LoadAssetAtPath<EmojiStartingLoadoutData>(
                    "Assets/_Game/Data/Items/EmojiStartingLoadout.asset");
                Assert.IsNotNull(loadout);
                InstallItemDatabase(loadout.Card1, loadout.Card2, loadout.Card3);
                for (int index = 0; index < m_inventory.HandSlotCount; index++)
                {
                    m_inventory.Items.Set(index, InventoryItem.Empty);
                }

                m_inventory.HasGrantedStartingLoadout = false;
                Assert.IsTrue(m_inventory.Internal_TryAddItem(loadout.Card1.ID, 1, 4));
                Assert.IsTrue(m_inventory.Internal_TryAddItem(loadout.Card3.ID, 5, 2));
                var before = new InventoryItem[m_inventory.HandSlotCount];
                for (int index = 0; index < before.Length; index++)
                {
                    before[index] = m_inventory.Items[index];
                }

                Assert.IsFalse(m_inventory.Internal_CanGrantStartingLoadout(loadout));
                Assert.IsFalse(m_inventory.Internal_TryGrantStartingLoadout(loadout));
                Assert.IsFalse(m_inventory.HasGrantedStartingLoadout);
                for (int index = 0; index < before.Length; index++)
                {
                    Assert.AreEqual(before[index], m_inventory.Items[index], $"실패 시 슬롯 {index} 보존");
                }

                Assert.IsTrue(m_inventory.Internal_ConsumeItem(1));
                Assert.IsTrue(m_inventory.Internal_CanGrantStartingLoadout(loadout));
                Assert.IsTrue(m_inventory.Internal_TryGrantStartingLoadout(loadout));
                Assert.AreEqual(6, m_inventory.Items[0].Amount);
                Assert.AreEqual(4, m_inventory.Items[0].RecoveryCount);
                for (int index = 1; index < 6; index++)
                {
                    Assert.AreEqual(0, m_inventory.Items[0].GetRecoveryCount(index));
                }

                Assert.AreEqual(9, m_inventory.Items[1].Amount);
                for (int index = 0; index < 9; index++)
                {
                    Assert.AreEqual(index < 4 ? 2 : 0, m_inventory.Items[1].GetRecoveryCount(index));
                }

                Assert.AreEqual(loadout.Card2.ID, m_inventory.Items[2].ItemID);
                Assert.AreEqual(5, m_inventory.Items[2].Amount);
                Assert.IsFalse(m_inventory.Internal_TryGrantStartingLoadout(loadout));
            });
        }

        [UnityTest]
        public IEnumerator Test_08_07_ClearBagForStageEnd_ClearsBagAndCapacity()
        {
            yield return RunUnityTestAsync(async () =>
        {
            m_inventory.BagItems.Set(0, new InventoryItem { ItemID = 8107, Amount = 3 });
            m_inventory.BagItems.Set(1, new InventoryItem { ItemID = 8108, Amount = 4 });
            m_inventory.UsedBagCapacity = 700;

            m_inventory.ClearBagForStageEnd();
            await UniTask.DelayFrame(1);

            AssertBagEmpty();
            Assert.AreEqual(0, m_inventory.UsedBagCapacity);
        });
        }

        [UnityTest]
        public IEnumerator Test_08_08_StageEndBagClearer_ClearsActivePlayerAndIsIdempotent()
        {
            yield return RunUnityTestAsync(async () =>
        {
            m_inventory.BagItems.Set(0, new InventoryItem { ItemID = 8109, Amount = 3 });
            m_inventory.UsedBagCapacity = 375;
            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);

            StageEndBagClearer.ClearAll(m_runner);
            StageEndBagClearer.ClearAll(m_runner);
            await UniTask.DelayFrame(1);

            AssertBagEmpty();
            Assert.AreEqual(0, m_inventory.UsedBagCapacity);
            Assert.IsNull(typeof(PlayerInventory).GetMethod("SettleBag"), "Stage end must not use the legacy delayed-settlement API.");
        });
        }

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

        [Test]
        public void StoreInBagSample_CurrentActionRead_FailsClosedWhenUnavailable()
        {
            PlayerInputHandler handler = ConfigureBagStoreNetworkInput(0f);
            SetPrivateField(handler, "m_playerInput", null);

            Assert.IsFalse(handler.TryReadStoreInBagPressed(out bool pressed));
            Assert.IsFalse(pressed);
        }

        [Test]
        public void StoreInBagSample_Source_UsesCurrentActionStateAndFailsClosed()
        {
            string sourcePath = System.IO.Path.Combine(Application.dataPath, "_Game/Scripts/03_Player/PlayerInputHandler.cs");
            string source = System.IO.File.ReadAllText(sourcePath);

            StringAssert.Contains("m_playerInput.currentActionMap == null", source);
            StringAssert.Contains("FindAction(\"StoreInBag\", false)", source);
            StringAssert.Contains("action.IsPressed()", source);
        }

        [Test]
        public void NetworkInputEndingGate_Source_RequiresSpawnedSameRunnerGameManager()
        {
            string sourcePath = System.IO.Path.Combine(
                Application.dataPath,
                "_Game/Scripts/02_Network/NetworkManager.cs");
            string source = System.IO.File.ReadAllText(sourcePath);

            StringAssert.Contains("gameManager.Object != null", source);
            StringAssert.Contains("gameManager.Object.IsValid", source);
            StringAssert.Contains("gameManager.Runner == runner", source);
        }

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
        /// [수정 내용]: 실제 GameScene baked GameManager와 권위 타이머, 가방 정리 및 거절 후 수락 흐름을 통합했습니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_08_12_05_CoreRoundLifecycle_ExpiresClearsBagAndAcceptsLobbyRetry()
        {
            yield return RunUnityTestAsync(async () =>
        {
            bool gameSceneLoaded = false;
            try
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
            gameSceneLoaded = true;

            m_runner.SetPlayerObject(m_runner.LocalPlayer, m_inventory.GetComponentInParent<NetworkObject>());

            GameManager gameManager = null;
            await UniTask.WaitUntil(() =>
            {
                gameManager = FindSpawnedGameManagerForRunner();
                return gameManager != null;
            }).Timeout(System.TimeSpan.FromSeconds(k_NetworkConditionTimeoutSeconds));
            Assert.IsNotNull(gameManager, "GameScene의 baked GameManager를 찾지 못했습니다.");
            Assert.IsNotNull(gameManager.Object, "GameManager의 baked NetworkObject가 Runner에 등록되지 않았습니다.");
            Assert.IsTrue(gameManager.Object.IsValid, "GameManager의 baked NetworkObject가 유효하지 않습니다.");
            gameManager.NetworkManagerInjected = m_networkManager;
            SetPrivateField(gameManager, "m_isTestMode", true);
            SetPrivateField(gameManager, "m_roundTime", 0.05f);
            SetPrivateField(gameManager, "m_lobbyReturnRetryDelaySeconds", 0.05f);

            m_inventory.BagItems.Set(0, new InventoryItem { ItemID = 8112, Amount = 3 });
            m_inventory.UsedBagCapacity = 375;
            SetPrivateField(m_networkManager, "m_gameStartOperationState", 1);

            gameManager.StartGame();
            Assert.AreEqual(GameState.Playing, gameManager.CurrentState);
            await WaitForGameStateAsync(gameManager, GameState.Ending, "GameManager가 라운드 타이머 만료 뒤 Ending으로 전환되지 않았습니다.");

            AssertBagEmpty();
            Assert.AreEqual(0, m_inventory.UsedBagCapacity);

            m_inventory.BagItems.Set(0, new InventoryItem { ItemID = 8113, Amount = 1 });
            m_inventory.UsedBagCapacity = 1;
            gameManager.RequestReturnToLobby();
            await WaitForLobbyReturnAttemptAsync(gameManager, 1, false);
            Assert.AreEqual(8113, m_inventory.BagItems[0].ItemID, "Ending 반복 갱신이 가방 정리를 두 번 실행했습니다.");
            Assert.AreEqual(1, m_inventory.UsedBagCapacity);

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
            }
            finally
            {
                if (gameSceneLoaded)
                {
                    await UnloadAdditiveGameSceneAsync();
                }
            }
        });
        }

        /// <summary>
        /// [기능]: 실제 baked MissionManager가 부분 플레이어 준비를 기다린 뒤 전원 준비 시 한 번만 미션을 분배하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Single runner의 ActivePlayers, PlayerObject 등록, 실제 PlayerMissionHandler RPC를 연결해 준비 장벽을 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_08_12_06_MissionManager_WaitsForPlayerObjectThenDistributesExactlyOnce()
        {
            yield return RunUnityTestAsync(async () =>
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

                GameManager gameManager = FindSpawnedGameManagerForRunner();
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
                await UnloadAdditiveGameSceneAsync();
            }
        });
        }

        [UnityTest]
        public IEnumerator Test_08_13_BagHudViewModel_BindsLocalReplicatedInventoryAndEmitsVisualOnlyState()
        {
            yield return RunUnityTestAsync(async () =>
        {
            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);
            SetPrivateField(m_networkManager, "m_runner", m_runner);

            var viewModel = new InGameHUDViewModel(
                m_networkManager,
                null,
                null,
                new InGameClockLogic(),
                new LinearBagCapacityPolicy(),
                null);
            BagHudState latestState = default;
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
        }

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
        public IEnumerator Test_09_07_ItemPickup_InteractThenThrowRestoresPhysics()
        {
            yield return RunUnityTestAsync(async () =>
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
            NetworkObjectGravity customGravity =
                pickupObject.GetComponentInChildren<NetworkObjectGravity>(true);
            Assert.AreEqual(
                customGravity == null,
                pickupBody.useGravity,
                "Dropped ItemPickup must use either built-in gravity or NetworkObjectGravity, but not both.");
            Assert.Greater(pickupBody.linearVelocity.sqrMagnitude, 0.0f);
            for (int index = 0; index < pickupColliders.Length; index++)
            {
                Assert.IsTrue(pickupColliders[index].enabled);
            }
        });
        }

        [UnityTest]
        public IEnumerator Test_09_07A_HeldItem_InteractPressed_ThrowsHeldItem()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData item = CreateBagItem(8208, 10, 10);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(item, interactionOrigin + Vector3.forward * 1.25f);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);
            Rigidbody pickupBody = pickupObject.GetComponentInChildren<Rigidbody>(true);
            Physics.SyncTransforms();

            InvokeInteractionHandler(interaction, "HandleInteract", default);
            await UniTask.DelayFrame(1);
            Assert.IsTrue(GetHeldObjectId(interaction).IsValid, "테스트 준비 단계에서 가치 아이템을 손에 들어야 합니다.");

            NetworkInputData input = default;
            NetworkButtons pressed = default;
            pressed.Set(MyButtons.Interact, true);
            InvokePressedInputHandler(interaction, input, pressed);
            await WaitForThrownPhysicsAsync(pickupBody);

            Assert.IsFalse(((IPickable)pickup).IsPicked, "소지 중 E 입력은 아이템을 손에서 놓아야 합니다.");
            Assert.IsFalse(GetHeldObjectId(interaction).IsValid, "소지 중 E 입력은 held 상태를 해제해야 합니다.");
            Assert.Greater(pickupBody.linearVelocity.sqrMagnitude, 0.0f, "소지 중 E 입력은 아이템을 전방으로 투척해야 합니다.");
        });
        }

        [UnityTest]
        public IEnumerator Test_09_07AA_HeldItem_InteractPressed_ThrowsAlongNetworkCameraForward()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData item = CreateBagItem(8216, 10, 10);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Assert.Greater(GetPrivateField<float>(interaction, "m_throwUpwardForce"), 0.0f,
                "기본 상향 설정이 있어도 카메라 정면 투척 방향을 유지해야 합니다.");
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(item, interactionOrigin + Vector3.forward * 1.25f);
            Rigidbody pickupBody = pickupObject.GetComponentInChildren<Rigidbody>(true);
            Physics.SyncTransforms();

            InvokeInteractionHandler(interaction, "HandleInteract", default);
            await UniTask.DelayFrame(1);
            Assert.IsTrue(GetHeldObjectId(interaction).IsValid, "테스트 준비 단계에서 가치 아이템을 손에 들어야 합니다.");

            NetworkInputData input = default;
            input.Yaw = 35.0f;
            input.Pitch = -25.0f;
            NetworkButtons pressed = default;
            pressed.Set(MyButtons.Interact, true);
            InvokePressedInputHandler(interaction, input, pressed);
            await WaitForThrownPhysicsAsync(pickupBody);

            Vector3 expectedDirection = Quaternion.Euler(input.Pitch, input.Yaw, 0.0f) * Vector3.forward;
            Vector3 actualDirection = pickupBody.linearVelocity.normalized;
            Assert.That(
                Vector3.Dot(actualDirection, expectedDirection.normalized),
                Is.GreaterThan(0.999f),
                $"소지 아이템은 네트워크 카메라 정면으로 투척되어야 합니다. Expected={expectedDirection.normalized}, Actual={actualDirection}");
        });
        }

        [UnityTest]
        public IEnumerator Test_09_07J_NoHeldItem_InteractPressed_RequiresHoldToPickUp()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData item = CreateBagItem(8220, 10, 10);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(item, interactionOrigin + Vector3.forward * 1.25f);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);
            Physics.SyncTransforms();

            Assert.IsFalse(GetHeldObjectId(interaction).IsValid, "초기 상태에서는 손에 아이템을 들고 있지 않아야 합니다.");

            NetworkInputData input = default;
            NetworkButtons pressed = default;
            pressed.Set(MyButtons.Interact, true);
            InvokePressedInputHandler(interaction, input, pressed);
            await UniTask.DelayFrame(1);

            Assert.IsFalse(GetHeldObjectId(interaction).IsValid, "손에 아이템이 없을 때 E 탭(단발) 입력은 즉시 집지 않고 홀드를 요구해야 합니다.");
            Assert.IsFalse(((IPickable)pickup).IsPicked, "홀드 완료 전에는 IsPicked 상태가 되지 않아야 합니다.");
        });
        }

        [UnityTest]
        public IEnumerator Test_09_07K_NoHeldItem_ThrowPressed_ThrowsSelectedEmojiCard()
        {
            yield return RunUnityTestAsync(async () =>
        {
            EmojiCardData emojiCard = LoadEmojiCardWithProjectile();
            InstallItemDatabase(emojiCard);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);

            m_inventory.Items.Set(0, new InventoryItem { ItemID = emojiCard.ID, Amount = 1 });
            m_inventory.SelectedSlotIndex = 0;

            Assert.IsFalse(GetHeldObjectId(interaction).IsValid, "초기 상태에서는 가치 아이템을 들고 있지 않아야 합니다.");

            NetworkInputData input = default;
            NetworkButtons pressed = default;
            pressed.Set(MyButtons.Throw, true);
            InvokePressedInputHandler(interaction, input, pressed);
            await UniTask.DelayFrame(1);

            Assert.AreEqual(0, m_inventory.Items[0].Amount, "아이템을 들고 있지 않을 때 좌클릭 Throw 입력은 선택된 이모지 카드를 던져 핫바에서 소비해야 합니다.");
        });
        }

        [UnityTest]
        public IEnumerator Test_09_07L_ThrownValuableItem_CanBeRePickedUpWithE()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData item = CreateBagItem(8221, 10, 10);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(item, interactionOrigin + Vector3.forward * 1.25f);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);
            Rigidbody pickupBody = pickupObject.GetComponentInChildren<Rigidbody>(true);
            Physics.SyncTransforms();

            NetworkInputData input = default;
            NetworkButtons pressed = default;
            pressed.Set(MyButtons.Interact, true);
            InvokePressedInputHandler(interaction, input, pressed);
            await UniTask.DelayFrame(1);
            Assert.IsTrue(GetHeldObjectId(interaction).IsValid, "1. 아이템을 손에 들어야 합니다.");

            SetPrivateField(interaction, "m_cooldown", 0.0f);
            InvokePressedInputHandler(interaction, input, pressed);
            await WaitForThrownPhysicsAsync(pickupBody);
            Assert.IsFalse(GetHeldObjectId(interaction).IsValid, "2. 아이템을 던져 손에서 놓아야 합니다.");

            SetPrivateField(interaction, "m_cooldown", 0.0f);
            pickupObject.transform.position = InvokeGetInteractionOrigin(interaction) + Vector3.forward * 1.25f;
            Physics.SyncTransforms();

            InvokePressedInputHandler(interaction, input, pressed);
            await UniTask.DelayFrame(1);

            Assert.IsTrue(GetHeldObjectId(interaction).IsValid, "3. 던진 아이템에 E를 눌러 재회수(pickup)할 수 있어야 합니다.");
            Assert.IsTrue(((IPickable)pickup).IsPicked, "재회수된 아이템은 IsPicked 상태가 되어야 합니다.");
        });
        }

        [UnityTest]
        public IEnumerator Test_09_07M_SimultaneousInteractAndThrow_PicksUpWithoutThrowing()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData item = CreateBagItem(8222, 10, 10);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(item, interactionOrigin + Vector3.forward * 1.25f);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);
            Rigidbody pickupBody = pickupObject.GetComponentInChildren<Rigidbody>(true);
            Physics.SyncTransforms();

            Assert.IsFalse(GetHeldObjectId(interaction).IsValid, "초기 상태에서는 손에 아이템을 들고 있지 않아야 합니다.");

            NetworkInputData input = default;
            NetworkButtons pressed = default;
            pressed.Set(MyButtons.Interact, true);
            pressed.Set(MyButtons.Throw, true);
            InvokePressedInputHandler(interaction, input, pressed);
            await UniTask.DelayFrame(1);

            Assert.IsTrue(GetHeldObjectId(interaction).IsValid, "E와 Throw가 동시 입력되었을 때 E 상호작용(집기)이 우선 적용되어 아이템을 손에 들어야 합니다.");
            Assert.IsTrue(((IPickable)pickup).IsPicked, "동시 입력 시 집은 아이템은 바로 던져지지 않고 IsPicked 상태로 손에 유지되어야 합니다.");
            Assert.AreEqual(Vector3.zero, pickupBody.linearVelocity, "동시 입력 시 집은 아이템에 투척 속도가 적용되면 안 됩니다.");
        });
        }

        [UnityTest]
        public IEnumerator BagStoreFixture_DoesNotReadGameManagerBeforeSpawned()
        {
            yield return RunUnityTestAsync(async () =>
        {
            GameManager gameManager = await LoadSpawnedGameManagerForBagStoreAsync();
            Assert.IsNotNull(gameManager);
            Assert.IsNotNull(gameManager.Object);
            Assert.IsTrue(gameManager.Object.IsValid);
            Assert.DoesNotThrow(() => _ = gameManager.CurrentState);
        });
        }

        [UnityTest]
        public IEnumerator Test_09_07B_HeldItem_StoreInBagPressed_RequiresHoldTimer()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData item = CreateBagItem(8209, 10, 10);
            InstallItemDatabase(item);
            try
            {
                GameManager gameManager = await LoadSpawnedGameManagerForBagStoreAsync();
                PlayerInteractionController interaction = GetInteractionController();
                interaction.GameManagerInjected = gameManager;
                SetPrivateField(m_networkManager, "m_gameManager", gameManager);
                SetPrivateField(interaction, "m_cooldown", 0.0f);
                Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
                NetworkObject pickupObject = SpawnBagPickup(item, interactionOrigin + Vector3.forward * 1.25f);
                Physics.SyncTransforms();

                InvokeInteractionHandler(interaction, "HandleInteract", default);
                await UniTask.DelayFrame(1);
                Assert.IsTrue(GetHeldObjectId(interaction).IsValid, "테스트 준비 단계에서 가치 아이템을 손에 들어야 합니다.");

                NetworkInputData input = default;
                input.Buttons.Set(MyButtons.StoreInBag, true);
                NetworkButtons pressed = default;
                pressed.Set(MyButtons.StoreInBag, true);
                InvokePressedInputHandler(interaction, input, pressed);
                await UniTask.DelayFrame(1);

                Assert.AreNotEqual(item.ID, m_inventory.BagItems[0].ItemID, "소지 중 B 입력도 1.5초 홀드 전에는 즉시 저장되지 않아야 합니다.");
                Assert.IsTrue(GetHeldObjectId(interaction).IsValid, "1.5초 홀드 완료 전에는 아이템을 계속 들고 있어야 합니다.");
                NetworkId pendingTargetId = GetPrivateProperty<NetworkId>(interaction, "m_pendingBagTargetId");
                Assert.AreEqual(pickupObject.Id, pendingTargetId, "소지 중 B 입력 시 1.5초 홀드 타겟으로 등록되어야 합니다.");
            }
            finally
            {
                await UnloadAdditiveGameSceneAsync();
            }
        });
        }

        [UnityTest]
        public IEnumerator Test_09_07C_AimedItem_StoreInBagPressed_DoesNotStoreImmediately()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData item = CreateBagItem(8210, 10, 10);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(item, interactionOrigin + Vector3.forward * 1.25f);
            Physics.SyncTransforms();

            NetworkInputData input = default;
            input.Buttons.Set(MyButtons.StoreInBag, true);
            NetworkButtons pressed = default;
            pressed.Set(MyButtons.StoreInBag, true);
            InvokePressedInputHandler(interaction, input, pressed);
            await WaitForFixedFramesAsync(1);

            Assert.AreEqual(0, m_inventory.BagItems[0].ItemID, "미소지 가치 아이템은 B 최초 입력만으로 가방에 저장되면 안 됩니다.");
            Assert.IsTrue(pickupObject != null && pickupObject.IsValid, "조준과 B 최초 입력만으로 월드 아이템이 제거되면 안 됩니다.");
            Assert.IsFalse(GetHeldObjectId(interaction).IsValid, "조준만으로 가치 아이템이 held 상태가 되면 안 됩니다.");
        });
        }

        [UnityTest]
        public IEnumerator Test_09_07D_HeldItem_StoreInBagReleased_CancelsHoldTimer()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData item = CreateBagItem(8211, 10, 10);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(item, interactionOrigin + Vector3.forward * 1.25f);
            Physics.SyncTransforms();

            InvokeInteractionHandler(interaction, "HandleInteract", default);
            await UniTask.DelayFrame(1);
            Assert.IsTrue(GetHeldObjectId(interaction).IsValid, "테스트 준비 단계에서 가치 아이템을 손에 들어야 합니다.");

            NetworkInputData heldInput = default;
            heldInput.Buttons.Set(MyButtons.StoreInBag, true);
            NetworkButtons pressed = default;
            pressed.Set(MyButtons.StoreInBag, true);
            InvokePressedInputHandler(interaction, heldInput, pressed);

            NetworkId pendingTargetId = GetPrivateProperty<NetworkId>(interaction, "m_pendingBagTargetId");
            Assert.AreEqual(pickupObject.Id, pendingTargetId, "소지 중 B 입력 시 1.5초 홀드 타겟으로 등록되어야 합니다.");

            // B 해제 시 홀드 타이머 취소 검증
            InvokePressedInputHandler(interaction, default, default);

            pendingTargetId = GetPrivateProperty<NetworkId>(interaction, "m_pendingBagTargetId");
            TickTimer pendingTimer = GetPrivateProperty<TickTimer>(interaction, "m_pendingBagStoreTimer");
            Assert.IsFalse(pendingTargetId.IsValid, "소지 중 B 해제 시 홀드 타겟이 초기화되어야 합니다.");
            Assert.AreEqual(TickTimer.None, pendingTimer, "소지 중 B 해제 시 홀드 타이머가 초기화되어야 합니다.");
        });
        }

        [UnityTest]
        public IEnumerator Test_09_07E_HeldValueItem_ThrowPressed_DoesNotThrowHeldItem()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData item = CreateBagItem(8212, 10, 10);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(item, interactionOrigin + Vector3.forward * 1.25f);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);
            Rigidbody pickupBody = pickupObject.GetComponentInChildren<Rigidbody>(true);
            Physics.SyncTransforms();

            InvokeInteractionHandler(interaction, "HandleInteract", default);
            await UniTask.DelayFrame(1);
            NetworkId heldObjectId = GetHeldObjectId(interaction);
            Assert.IsTrue(heldObjectId.IsValid, "테스트 준비 단계에서 가치 아이템을 손에 들어야 합니다.");

            NetworkInputData input = default;
            NetworkButtons pressed = default;
            pressed.Set(MyButtons.Throw, true);
            InvokePressedInputHandler(interaction, input, pressed);

            Assert.AreEqual(heldObjectId, GetHeldObjectId(interaction), "소지 중 마우스 Throw 입력은 held 상태를 해제하면 안 됩니다.");
            Assert.IsTrue(((IPickable)pickup).IsPicked, "소지 중 마우스 Throw 입력은 가치 아이템을 떨어뜨리면 안 됩니다.");
            Assert.IsTrue(pickupBody.isKinematic, "소지 중 마우스 Throw 입력은 가치 아이템 물리를 재활성화하면 안 됩니다.");
            Assert.AreEqual(Vector3.zero, pickupBody.linearVelocity, "소지 중 마우스 Throw 입력은 가치 아이템에 투척 속도를 주면 안 됩니다.");
        });
        }

        [UnityTest]
        public IEnumerator Test_09_07F_HeldItem_StoreInBagPressed_IgnoresPickupCooldown()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData item = CreateBagItem(8213, 10, 10);
            InstallItemDatabase(item);
            try
            {
                GameManager gameManager = await LoadSpawnedGameManagerForBagStoreAsync();
                PlayerInteractionController interaction = GetInteractionController();
                interaction.GameManagerInjected = gameManager;
                SetPrivateField(m_networkManager, "m_gameManager", gameManager);
                SetPrivateField(interaction, "m_cooldown", 10.0f);
                Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
                NetworkObject pickupObject = SpawnBagPickup(item, interactionOrigin + Vector3.forward * 1.25f);
                Physics.SyncTransforms();

                InvokeInteractionHandler(interaction, "HandleInteract", default);
                await UniTask.DelayFrame(1);
                Assert.IsTrue(GetHeldObjectId(interaction).IsValid, "테스트 준비 단계에서 가치 아이템을 손에 들어야 합니다.");

                NetworkInputData input = default;
                input.Buttons.Set(MyButtons.StoreInBag, true);
                NetworkButtons pressed = default;
                pressed.Set(MyButtons.StoreInBag, true);
                InvokePressedInputHandler(interaction, input, pressed);
                await UniTask.DelayFrame(1);

                Assert.AreEqual(item.ID, m_inventory.BagItems[0].ItemID, "집기 쿨다운 중에도 소지 B 입력은 즉시 가방에 저장해야 합니다.");
                Assert.IsFalse(GetHeldObjectId(interaction).IsValid, "즉시 가방 저장 성공 후 held 상태를 해제해야 합니다.");
                Assert.IsTrue(pickupObject == null || !pickupObject.IsValid, "가방 저장 성공 후 월드 아이템을 제거해야 합니다.");
            }
            finally
            {
                await UnloadAdditiveGameSceneAsync();
            }
        });
        }

        [UnityTest]
        public IEnumerator BagStore_ReleaseThenSecondPress_StoresTwoDistinctItems()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData firstItem = CreateBagItem(8301, 10, 10);
            ItemData secondItem = CreateBagItem(8302, 10, 10);
            InstallItemDatabase(firstItem, secondItem);
            try
            {
                GameManager gameManager = await LoadSpawnedGameManagerForBagStoreAsync();
                PlayerInteractionController interaction = GetInteractionController();
                interaction.GameManagerInjected = gameManager;
                SetPrivateField(interaction, "m_cooldown", 0.0f);

                NetworkObject first = SpawnBagPickup(firstItem, ForwardPickupPosition(interaction));
                await StoreHeldItemWithB(interaction, first);
                Assert.AreEqual(8301, m_inventory.BagItems[0].ItemID);

                InvokePressedInputHandler(interaction, default, default);

                NetworkObject second = SpawnBagPickup(secondItem, ForwardPickupPosition(interaction));
                await StoreHeldItemWithB(interaction, second);
                Assert.AreEqual(8302, m_inventory.BagItems[1].ItemID);
            }
            finally
            {
                await UnloadAdditiveGameSceneAsync();
            }
        });
        }

        [UnityTest]
        public IEnumerator Test_09_07G_StoreInBagLatch_RequiresReleaseBeforeAimedHoldCanStart()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData firstItem = CreateBagItem(8214, 10, 10);
            ItemData secondItem = CreateBagItem(8215, 10, 10);
            InstallItemDatabase(firstItem, secondItem);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            SpawnBagPickup(firstItem, interactionOrigin + Vector3.forward * 1.25f);
            Physics.SyncTransforms();

            InvokeInteractionHandler(interaction, "HandleInteract", default);
            await UniTask.DelayFrame(1);

            NetworkInputData heldInput = default;
            heldInput.Buttons.Set(MyButtons.StoreInBag, true);
            NetworkButtons pressed = default;
            pressed.Set(MyButtons.StoreInBag, true);
            InvokePressedInputHandler(interaction, heldInput, pressed);
            SetHeldObjectId(interaction, default);

            NetworkObject secondPickupObject = SpawnBagPickup(secondItem, interactionOrigin + Vector3.forward * 1.25f);
            Physics.SyncTransforms();
            InvokePressedInputHandler(interaction, heldInput, default);

            Assert.IsFalse(
                GetPrivateProperty<NetworkId>(interaction, "m_pendingBagTargetId").IsValid,
                "B release 전에는 다음 조준 아이템의 홀드 타겟을 시작하면 안 됩니다.");
            Assert.IsTrue(secondPickupObject != null && secondPickupObject.IsValid, "B가 계속 true인 동안 다음 아이템을 수집하면 안 됩니다.");

            InvokePressedInputHandler(interaction, default, default);
            Assert.IsFalse(
                GetPrivateProperty<NetworkId>(interaction, "m_pendingBagTargetId").IsValid,
                "B release를 확인한 tick에는 조준 홀드를 시작하면 안 됩니다.");

            InvokePressedInputHandler(interaction, heldInput, pressed);
            Assert.IsTrue(
                GetPrivateProperty<NetworkId>(interaction, "m_pendingBagTargetId").IsValid,
                "B release 확인 후 새 press부터 조준 아이템 홀드를 시작해야 합니다.");
        });
        }

        [UnityTest]
        public IEnumerator Test_09_07H_AimedHoldStoreSuccess_RequiresReleaseBeforeNextTargetHold()
        {
            yield return RunUnityTestAsync(() =>
        {
            ItemData nextItem = CreateBagItem(8216, 10, 10);
            InstallItemDatabase(nextItem);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            NetworkObject nextPickupObject = SpawnBagPickup(nextItem, interactionOrigin + Vector3.forward * 1.25f);
            Physics.SyncTransforms();

            InvokeSuccessfulBagStoreHandler(interaction, default, false);

            NetworkInputData heldInput = default;
            heldInput.Buttons.Set(MyButtons.StoreInBag, true);
            InvokePressedInputHandler(interaction, heldInput, default);

            Assert.IsFalse(
                GetPrivateProperty<NetworkId>(interaction, "m_pendingBagTargetId").IsValid,
                "미소지 B 홀드 저장 성공 후 release 전에는 다음 조준 타겟 홀드를 시작하면 안 됩니다.");
            Assert.IsTrue(nextPickupObject != null && nextPickupObject.IsValid, "B가 계속 true인 동안 다음 가치 아이템을 수집하면 안 됩니다.");

            InvokePressedInputHandler(interaction, default, default);
            Assert.IsFalse(
                GetPrivateProperty<NetworkId>(interaction, "m_pendingBagTargetId").IsValid,
                "B release 확인 tick에는 다음 조준 타겟 홀드를 시작하면 안 됩니다.");

            NetworkButtons pressed = default;
            pressed.Set(MyButtons.StoreInBag, true);
            InvokePressedInputHandler(interaction, heldInput, pressed);
            Assert.IsTrue(
                GetPrivateProperty<NetworkId>(interaction, "m_pendingBagTargetId").IsValid,
                "release 이후 새 B press부터 다음 조준 타겟 홀드를 시작해야 합니다.");
            return UniTask.CompletedTask;
        });
        }

        [UnityTest]
        public IEnumerator Test_09_07I_UnspawnedEmojiCandidate_DoesNotAbortRemainingNetworkTick()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData heldItem = CreateBagItem(8217, 10, 10);
            InstallItemDatabase(heldItem);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            NetworkObject heldPickupObject = SpawnBagPickup(heldItem, interactionOrigin + Vector3.forward * 1.25f);
            Rigidbody heldBody = heldPickupObject.GetComponentInChildren<Rigidbody>(true);
            Physics.SyncTransforms();
            InvokeInteractionHandler(interaction, "HandleInteract", default);
            await UniTask.DelayFrame(1);

            EmojiCardData emojiCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_207_Good.asset");
            Assert.IsNotNull(emojiCard, "미스폰 이모지 회귀 테스트에는 Emoji_207_Good 카드가 필요합니다.");
            Assert.IsNotNull(emojiCard.ProjectilePrefab, "미스폰 이모지 회귀 테스트에는 실제 EmojiProjectile 프리팹이 필요합니다.");
            GameObject unspawnedProjectile = Object.Instantiate(
                emojiCard.ProjectilePrefab,
                m_inventory.transform.root.position,
                Quaternion.identity);
            try
            {
                Transform[] projectileTransforms = unspawnedProjectile.GetComponentsInChildren<Transform>(true);
                for (int index = 0; index < projectileTransforms.Length; index++)
                {
                    projectileTransforms[index].gameObject.layer = LayerMask.NameToLayer("Interaction");
                }

                Collider[] projectileColliders = unspawnedProjectile.GetComponentsInChildren<Collider>(true);
                for (int index = 0; index < projectileColliders.Length; index++)
                {
                    projectileColliders[index].enabled = true;
                }

                ItemPickup unspawnedPickup = unspawnedProjectile.GetComponentInChildren<ItemPickup>(true);
                EmojiProjectile projectile = unspawnedProjectile.GetComponentInChildren<EmojiProjectile>(true);
                Assert.IsNotNull(unspawnedPickup, "실제 EmojiProjectile 프리팹에는 ItemPickup이 필요합니다.");
                Assert.IsNotNull(projectile, "실제 EmojiProjectile 프리팹에는 EmojiProjectile이 필요합니다.");
                Assert.IsTrue(unspawnedPickup.Object == null || !unspawnedPickup.Object.IsValid, "회귀 후보 ItemPickup은 Spawned 전 상태여야 합니다.");
                Assert.IsTrue(projectile.Object == null || !projectile.Object.IsValid, "회귀 후보 EmojiProjectile은 Spawned 전 상태여야 합니다.");
                Physics.SyncTransforms();
                heldBody.position = interaction.transform.position + Vector3.right * 5.0f;
                Transform holdPoint = GetPrivateField<Transform>(interaction, "m_holdPoint");

                Assert.DoesNotThrow(() =>
                {
                    InvokeInteractionHandler(interaction, "TryCollectNearbyEmojiCards", default);
                    InvokeInteractionHandler(interaction, "UpdateHeldObjectPosition", default);
                },
                    "Spawned되지 않은 EmojiProjectile 후보가 자동수집 스캔에 섞여도 네트워크 틱을 중단하면 안 됩니다.");
                Assert.That(Vector3.Distance(heldBody.position, holdPoint.position), Is.LessThan(0.01f),
                    "자동수집 스캔 이후에도 같은 틱의 held 위치 동기화가 계속 실행되어야 합니다.");
            }
            finally
            {
                Object.DestroyImmediate(unspawnedProjectile);
            }
        });
        }

        /// <summary>
        /// [기능]: 실제 Runner 스폰 플레이어 컨트롤러에서 외력 충격 시 수평 외력 적용, 접지 음수 속도 리셋 후 수직 충격 적용,
        /// 다음 틱 수직 중복 누적 없음 및 unspawned/invalid 호출에 대한 무변경 안전성을 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-09-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 발차기 외력/수직누적 방지 및 invalid 방어 회귀 테스트 추가 (M1 독립 검수 반영)
        /// </summary>
        [UnityTest]
        public IEnumerator Test_09_07N_ApplyKickImpulse_AppliesHorizontalExternalAndLiftsGroundedPlayerWithoutDuplicateYAccumulation()
        {
            yield return RunUnityTestAsync(async () =>
        {
            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            Assert.IsNotNull(playerObject, "스폰된 플레이어 NetworkObject가 존재해야 합니다.");
            var playerController = playerObject.GetComponent<SimpleNetworkPlayerController>();
            Assert.IsNotNull(playerController, "스폰된 플레이어에 SimpleNetworkPlayerController가 존재해야 합니다.");
            Assert.IsTrue(playerController.HasStateAuthority, "스폰된 플레이어는 StateAuthority를 가져야 합니다.");

            // 1. 접지 상태에서 음수 vertical velocity(-2f)를 0으로 리셋 후 impulse.y=2f 적용 시 수직 양수 확인
            SetPrivateProperty(playerController, "Velocity", new Vector3(0f, -2.0f, 0f));
            SetPrivateProperty(playerController, "IsGrounded", (NetworkBool)true);
            SetPrivateProperty(playerController, "ExternalVelocity", Vector3.zero);

            Vector3 impulse = new Vector3(4.0f, 2.0f, 0f);
            playerController.ApplyKickImpulse(impulse);

            Vector3 velocityAfterKick = GetPrivateProperty<Vector3>(playerController, "Velocity");
            Vector3 externalAfterKick = GetPrivateProperty<Vector3>(playerController, "ExternalVelocity");

            // 수평 외력 > 0
            Assert.Greater(externalAfterKick.sqrMagnitude, 0.001f, "발차기 수평 충격은 ExternalVelocity에 누적되어야 합니다.");
            Assert.AreEqual(4.0f, externalAfterKick.x, 0.0001f);
            Assert.AreEqual(0.0f, externalAfterKick.y, 0.0001f, "ExternalVelocity는 수평 전용이어야 합니다.");

            // 접지 수직 양수 확인 (-2f 음수가 0으로 리셋된 후 +2f가 되어 2.0f)
            Assert.Greater(velocityAfterKick.y, 0f, "접지 상태에서 발차기 수직 충격 적용 시 수직 속도가 양수여야 합니다.");
            Assert.AreEqual(2.0f, velocityAfterKick.y, 0.0001f);

            // 2. 수직 중복 누적 없음 확인: 후속 프레임에서 ExternalVelocity는 수평에만 더해지므로 Velocity.y에 중복 가산되지 않음
            await UniTask.DelayFrame(1);
            Vector3 velocityNextFrame = GetPrivateProperty<Vector3>(playerController, "Velocity");
            Assert.LessOrEqual(velocityNextFrame.y, 2.0f, "다음 틱에서 수직 외력이 중복 누적되어 증가하지 않아야 합니다.");

            // 3. invalid / unspawned 호출 시 네트워크 프로퍼티 무변경 방어 확인
            var unspawnedGo = new GameObject("UnspawnedPlayerTest");
            var unspawnedController = unspawnedGo.AddComponent<SimpleNetworkPlayerController>();
            try
            {
                Assert.DoesNotThrow(() => unspawnedController.ApplyKickImpulse(new Vector3(5f, 5f, 5f)));
            }
            finally
            {
                Object.DestroyImmediate(unspawnedGo);
            }
        });
        }

        [UnityTest]
        public IEnumerator Test_09_08_EmojiCardInteractCollectsIntoHotbarInsteadOfHoldingWorldObject()
        {
            yield return RunUnityTestAsync(async () =>
        {
            EmojiCardData emojiCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_207_Good.asset");
            Assert.IsNotNull(emojiCard, "GameScene emoji interaction test requires Emoji_207_Good.asset.");
            InstallItemDatabase(emojiCard);
            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);
            m_inventory.Items.Set(1, new InventoryItem { ItemID = 999999, Amount = 1 });
            m_inventory.Items.Set(4, new InventoryItem { ItemID = emojiCard.ID, Amount = 1, RecoveryCount = 0 });
            m_inventory.SelectedSlotIndex = 1;

            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(emojiCard, interactionOrigin + Vector3.forward * 1.25f);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);
            Physics.SyncTransforms();

            // 1. 검증: EmojiCard는 CanInteract가 false이며 GetInteractText가 비어 있음
            Assert.IsFalse(pickup.CanInteract(), "EmojiCardItemPickup은 CanInteract가 false여야 합니다.");
            Assert.AreEqual(string.Empty, pickup.GetInteractText(), "EmojiCardItemPickup은 프롬프트 텍스트가 비어있어야 합니다.");

            // 2. 검증: 수동 E 키 입력(HandleInteract) 시 획득되지 않고 월드 오브젝트 유지
            InvokeInteractionHandler(interaction, "HandleInteract", default);
            await UniTask.DelayFrame(1);

            Assert.AreEqual(1, m_inventory.Items[4].Amount, "수동 E 키 상호작용으로는 이모지 카드가 획득되면 안 됩니다.");
            Assert.IsTrue(pickupObject.IsValid, "수동 E 키 상호작용 시 월드 이모지 카드가 Despawn되면 안 됩니다.");
            Assert.IsFalse(GetHeldObjectId(interaction).IsValid, "이모지 카드는 들기(Held) 상태가 될 수 없습니다.");

            // 3. 자동 근접 수집은 기존 종류 슬롯에 합치며 빈 슬롯으로 분산하지 않습니다.
            InvokeInteractionHandler(interaction, "TryCollectNearbyEmojiCards", default);
            await UniTask.DelayFrame(1);

            Assert.AreEqual(InventoryItem.Empty, m_inventory.Items[0]);
            Assert.AreEqual(emojiCard.ID, m_inventory.Items[4].ItemID);
            Assert.AreEqual(2, m_inventory.Items[4].Amount);
            Assert.AreEqual(0, m_inventory.Items[4].GetRecoveryCount(0));
            Assert.AreEqual(0, m_inventory.Items[4].GetRecoveryCount(1));
            Assert.AreEqual(1, m_inventory.SelectedSlotIndex,
                "이모지 카드 수집은 선택된 슬롯 인덱스(SelectedSlotIndex)를 변경해서는 안 됩니다.");
            Assert.IsFalse(GetHeldObjectId(interaction).IsValid,
                "이모지 카드는 일반 들기(Held) 경로를 점유해서는 안 됩니다.");
            Assert.IsTrue(pickupObject == null || !pickupObject.IsValid,
                "핫바 보관에 성공한 이모지 카드는 월드에서 Despawn되어야 합니다.");
        });
        }

        /// <summary>
        /// [기능]: 핫바의 Amount=1 이모지 카드를 성공적으로 투척 시 해당 슬롯이 Empty(Amount=0)로 완전 소비되는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_09_08F_EmojiCardThrowSuccess_ConsumesAmount1AndMakesSlotEmpty()
        {
            yield return RunUnityTestAsync(async () =>
        {
            EmojiCardData emojiCard = LoadEmojiCardWithProjectile();
            InstallItemDatabase(emojiCard);

            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);
            m_inventory.Items.Set(0, new InventoryItem { ItemID = emojiCard.ID, Amount = 1, RecoveryCount = 0 });
            m_inventory.SelectedSlotIndex = 0;

            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);

            var input = new NetworkInputData
            {
                Pitch = 0,
                Yaw = 0
            };

            InvokeInteractionHandler(interaction, "TryThrowEmojiCard", input);
            await UniTask.DelayFrame(1);

            Assert.IsTrue(m_inventory.Items[0].IsEmpty, "투척 성공 후 Amount=1 슬롯은 Empty 상태가 되어야 합니다.");
            Assert.AreEqual(0, m_inventory.Items[0].Amount, "투척 성공 후 해당 슬롯의 수량은 0이어야 합니다.");
        });
        }

        [UnityTest]
        public IEnumerator Test_EmojiFifo_ProjectileInitializationFailurePreservesWholeSlot()
        {
            yield return RunUnityTestAsync(async () =>
            {
                await UniTask.CompletedTask;
                EmojiCardData card = Object.Instantiate(LoadEmojiCardWithProjectile());
                m_createdScriptableObjects.Add(card);
                GameObject worldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/world_card.prefab");
                Assert.IsNotNull(worldPrefab);
                Assert.IsNull(worldPrefab.GetComponent<EmojiProjectile>());
                SetPrivateField(card, "m_projectilePrefab", worldPrefab);
                InstallItemDatabase(card);
                Assert.IsTrue(m_inventory.Internal_TryAddItem(card.ID, 1, 2));
                Assert.IsTrue(m_inventory.Internal_TryAddItem(card.ID, 1, 4));
                m_inventory.SelectedSlotIndex = 0;
                InventoryItem before = m_inventory.Items[0];

                LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex(".*EmojiProjectile 컴포넌트를 찾지 못해.*"));
                LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex(".*투사체 스폰 실패로 핫바를 소비하지 않습니다.*"));
                InvokeInteractionHandler(GetInteractionController(), "TryThrowEmojiCard", default);

                Assert.AreEqual(before, m_inventory.Items[0]);
            });
        }

        [UnityTest]
        public IEnumerator Test_EmojiFifo_ThrowAndAutoRecoveryAppendLifetimeAfterRemainingCard()
        {
            yield return RunUnityTestAsync(async () =>
            {
                await UniTask.CompletedTask;
                EmojiCardData emojiCard = LoadEmojiCardWithProjectile();
                InstallItemDatabase(emojiCard);
                NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
                m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);
                PlayerInteractionController interaction = GetInteractionController();
                SetPrivateField(interaction, "m_cooldown", 0f);
                Assert.IsTrue(m_inventory.Internal_TryAddItem(emojiCard.ID, 1, 2));
                Assert.IsTrue(m_inventory.Internal_TryAddItem(emojiCard.ID, 1, 3));
                m_inventory.SelectedSlotIndex = 0;

                InvokeInteractionHandler(interaction, "TryThrowEmojiCard", default);
                Assert.AreEqual(1, m_inventory.Items[0].Amount);
                Assert.AreEqual(3, m_inventory.Items[0].RecoveryCount);
                EmojiProjectile thrown = null;
                foreach (EmojiProjectile candidate in Object.FindObjectsByType<EmojiProjectile>(FindObjectsSortMode.None))
                {
                    if (candidate.Object != null && candidate.Object.IsValid && candidate.Runner == m_runner
                        && candidate.CardItemID == emojiCard.ID)
                    {
                        Assert.IsNull(thrown, "투척은 실제 투사체 하나만 생성해야 합니다.");
                        thrown = candidate;
                    }
                }

                Assert.IsNotNull(thrown);
                Assert.AreEqual(2, thrown.RecoveryCount, "투사체는 소비한 선두 카드의 수명을 사용합니다.");
                thrown.NetworkManagerInjected = m_networkManager;
                // 기존 부착 fixture를 재사용합니다. 물리 충돌에 의한 횟수 증가는 이 테스트의 증거가 아닙니다.
                SetProjectileStuckForAutoPickup(thrown);
                thrown.transform.position = playerObject.transform.position + Vector3.right;
                ItemPickup pickup = thrown.GetComponentInChildren<ItemPickup>(true);
                Assert.IsNotNull(pickup);
                pickup.NetworkManagerInjected = m_networkManager;
                Assert.AreEqual(2, pickup.RecoveryCount);
                Physics.SyncTransforms();

                InvokeInteractionHandler(interaction, "TryCollectNearbyEmojiCards", default);
                Assert.AreEqual(2, m_inventory.Items[0].Amount);
                Assert.AreEqual(3, m_inventory.Items[0].RecoveryCount);
                Assert.AreEqual(2, m_inventory.Items[0].GetRecoveryCount(1));
                Assert.AreEqual(InventoryItem.Empty, m_inventory.Items[1]);
                Assert.IsTrue(thrown == null || thrown.Object == null || !thrown.Object.IsValid);

                InvokeInteractionHandler(interaction, "TryThrowEmojiCard", default);
                Assert.AreEqual(1, m_inventory.Items[0].Amount);
                Assert.AreEqual(2, m_inventory.Items[0].RecoveryCount);
            });
        }

        /// <summary>
        /// [기능]: 6번째 표면 부착 시(MaxRecoveryCount=5 초과) 실제 이모지 투사체가 폭발(IsExploding=true)하여 회수 불가(IsRecoverableByAutoPickup=false) 상태가 되는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_09_08G_EmojiProjectile_SixthAttachmentExplodesAndIsNotRecoverable()
        {
            yield return RunUnityTestAsync(async () =>
        {
            EmojiCardData emojiCard = LoadEmojiCardWithProjectile();
            InstallItemDatabase(emojiCard);

            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);
            PlayerInteractionController interaction = GetInteractionController();

            // 5회 부착된 이모지 투사체 스폰 후 부착(Stuck) 상태 설정
            NetworkObject projectileObject = SpawnEmojiProjectileForAutoPickup(
                emojiCard,
                5,
                playerObject.transform.position + Vector3.right * 1.0f,
                out EmojiProjectile projectile);
            ItemPickup pickup = projectileObject.GetComponentInChildren<ItemPickup>(true);
            pickup.NetworkManagerInjected = m_networkManager;
            SetProjectileStuckForAutoPickup(projectile);
            Physics.SyncTransforms();

            Assert.IsTrue(projectile.IsRecoverableByAutoPickup, "폭발 전 5회 부착 카드는 자동 회수 가능 상태여야 합니다.");

            // 6번째 부착 시 수명 규칙(ResolveNextAttachment)에 의해 ShouldExplode = true 판정
            EmojiAttachmentLifetimeResult lifetime =
                EmojiAttachmentLifetimeRules.ResolveNextAttachment(projectile.RecoveryCount, emojiCard.MaxRecoveryCount);
            Assert.AreEqual(6, lifetime.NextAttachmentCount);
            Assert.IsTrue(lifetime.ShouldExplode, "6번째 부착 시 MaxRecoveryCount=5 초과로 폭발 판정이 발생해야 합니다.");

            // 실제 EmojiProjectile의 폭발(BeginExplosion) 처리 실행
            System.Reflection.MethodInfo beginExplosion = typeof(EmojiProjectile).GetMethod(
                "BeginExplosion",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(beginExplosion, "EmojiProjectile에는 BeginExplosion 메서드가 존재해야 합니다.");
            beginExplosion.Invoke(projectile, null);

            // IsExploding = true 및 IsRecoverableByAutoPickup = false 검증
            System.Reflection.PropertyInfo isExplodingProp = typeof(EmojiProjectile).GetProperty(
                "IsExploding",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(isExplodingProp, "EmojiProjectile에는 IsExploding 네트워크 속성이 존재해야 합니다.");
            Assert.IsTrue((NetworkBool)isExplodingProp.GetValue(projectile), "BeginExplosion 호출 후 IsExploding은 true여야 합니다.");
            Assert.IsFalse(projectile.IsRecoverableByAutoPickup, "폭발(IsExploding=true) 중인 투사체는 IsRecoverableByAutoPickup이 false여야 합니다.");

            // 근접 자동 수집(TryCollectNearbyEmojiCards) 시도 시 폭발 투사체는 핫바에 추가되지 않음을 검증
            InvokeInteractionHandler(interaction, "TryCollectNearbyEmojiCards", default);
            await UniTask.DelayFrame(1);

            Assert.AreNotEqual(emojiCard.ID, m_inventory.Items[0].ItemID, "폭발한 이모지 투사체는 핫바에 회수되면 안 됩니다.");
        });
        }

        [UnityTest]
        public IEnumerator Test_09_08A_EmojiCard_AutoProximityCollection_StorageFailurePreservesWorldObject()
        {
            yield return RunUnityTestAsync(async () =>
        {
            EmojiCardData emojiCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_207_Good.asset");
            Assert.IsNotNull(emojiCard);
            InstallItemDatabase(emojiCard);
            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);

            // 핫바 5개 슬롯을 모두 다른 아이템으로 채워 여유 용량을 0으로 만듦
            for (int i = 0; i < m_inventory.HandSlotCount; i++)
            {
                m_inventory.Items.Set(i, new InventoryItem { ItemID = 9000 + i, Amount = 1 });
            }

            PlayerInteractionController interaction = GetInteractionController();
            Vector3 interactionOrigin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(emojiCard, interactionOrigin + Vector3.forward * 1.25f);
            Physics.SyncTransforms();

            // 근접 수집 시도 (용량 부족 실패)
            LogAssert.Expect(UnityEngine.LogType.Warning, new System.Text.RegularExpressions.Regex(".*이모지 카드 자동 수집 불변성 위반.*"));
            InvokeInteractionHandler(interaction, "TryCollectNearbyEmojiCards", default);
            await UniTask.DelayFrame(1);

            Assert.IsTrue(pickupObject != null && pickupObject.IsValid,
                "인벤토리 보관 실패 시 월드 이모지 카드 오브젝트가 보존되어야 합니다.");
        });
        }

        /// <summary>
        /// [기능]: 자동 이모지 획득은 로컬 카메라와 Interaction 자식 위치가 아닌 네트워크 플레이어 몸체를 중심으로 판정하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 몸체와 다른 위치의 Interaction 자식에서도 동일한 몸체 기준 반경 카드를 로컬 및 원격 권한 경로가 FixedUpdateNetwork에서 수집하는 회귀를 방지합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_09_08C_EmojiCardAutoPickup_FixedUpdateUsesBodyCenterForLocalAndRemoteAuthority()
        {
            yield return RunUnityTestAsync(async () =>
        {
            EmojiCardData emojiCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_207_Good.asset");
            Assert.IsNotNull(emojiCard);
            InstallItemDatabase(emojiCard);

            NetworkObject playerPrefab = AssetDatabase.LoadAssetAtPath<NetworkObject>("Assets/_Game/Prefabs/Player.prefab");
            Assert.IsNotNull(playerPrefab);

            NetworkObject localPlayerObject = m_runner.Spawn(
                playerPrefab,
                Vector3.zero,
                Quaternion.identity,
                m_runner.LocalPlayer);
            NetworkObject remotePlayerObject = m_runner.Spawn(
                playerPrefab,
                Vector3.right * 10.0f,
                Quaternion.identity,
                PlayerRef.None);
            PlayerInventory localInventory = localPlayerObject.GetComponentInChildren<PlayerInventory>();
            PlayerInventory remoteInventory = remotePlayerObject.GetComponentInChildren<PlayerInventory>();
            m_container.Inject(localInventory);
            m_container.Inject(remoteInventory);
            m_runner.SetPlayerObject(m_runner.LocalPlayer, localPlayerObject);

            PlayerInteractionController localInteraction = localPlayerObject.GetComponentInChildren<PlayerInteractionController>(true);
            PlayerInteractionController remoteInteraction = remotePlayerObject.GetComponentInChildren<PlayerInteractionController>(true);
            CharacterController localBody = localPlayerObject.GetComponent<CharacterController>();
            CharacterController remoteBody = remotePlayerObject.GetComponent<CharacterController>();
            Assert.IsTrue(localInteraction.Object.HasInputAuthority, "로컬 경로는 입력 권한을 가져야 합니다.");
            Assert.IsFalse(remoteInteraction.Object.HasInputAuthority, "원격/프록시 경로는 입력 권한이 없어야 합니다.");
            Assert.IsNotNull(localBody, "Player 루트는 자동 획득 몸체 CharacterController를 가져야 합니다.");
            Assert.IsNotNull(remoteBody, "원격 Player 루트는 자동 획득 몸체 CharacterController를 가져야 합니다.");

            Vector3 localBodyPosition = localBody.transform.position;
            Vector3 remoteBodyPosition = remoteBody.transform.position;
            localInteraction.transform.position = localBodyPosition + Vector3.up * 5.0f;
            remoteInteraction.transform.position = remoteBodyPosition + Vector3.up * 5.0f;

            GameObject localCamera = new GameObject("AutoPickupLocalCamera");
            localCamera.transform.SetParent(m_env.transform);
            localCamera.transform.position = localBodyPosition + Vector3.up * 1.2f;
            SetPrivateField(localInteraction, "m_cameraTransform", localCamera.transform);

            Vector3 bodyRelativeCardOffset = Vector3.right * 1.4f;
            NetworkObject localCardObject = SpawnBagPickup(
                emojiCard,
                localBodyPosition + bodyRelativeCardOffset);
            NetworkObject remoteCardObject = SpawnBagPickup(
                emojiCard,
                remoteBodyPosition + bodyRelativeCardOffset);
            Physics.SyncTransforms();

            localInteraction.FixedUpdateNetwork();
            remoteInteraction.FixedUpdateNetwork();
            await UniTask.DelayFrame(1);

            Assert.AreEqual(emojiCard.ID, localInventory.Items[0].ItemID,
                "로컬 플레이어는 몸체 기준 반경 안의 카드를 카메라 위치와 무관하게 수집해야 합니다.");
            Assert.AreEqual(emojiCard.ID, remoteInventory.Items[0].ItemID,
                "원격 플레이어는 동일한 몸체 기준 반경의 카드를 프록시 눈높이와 무관하게 수집해야 합니다.");
            Assert.IsTrue(localCardObject == null || !localCardObject.IsValid,
                "로컬 플레이어가 수집한 카드는 월드에서 제거되어야 합니다.");
            Assert.IsTrue(remoteCardObject == null || !remoteCardObject.IsValid,
                "원격 플레이어가 수집한 카드는 월드에서 제거되어야 합니다.");
        });
        }

        /// <summary>
        /// [기능]: 표면에 부착되어 회수 가능한 이모지 투사체는 자동 근접 수집으로 회수되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 수동 상호작용이 차단된 부착 카드의 자동 회수와 RecoveryCount 보존 회귀를 방지합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_09_08D_EmojiProjectileAutoPickup_StuckCardIsCollectedAndPreservesRecoveryCount()
        {
            yield return RunUnityTestAsync(async () =>
        {
            EmojiCardData emojiCard = LoadEmojiCardWithProjectile();
            InstallItemDatabase(emojiCard);

            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);
            PlayerInteractionController interaction = GetInteractionController();
            int attachedRecoveryCount = 2;
            NetworkObject projectileObject = SpawnEmojiProjectileForAutoPickup(
                emojiCard,
                attachedRecoveryCount,
                playerObject.transform.position + Vector3.right * 1.0f,
                out EmojiProjectile projectile);
            ItemPickup pickup = projectileObject.GetComponentInChildren<ItemPickup>(true);
            pickup.NetworkManagerInjected = m_networkManager;

            SetProjectileStuckForAutoPickup(projectile);
            Physics.SyncTransforms();
            Assert.IsFalse(pickup.CanInteract(), "EmojiCard는 수동 상호작용 대신 자동 근접 수집만 허용해야 합니다.");
            Assert.IsTrue(projectile.IsRecoverableByAutoPickup,
                "부착 후 폭발하지 않은 이모지 투사체는 자동 회수 가능 상태여야 합니다.");
            Assert.AreEqual(LayerMask.NameToLayer("Interaction"), projectile.gameObject.layer,
                "부착 투사체는 Interaction 레이어에서 자동 수집 대상이 되어야 합니다.");
            Assert.IsTrue(projectile.GetComponent<Collider>().isTrigger,
                "부착 계약은 비행 Collider를 Trigger로 전환해 안정화된 카드를 나타내야 합니다.");

            InvokeInteractionHandler(interaction, "TryCollectNearbyEmojiCards", default);
            await UniTask.DelayFrame(1);

            Assert.AreEqual(emojiCard.ID, m_inventory.Items[0].ItemID,
                "부착된 이모지 카드는 자동 수집으로 핫바에 회수되어야 합니다.");
            Assert.AreEqual(attachedRecoveryCount, m_inventory.Items[0].RecoveryCount,
                "자동 회수는 부착된 카드의 RecoveryCount를 보존해야 합니다.");
            Assert.IsFalse(projectileObject.IsValid, "보관 성공한 부착 투사체는 월드에서 제거되어야 합니다.");
        });
        }

        /// <summary>
        /// [기능]: 비행 중인 이모지 투사체는 자동 근접 수집으로 제거되지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Interaction 레이어에 노출돼도 비행 상태 투사체가 회수되지 않도록 회귀를 방지합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_09_08E_EmojiProjectileAutoPickup_FlyingCardIsNotCollected()
        {
            yield return RunUnityTestAsync(async () =>
        {
            EmojiCardData emojiCard = LoadEmojiCardWithProjectile();
            InstallItemDatabase(emojiCard);

            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);
            PlayerInteractionController interaction = GetInteractionController();
            NetworkObject projectileObject = SpawnEmojiProjectileForAutoPickup(
                emojiCard,
                0,
                playerObject.transform.position + Vector3.right * 1.0f,
                out EmojiProjectile projectile);
            ItemPickup pickup = projectileObject.GetComponentInChildren<ItemPickup>(true);
            pickup.NetworkManagerInjected = m_networkManager;
            projectile.gameObject.layer = LayerMask.NameToLayer("Interaction");
            Physics.SyncTransforms();

            Assert.IsFalse(IsProjectileStuck(projectile), "새로 발사된 투사체는 부착 상태가 아니어야 합니다.");
            Assert.IsFalse(pickup.CanInteract(), "EmojiCard는 수동 상호작용으로 비행 중 투사체를 회수할 수 없어야 합니다.");
            InvokeInteractionHandler(interaction, "TryCollectNearbyEmojiCards", default);
            await UniTask.DelayFrame(1);

            Assert.IsTrue(projectileObject.IsValid, "비행 중 이모지 투사체는 자동 수집으로 제거되면 안 됩니다.");
            Assert.AreNotEqual(emojiCard.ID, m_inventory.Items[0].ItemID,
                "비행 중 이모지 투사체는 핫바에 보관되면 안 됩니다.");
        });
        }

        /// <summary>
        /// [기능]: SelectedSlotIndex = 4이고 슬롯 0과 2가 비어있을 때 새 이모지 카드를 추가하면 슬롯 0에 배치되고 SelectedSlotIndex는 4로 유지되는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_09_08B_AddNewEmojiCard_PlacesInLowestEmptySlot0AndPreservesSelectedSlotIndex4()
        {
            yield return RunUnityTestAsync(async () =>
        {
            EmojiCardData emojiCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_207_Good.asset");
            Assert.IsNotNull(emojiCard);
            InstallItemDatabase(emojiCard);
            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);

            // 핫바 초기 구성: 슬롯 0, 2는 빈 슬롯(Empty), 슬롯 1, 3, 4, 5는 다른 아이템으로 채움
            m_inventory.Items.Set(0, InventoryItem.Empty);
            m_inventory.Items.Set(1, new InventoryItem { ItemID = 9001, Amount = 1 });
            m_inventory.Items.Set(2, InventoryItem.Empty);
            m_inventory.Items.Set(3, new InventoryItem { ItemID = 9003, Amount = 1 });
            m_inventory.Items.Set(4, new InventoryItem { ItemID = 9004, Amount = 1 });
            m_inventory.Items.Set(5, new InventoryItem { ItemID = 9005, Amount = 1 });

            m_inventory.SelectedSlotIndex = 4;

            bool added = m_inventory.Internal_TryAddItem(emojiCard.ID, 1);
            await UniTask.DelayFrame(1);

            Assert.IsTrue(added, "이모지 카드 추가에 성공해야 합니다.");
            Assert.AreEqual(emojiCard.ID, m_inventory.Items[0].ItemID, "새 이모지 카드는 가장 낮은 빈 슬롯 0에 배치되어야 합니다.");
            Assert.AreEqual(1, m_inventory.Items[0].Amount);
            Assert.IsTrue(m_inventory.Items[2].IsEmpty, "슬롯 2는 여전히 비어있어야 합니다.");
            Assert.AreEqual(4, m_inventory.SelectedSlotIndex, "아이템 추가 후에도 SelectedSlotIndex는 4로 유지되어야 합니다.");
        });
        }

        [UnityTest]
        public IEnumerator Test_09_09_EmojiCardWorldVisuals_AppliesSelectedSpriteAtlasUv()
        {
            EmojiCardData emojiCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_207_Good.asset");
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
        public IEnumerator Test_09_10_PlayerEquipment_DoesNotRenderSelectedEmojiCard()
        {
            yield return RunUnityTestAsync(async () =>
        {
            EmojiCardData firstCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_207_Good.asset");
            EmojiCardData secondCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_200_Bad.asset");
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
            Assert.IsNull(equippedModel,
                "Selecting a hotbar emoji must not create a held equipment model.");
        });
        }

        [UnityTest]
        public IEnumerator Test_09_17_BagStoreHold_1_49sHold_DoesNotStoreLoot()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData item = CreateBagItem(9917, 10, 10);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 origin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(item, origin + Vector3.forward * 1.25f);
            Physics.SyncTransforms();

            NetworkInputData input = default;
            input.Buttons.Set(MyButtons.StoreInBag, true);

            for (int frame = 0; frame < 80; frame++)
            {
                InvokeInteractionHandler(interaction, "ProcessBagStoreHoldServer", input);
                await WaitForFixedFramesAsync(1);
            }

            Assert.AreEqual(0, m_inventory.BagItems[0].ItemID, "1.49초(80프레임) 홀드 중에는 가방에 저장되면 안 됩니다.");
            Assert.IsTrue(pickupObject != null && pickupObject.IsValid, "1.49초 홀드 중에는 월드 아이템이 파괴되면 안 됩니다.");
        });
        }

        [UnityTest]
        public IEnumerator Test_09_18_BagStoreHold_ReleaseBefore1_5s_ResetsTimerAndPreservesItem()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData item = CreateBagItem(9918, 10, 10);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 origin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(item, origin + Vector3.forward * 1.25f);
            Physics.SyncTransforms();

            NetworkInputData input = default;
            input.Buttons.Set(MyButtons.StoreInBag, true);

            for (int frame = 0; frame < 60; frame++)
            {
                InvokeInteractionHandler(interaction, "ProcessBagStoreHoldServer", input);
                await WaitForFixedFramesAsync(1);
            }

            // 버튼 해제
            NetworkInputData emptyInput = default;
            InvokeInteractionHandler(interaction, "ProcessBagStoreHoldServer", emptyInput);
            await WaitForFixedFramesAsync(1);

            for (int frame = 0; frame < 60; frame++)
            {
                InvokeInteractionHandler(interaction, "ProcessBagStoreHoldServer", emptyInput);
                await WaitForFixedFramesAsync(1);
            }

            Assert.AreEqual(0, m_inventory.BagItems[0].ItemID, "1.5초 이전 버튼 해제 시 가방에 저장되면 안 됩니다.");
            Assert.IsTrue(pickupObject != null && pickupObject.IsValid, "버튼 해제 시 월드 아이템이 보존되어야 합니다.");
        });
        }

        [UnityTest]
        public IEnumerator Test_09_19_BagStoreHold_SwitchAimFromItemAToItemB_ResetsTimer()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData itemA = CreateBagItem(9919, 10, 10);
            ItemData itemB = CreateBagItem(9920, 10, 10);
            InstallItemDatabase(itemA, itemB);
            try
            {
            GameManager gameManager = await LoadSpawnedGameManagerForBagStoreAsync();
            PlayerInteractionController interaction = GetInteractionController();
            interaction.GameManagerInjected = gameManager;
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 origin = InvokeGetInteractionOrigin(interaction);

            NetworkObject pickupObjectA = SpawnBagPickup(itemA, origin + Vector3.forward * 1.25f);
            NetworkObject pickupObjectB = SpawnBagPickup(itemB, origin + Vector3.right * 1.25f);
            Physics.SyncTransforms();

            // Item A 조준 (Yaw 0도)
            NetworkInputData inputA = default;
            inputA.Buttons.Set(MyButtons.StoreInBag, true);
            inputA.Yaw = 0;
            PlayerInputHandler networkInput = ConfigureBagStoreNetworkInput(0f);
            AssertBagStoreTarget(interaction, inputA, itemA.ID);

            for (int frame = 0; frame < 30; frame++)
            {
                InvokeInteractionHandler(interaction, "ProcessBagStoreHoldServer", inputA);
                await WaitForFixedFramesAsync(1);
            }

            // Item B 조준 전환 (Yaw 90도)
            NetworkInputData inputB = default;
            inputB.Buttons.Set(MyButtons.StoreInBag, true);
            inputB.Yaw = 90;
            SetPrivateField(networkInput, "<ViewYaw>k__BackingField", 90f);
            AssertBagStoreTarget(interaction, inputB, itemB.ID);

            for (int frame = 0; frame < 40; frame++)
            {
                InvokeInteractionHandler(interaction, "ProcessBagStoreHoldServer", inputB);
                await WaitForFixedFramesAsync(1);
            }

            Assert.AreEqual(0, m_inventory.BagItems[0].ItemID, "타겟 전환 직후에는 새로운 1.5초 타이머가 초기화되어 즉시 저장되면 안 됩니다.");

            float timeoutAt = Time.realtimeSinceStartup + k_NetworkConditionTimeoutSeconds;
            while (m_inventory.BagItems[0].ItemID != itemB.ID && Time.realtimeSinceStartup < timeoutAt)
            {
                InvokeInteractionHandler(interaction, "ProcessBagStoreHoldServer", inputB);
                await WaitForFixedFramesAsync(1);
            }

            Assert.AreEqual(
                itemB.ID,
                m_inventory.BagItems[0].ItemID,
                BuildBagStoreDiagnostic(interaction, "Item B는 전환 후 1.5초 차징 완료 시 저장되어야 합니다."));
            Assert.IsTrue(pickupObjectA != null && pickupObjectA.IsValid, "Item A는 저장되지 않고 월드에 보존되어야 합니다.");
            }
            finally
            {
                await UnloadAdditiveGameSceneAsync();
            }
        });
        }

        [UnityTest]
        public IEnumerator Test_09_20_BagStoreHold_ItemMovesOutOfRangeOrLOS_ResetsTimer()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData item = CreateBagItem(9921, 10, 10);
            InstallItemDatabase(item);
            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 origin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(item, origin + Vector3.forward * 1.25f);
            Physics.SyncTransforms();

            NetworkInputData input = default;
            input.Buttons.Set(MyButtons.StoreInBag, true);
            ConfigureBagStoreNetworkInput(0f);
            AssertBagStoreTarget(interaction, input, item.ID);

            for (int frame = 0; frame < 60; frame++)
            {
                InvokeInteractionHandler(interaction, "ProcessBagStoreHoldServer", input);
                await WaitForFixedFramesAsync(1);
            }

            // 아이템을 조준선 범위 밖으로 이동
            pickupObject.transform.position = origin + Vector3.forward * 50.0f;
            Physics.SyncTransforms();

            for (int frame = 0; frame < 60; frame++)
            {
                InvokeInteractionHandler(interaction, "ProcessBagStoreHoldServer", input);
                await WaitForFixedFramesAsync(1);
            }

            Assert.AreEqual(0, m_inventory.BagItems[0].ItemID, "조준선/범위가 이탈하면 홀드 타이머가 리셋되어 저장되지 않아야 합니다.");
        });
        }

        [UnityTest]
        public IEnumerator Test_09_21_BagStoreHold_Hold1_5s_StoresLootOnce()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData item = CreateBagItem(9922, 10, 10);
            InstallItemDatabase(item);
            try
            {
            GameManager gameManager = await LoadSpawnedGameManagerForBagStoreAsync();
            PlayerInteractionController interaction = GetInteractionController();
            interaction.GameManagerInjected = gameManager;
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 origin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(item, origin + Vector3.forward * 1.25f);
            Physics.SyncTransforms();

            NetworkInputData input = default;
            input.Buttons.Set(MyButtons.StoreInBag, true);
            ConfigureBagStoreNetworkInput(0f);
            AssertBagStoreTarget(interaction, input, item.ID);

            float timeoutAt = Time.realtimeSinceStartup + k_NetworkConditionTimeoutSeconds;
            while (m_inventory.BagItems[0].ItemID != item.ID && Time.realtimeSinceStartup < timeoutAt)
            {
                InvokeInteractionHandler(interaction, "ProcessBagStoreHoldServer", input);
                await WaitForFixedFramesAsync(1);
            }

            Assert.AreEqual(
                item.ID,
                m_inventory.BagItems[0].ItemID,
                BuildBagStoreDiagnostic(interaction, "1.5초 홀드 완료 시 아이템이 가방에 저장되어야 합니다."));
            Assert.AreEqual(1, m_inventory.BagItems[0].Amount, "아이템은 단 1회만 저장되어야 합니다.");

            // 계속 홀드 입력
            for (int frame = 0; frame < 20; frame++)
            {
                InvokeInteractionHandler(interaction, "ProcessBagStoreHoldServer", input);
                await WaitForFixedFramesAsync(1);
            }

            Assert.AreEqual(1, m_inventory.BagItems[0].Amount, "만료 후 추가 홀드 입력으로 중복 저장되면 안 됩니다.");
            }
            finally
            {
                await UnloadAdditiveGameSceneAsync();
            }
        });
        }

        [UnityTest]
        public IEnumerator Test_09_22_BagStoreHold_EmojiCardOrNonStorable_DoesNotStartTimer()
        {
            yield return RunUnityTestAsync(async () =>
        {
            ItemData nonStorable = CreateBagItem(9923, 10, 10);
            SetPrivateField(nonStorable, "m_canStoreInBag", false);
            InstallItemDatabase(nonStorable);

            PlayerInteractionController interaction = GetInteractionController();
            SetPrivateField(interaction, "m_cooldown", 0.0f);
            Vector3 origin = InvokeGetInteractionOrigin(interaction);
            NetworkObject pickupObject = SpawnBagPickup(nonStorable, origin + Vector3.forward * 1.25f);
            Physics.SyncTransforms();

            NetworkInputData input = default;
            input.Buttons.Set(MyButtons.StoreInBag, true);

            for (int frame = 0; frame < 95; frame++)
            {
                InvokeInteractionHandler(interaction, "ProcessBagStoreHoldServer", input);
                await WaitForFixedFramesAsync(1);
            }

            Assert.AreEqual(0, m_inventory.BagItems[0].ItemID, "CanStoreInBag이 false인 아이템은 홀드가 기동되면 안 됩니다.");
            Assert.IsTrue(pickupObject != null && pickupObject.IsValid, "가방 보관 불가능한 아이템은 월드에 유지되어야 합니다.");
        });
        }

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

        private EmojiCardData LoadEmojiCardForHandInventory()
        {
            EmojiCardData emojiCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_207_Good.asset");
            NUnit.Framework.Assert.IsNotNull(emojiCard, "핫바 계약 테스트에는 Emoji_207_Good 이모지 카드가 필요합니다.");
            return emojiCard;
        }

        private GameManager FindSpawnedGameManagerForRunner()
        {
            GameManager[] candidates = Object.FindObjectsByType<GameManager>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int index = 0; index < candidates.Length; index++)
            {
                GameManager candidate = candidates[index];
                if (candidate != null
                    && candidate.Object != null
                    && candidate.Object.IsValid
                    && candidate.Runner == m_runner)
                {
                    return candidate;
                }
            }

            return null;
        }

        private async UniTask<GameManager> LoadSpawnedGameManagerForBagStoreAsync()
        {
            Object.DontDestroyOnLoad(m_env);
            NetworkObject fixturePlayer = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, fixturePlayer);
            SetPrivateField(m_networkManager, "m_runner", m_runner);

            bool previousUseScenePlayer = DevelopmentBootstrap.UseScenePlayer;
            UnityEngine.Events.UnityAction<Scene, LoadSceneMode> suppressAutomaticPlayerSpawn = (loadedScene, _) =>
            {
                if (loadedScene.buildIndex != m_networkManager.GameSceneIndex)
                {
                    return;
                }

                PlayerSpawner playerSpawner = Object.FindFirstObjectByType<PlayerSpawner>(FindObjectsInactive.Include);
                NUnit.Framework.Assert.IsNotNull(playerSpawner, "GameScene의 baked PlayerSpawner가 필요합니다.");
                SetPrivateField(playerSpawner, "m_playerPrefab", default(NetworkPrefabRef));
                SetStaticPrivateField(typeof(DevelopmentBootstrap), "<UseScenePlayer>k__BackingField", false);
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
                SetStaticPrivateField(typeof(DevelopmentBootstrap), "<UseScenePlayer>k__BackingField", previousUseScenePlayer);
            }

            GameManager gameManager = null;
            await UniTask.WaitUntil(() =>
            {
                gameManager = FindSpawnedGameManagerForRunner();
                return gameManager != null;
            }).Timeout(System.TimeSpan.FromSeconds(k_NetworkConditionTimeoutSeconds));

            m_runner.SetPlayerObject(m_runner.LocalPlayer, fixturePlayer);
            gameManager.NetworkManagerInjected = m_networkManager;
            NetworkManager[] networkManagers = Object.FindObjectsByType<NetworkManager>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int index = 0; index < networkManagers.Length; index++)
            {
                SetPrivateField(networkManagers[index], "m_gameManager", gameManager);
            }

            return gameManager;
        }

        private Vector3 ForwardPickupPosition(PlayerInteractionController interaction)
        {
            return InvokeGetInteractionOrigin(interaction) + Vector3.forward * 1.25f;
        }

        private async UniTask StoreHeldItemWithB(
            PlayerInteractionController interaction,
            NetworkObject pickupObject)
        {
            Physics.SyncTransforms();
            InvokeInteractionHandler(interaction, "HandleInteract", default);
            await UniTask.DelayFrame(1);
            Assert.IsTrue(GetHeldObjectId(interaction).IsValid, "테스트 준비 단계에서 가치 아이템을 손에 들어야 합니다.");

            NetworkInputData input = default;
            input.Buttons.Set(MyButtons.StoreInBag, true);
            NetworkButtons pressed = default;
            pressed.Set(MyButtons.StoreInBag, true);
            InvokePressedInputHandler(interaction, input, pressed);
            await UniTask.DelayFrame(1);

            Assert.IsFalse(GetHeldObjectId(interaction).IsValid, "가방 저장 성공 후 held 상태를 해제해야 합니다.");
            Assert.IsTrue(pickupObject == null || !pickupObject.IsValid, "가방 저장 성공 후 월드 아이템을 제거해야 합니다.");
        }

        private async UniTask UnloadAdditiveGameSceneAsync()
        {
            int gameSceneIndex = m_networkManager != null ? m_networkManager.GameSceneIndex : 1;
            Scene gameScene = SceneManager.GetSceneByBuildIndex(gameSceneIndex);
            if (!gameScene.isLoaded)
            {
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.buildIndex == gameSceneIndex)
            {
                Scene titleScene = SceneManager.GetSceneByBuildIndex(0);
                if (!titleScene.isLoaded)
                {
                    await SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
                    titleScene = SceneManager.GetSceneByBuildIndex(0);
                }

                SceneManager.SetActiveScene(titleScene);
            }

            await SceneManager.UnloadSceneAsync(gameScene);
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
            Rigidbody rigidbody = pickupObject.GetComponentInChildren<Rigidbody>(true);
            if (rigidbody != null)
            {
                rigidbody.isKinematic = true;
                rigidbody.useGravity = false;
            }
            pickup.NetworkManagerInjected = m_networkManager;
            pickup.SetItemData(item);
            return pickupObject;
        }

        /// <summary>
        /// [기능]: 자동 획득 투사체 테스트에 사용할 실제 이모지 카드와 투사체 프리팹을 조회합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 자동 회수 테스트가 월드 카드 프리팹 대신 실제 EmojiProjectile 계약을 사용하도록 추가했습니다.
        /// </summary>
        private EmojiCardData LoadEmojiCardWithProjectile()
        {
            EmojiCardData emojiCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_207_Good.asset");
            Assert.IsNotNull(emojiCard, "자동 획득 투사체 테스트에는 Emoji_207_Good 카드가 필요합니다.");
            Assert.IsNotNull(emojiCard.ProjectilePrefab, "이모지 카드에는 EmojiProjectile 프리팹이 필요합니다.");
            return emojiCard;
        }

        /// <summary>
        /// [기능]: 실제 이모지 투사체와 포함된 ItemPickup을 자동 획득 테스트 위치에 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비행과 부착 상태가 동일한 실제 프리팹 계약에서 검증되도록 추가했습니다.
        /// </summary>
        private NetworkObject SpawnEmojiProjectileForAutoPickup(
            EmojiCardData emojiCard,
            int recoveryCount,
            Vector3 position,
            out EmojiProjectile projectile)
        {
            EmojiProjectile spawnedProjectile = null;
            NetworkObject projectileObject = m_runner.Spawn(
                emojiCard.ProjectilePrefab,
                position,
                Quaternion.identity,
                m_runner.LocalPlayer,
                (runner, spawnedObject) =>
                {
                    spawnedProjectile = spawnedObject.GetComponent<EmojiProjectile>();
                    if (spawnedProjectile != null)
                    {
                        spawnedProjectile.NetworkManagerInjected = m_networkManager;
                        spawnedProjectile.Initialize(emojiCard.ID, Vector3.forward, recoveryCount, 25.0f, 2.0f);
                    }
                });

            projectile = spawnedProjectile;
            Assert.IsNotNull(projectile, "이모지 카드 투사체 생성에 실패했습니다.");
            return projectileObject;
        }

        /// <summary>
        /// [기능]: 실제 EmojiProjectile의 부착 계약을 호출하여 자동 회수 가능한 상태로 전환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 테스트에서 비행 상태와 표면 부착 상태를 명시적으로 분리하도록 추가했습니다.
        /// </summary>
        private static void SetProjectileStuckForAutoPickup(EmojiProjectile projectile)
        {
            System.Reflection.PropertyInfo stuckProperty = typeof(EmojiProjectile).GetProperty(
                "IsStuck",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            System.Reflection.MethodInfo setStuckState = typeof(EmojiProjectile).GetMethod(
                "SetStuckState",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(stuckProperty, "EmojiProjectile에는 부착 상태 네트워크 속성이 필요합니다.");
            Assert.IsNotNull(setStuckState, "EmojiProjectile에는 부착 상태 적용 메서드가 필요합니다.");

            stuckProperty.SetValue(projectile, (NetworkBool)true);
            setStuckState.Invoke(projectile, new object[] { true });
        }

        /// <summary>
        /// [기능]: 실제 EmojiProjectile의 비행/부착 상태를 조회합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비행 중 투사체 보호 테스트의 상태 전제를 검증하도록 추가했습니다.
        /// </summary>
        private static bool IsProjectileStuck(EmojiProjectile projectile)
        {
            System.Reflection.PropertyInfo stuckProperty = typeof(EmojiProjectile).GetProperty(
                "IsStuck",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(stuckProperty, "EmojiProjectile에는 부착 상태 네트워크 속성이 필요합니다.");
            return (NetworkBool)stuckProperty.GetValue(projectile);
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
            if (method.GetParameters().Length == 0)
            {
                method.Invoke(interaction, null);
            }
            else
            {
                method.Invoke(interaction, new object[] { input });
            }
        }

        private static void InvokePressedInputHandler(
            PlayerInteractionController interaction,
            NetworkInputData input,
            NetworkButtons pressed)
        {
            System.Reflection.MethodInfo method = typeof(PlayerInteractionController).GetMethod(
                "ProcessPressedInput",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(method, "PlayerInteractionController에는 입력 edge를 소지 상태에 따라 라우팅하는 ProcessPressedInput이 필요합니다.");
            method.Invoke(interaction, new object[] { input, pressed });
        }

        private static void InvokeSuccessfulBagStoreHandler(
            PlayerInteractionController interaction,
            NetworkId storedTargetId,
            bool targetWasHeld)
        {
            System.Reflection.MethodInfo method = typeof(PlayerInteractionController).GetMethod(
                "CompleteSuccessfulBagStore",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(method, "PlayerInteractionController에는 성공한 가방 저장의 release latch를 처리하는 CompleteSuccessfulBagStore가 필요합니다.");
            method.Invoke(interaction, new object[] { storedTargetId, targetWasHeld });
        }

        private static void AssertBagStoreTarget(
            PlayerInteractionController interaction,
            NetworkInputData input,
            int expectedItemId)
        {
            System.Reflection.MethodInfo method = typeof(PlayerInteractionController).GetMethod(
                "TryGetBagStoreTargetServer",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(method);
            object[] arguments = { input, null, null, false };
            bool found = (bool)method.Invoke(interaction, arguments);
            Assert.IsTrue(found, $"가방 홀드 전제인 조준 타겟 ID {expectedItemId}를 찾지 못했습니다.");
            ItemData itemData = arguments[2] as ItemData;
            Assert.IsNotNull(itemData);
            Assert.AreEqual(expectedItemId, itemData.ID);
        }

        private PlayerInputHandler ConfigureBagStoreNetworkInput(float yaw)
        {
            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            PlayerInputHandler inputHandler = playerObject.GetComponentInChildren<PlayerInputHandler>(true);
            if (inputHandler == null)
            {
                inputHandler = m_env.AddComponent<PlayerInputHandler>();
            }

            SetPrivateField(inputHandler, "<StoreInBagInput>k__BackingField", true);
            SetPrivateField(inputHandler, "<ViewYaw>k__BackingField", yaw);
            SetPrivateField(inputHandler, "<ViewPitch>k__BackingField", 0f);
            NetworkManager[] networkManagers = Object.FindObjectsByType<NetworkManager>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
            for (int index = 0; index < networkManagers.Length; index++)
            {
                networkManagers[index].LocalInput = inputHandler;
            }

            return inputHandler;
        }

        private string BuildBagStoreDiagnostic(
            PlayerInteractionController interaction,
            string message)
        {
            System.Reflection.PropertyInfo targetProperty = typeof(PlayerInteractionController).GetProperty(
                "m_pendingBagTargetId",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            System.Reflection.PropertyInfo timerProperty = typeof(PlayerInteractionController).GetProperty(
                "m_pendingBagStoreTimer",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            NetworkId targetId = targetProperty != null
                ? (NetworkId)targetProperty.GetValue(interaction)
                : default;
            TickTimer timer = timerProperty != null
                ? (TickTimer)timerProperty.GetValue(interaction)
                : TickTimer.None;
            bool storeInput = m_networkManager != null
                && m_networkManager.LocalInput != null
                && m_networkManager.LocalInput.StoreInBagInput;
            return $"{message} Pending={targetId}, Expired={timer.Expired(m_runner)}, StoreInput={storeInput}, Tick={m_runner.Tick}";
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

        private static T GetPrivateProperty<T>(object target, string propertyName)
        {
            System.Reflection.PropertyInfo property = target.GetType().GetProperty(
                propertyName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(property, $"Expected private property {propertyName} on {target.GetType().Name}.");
            return (T)property.GetValue(target);
        }

        private static void SetPrivateProperty(object target, string propertyName, object value)
        {
            System.Reflection.PropertyInfo property = target.GetType().GetProperty(
                propertyName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            Assert.IsNotNull(property, $"Expected property {propertyName} on {target.GetType().Name}.");
            property.SetValue(target, value);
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
        public IEnumerator Test_01_LowestEmptySlot_AssignmentPreservesSelection()
        {
            yield return RunUnityTestAsync(async () =>
        {
            // [Arrange]
            EmojiCardData emojiCard = LoadEmojiCardForHandInventory();
            InstallItemDatabase(emojiCard);
            int selectedSlot = Mathf.Min(3, m_inventory.HandSlotCount - 1);
            m_inventory.SelectedSlotIndex = selectedSlot;
            await UniTask.DelayFrame(1); // 동기화 대기

            // [Act]
            NUnit.Framework.Assert.IsTrue(m_inventory.Internal_TryAddItem(emojiCard.ID, 1));

            // [Assert]
            NUnit.Framework.Assert.AreEqual(emojiCard.ID, m_inventory.Items[0].ItemID,
                "새 이모지 카드는 현재 정책에 따라 가장 낮은 빈 슬롯에 추가되어야 합니다.");
            NUnit.Framework.Assert.AreEqual(selectedSlot, m_inventory.SelectedSlotIndex,
                "아이템 추가는 현재 선택 슬롯을 변경하면 안 됩니다.");
        });
        }

        /// <summary>
        /// [시나리오]: 동일한 ID의 아이템을 추가할 때, 기존 슬롯에 수량이 합산되는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_02_Stacking_Logic()
        {
            yield return RunUnityTestAsync(async () =>
        {
            await UniTask.CompletedTask;
            // [Arrange]
            EmojiCardData emojiCard = LoadEmojiCardForHandInventory();
            InstallItemDatabase(emojiCard);
            int maxStack = HotbarItemPolicy.ResolveMaxStack(emojiCard);
            NUnit.Framework.Assert.GreaterOrEqual(maxStack, 2);
            NUnit.Framework.Assert.IsTrue(m_inventory.Internal_TryAddItem(emojiCard.ID, maxStack - 1));
            InventoryItem beforeOverflow = m_inventory.Items[0];
            Assert.IsFalse(m_inventory.Internal_TryAddItem(emojiCard.ID, 2, 3));
            Assert.AreEqual(beforeOverflow, m_inventory.Items[0]);
            
            // [Act]
            NUnit.Framework.Assert.IsTrue(m_inventory.Internal_TryAddItem(emojiCard.ID, 1));

            // [Assert]
            NUnit.Framework.Assert.AreEqual(maxStack, m_inventory.Items[0].Amount,
                "동일 이모지 카드는 현재 핫바 최대 스택까지 기존 슬롯에 합산되어야 합니다.");
            NUnit.Framework.Assert.IsTrue(m_inventory.Items[1].IsEmpty, "두 번째 슬롯은 비어있어야 합니다.");
            Assert.AreEqual(9, maxStack);
            Assert.IsFalse(m_inventory.Internal_TryAddItem(emojiCard.ID, 1, 4));
            Assert.AreEqual(9, m_inventory.Items[0].Amount);
            Assert.AreEqual(InventoryItem.Empty, m_inventory.Items[1]);
        });
        }

        /// <summary>
        /// [시나리오]: 현재 핫바 슬롯 수 안에서 가장 낮은 빈 슬롯을 찾아 추가하는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_03_LowestEmptySlot_UsesCurrentHandSlotCount()
        {
            yield return RunUnityTestAsync(async () =>
        {
            // [Arrange]
            EmojiCardData emojiCard = LoadEmojiCardForHandInventory();
            InstallItemDatabase(emojiCard);
            NUnit.Framework.Assert.Greater(m_inventory.HandSlotCount, 2);
            // 슬롯 1번만 비우고 나머지 현재 핫바 슬롯을 모두 채움
            for (int i = 0; i < m_inventory.HandSlotCount; i++)
            {
                if (i == 1) continue;
                m_inventory.Items.Set(i, new InventoryItem { ItemID = 999, Amount = 1 });
            }
            
            m_inventory.SelectedSlotIndex = m_inventory.HandSlotCount - 1;
            await UniTask.DelayFrame(1);

            // [Act]
            NUnit.Framework.Assert.IsTrue(m_inventory.Internal_TryAddItem(emojiCard.ID, 1));

            // [Assert]
            NUnit.Framework.Assert.AreEqual(emojiCard.ID, m_inventory.Items[1].ItemID,
                "마지막 슬롯 이후가 가득 차면 현재 핫바 범위의 앞쪽 빈 슬롯을 찾아야 합니다.");
        });
        }

        /// <summary>
        /// [시나리오]: 서로 다른 부착 수명을 같은 종류 슬롯에 보존하고 FIFO로 소비하는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_04_Recovery_Count_FifoInOneSlot()
        {
            yield return RunUnityTestAsync(async () =>
        {
            await UniTask.CompletedTask;
            // [Arrange]
            EmojiCardData emojiCard = LoadEmojiCardForHandInventory();
            InstallItemDatabase(emojiCard);
            NUnit.Framework.Assert.IsTrue(m_inventory.Internal_TryAddItem(emojiCard.ID, 1, recoveryCount: 0));
            
            // [Act]
            NUnit.Framework.Assert.IsTrue(m_inventory.Internal_TryAddItem(emojiCard.ID, 1, recoveryCount: 1));

            // [Assert]
            Assert.AreEqual(2, m_inventory.Items[0].Amount);
            Assert.AreEqual(0, m_inventory.Items[0].RecoveryCount);
            Assert.AreEqual(1, m_inventory.Items[0].GetRecoveryCount(1));
            Assert.AreEqual(InventoryItem.Empty, m_inventory.Items[1]);
            for (int index = 2; index < 9; index++)
            {
                Assert.IsTrue(m_inventory.Internal_TryAddItem(emojiCard.ID, 1, index % 5));
            }

            InventoryItem copied = m_inventory.Items[0];
            for (int index = 0; index < 9; index++)
            {
                Assert.AreEqual(index % 5, copied.GetRecoveryCount(index));
                Assert.AreEqual(index % 5, m_inventory.Items[0].RecoveryCount);
                Assert.IsTrue(m_inventory.Internal_ConsumeItem(0));
            }

            Assert.AreEqual(InventoryItem.Empty, m_inventory.Items[0]);
            Assert.IsTrue(m_inventory.Internal_TryAddItem(emojiCard.ID, 9, 4));
            Assert.IsTrue(m_inventory.Internal_RemoveItem(0));
            Assert.AreEqual(InventoryItem.Empty, m_inventory.Items[0]);
        });
        }

        /// <summary>
        /// [시나리오]: 인벤토리가 완전히 가득 찼을 때, 아이템 추가가 무시되고 기존 상태가 유지되는지 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_05_Full_Inventory_Boundary()
        {
            yield return RunUnityTestAsync(async () =>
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
        }

        /// <summary>
        /// [시나리오]: 월드에 스폰된 ItemPickup 객체의 RPC_Collect가 실행되었을 때, 
        /// 플레이어 프리팹이 분할된 구조에서도 GetComponentInChildren을 통해 인벤토리를 성공적으로 탐색하고 아이템을 습득하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 아이템 픽업 획득 통합 테스트 시나리오 구현 및 널 안정성 강화
        /// </summary>
        [UnityTest]
        public IEnumerator Test_06_ItemPickup_RPC_Collect_Success()
        {
            yield return RunUnityTestAsync(async () =>
        {
            // [Arrange]
            NUnit.Framework.Assert.IsNotNull(m_networkManager, "NetworkManager 필드가 Setup에서 할당되지 않았습니다.");
            NUnit.Framework.Assert.IsNotNull(m_inventory, "m_inventory가 Setup에서 할당되지 않았습니다.");

            EmojiCardData itemData = LoadEmojiCardForHandInventory();
            InstallItemDatabase(itemData);

            // 플레이어 인스턴스를 러너의 LocalPlayer 오브젝트로 등록하여 GetPlayerObject 탐색이 가능하도록 보완
            var playerObj = m_inventory.GetComponentInParent<NetworkObject>();
            NUnit.Framework.Assert.IsNotNull(playerObj, "플레이어 NetworkObject를 찾을 수 없습니다.");
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObj);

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
        }

        /// <summary>
        /// [기능]: 손 슬롯이 가득 찬 경우 획득 실패가 원자적으로 처리되고 월드 아이템이 유지되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 보상 실패에도 픽업이 소멸하던 회귀를 방지합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_06_02_FullInventory_PickupRemainsInWorld()
        {
            yield return RunUnityTestAsync(async () =>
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
        }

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
        public IEnumerator Test_07_01_DecalItem_Pickup_Success()
        {
            yield return RunUnityTestAsync(async () =>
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
        }

        /// <summary>
        /// [시나리오]: 인벤토리에 이모지 카드가 들어있는 상태에서 슬롯을 선택(SelectedSlotIndex)하면 핫바 슬롯이 정상 변경되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 데칼 라이프사이클 분할 검증 테스트 (2단계: 핫바 선택) 구현
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_02_DecalItem_Hotbar_Selection()
        {
            yield return RunUnityTestAsync(async () =>
        {
            // [Arrange]
            EmojiCardData emojiCard = LoadEmojiCardForHandInventory();
            InstallItemDatabase(emojiCard);
            int targetItemId = emojiCard.ID;
            NUnit.Framework.Assert.IsTrue(m_inventory.Internal_TryAddItem(targetItemId, 1));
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
        }

        /// <summary>
        /// [기능]: 서로 다른 이모지 핫바 슬롯을 선택하면 손 장착 모델의 아이템 데이터도 선택 카드로 교체되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 핫바 인덱스만 변경되고 손 모델이 이전 이모지로 남는 회귀를 검증합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_02A_EmojiHotbarSelection_DoesNotCreateHeldModel()
        {
            yield return RunUnityTestAsync(async () =>
        {
            EmojiCardData firstCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_200_Bad.asset");
            EmojiCardData secondCard = AssetDatabase.LoadAssetAtPath<EmojiCardData>(
                "Assets/_Game/Data/Items/EmojiCards/Emoji_201_Bell.asset");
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
            Assert.IsNull(equippedModel, "선택한 이모지는 손 장착 모델을 생성하지 않아야 합니다.");
        });
        }

        /// <summary>
        /// [시나리오]: 선택한 데칼 카드를 투척할 때, 슬롯에서 카드가 소모(차감)되고 월드에 EmojiProjectile 투사체가 생성되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 데칼 라이프사이클 분할 검증 테스트 (3단계: 투척 및 소모) 구현
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_03_DecalItem_Throw_ConsumesItemAndSpawns()
        {
            yield return RunUnityTestAsync(async () =>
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
        }

        /// <summary>
        /// [시나리오]: 생성된 EmojiProjectile이 전방의 벽면과 물리 충돌했을 때 정상적으로 IsStuck 상태가 활성화되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 데칼 라이프사이클 분할 검증 테스트 (4단계: 벽면 물리 스냅) 구현
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_04_DecalItem_Stick_To_Wall_Physics()
        {
            yield return RunUnityTestAsync(async () =>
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
            // 자동 회수 반경(1.5m)과 물리 부착 검증을 분리하기 위해 벽의 앞면을 반경 밖에 둔다.
            wall.transform.position = playerObj.transform.position + playerObj.transform.forward * 5.0f + Vector3.up * 1.5f;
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
        }

        /// <summary>
        /// [기능]: 투사체가 발사자 콜라이더를 물리적으로 무시하고 초기 조준 회전을 유지하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 발사 직후 플레이어 본체에 튕겨 투척 궤도가 이탈하는 회귀를 방지합니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_05_Projectile_IgnoresOwnerCollisionAndKeepsAim()
        {
            yield return RunUnityTestAsync(async () =>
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
        }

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
        /// [기능]: 부착된 이모지 카드를 회수하면 부착 횟수가 증가하지 않고 보존되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 카드 횟수 증가는 표면 부착 시점에만 발생하도록 계약을 변경했습니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_07_StuckEmojiRecovery_PreservesAttachmentCount()
        {
            yield return RunUnityTestAsync(async () =>
        {
            EmojiCardData emojiCard = LoadEmojiCardWithProjectile();
            InstallItemDatabase(emojiCard);
            int attachedCount = 2;
            NetworkObject playerObject = m_inventory.GetComponentInParent<NetworkObject>();
            m_runner.SetPlayerObject(m_runner.LocalPlayer, playerObject);
            NetworkObject pickupObject = SpawnEmojiProjectileForAutoPickup(
                emojiCard,
                attachedCount,
                playerObject.transform.position + Vector3.right,
                out EmojiProjectile projectile);
            ItemPickup pickup = pickupObject.GetComponentInChildren<ItemPickup>(true);
            pickup.NetworkManagerInjected = m_networkManager;
            SetProjectileStuckForAutoPickup(projectile);

            pickup.RPC_Collect(m_runner.LocalPlayer);
            await UniTask.DelayFrame(2);

            bool foundRecoveredCard = false;
            for (int index = 0; index < m_inventory.Items.Length; index++)
            {
                InventoryItem item = m_inventory.Items[index];
                if (item.ItemID == emojiCard.ID && item.RecoveryCount == attachedCount)
                {
                    foundRecoveredCard = true;
                    break;
                }
            }

            NUnit.Framework.Assert.IsTrue(foundRecoveredCard, "회수는 부착 횟수를 추가 증가시키지 않고 그대로 보존해야 합니다.");
            NUnit.Framework.Assert.IsTrue(pickupObject == null || !pickupObject.IsValid, "회수에 성공한 월드 카드는 제거되어야 합니다.");
        });
        }

        /// <summary>
        /// [기능]: 손 슬롯이 가득 찬 상태에서는 이모지 카드 회수가 실패하고 부착 카드가 유지되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이모지 회수 실패의 원자성 테스트를 추가했습니다.
        /// </summary>
        [UnityTest]
        public IEnumerator Test_07_09_FullInventory_StuckEmojiRemainsRecoverable()
        {
            yield return RunUnityTestAsync(async () =>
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
        }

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

using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Cysharp.Threading.Tasks;
using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Managers;
using GW_Devpirot.Network;
using GW_Devpirot.Player;
using GW_Devpirot.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Assert = NUnit.Framework.Assert;

namespace GW_Devpirot.Tests
{
    public sealed class GameManagerRoundIntegrationPlayModeTests
    {
        private NetworkRunner m_runner;
        private ClueSubscriptionProbe m_clueProbe;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            System.Exception shutdownException = null;

            if (m_runner != null)
            {
                if (m_runner.IsRunning)
                {
                    System.Threading.Tasks.Task shutdownTask = null;
                    try
                    {
                        shutdownTask = m_runner.Shutdown();
                    }
                    catch (System.Exception ex)
                    {
                        shutdownException = ex;
                    }

                    if (shutdownTask != null)
                    {
                        while (!shutdownTask.IsCompleted)
                        {
                            yield return null;
                        }

                        if (shutdownTask.IsFaulted)
                        {
                            shutdownException = shutdownTask.Exception?.InnerException ?? shutdownTask.Exception;
                        }
                        else if (shutdownTask.IsCanceled)
                        {
                            shutdownException = new System.Threading.Tasks.TaskCanceledException(shutdownTask);
                        }
                    }
                }

                if (m_runner != null && m_runner.gameObject != null)
                {
                    Object.DestroyImmediate(m_runner.gameObject);
                }
                m_runner = null;
            }

            Scene titleScene = SceneManager.GetSceneByBuildIndex(0);
            if (!titleScene.isLoaded)
            {
                AsyncOperation loadOp = SceneManager.LoadSceneAsync(0, LoadSceneMode.Additive);
                if (loadOp != null)
                {
                    yield return loadOp;
                }
                titleScene = SceneManager.GetSceneByBuildIndex(0);
            }

            if (titleScene.IsValid() && titleScene.isLoaded)
            {
                SceneManager.SetActiveScene(titleScene);
            }

            Scene gameScene = SceneManager.GetSceneByBuildIndex(1);
            if (gameScene.IsValid() && gameScene.isLoaded)
            {
                AsyncOperation unloadOp = SceneManager.UnloadSceneAsync(gameScene);
                if (unloadOp != null)
                {
                    yield return unloadOp;
                }
            }

            if (shutdownException != null)
            {
                throw shutdownException;
            }
        }

        [UnityTest]
        public IEnumerator ProductionRound_UsesActualGameManagerBoundaries() => UniTask.ToCoroutine(async () =>
        {
            GameManager gameManager = await StartGameSceneAsync(false);
            PlayerRef localPlayer = m_runner.LocalPlayer;
            NetworkObject playerObject = await WaitForPlayerObjectAsync(localPlayer);
            await UniTask.WaitUntil(() => m_clueProbe.Handler != null).Timeout(System.TimeSpan.FromSeconds(10));
            PlayerRoundClueHandler clueHandler = m_clueProbe.Handler;
            PlayerInventory inventory = playerObject.GetComponentInChildren<PlayerInventory>();
            await UniTask.WaitUntil(() => clueHandler.Clues.Count > 0).Timeout(System.TimeSpan.FromSeconds(10));

            Assert.That(gameManager.StateTimer, Is.EqualTo(TickTimer.None));
            Assert.That(gameManager.TotalStageCurrency, Is.EqualTo(0), "라운드 시작 시 TotalStageCurrency는 0이어야 합니다.");

            NetworkManager networkManager = playerObject.GetComponentInParent<NetworkManager>() ?? Object.FindFirstObjectByType<NetworkManager>();
            ItemDatabase itemDatabase = networkManager != null ? networkManager.ItemDatabase : null;
            int emojiTypeCount = 0;
            int totalEmojiCards = 0;
            if (itemDatabase != null)
            {
                for (int i = 0; i < inventory.Items.Length; i++)
                {
                    InventoryItem item = inventory.Items[i];
                    if (!item.IsEmpty)
                    {
                        ItemData itemData = itemDatabase.GetItem(item.ItemID);
                        if (itemData is EmojiCardData)
                        {
                            Assert.That(item.Amount, Is.EqualTo(5), "시작 이모지 카드마다 5장이 지급되어야 합니다.");
                            emojiTypeCount++;
                            totalEmojiCards += item.Amount;
                        }
                    }
                }
            }
            Assert.That(emojiTypeCount, Is.EqualTo(3), "게임 시작 시 이모지 카드 3종이 지급되어야 합니다.");
            Assert.That(totalEmojiCards, Is.EqualTo(15), "게임 시작 시 핫바의 이모지 카드 총 수량은 15장이어야 합니다.");

            Assert.That(clueHandler.Clues.Count, Is.GreaterThan(0));
            await UniTask.DelayFrame(5);
            Assert.That(clueHandler.ReceivedCluesRevision, Is.EqualTo(1), "초기 참가자 단서는 정확히 한 번만 전달돼야 합니다.");

            RoundObjectivePhase phase = gameManager.ObjectivePhase;
            int deadline = gameManager.ArrestDeadlineElapsedMinutes;
            VaultKeyColor wrongColor = gameManager.CorrectKeyColor == VaultKeyColor.Red ? VaultKeyColor.Blue : VaultKeyColor.Red;
            Assert.That(gameManager.TryOpenVault(wrongColor), Is.False);
            Assert.That(gameManager.TryApplyTrapPenalty(wrongColor == gameManager.TrapKeyColor ? gameManager.CorrectKeyColor : wrongColor), Is.False);
            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(phase));
            Assert.That(gameManager.ArrestDeadlineElapsedMinutes, Is.EqualTo(deadline));

            gameManager.CurrentState = GameState.Waiting;
            Assert.That(gameManager.TryOpenVault(gameManager.CorrectKeyColor), Is.False);
            Assert.That(gameManager.TryApplyTrapPenalty(gameManager.TrapKeyColor), Is.False);
            Assert.That(gameManager.TryCompleteEscape(new[] { localPlayer.RawEncoded }), Is.False);
            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(phase));
            Assert.That(gameManager.ArrestDeadlineElapsedMinutes, Is.EqualTo(deadline));

            gameManager.CurrentState = GameState.Playing;
            gameManager.ObjectivePhase = RoundObjectivePhase.Cleared;
            Assert.That(gameManager.TryOpenVault(gameManager.CorrectKeyColor), Is.False);
            Assert.That(gameManager.TryApplyTrapPenalty(gameManager.TrapKeyColor), Is.False);
            Assert.That(gameManager.TryCompleteEscape(new[] { localPlayer.RawEncoded }), Is.False);

            inventory.BagItems.Set(0, new InventoryItem { ItemID = 999, Amount = 1 });
            inventory.UsedBagCapacity = 1;
            gameManager.ObjectivePhase = RoundObjectivePhase.VaultOpened;
            gameManager.ElapsedGameMinutes = gameManager.ArrestDeadlineElapsedMinutes;
            Assert.That(gameManager.TryCompleteEscape(new[] { localPlayer.RawEncoded }), Is.False);
            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.Arrested));
            Assert.That(gameManager.CurrentState, Is.EqualTo(GameState.Ending));
            Assert.That(inventory.UsedBagCapacity, Is.Zero);
            inventory.BagItems.Set(0, new InventoryItem { ItemID = 1000, Amount = 1 });
            inventory.UsedBagCapacity = 1;
            Assert.That(gameManager.TryCompleteEscape(new[] { localPlayer.RawEncoded }), Is.False);
            Assert.That(inventory.UsedBagCapacity, Is.EqualTo(1), "종착 재요청은 가방 정리를 다시 실행하면 안 됩니다.");
        });

        [UnityTest]
        public IEnumerator TestModeRound_CreatesLegacyTimeout() => UniTask.ToCoroutine(async () =>
        {
            GameManager gameManager = await StartGameSceneAsync(true);

            Assert.That(gameManager.StateTimer, Is.Not.EqualTo(TickTimer.None));
        });

        [UnityTest]
        public IEnumerator TryStoreLoot_IntegrationTests() => UniTask.ToCoroutine(async () =>
        {
            GameManager gameManager = await StartGameSceneAsync(false);
            PlayerRef localPlayer = m_runner.LocalPlayer;
            NetworkObject playerObject = await WaitForPlayerObjectAsync(localPlayer);
            PlayerInventory inventory = playerObject.GetComponentInChildren<PlayerInventory>();
            NetworkManager networkManager = playerObject.GetComponentInParent<NetworkManager>() ?? Object.FindFirstObjectByType<NetworkManager>();
            ItemDatabase itemDatabase = networkManager != null ? networkManager.ItemDatabase : null;

            Assert.That(itemDatabase, Is.Not.Null, "ItemDatabase가 필요합니다.");
            ItemData storableItem = null;
            foreach (ItemData item in itemDatabase.AllItems)
            {
                if (item != null && !(item is EmojiCardData) && item.CanStoreInBag)
                {
                    storableItem = item;
                    break;
                }
            }
            Assert.That(storableItem, Is.Not.Null, "가방에 저장 가능한 아이템이 존재해야 합니다.");

            // 1. 정상 저장 테스트 (Valid Storage)
            NetworkObject pickupNetObj = m_runner.Spawn(storableItem.WorldPrefab, Vector3.zero, Quaternion.identity);
            await UniTask.WaitUntil(() => pickupNetObj.IsValid);
            ItemPickup pickup = pickupNetObj.GetComponentInChildren<ItemPickup>();
            Assert.That(pickup, Is.Not.Null);
            pickup.SetItemData(storableItem);

            int initialCurrency = inventory.StageCurrency;
            float initialWeight = inventory.CurrentBagWeight;
            float initialVolume = inventory.CurrentBagVolume;

            bool storeSuccess = gameManager.TryStoreLoot(inventory, pickup, default);

            // 1.1 정상 루프 아이템 저장 및 상태 어서션
            Assert.That(storeSuccess, Is.True, "정상 루프 아이템 저장은 성공해야 합니다.");
            Assert.That(inventory.StageCurrency, Is.EqualTo(initialCurrency + storableItem.SellPrice * pickup.Amount));
            Assert.That(inventory.CurrentBagWeight, Is.EqualTo(initialWeight + storableItem.Weight * pickup.Amount));
            Assert.That(inventory.CurrentBagVolume, Is.EqualTo(initialVolume + storableItem.Volume * pickup.Amount));
            Assert.That(pickupNetObj.IsValid, Is.False, "저장 성공 시 월드 아이템은 Despawn 되어야 합니다.");

            // 1.2 GameScene UI (InGameHUDView) Reflection 검증 어서션
            InGameHUDView hudView = Object.FindFirstObjectByType<InGameHUDView>();
            Assert.That(hudView, Is.Not.Null, "GameScene 씬 내에 InGameHUDView가 존재해야 합니다.");

            FieldInfo vmField = typeof(InGameHUDView).GetField("m_viewModel", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(vmField, Is.Not.Null, "InGameHUDView에 m_viewModel 필드가 존재해야 합니다.");
            InGameHUDViewModel hudViewModel = vmField.GetValue(hudView) as InGameHUDViewModel;
            Assert.That(hudViewModel, Is.Not.Null, "InGameHUDView의 m_viewModel이 InGameHUDViewModel이어야 합니다.");

            MethodInfo bindMethod = typeof(InGameHUDViewModel).GetMethod("BindLocalSources", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(bindMethod, Is.Not.Null, "InGameHUDViewModel에 BindLocalSources 메서드가 존재해야 합니다.");
            bindMethod.Invoke(hudViewModel, new object[] { inventory, null, null });

            FieldInfo fieldInfo = typeof(InGameHUDView).GetField("m_walletText", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(fieldInfo, Is.Not.Null, "InGameHUDView에 m_walletText 필드가 존재해야 합니다.");

            TMP_Text walletText = fieldInfo.GetValue(hudView) as TMP_Text;
            Assert.That(walletText, Is.Not.Null, "InGameHUDView의 m_walletText(TMP_Text) 참조가 할당되어 있어야 합니다.");

            await UniTask.DelayFrame(2);
            string expectedWalletText = "$" + inventory.StageCurrency;
            await UniTask.WaitUntil(() => walletText.text == expectedWalletText).Timeout(System.TimeSpan.FromSeconds(1));
            Assert.That(walletText.text, Is.EqualTo(expectedWalletText), "HUD walletText가 $" + inventory.StageCurrency + " 형태로 갱신되어야 합니다.");

            // 2. 중복 요청 거부 테스트 (Duplicate Request Rejection)
            int currencyAfterValid = inventory.StageCurrency;
            float weightAfterValid = inventory.CurrentBagWeight;
            float volumeAfterValid = inventory.CurrentBagVolume;

            bool duplicateSuccess = gameManager.TryStoreLoot(inventory, pickup, default);
            Assert.That(duplicateSuccess, Is.False, "이미 Despawn 된 아이템의 중복 저장은 거부되어야 합니다.");
            Assert.That(inventory.StageCurrency, Is.EqualTo(currencyAfterValid));
            Assert.That(inventory.CurrentBagWeight, Is.EqualTo(weightAfterValid));
            Assert.That(inventory.CurrentBagVolume, Is.EqualTo(volumeAfterValid));

            // 3. 가방 용량 초과 거부 테스트 (Full Bag Rejection)
            inventory.CurrentBagVolume = inventory.MaxBagVolume;
            NetworkObject fullBagPickupObj = m_runner.Spawn(storableItem.WorldPrefab, Vector3.zero, Quaternion.identity);
            await UniTask.WaitUntil(() => fullBagPickupObj.IsValid);
            ItemPickup fullBagPickup = fullBagPickupObj.GetComponentInChildren<ItemPickup>();

            int currencyBeforeFull = inventory.StageCurrency;
            float weightBeforeFull = inventory.CurrentBagWeight;

            bool fullBagSuccess = gameManager.TryStoreLoot(inventory, fullBagPickup, default);
            Assert.That(fullBagSuccess, Is.False, "가방 용량이 초과된 경우 저장이 거부되어야 합니다.");
            Assert.That(inventory.StageCurrency, Is.EqualTo(currencyBeforeFull));
            Assert.That(inventory.CurrentBagWeight, Is.EqualTo(weightBeforeFull));
            Assert.That(inventory.CurrentBagVolume, Is.EqualTo(inventory.MaxBagVolume));
            Assert.That(fullBagPickupObj.IsValid, Is.True, "저장 실패 시 월드 아이템은 유지(IsValid == true)되어야 합니다.");

            // 4. 재화 오버플로우 거부 테스트 (Currency Overflow Rejection)
            inventory.CurrentBagVolume = 0f; // 가방 여유 공간 확보
            inventory.StageCurrency = int.MaxValue - 5; // 오버플로우 유도
            NetworkObject overflowPickupObj = m_runner.Spawn(storableItem.WorldPrefab, Vector3.zero, Quaternion.identity);
            await UniTask.WaitUntil(() => overflowPickupObj.IsValid);
            ItemPickup overflowPickup = overflowPickupObj.GetComponentInChildren<ItemPickup>();

            int currencyBeforeOverflow = inventory.StageCurrency;
            float weightBeforeOverflow = inventory.CurrentBagWeight;
            float volumeBeforeOverflow = inventory.CurrentBagVolume;

            bool overflowSuccess = gameManager.TryStoreLoot(inventory, overflowPickup, default);
            Assert.That(overflowSuccess, Is.False, "재화 오버플로우 발생 시 저장이 거부되어야 합니다.");
            Assert.That(inventory.StageCurrency, Is.EqualTo(currencyBeforeOverflow));
            Assert.That(inventory.CurrentBagWeight, Is.EqualTo(weightBeforeOverflow));
            Assert.That(inventory.CurrentBagVolume, Is.EqualTo(volumeBeforeOverflow));
            Assert.That(overflowPickupObj.IsValid, Is.True, "저장 실패 시 월드 아이템은 유지되어야 합니다.");
        });

        [UnityTest]
        public IEnumerator StartGame_WithInvalidLoadout_FailsAndStaysInWaiting() => UniTask.ToCoroutine(async () =>
        {
            GameManager gameManager = await StartGameSceneAsync(false);
            var serializedObj = new UnityEditor.SerializedObject(gameManager);
            serializedObj.FindProperty("m_startingEmojiLoadout").objectReferenceValue = null;
            serializedObj.ApplyModifiedProperties();

            gameManager.CurrentState = GameState.Waiting;
            LogAssert.Expect(
                UnityEngine.LogType.Error,
                "[GameManager] 아이템 획득 설정 검증 실패로 게임 시작 중단: 시작 로드아웃(EmojiStartingLoadoutData)이 설정되지 않았습니다.");
            gameManager.StartGame();

            Assert.That(gameManager.CurrentState, Is.EqualTo(GameState.Waiting), "유효하지 않은 로드아웃으로 StartGame 실행 시 CurrentState는 Waiting을 유지해야 합니다.");
        });

        [UnityTest]
        public IEnumerator StartGame_WithExceedingStaticPlacement_FailsAndStaysInWaiting() => UniTask.ToCoroutine(async () =>
        {
            GameManager gameManager = await StartGameSceneAsync(false);
            PlayerRef localPlayer = m_runner.LocalPlayer;
            NetworkObject playerObject = await WaitForPlayerObjectAsync(localPlayer);
            NetworkManager networkManager = playerObject.GetComponentInParent<NetworkManager>() ?? Object.FindFirstObjectByType<NetworkManager>();
            ItemDatabase itemDatabase = networkManager != null ? networkManager.ItemDatabase : null;
            Assert.That(itemDatabase, Is.Not.Null);

            EmojiCardData startingCard = gameManager.StartingEmojiLoadout.Card1;
            Assert.That(startingCard, Is.Not.Null);

            for (int i = 0; i < 5; i++)
            {
                NetworkObject pickupObj = m_runner.Spawn(startingCard.WorldPrefab, Vector3.zero, Quaternion.identity);
                await UniTask.WaitUntil(() => pickupObj.IsValid);
                ItemPickup pickup = pickupObj.GetComponentInChildren<ItemPickup>();
                Assert.That(pickup, Is.Not.Null);
                pickup.SetItemData(startingCard);
            }

            gameManager.CurrentState = GameState.Waiting;
            LogAssert.Expect(
                UnityEngine.LogType.Error,
                new Regex(@"\[GameManager\] 아이템 획득 설정 검증 실패로 게임 시작 중단: .*정적 필드 배치 수량\(5개\).*"));
            gameManager.StartGame();

            Assert.That(gameManager.CurrentState, Is.EqualTo(GameState.Waiting), "시작 카드 정적 배치가 4개를 초과하면 StartGame 실행 시 CurrentState는 Waiting을 유지해야 합니다.");
        });

        [UnityTest]
        public IEnumerator StartingEmojiLoadout_RemainsGrantedOnceAcrossNetworkTicks() => UniTask.ToCoroutine(async () =>
        {
            await StartGameSceneAsync(false);
            PlayerRef localPlayer = m_runner.LocalPlayer;
            NetworkObject playerObject = await WaitForPlayerObjectAsync(localPlayer);
            PlayerInventory inventory = playerObject.GetComponentInChildren<PlayerInventory>();
            NetworkManager networkManager = playerObject.GetComponentInParent<NetworkManager>() ?? Object.FindFirstObjectByType<NetworkManager>();
            ItemDatabase itemDatabase = networkManager != null ? networkManager.ItemDatabase : null;

            for (int i = 0; i < 10; i++)
            {
                await UniTask.DelayFrame(1);
            }

            int emojiTypeCount = 0;
            int totalCards = 0;
            if (itemDatabase != null)
            {
                for (int i = 0; i < inventory.Items.Length; i++)
                {
                    InventoryItem item = inventory.Items[i];
                    if (!item.IsEmpty)
                    {
                        ItemData itemData = itemDatabase.GetItem(item.ItemID);
                        if (itemData is EmojiCardData)
                        {
                            emojiTypeCount++;
                            totalCards += item.Amount;
                        }
                    }
                }
            }

            Assert.That(totalCards, Is.EqualTo(15), "여러 네트워크 틱 이후에도 시작 이모지 카드는 총 15장이어야 합니다.");
            Assert.That(emojiTypeCount, Is.EqualTo(3), "여러 네트워크 틱 이후에도 시작 이모지 카드는 3종이어야 합니다.");
            Assert.That((bool)inventory.HasGrantedStartingLoadout, Is.True, "시작 로드아웃은 한 번 지급 완료 상태여야 합니다.");
        });

        [UnityTest]
        public IEnumerator StartingLoadoutCapacityCheck_WithFullInventory_ReturnsFalse() => UniTask.ToCoroutine(async () =>
        {
            var dummyLoadout = ScriptableObject.CreateInstance<EmojiStartingLoadoutData>();
            var card1 = ScriptableObject.CreateInstance<EmojiCardData>();
            var card2 = ScriptableObject.CreateInstance<EmojiCardData>();
            var card3 = ScriptableObject.CreateInstance<EmojiCardData>();

            var s1 = new UnityEditor.SerializedObject(card1);
            s1.FindProperty("m_id").intValue = 301;
            s1.ApplyModifiedProperties();

            var s2 = new UnityEditor.SerializedObject(card2);
            s2.FindProperty("m_id").intValue = 302;
            s2.ApplyModifiedProperties();

            var s3 = new UnityEditor.SerializedObject(card3);
            s3.FindProperty("m_id").intValue = 303;
            s3.ApplyModifiedProperties();

            var sLoadout = new UnityEditor.SerializedObject(dummyLoadout);
            sLoadout.FindProperty("m_card1").objectReferenceValue = card1;
            sLoadout.FindProperty("m_card2").objectReferenceValue = card2;
            sLoadout.FindProperty("m_card3").objectReferenceValue = card3;
            sLoadout.ApplyModifiedProperties();

            GameManager gameManager = await StartGameSceneAsync(false);
            PlayerRef localPlayer = m_runner.LocalPlayer;
            NetworkObject playerObject = await WaitForPlayerObjectAsync(localPlayer);
            PlayerInventory inventory = playerObject.GetComponentInChildren<PlayerInventory>();

            for (int i = 0; i < inventory.HandSlotCount; i++)
            {
                inventory.Items.Set(i, new InventoryItem { ItemID = 9900 + i, Amount = 1 });
            }

            bool canGrant = inventory.Internal_CanGrantStartingLoadout(dummyLoadout);
            Assert.That(canGrant, Is.False, "핫바 슬롯이 가득 찬 경우 Internal_CanGrantStartingLoadout은 false를 반환해야 합니다.");

            Object.DestroyImmediate(dummyLoadout);
            Object.DestroyImmediate(card1);
            Object.DestroyImmediate(card2);
            Object.DestroyImmediate(card3);
        });

        private async UniTask<GameManager> StartGameSceneAsync(bool testMode)
        {
            if (SceneManager.GetActiveScene().buildIndex == 1)
            {
                await SceneManager.LoadSceneAsync(0);
            }

            GameObject runnerObject = new GameObject("GameManagerRoundRunner");
            m_runner = runnerObject.AddComponent<NetworkRunner>();
            m_clueProbe = runnerObject.AddComponent<ClueSubscriptionProbe>();
            NetworkSceneManagerDefault sceneManager = runnerObject.AddComponent<NetworkSceneManagerDefault>();
            var properties = new Dictionary<string, SessionProperty>
            {
                { "TestMode", (SessionProperty)(testMode ? 1 : 0) }
            };
            StartGameResult result = await m_runner.StartGame(new StartGameArgs
            {
                GameMode = GameMode.Single,
                Scene = SceneRef.FromIndex(1),
                SceneManager = sceneManager,
                SessionProperties = properties
            });
            Assert.That(result.Ok, Is.True, result.ShutdownReason.ToString());
            await UniTask.WaitUntil(() => SceneManager.GetActiveScene().buildIndex == 1).Timeout(System.TimeSpan.FromSeconds(10));
            GameManager gameManager = Object.FindFirstObjectByType<GameManager>();
            Assert.That(gameManager, Is.Not.Null);
            await UniTask.WaitUntil(() => gameManager.Object != null && gameManager.CurrentState == GameState.Playing)
                .Timeout(System.TimeSpan.FromSeconds(10));
            return gameManager;
        }

        private async UniTask<NetworkObject> WaitForPlayerObjectAsync(PlayerRef player)
        {
            NetworkObject playerObject = null;
            await UniTask.WaitUntil(() => (playerObject = m_runner.GetPlayerObject(player)) != null)
                .Timeout(System.TimeSpan.FromSeconds(10));
            return playerObject;
        }

        private sealed class ClueSubscriptionProbe : SimulationBehaviour
        {
            public PlayerRoundClueHandler Handler { get; private set; }

            public override void FixedUpdateNetwork()
            {
                if (Handler != null)
                {
                    return;
                }

                foreach (PlayerRef player in Runner.ActivePlayers)
                {
                    NetworkObject playerObject = Runner.GetPlayerObject(player);
                    if (playerObject == null)
                    {
                        continue;
                    }

                    Handler = playerObject.GetComponentInChildren<PlayerRoundClueHandler>();
                    if (Handler != null)
                    {
                        return;
                    }
                }
            }
        }
    }
}

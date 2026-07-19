using System.Collections;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Managers;
using GW_Devpirot.Player;
using NUnit.Framework;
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
            Assert.That(clueHandler.Clues.Count, Is.GreaterThan(0));
            await UniTask.DelayFrame(5);
            Assert.That(m_clueProbe.ClueChangedCount, Is.EqualTo(1), "초기 참가자 단서는 정확히 한 번만 전달돼야 합니다.");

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
            inventory.Wallet = 77;
            gameManager.ObjectivePhase = RoundObjectivePhase.VaultOpened;
            gameManager.ElapsedGameMinutes = gameManager.ArrestDeadlineElapsedMinutes;
            Assert.That(gameManager.TryCompleteEscape(new[] { localPlayer.RawEncoded }), Is.False);
            Assert.That(gameManager.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.Arrested));
            Assert.That(gameManager.CurrentState, Is.EqualTo(GameState.Ending));
            Assert.That(inventory.UsedBagCapacity, Is.Zero);
            Assert.That(inventory.Wallet, Is.EqualTo(77));
            inventory.BagItems.Set(0, new InventoryItem { ItemID = 1000, Amount = 1 });
            inventory.UsedBagCapacity = 1;
            Assert.That(gameManager.TryCompleteEscape(new[] { localPlayer.RawEncoded }), Is.False);
            Assert.That(inventory.UsedBagCapacity, Is.EqualTo(1), "종착 재요청은 가방 정리를 다시 실행하면 안 됩니다.");
            Assert.That(inventory.Wallet, Is.EqualTo(77));
        });

        [UnityTest]
        public IEnumerator TestModeRound_CreatesLegacyTimeout() => UniTask.ToCoroutine(async () =>
        {
            GameManager gameManager = await StartGameSceneAsync(true);

            Assert.That(gameManager.StateTimer, Is.Not.EqualTo(TickTimer.None));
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
            public int ClueChangedCount { get; private set; }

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
                        Handler.CluesChanged += _ => ClueChangedCount++;
                        if (Handler.Clues.Count > 0)
                        {
                            ClueChangedCount = 1;
                        }

                        return;
                    }
                }
            }
        }
    }
}

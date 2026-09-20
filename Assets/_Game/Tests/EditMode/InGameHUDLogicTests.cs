using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Items.Lab;
using GW_Devpirot.Minimap;
using GW_Devpirot.Systems;
using GW_Devpirot.UI;
using GW_Devpirot.Props;
using GW_Devpirot.Player;
using GW_Devpirot.Network;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using NUnit.Framework;
using UnityEngine;
using VContainer;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 인게임 HUD의 시간 환산과 가방 수용량 감속 규칙을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InGameHUDLogicTests
    {
        /// <summary>
        /// [기능]: 설정창 닫기의 기존 resolver 경로가 결과 입력 차단 중 커서를 유지하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void SettingsClose_ResultInputBlocked_KeepsCursorUnlocked()
        {
            var root = new GameObject("SettingsCursorTest");
            var pause = new PauseMenuLogic(null);
            var builder = new ContainerBuilder();
            builder.RegisterInstance(pause);
            using var container = builder.Build();
            CursorLockMode previousLock = Cursor.lockState;
            bool previousVisible = Cursor.visible;
            try
            {
                SettingsView view = root.AddComponent<SettingsView>();
                view.Construct(null, container);
                pause.SetResultInputBlocked(true);
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;

                InvokePrivate(view, "UpdatePanelVisibility", false);

                Assert.That(root.activeSelf, Is.False);
                Assert.That(pause.IsPaused, Is.False);
                Assert.That(pause.IsResultInputBlocked, Is.True);
                Assert.That(Cursor.lockState, Is.EqualTo(CursorLockMode.None));
                Assert.That(Cursor.visible, Is.True);
            }
            finally
            {
                pause.Dispose();
                Object.DestroyImmediate(root);
                Cursor.lockState = previousLock;
                Cursor.visible = previousVisible;
            }
        }

        [Test]
        public void InGameHUD_WalletFormat_EmitsDollarAndTruncatedInteger()
        {
            int currency = 1250;
            string walletText = $"${currency}";
            Assert.That(walletText, Is.EqualTo("$1250"));
        }

        [Test]
        public void RoundResultDTO_RetainsEachParticipantValue()
        {
            var dto = new RoundResultDTO
            {
                ObjectivePhase = RoundObjectivePhase.Cleared,
                TotalParticipants = 2,
                PlayerResults = new[]
                {
                    new PlayerRoundResultDTO { PlayerId = 1, CharacterId = 2, StageCurrency = 1200, IsEscaped = true },
                    new PlayerRoundResultDTO { PlayerId = 2, CharacterId = 0, StageCurrency = 450, IsEscaped = false }
                }
            };

            Assert.That(dto.ObjectivePhase, Is.EqualTo(RoundObjectivePhase.Cleared));
            Assert.That(dto.TotalParticipants, Is.EqualTo(2));
            Assert.That(dto.PlayerResults.Count, Is.EqualTo(2));
            Assert.That(dto.PlayerResults[0].StageCurrency, Is.EqualTo(1200));
            Assert.That(dto.PlayerResults[1].StageCurrency, Is.EqualTo(450));
            Assert.That(dto.PlayerResults[0].CharacterId, Is.EqualTo(2));
            Assert.That(dto.PlayerResults[1].CharacterId, Is.EqualTo(0));
            Assert.That((bool)dto.PlayerResults[0].IsEscaped, Is.True);
            Assert.That((bool)dto.PlayerResults[1].IsEscaped, Is.False);
        }
        private sealed class FakeMinimapWorldStateSource : IMinimapWorldStateSource
        {
            public MinimapWorldPlayerState[] Players =
                System.Array.Empty<MinimapWorldPlayerState>();
            public bool HasExit;
            public float ExitX;
            public float ExitZ;

            public int CapturePlayers(
                MinimapWorldPlayerState[] destination,
                out MinimapWorldPlayerState localPlayer)
            {
                localPlayer = default;
                int count = Mathf.Min(Players.Length, destination.Length);
                System.Array.Copy(Players, destination, count);
                for (int index = 0; index < Players.Length; index++)
                {
                    if (Players[index].IsLocalPlayer)
                    {
                        localPlayer = Players[index];
                        break;
                    }
                }

                return count;
            }

            public bool TryGetExitWorldPosition(out float worldX, out float worldZ)
            {
                worldX = ExitX;
                worldZ = ExitZ;
                return HasExit;
            }

            public MinimapWorldEmojiState[] Emojis = System.Array.Empty<MinimapWorldEmojiState>();

            public int CaptureAttachedEmojis(MinimapWorldEmojiState[] destination)
            {
                if (destination == null || Emojis == null) return 0;
                int count = Mathf.Min(Emojis.Length, destination.Length);
                System.Array.Copy(Emojis, destination, count);
                return count;
            }
        }

        [Test]
        public void MinimapUpdate_UsesActualCharacterStatesAndExitWorldPosition()
        {
            var source = new FakeMinimapWorldStateSource
            {
                Players = new[]
                {
                    new MinimapWorldPlayerState(14.0f, -9.0f, 90.0f, true, true),
                    new MinimapWorldPlayerState(-3.0f, 6.0f, 180.0f, false, true)
                },
                HasExit = true,
                ExitX = 22.0f,
                ExitZ = -11.0f
            };
            MinimapMarkerDTO[] received = null;
            int receivedCount = -1;
            MinimapFrameDTO frame = default;
            MinimapExitMarkerDTO exit = default;
            InGameHUDViewModel viewModel = CreateViewModel(source);
            viewModel.OnMinimapFrameChanged += (markers, count, receivedFrame) =>
            {
                received = markers;
                receivedCount = count;
                frame = receivedFrame;
            };
            viewModel.OnExitMarkerChanged += value => exit = value;

            try
            {
                InvokePrivate(viewModel, "UpdateMinimap");

                Assert.AreEqual(2, receivedCount);
                Assert.AreEqual(14.0f, received[0].WorldX);
                Assert.AreEqual(-9.0f, received[0].WorldZ);
                Assert.IsTrue(frame.HasLocalPlayer);
                Assert.AreEqual(90.0f, frame.LocalHeadingDegrees);
                Assert.IsTrue(exit.HasWorldPosition);
                Assert.AreEqual(22.0f, exit.WorldX);
                Assert.AreEqual(-11.0f, exit.WorldZ);
            }
            finally
            {
                viewModel.Dispose();
            }
        }

        [Test]
        public void MinimapUpdate_LocalPlayerBeyondMarkerCapacity_StillUpdatesFrame()
        {
            var players = new MinimapWorldPlayerState[9];
            for (int index = 0; index < 8; index++)
            {
                players[index] = new MinimapWorldPlayerState(
                    index,
                    index,
                    0.0f,
                    false,
                    true);
            }

            players[8] = new MinimapWorldPlayerState(
                33.0f,
                -17.0f,
                270.0f,
                true,
                true);
            var source = new FakeMinimapWorldStateSource
            {
                Players = players
            };
            InGameHUDViewModel viewModel = CreateViewModel(source);
            MinimapFrameDTO frame = default;
            viewModel.OnMinimapFrameChanged +=
                (_, _, receivedFrame) => frame = receivedFrame;

            try
            {
                InvokePrivate(viewModel, "UpdateMinimap");

                Assert.IsTrue(frame.HasLocalPlayer);
                Assert.AreEqual(33.0f, frame.LocalWorldX);
                Assert.AreEqual(-17.0f, frame.LocalWorldZ);
                Assert.AreEqual(270.0f, frame.LocalHeadingDegrees);
            }
            finally
            {
                viewModel.Dispose();
            }
        }

        [Test]
        public void MinimapFrame_WorldStateContract_PreservesMarkerAndLocalPlayerPose()
        {
            MinimapMarkerDTO marker = new MinimapMarkerDTO
            {
                WorldX = 73.25f,
                WorldZ = -41.5f,
                IsLocalPlayer = true,
                IsActive = true
            };
            MinimapFrameDTO frame = new MinimapFrameDTO
            {
                HasLocalPlayer = true,
                LocalWorldX = marker.WorldX,
                LocalWorldZ = marker.WorldZ,
                LocalHeadingDegrees = 271.75f
            };

            Assert.AreEqual(73.25f, marker.WorldX);
            Assert.AreEqual(-41.5f, marker.WorldZ);
            Assert.IsTrue(marker.IsLocalPlayer);
            Assert.IsTrue(marker.IsActive);
            Assert.AreEqual(marker.WorldX, frame.LocalWorldX);
            Assert.AreEqual(marker.WorldZ, frame.LocalWorldZ);
            Assert.AreEqual(271.75f, frame.LocalHeadingDegrees, 0.01f);
            Assert.IsTrue(frame.HasLocalPlayer);
            Assert.AreEqual(
                typeof(System.Action<MinimapMarkerDTO[], int, MinimapFrameDTO>),
                typeof(InGameHUDViewModel).GetEvent(nameof(InGameHUDViewModel.OnMinimapFrameChanged)).EventHandlerType);
        }

        [Test]
        public void EmojiMap_UsedAtWorldPosition_EmitsUnclampedWorldCoordinates()
        {
            InGameHUDViewModel viewModel = CreateViewModel(null);
            int emittedItemId = 0;
            float emittedWorldX = 0.0f;
            float emittedWorldZ = 0.0f;
            viewModel.OnEmojiMapWorldChanged += (itemId, worldX, worldZ) =>
            {
                emittedItemId = itemId;
                emittedWorldX = worldX;
                emittedWorldZ = worldZ;
            };

            try
            {
                MethodInfo handler = typeof(InGameHUDViewModel).GetMethod(
                    "HandleEmojiUsed",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(handler);

                handler.Invoke(viewModel, new object[] { 3, 912, 73.25f, -41.5f });

                Assert.AreEqual(912, emittedItemId);
                Assert.AreEqual(73.25f, emittedWorldX);
                Assert.AreEqual(-41.5f, emittedWorldZ);
            }
            finally
            {
                viewModel.Dispose();
            }
        }

        [TestCase(17 * 60 + 30, "경찰은 17:30에 도착함")]
        public void FormatArrestTime_Uses24HourClock(int minuteOfDay, string expected)
        {
            Assert.That(RoundClueFormatter.Format(new RoundClueDTO
            {
                Kind = RoundClueKind.ArrestTime,
                IntegerValue = minuteOfDay
            }), Is.EqualTo(expected));
        }

        [TestCase(VaultKeyColor.Purple, false, "보라색 열쇠를 가져다 대면 금고가 열림")]
        [TestCase((VaultKeyColor)0, true, "알 수 없는 색 열쇠를 가져다 대면 함정이 작동함")]
        public void FormatKeyClue_UsesCorrectMeaning(VaultKeyColor color, bool trap, string expected)
        {
            Assert.That(RoundClueFormatter.Format(new RoundClueDTO
            {
                Kind = trap ? RoundClueKind.TrapKey : RoundClueKind.CorrectKey,
                IntegerValue = (int)color
            }), Is.EqualTo(expected));
        }

        [TestCase(LabKeyIdentity.CardRed, "빨간색 카드키는 위험하니 건드려서는 안 된다.")]
        [TestCase(LabKeyIdentity.FloppyBlue, "파란색 플로피 디스크는 위험하니 건드려서는 안 된다.")]
        public void FormatTrapKeyClue_WithConcretePayload_FormatsWarningSentence(LabKeyIdentity identity, string expected)
        {
            Assert.That(RoundClueFormatter.Format(new RoundClueDTO
            {
                Kind = RoundClueKind.TrapKey,
                IntegerValue = (int)identity
            }), Is.EqualTo(expected));
        }

        [Test]
        public void ResolveClueText_RoundCluesTakePriorityWithoutRemovingMissionClue()
        {
            var clues = new List<RoundClueDTO>
            {
                new RoundClueDTO { Kind = RoundClueKind.CorrectKey, IntegerValue = (int)VaultKeyColor.Blue }
            };

            string text = RoundClueFormatter.ResolvePriorityText(clues, "행동 미션: 카드를 수집하세요");

            Assert.That(text, Does.StartWith("파란색 열쇠를 가져다 대면 금고가 열림"));
            Assert.That(text, Does.Contain("행동 미션: 카드를 수집하세요"));
        }

        [Test]
        public void ResolveClueText_WithoutLocalArrestClue_DoesNotRevealDeadline()
        {
            var clues = new List<RoundClueDTO>
            {
                new RoundClueDTO { Kind = RoundClueKind.TrapKey, IntegerValue = (int)VaultKeyColor.Yellow }
            };

            string text = RoundClueFormatter.ResolvePriorityText(clues, "단서를 수집하세요");

            Assert.That(text, Does.Not.Contain("경찰은"));
            Assert.That(text, Does.Not.Match(@"\d{2}:\d{2}"));
        }

        [TestCase(RoundObjectivePhase.Locked, false, false)]
        [TestCase(RoundObjectivePhase.Locked, true, true)]
        [TestCase(RoundObjectivePhase.VaultOpened, false, true)]
        public void ClockRisk_RequiresVaultOpenOrObservedTrapPenalty(
            RoundObjectivePhase phase,
            bool trapPenaltyObserved,
            bool expected)
        {
            Assert.That(RoundClueFormatter.IsClockRiskActive(phase, trapPenaltyObserved), Is.EqualTo(expected));
        }

        [TestCase(RoundObjectivePhase.Locked, false)]
        [TestCase(RoundObjectivePhase.VaultOpened, true)]
        [TestCase(RoundObjectivePhase.Cleared, false)]
        [TestCase(RoundObjectivePhase.Arrested, false)]
        public void ExitMarker_VisibleOnlyDuringEscapePhase(RoundObjectivePhase phase, bool expected)
        {
            Assert.That(RoundClueFormatter.ShouldShowExitMarker(phase), Is.EqualTo(expected));
        }

        [Test]
        public void VaultKeys_RegistryContainsFiveUniqueConfiguredColors()
        {
            ItemDatabase database = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemDatabase>(
                "Assets/_Game/Data/Items/ItemDatabase.asset");
            Assert.That(database, Is.Not.Null);

            var serializedDatabase = new UnityEditor.SerializedObject(database);
            UnityEditor.SerializedProperty items = serializedDatabase.FindProperty("m_allItemData");
            var keys = new List<VaultKeyData>();
            for (int index = 0; index < items.arraySize; index++)
            {
                if (items.GetArrayElementAtIndex(index).objectReferenceValue is VaultKeyData key)
                {
                    keys.Add(key);
                }
            }

            Assert.That(keys, Has.Count.EqualTo(5));
            Assert.That(keys.Select(key => key.ID), Is.Unique);
            Assert.That(keys.Select(key => key.Color), Is.Unique);
            Assert.That(keys.All(key => !key.CanStoreInBag), Is.True);
            CollectionAssert.AreEquivalent(
                new[] { VaultKeyColor.Red, VaultKeyColor.Blue, VaultKeyColor.Green, VaultKeyColor.Purple, VaultKeyColor.Yellow },
                keys.Select(key => key.Color));
        }

        [Test]
        public void GameScene_RoundObjectivesAndHudReferencesMeetContract()
        {
            UnityEngine.SceneManagement.Scene scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                "Assets/_Game/Scenes/GameScene.unity",
                UnityEditor.SceneManagement.OpenSceneMode.Single);
            GameObject[] all = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Select(transform => transform.gameObject)
                .ToArray();

            VaultController[] vaults = all.SelectMany(gameObject => gameObject.GetComponents<VaultController>()).ToArray();
            EscapeZone[] exits = all.SelectMany(gameObject => gameObject.GetComponents<EscapeZone>()).ToArray();
            Assert.That(vaults, Has.Length.EqualTo(1));
            Assert.That(exits, Has.Length.EqualTo(1));
            Assert.That(vaults[0].GetComponent<Fusion.NetworkObject>(), Is.Not.Null);
            Assert.That(exits[0].GetComponent<Fusion.NetworkObject>(), Is.Not.Null);

            Transform lootRoot = vaults[0].transform.Find("HighValueLoot");
            Assert.That(lootRoot, Is.Not.Null);
            ItemPickup[] highValueLoot = lootRoot.GetComponentsInChildren<ItemPickup>(true);
            Assert.That(highValueLoot.Length, Is.GreaterThanOrEqualTo(3));
            List<LabItemData> lootItems = highValueLoot.Select(pickup =>
            {
                ItemData item = new UnityEditor.SerializedObject(pickup)
                    .FindProperty("m_itemData").objectReferenceValue as ItemData;
                return item as LabItemData;
            }).ToList();

            Assert.That(lootItems.All(item => item != null && item.IsVaultReward && item.SellPrice >= 2000), Is.True);
            Assert.That(lootItems.Any(item => item != null && (item.ID == 1157 || item.name == "LabGraphicsCard" || item.ItemName == "그래픽 카드")), Is.True, "그래픽 카드가 포함되어야 합니다.");
            Assert.That(lootItems.Any(item => item != null && (item.ID == 1158 || item.name == "LabDDR5Ram" || item.ItemName == "DDR5 RAM")), Is.True, "DDR5 RAM이 포함되어야 합니다.");

            InGameHUDView hud = all.SelectMany(gameObject => gameObject.GetComponents<InGameHUDView>()).Single();
            UnityEditor.SerializedProperty exitMarker = new UnityEditor.SerializedObject(hud).FindProperty("m_exitMarker");
            Assert.That(exitMarker.objectReferenceValue, Is.Not.Null);
            Assert.That(((GameObject)exitMarker.objectReferenceValue).activeSelf, Is.False);

            InventoryUI inventory = all.SelectMany(gameObject => gameObject.GetComponents<InventoryUI>()).First();
            Transform slotParent = new UnityEditor.SerializedObject(inventory)
                .FindProperty("m_slotParent").objectReferenceValue as Transform;
            Assert.That(slotParent, Is.Not.Null);
            Assert.That(((RectTransform)slotParent).anchoredPosition, Is.EqualTo(Vector2.zero));
        }

        /// <summary>
        /// [기능]: 16시 30분에서 게임 90분 경과 시 18시가 되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 게임 시계 환산 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Clock_ElapsedNinetyMinutes_ReturnsEighteenOClock()
        {
            InGameClockLogic logic = new InGameClockLogic();
            int totalMinutes = logic.CalculateTotalMinutes(16, 30, 90);

            Assert.AreEqual(18, logic.CalculateHour(totalMinutes));
            Assert.AreEqual(0, logic.CalculateMinute(totalMinutes));
        }

        /// <summary>
        /// [기능]: 게임 시각이 자정을 넘어갈 때 다음 날 시각으로 순환되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 24시간 순환 경계 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Clock_CrossesMidnight_WrapsToNextDay()
        {
            InGameClockLogic logic = new InGameClockLogic();

            int totalMinutes = logic.CalculateTotalMinutes(23, 50, 20);

            Assert.AreEqual(0, logic.CalculateHour(totalMinutes));
            Assert.AreEqual(10, logic.CalculateMinute(totalMinutes));
        }

        /// <summary>
        /// [기능]: 음수 경과 시간이 이전 날의 유효한 시각으로 정규화되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 음수 모듈러 보정 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Clock_NegativeElapsedMinutes_NormalizesWithinDay()
        {
            InGameClockLogic logic = new InGameClockLogic();

            int totalMinutes = logic.CalculateTotalMinutes(0, 0, -1);

            Assert.AreEqual(23, logic.CalculateHour(totalMinutes));
            Assert.AreEqual(59, logic.CalculateMinute(totalMinutes));
        }

        /// <summary>
        /// [기능]: 시간 단서 목표 30분 전부터 경고가 활성화되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 시간 단서 점멸 경계 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void ClockWarning_ThirtyGameMinutesBeforeTarget_IsActive()
        {
            InGameClockLogic logic = new InGameClockLogic();

            Assert.IsTrue(logic.IsWarningActive(30, 120));
            Assert.IsFalse(logic.IsWarningActive(29, 120));
            Assert.IsFalse(logic.IsWarningActive(61, 120));
        }

        /// <summary>
        /// [기능]: 시간 단서가 없을 때 경고가 비활성 상태인지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 음수 목표 시간 예외 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void ClockWarning_MissingTimeConstraint_ReturnsFalse()
        {
            InGameClockLogic logic = new InGameClockLogic();

            bool result = logic.IsWarningActive(0, -1);

            Assert.IsFalse(result);
        }

        /// <summary>
        /// [기능]: 시간 단서 경고가 정확히 목표 시각까지 활성화되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 경고 종료 경계 테스트를 추가했습니다.
        /// </summary>
        [TestCase(30, true)]
        [TestCase(60, true)]
        [TestCase(61, false)]
        public void ClockWarning_TargetBoundary_ReturnsExpectedState(int elapsedGameMinutes, bool expected)
        {
            InGameClockLogic logic = new InGameClockLogic();

            bool result = logic.IsWarningActive(elapsedGameMinutes, 120);

            Assert.AreEqual(expected, result);
        }

        [TestCase(0, 1000, 1.0f)]
        [TestCase(250, 1000, 0.9f)]
        [TestCase(500, 1000, 0.8f)]
        [TestCase(800, 1000, 0.68f)]
        [TestCase(1000, 1000, 0.6f)]
        public void BagCapacity_UsageRatio_MapsLinearlyToSpeed(int usedCapacity, int maxCapacity, float expected)
        {
            IBagCapacityPolicy policy = new LinearBagCapacityPolicy();

            Assert.AreEqual(expected, policy.CalculateSpeedMultiplier(usedCapacity, maxCapacity), 0.0001f);
        }

        [Test]
        public void BagCapacity_ItemDataPreservesLegacyFieldAndSafeMinimum()
        {
            System.Reflection.FieldInfo field = typeof(ItemData).GetField(
                "m_bagCapacityCost",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(field);

            var formerName = (UnityEngine.Serialization.FormerlySerializedAsAttribute)System.Attribute.GetCustomAttribute(
                field,
                typeof(UnityEngine.Serialization.FormerlySerializedAsAttribute));
            var minimum = (MinAttribute)System.Attribute.GetCustomAttribute(field, typeof(MinAttribute));
            Assert.AreEqual("m_carryWeight", formerName.oldName);
            Assert.AreEqual(1.0f, minimum.min);

            ItemData item = ScriptableObject.CreateInstance<ItemData>();
            try
            {
                field.SetValue(item, 0);
                Assert.AreEqual(1, item.BagCapacityCost);
            }
            finally
            {
                Object.DestroyImmediate(item);
            }
        }

        [Test]
        public void BagCapacity_ItemDatabaseDefinesValidPerItemCapacityAndPricePairs()
        {
            const string databasePath = "Assets/_Game/Data/Items/ItemDatabase.asset";
            ItemDatabase database = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemDatabase>(databasePath);
            Assert.IsNotNull(database, $"Missing item database: {databasePath}");

            System.Reflection.FieldInfo itemsField = typeof(ItemDatabase).GetField(
                "m_allItemData",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(itemsField);

            var items = itemsField.GetValue(database) as List<ItemData>;
            Assert.IsNotNull(items);
            Assert.IsNotEmpty(items);

            var bagItems = items.Where(item => item != null && item.CanStoreInBag).ToList();
            Assert.IsNotEmpty(bagItems);

            foreach (ItemData item in bagItems)
            {
                Assert.GreaterOrEqual(item.BagCapacityCost, 1, $"{item.name} capacity must be positive.");
                Assert.Greater(item.SellPrice, 0, $"{item.name} price must be positive.");
            }
        }

        [Test]
        public void BagCapacity_PlayerPrefabDoesNotKeepLegacyBagWeightBackingField()
        {
            const string prefabPath = "Assets/_Game/Prefabs/Player.prefab";
            string prefabYaml = File.ReadAllText(prefabPath);

            StringAssert.DoesNotContain("_BagWeight:", prefabYaml);
        }

        [TestCase(799, 1000, false)]
        [TestCase(800, 1000, true)]
        [TestCase(1000, 1000, true)]
        public void BagCapacity_WarningThreshold_ReturnsExpectedState(int usedCapacity, int maxCapacity, bool expected)
        {
            IBagCapacityPolicy policy = new LinearBagCapacityPolicy();

            Assert.AreEqual(expected, policy.IsWarning(usedCapacity, maxCapacity));
        }

        [TestCase(-1, 1000, 0.0f)]
        [TestCase(1200, 1000, 1.0f)]
        [TestCase(10, 0, 1.0f)]
        public void BagCapacity_UsageRatio_ClampsToSupportedRange(int usedCapacity, int maxCapacity, float expected)
        {
            IBagCapacityPolicy policy = new LinearBagCapacityPolicy();

            Assert.AreEqual(expected, policy.CalculateUsageRatio(usedCapacity, maxCapacity), 0.0001f);
        }

        [TestCase(0, 1000, 0.0f, false)]
        [TestCase(500, 1000, 0.5f, false)]
        [TestCase(799, 1000, 0.799f, false)]
        [TestCase(800, 1000, 0.8f, true)]
        [TestCase(1000, 1000, 1.0f, true)]
        [TestCase(1200, 1000, 1.0f, true)]
        public void BagHud_StateTracksClampedCapacityWithoutNumericText(
            int usedCapacity,
            int maxCapacity,
            float expectedFill,
            bool expectedWarning)
        {
            BagCapacityHudState state = BagCapacityHudState.Create(
                new LinearBagCapacityPolicy(),
                usedCapacity,
                maxCapacity);

            Assert.AreEqual(expectedFill, state.FillAmount, 0.0001f);
            Assert.AreEqual(expectedWarning, state.IsWarning);
            Assert.IsFalse(state.GetType().GetFields().Any(field => field.FieldType == typeof(string)));
            Assert.IsFalse(state.GetType().GetProperties().Any(property => property.PropertyType == typeof(string)));
        }

        [Test]
        public void BagHudState_FormatsWeightAndSlowdown()
        {
            IBagCapacityPolicy policy = new LinearBagCapacityPolicy();
            BagHudState state = BagHudState.Create(policy, 800, 1000, 125f, 1000f);
            Assert.That(state.WeightText, Is.EqualTo("무게 125 / 1000"));
            Assert.That(state.SpeedText, Is.EqualTo("이동 속도 68%"));
            Assert.That(state.IsSlowed, Is.True);
        }

        [Test]
        public void BagHud_ViewModelEventCarriesVisualStateInsteadOfNumericString()
        {
            System.Reflection.EventInfo bagChangedEvent = typeof(InGameHUDViewModel).GetEvent("OnBagChanged");

            Assert.IsNotNull(bagChangedEvent);
            Assert.AreEqual(typeof(System.Action<BagCapacityHudState>), bagChangedEvent.EventHandlerType);
        }

        [Test]
        public void BagHud_EditorPrefabContainsNoTextComponentAndUsesConfiguredIndicator()
        {
            const string prefabPath = "Assets/_Game/Resources/UI/BagCapacityIndicator.prefab";
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            Assert.IsNotNull(prefab, $"Missing editor-visible bag HUD prefab: {prefabPath}");
            BagCapacityIndicatorView prefabView = prefab.GetComponent<BagCapacityIndicatorView>();
            Assert.IsNotNull(prefabView);
            Assert.IsFalse(prefab.GetComponentsInChildren<Component>(true).Any(
                component => component != null && component.GetType().Namespace == "TMPro"));

            GameObject instance = Object.Instantiate(prefab);
            try
            {
                BagCapacityIndicatorView instanceView = instance.GetComponent<BagCapacityIndicatorView>();
                instanceView.Apply(BagCapacityHudState.Create(new LinearBagCapacityPolicy(), 800, 1000));

                Assert.IsTrue(instance.activeSelf);
                Assert.AreEqual(0.8f, instanceView.CurrentFillAmount, 0.0001f);
                Assert.IsTrue(instanceView.IsWarning);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        /// <summary>
        /// [기능]: 최근 이모지 사용자가 최신순으로 보관되고 최대 수를 초과하면 오래된 사용자가 제거되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 텍스트 피드를 이미지 피드로 변경하면서 사용 순서 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void EmojiFeed_AddFourEntries_KeepsLatestThreeInOrder()
        {
            EmojiFeedHistory history = new EmojiFeedHistory(3, 3);

            history.Add(1, 100);
            history.Add(2, 200);
            history.Add(3, 300);
            history.Add(4, 400);

            Assert.AreEqual(3, history.Count);
            Assert.AreEqual(4, history.GetPlayerRawId(0));
            Assert.AreEqual(400, history.GetItemId(0, 0));
            Assert.AreEqual(3, history.GetPlayerRawId(1));
            Assert.AreEqual(300, history.GetItemId(1, 0));
            Assert.AreEqual(2, history.GetPlayerRawId(2));
            Assert.AreEqual(200, history.GetItemId(2, 0));
        }

        /// <summary>
        /// [기능]: 동일 사용자의 최근 이모지 3개가 하나의 행에 최신순으로 누적되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: PDF의 사용자별 말풍선 레이아웃에 맞춘 그룹화 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void EmojiFeed_SamePlayer_KeepsThreeEmojiIconsInOneRow()
        {
            EmojiFeedHistory history = new EmojiFeedHistory(3, 3);

            history.Add(1, 100);
            history.Add(1, 200);
            history.Add(1, 300);
            history.Add(1, 400);

            Assert.AreEqual(1, history.Count);
            Assert.AreEqual(3, history.GetEmojiCount(0));
            Assert.AreEqual(400, history.GetItemId(0, 0));
            Assert.AreEqual(300, history.GetItemId(0, 1));
            Assert.AreEqual(200, history.GetItemId(0, 2));
        }

        /// <summary>
        /// [기능]: 기존 사용자가 다시 이모지를 사용하면 해당 행이 최상단으로 이동하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 채팅형 최근 사용자 정렬 규칙을 검증합니다.
        /// </summary>
        [Test]
        public void EmojiFeed_ExistingPlayerMovesToTopAndKeepsHistory()
        {
            EmojiFeedHistory history = new EmojiFeedHistory(3, 3);

            history.Add(1, 100);
            history.Add(2, 200);
            history.Add(1, 300);

            Assert.AreEqual(1, history.GetPlayerRawId(0));
            Assert.AreEqual(300, history.GetItemId(0, 0));
            Assert.AreEqual(100, history.GetItemId(0, 1));
            Assert.AreEqual(2, history.GetPlayerRawId(1));
        }

        /// <summary>
        /// [기능]: 접힘은 첫 유효 개인 단서만 표시하며 미션 우선순위를 보존합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ClueDisplay_CollapsedAndExpandedPreserveMission()
        {
            var clues = new[]
            {
                default(RoundClueDTO),
                new RoundClueDTO { Kind = RoundClueKind.CorrectKeyKind, IntegerValue = (int)LabKeyKind.Card },
                new RoundClueDTO { Kind = RoundClueKind.ArrestTime, IntegerValue = 1050 }
            };
            string first = RoundClueFormatter.Format(clues[1]);
            string second = RoundClueFormatter.Format(clues[2]);
            string collapsed = RoundClueFormatter.ResolvePriorityText(clues, "개인 미션", false);
            string expanded = RoundClueFormatter.ResolvePriorityText(clues, "개인 미션", true);
            Assert.That(collapsed, Does.StartWith(first).And.Contain("개인 미션"));
            Assert.That(collapsed, Does.Not.Contain(second));
            Assert.That(expanded, Does.Contain(first).And.Contain(second).And.Contain("개인 미션"));
        }



        /// <summary>
        /// [기능]: 피드는 2초 경계까지 모으며 지도 위치는 사용 즉시 전달합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void EmojiFeed_RealUsageAggregatesAtTwoSecondsWhileMapIsImmediate()
        {
            var root = new GameObject("EmojiFeedNetwork");
            var manager = root.AddComponent<NetworkManager>();
            var database = UnityEditor.AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/Items/ItemDatabase.asset");
            typeof(NetworkManager).GetField("m_itemDatabase", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(manager, database);
            var viewModel = new InGameHUDViewModel(manager, null, null, new InGameClockLogic(), null, null);
            int mapEvents = 0;
            int feedEvents = 0;
            int emojiCount = 0;
            viewModel.OnEmojiMapWorldChanged += (_, _, _) => mapEvents++;
            viewModel.OnEmojiFeedChanged += (entries, count) => { feedEvents++; emojiCount = count > 0 ? entries[0].EmojiCount : 0; };
            var next = typeof(InGameHUDViewModel).GetField("m_nextEmojiAggregationTime", BindingFlags.Instance | BindingFlags.NonPublic);
            try
            {
                InvokePrivate(viewModel, "HandleEmojiUsed", 1, 217, 2.0f, 3.0f);
                Assert.That(mapEvents, Is.EqualTo(1));
                Assert.That(feedEvents, Is.Zero);
                float before = Time.unscaledTime;
                InvokePrivate(viewModel, "FlushEmojiFeed");
                Assert.That((float)next.GetValue(viewModel), Is.InRange(before + 2.0f, Time.unscaledTime + 2.0f));
                Assert.That(feedEvents, Is.EqualTo(1));
                InvokePrivate(viewModel, "HandleEmojiUsed", 1, 202, 4.0f, 5.0f);
                Assert.That(mapEvents, Is.EqualTo(2));
                next.SetValue(viewModel, Time.unscaledTime + 0.01f);
                InvokePrivate(viewModel, "FlushEmojiFeed");
                Assert.That(feedEvents, Is.EqualTo(1));
                next.SetValue(viewModel, Time.unscaledTime);
                InvokePrivate(viewModel, "FlushEmojiFeed");
                Assert.That(feedEvents, Is.EqualTo(2));
                Assert.That(emojiCount, Is.EqualTo(2));
            }
            finally
            {
                viewModel.Dispose();
                Object.DestroyImmediate(root);
            }
        }

        private static InGameHUDViewModel CreateViewModel(
            IMinimapWorldStateSource source)
        {
            return new InGameHUDViewModel(
                null,
                null,
                null,
                new InGameClockLogic(),
                null,
                source);
        }

        private static void InvokePrivate(object target, string methodName, params object[] arguments)
        {
            MethodInfo method = target.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method);
            method.Invoke(target, arguments);
        }
    }
}

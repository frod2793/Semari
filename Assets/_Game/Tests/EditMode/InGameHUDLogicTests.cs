using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Systems;
using GW_Devpirot.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 인게임 HUD의 시간 환산과 가방 수용량 감속 규칙을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InGameHUDLogicTests
    {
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
            Assert.AreEqual(
                typeof(System.Action<MinimapMarkerDTO[], int, MinimapFrameDTO>),
                typeof(InGameHUDViewModel).GetEvent(nameof(InGameHUDViewModel.OnMinimapFrameChanged)).EventHandlerType);
        }

        [Test]
        public void EmojiMap_UsedAtWorldPosition_EmitsUnclampedWorldCoordinates()
        {
            var viewModel = new InGameHUDViewModel(null, null, null, new InGameClockLogic(), null);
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

        [Test]
        public void MinimapView_WorldFrameAdapter_ClampsAndDisplaysLegacyMarkers()
        {
            GameObject viewObject = new GameObject("HUD View", typeof(RectTransform), typeof(InGameHUDView));
            GameObject contentObject = new GameObject("Minimap Content", typeof(RectTransform));
            GameObject markerObject = new GameObject("Player Marker", typeof(RectTransform), typeof(Image));
            try
            {
                InGameHUDView view = viewObject.GetComponent<InGameHUDView>();
                RectTransform content = contentObject.GetComponent<RectTransform>();
                RectTransform marker = markerObject.GetComponent<RectTransform>();
                content.sizeDelta = new Vector2(200.0f, 100.0f);
                SetPrivateField(view, "m_minimapContent", content);
                SetPrivateField(view, "m_playerMarkers", new[] { marker });
                MinimapMarkerDTO[] markers =
                {
                    new MinimapMarkerDTO { WorldX = 12.5f, WorldZ = -50.0f, IsActive = true }
                };

                MethodInfo handler = typeof(InGameHUDView).GetMethod(
                    "HandleMinimapFrameChanged",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(handler);
                handler.Invoke(view, new object[] { markers, 1, default(MinimapFrameDTO) });

                Assert.IsTrue(marker.gameObject.activeSelf);
                Assert.AreEqual(new Vector2(50.0f, -50.0f), marker.anchoredPosition);
            }
            finally
            {
                Object.DestroyImmediate(markerObject);
                Object.DestroyImmediate(contentObject);
                Object.DestroyImmediate(viewObject);
            }
        }

        [Test]
        public void MinimapView_WorldEmojiAdapter_ClampsAndDisplaysLegacyMarker()
        {
            GameObject viewObject = new GameObject("HUD View", typeof(RectTransform), typeof(InGameHUDView));
            GameObject contentObject = new GameObject("Minimap Content", typeof(RectTransform));
            GameObject markerObject = new GameObject("Emoji Marker", typeof(RectTransform));
            try
            {
                InGameHUDView view = viewObject.GetComponent<InGameHUDView>();
                RectTransform content = contentObject.GetComponent<RectTransform>();
                RectTransform marker = markerObject.GetComponent<RectTransform>();
                content.sizeDelta = new Vector2(200.0f, 100.0f);
                SetPrivateField(view, "m_minimapContent", content);
                SetPrivateField(view, "m_emojiMapMarker", marker);

                MethodInfo handler = typeof(InGameHUDView).GetMethod(
                    "HandleEmojiMapWorldChanged",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(handler);
                handler.Invoke(view, new object[] { 912, 50.0f, -12.5f });

                Assert.IsTrue(marker.gameObject.activeSelf);
                Assert.AreEqual(new Vector2(100.0f, -25.0f), marker.anchoredPosition);
            }
            finally
            {
                Object.DestroyImmediate(markerObject);
                Object.DestroyImmediate(contentObject);
                Object.DestroyImmediate(viewObject);
            }
        }

        [Test]
        public void MinimapFrame_LocalPlayerBeyondMarkerCapacity_StillUpdatesFrame()
        {
            MethodInfo collector = typeof(InGameHUDViewModel).GetMethod(
                "CaptureLocalMinimapFrame",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.IsNotNull(collector);
            MinimapFrameDTO frame = default;
            object[] arguments = { new Vector3(81.0f, 2.0f, -63.0f), 147.5f, true, frame };

            collector.Invoke(null, arguments);
            frame = (MinimapFrameDTO)arguments[3];

            Assert.AreEqual(81.0f, frame.LocalWorldX);
            Assert.AreEqual(-63.0f, frame.LocalWorldZ);
            Assert.AreEqual(147.5f, frame.LocalHeadingDegrees, 0.01f);
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Missing field: {fieldName}");
            field.SetValue(target, value);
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

            var configuredPairs = new HashSet<(int Capacity, int Price)>();
            foreach (ItemData item in items)
            {
                Assert.IsNotNull(item);
                Assert.GreaterOrEqual(item.BagCapacityCost, 1, $"{item.name} capacity must be positive.");
                Assert.GreaterOrEqual(item.SellPrice, 0, $"{item.name} price must be non-negative.");
                Assert.IsTrue(
                    configuredPairs.Add((item.BagCapacityCost, item.SellPrice)),
                    $"{item.name} must have its own configured capacity/price pair.");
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
    }
}

using System.Reflection;
using DG.Tweening;
using System.Linq;
using GW_Devpirot.Data;
using GW_Devpirot.UI;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;
using GW_Devpirot.Items.Lab;
using TMPro;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace GW_Devpirot.Tests
{
    public sealed class InGameHUDViewTests
    {
        private const BindingFlags k_Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject m_root;
        private InGameHUDView m_view;
        private RectTransform m_viewport;
        private RectTransform m_content;
        private Image m_mapImage;
        private RectTransform m_localMarker;
        private RectTransform m_remoteMarker;
        private RectTransform m_emojiMarker;
        private RectTransform m_exitMarker;
        private MinimapMapDefinition m_definition;
        private Texture2D m_texture;
        private Sprite m_sprite;

        [SetUp]
        public void SetUp()
        {
            m_root = new GameObject("HUD", typeof(RectTransform), typeof(InGameHUDView));
            m_view = m_root.GetComponent<InGameHUDView>();
            m_viewport = CreateRect("Viewport", m_root.transform, new Vector2(200.0f, 200.0f));
            m_content = CreateRect("Content", m_viewport, new Vector2(200.0f, 200.0f));
            m_mapImage = CreateRect("Map", m_content, new Vector2(200.0f, 200.0f)).gameObject.AddComponent<Image>();
            m_localMarker = CreateRect("Local", m_viewport, new Vector2(16.0f, 16.0f));
            m_remoteMarker = CreateRect("Remote", m_viewport, new Vector2(16.0f, 16.0f));
            m_emojiMarker = CreateRect("Emoji", m_viewport, new Vector2(16.0f, 16.0f));
            m_exitMarker = CreateRect("Exit", m_viewport, new Vector2(18.0f, 18.0f));

            m_texture = new Texture2D(2, 2);
            m_sprite = Sprite.Create(m_texture, new Rect(0.0f, 0.0f, 2.0f, 2.0f), Vector2.one * 0.5f);
            m_definition = ScriptableObject.CreateInstance<MinimapMapDefinition>();
            SetField(m_definition, "m_mapSprite", m_sprite);
            SetField(m_definition, "m_worldCenter", Vector2.zero);
            SetField(m_definition, "m_worldSize", Vector2.one * 100.0f);
            SetField(m_definition, "m_northRotation", 0.0f);
            SetField(m_definition, "m_defaultZoom", 1.0f);
            SetField(m_view, "m_minimapDefinition", m_definition);
            SetField(m_view, "m_minimapMapImage", m_mapImage);
            SetField(m_view, "m_minimapViewport", m_viewport);
            SetField(m_view, "m_minimapContent", m_content);
            SetField(m_view, "m_localPlayerMarker", m_localMarker);
            SetField(m_view, "m_playerMarkers", new[] { m_remoteMarker });
            SetField(m_view, "m_emojiMapMarker", m_emojiMarker);
            SetField(m_view, "m_exitMarker", m_exitMarker.gameObject);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_definition);
            Object.DestroyImmediate(m_sprite);
            Object.DestroyImmediate(m_texture);
            Object.DestroyImmediate(m_root);
        }

        [Test]
        public void MinimapFrame_LocalYaw90_KeepsLocalCenteredAndProjectsRemoteOnce()
        {
            var markers = new[] { new MinimapMarkerDTO { WorldX = 25.0f, IsActive = true } };
            var frame = new MinimapFrameDTO { HasLocalPlayer = true, LocalHeadingDegrees = 90.0f };

            Invoke("HandleMinimapFrameChanged", markers, 1, frame);

            Assert.That(m_localMarker.anchoredPosition.x, Is.EqualTo(0.0f).Within(0.01f));
            Assert.That(m_localMarker.anchoredPosition.y, Is.EqualTo(0.0f).Within(0.01f));
            Assert.That(Mathf.DeltaAngle(m_content.localEulerAngles.z, 90.0f), Is.EqualTo(0.0f).Within(0.5f));
            Assert.That(m_remoteMarker.anchoredPosition.x, Is.EqualTo(0.0f).Within(0.01f));
            Assert.That(m_remoteMarker.anchoredPosition.y, Is.EqualTo(50.0f).Within(0.01f));
        }

        [Test]
        public void MinimapFrame_OffsetLocalYaw90_KeepsMapLocalPointAtViewportCenter()
        {
            var frame = new MinimapFrameDTO
            {
                HasLocalPlayer = true,
                LocalWorldX = 10.0f,
                LocalHeadingDegrees = 90.0f
            };

            Invoke("HandleMinimapFrameChanged", new MinimapMarkerDTO[0], 0, frame);

            Vector2 localPointInsideMap = new Vector2(20.0f, 0.0f);
            Vector2 rotatedLocalPoint = Quaternion.Euler(0.0f, 0.0f, m_content.localEulerAngles.z) * localPointInsideMap;
            Vector2 viewportPosition = m_content.anchoredPosition + rotatedLocalPoint;
            Assert.That(viewportPosition.x, Is.EqualTo(0.0f).Within(0.01f));
            Assert.That(viewportPosition.y, Is.EqualTo(0.0f).Within(0.01f));
        }

        [Test]
        public void MinimapFrame_WithoutLocalPlayerBeforeFirstValidFrame_HidesAllMarkers()
        {
            m_localMarker.gameObject.SetActive(true);
            m_remoteMarker.gameObject.SetActive(true);
            m_emojiMarker.gameObject.SetActive(true);

            Invoke("HandleMinimapFrameChanged",
                new[] { new MinimapMarkerDTO { WorldX = 25.0f, IsActive = true } },
                1,
                default(MinimapFrameDTO));

            Assert.IsFalse(m_localMarker.gameObject.activeSelf);
            Assert.IsFalse(m_remoteMarker.gameObject.activeSelf);
            Assert.IsFalse(m_emojiMarker.gameObject.activeSelf);
        }

        [Test]
        public void EmojiMarker_BeforeFirstValidFrame_StaysHiddenThenProjectsOnValidFrame()
        {
            Invoke("HandleEmojiMapWorldChanged", 3, 25.0f, 0.0f);
            Assert.IsFalse(m_emojiMarker.gameObject.activeSelf);

            Invoke("HandleMinimapFrameChanged", new MinimapMarkerDTO[0], 0,
                new MinimapFrameDTO { HasLocalPlayer = true });

            Assert.IsTrue(m_emojiMarker.gameObject.activeSelf);
            Assert.That(m_emojiMarker.anchoredPosition.x, Is.EqualTo(50.0f).Within(0.01f));
            Assert.That(m_emojiMarker.anchoredPosition.y, Is.EqualTo(0.0f).Within(0.01f));
        }

        [Test]
        public void MinimapFrame_MissingLocalAfterValidFrame_PreservesLastRenderedState()
        {
            Invoke("HandleMinimapFrameChanged",
                new[] { new MinimapMarkerDTO { WorldX = 25.0f, IsActive = true } },
                1,
                new MinimapFrameDTO { HasLocalPlayer = true, LocalWorldX = 10.0f, LocalHeadingDegrees = 90.0f });
            Vector2 contentPosition = m_content.anchoredPosition;
            Quaternion contentRotation = m_content.localRotation;
            Vector2 remotePosition = m_remoteMarker.anchoredPosition;

            Invoke("HandleMinimapFrameChanged", new MinimapMarkerDTO[0], 0, default(MinimapFrameDTO));

            Assert.IsTrue(m_localMarker.gameObject.activeSelf);
            Assert.IsTrue(m_remoteMarker.gameObject.activeSelf);
            Assert.AreEqual(contentPosition, m_content.anchoredPosition);
            Assert.AreEqual(contentRotation, m_content.localRotation);
            Assert.AreEqual(remotePosition, m_remoteMarker.anchoredPosition);
        }

        [Test]
        public void EmojiMarker_AfterFiveUnscaledSeconds_IsHidden()
        {
            Invoke("HandleMinimapFrameChanged", new MinimapMarkerDTO[0], 0,
                new MinimapFrameDTO { HasLocalPlayer = true });
            Invoke("HandleEmojiMapWorldChanged", 3, 10.0f, 0.0f);
            Assert.IsTrue(m_emojiMarker.gameObject.activeSelf);

            SetField(m_view, "m_emojiMapExpiryTime", Time.unscaledTime - 0.01f);
            Invoke("Update");

            Assert.IsFalse(m_emojiMarker.gameObject.activeSelf);
        }

        [Test]
        public void ExitMarker_ProjectsWorldPositionUsingLastLocalFrame()
        {
            Invoke("HandleMinimapFrameChanged", new MinimapMarkerDTO[0], 0,
                new MinimapFrameDTO
                {
                    HasLocalPlayer = true,
                    LocalWorldX = 10.0f,
                    LocalHeadingDegrees = 90.0f
                });

            Invoke("HandleExitMarkerChanged",
                new MinimapExitMarkerDTO
                {
                    IsVisible = true,
                    HasWorldPosition = true,
                    WorldX = 10.0f,
                    WorldZ = 25.0f
                });

            Assert.IsTrue(m_exitMarker.gameObject.activeSelf);
            Assert.That(m_exitMarker.anchoredPosition.x, Is.EqualTo(-50.0f).Within(0.01f));
            Assert.That(m_exitMarker.anchoredPosition.y, Is.EqualTo(0.0f).Within(0.01f));
        }

        [Test]
        public void ExitMarker_MissingLocalFrameOrWorldPosition_StaysHidden()
        {
            Invoke("HandleExitMarkerChanged",
                new MinimapExitMarkerDTO
                {
                    IsVisible = true,
                    HasWorldPosition = false
                });

            Assert.IsFalse(m_exitMarker.gameObject.activeSelf);
        }

        [Test]
        public void InvalidDefinition_UsesSolidFallbackWithoutThrowing()
        {
            SetField(m_view, "m_minimapDefinition", null);
            LogAssert.Expect(LogType.Warning, "[InGameHUDView] 미니맵 정의, Sprite, 크기 또는 UI 참조가 유효하지 않아 단색 배경을 사용합니다.");

            Assert.DoesNotThrow(() => Invoke("HandleMinimapFrameChanged",
                new[] { new MinimapMarkerDTO { IsActive = true } }, 1,
                new MinimapFrameDTO { HasLocalPlayer = true }));
            Assert.IsNull(m_mapImage.sprite);
            Assert.AreEqual(Color.white, m_mapImage.color);
            Assert.IsFalse(m_remoteMarker.gameObject.activeSelf);
        }

        /// <summary>
        /// [기능]: HUD의 실제 단서 변경 이벤트가 기존 패널을 늘리고 접힘 및 연결 해제 때 복구합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CluePanel_ViewModelEventsExpandAndCollapseExistingPanel()
        {
            RectTransform panel = CreateRect("CluePanel", m_root.transform, new Vector2(553f, 162f));
            panel.pivot = new Vector2(0f, 1f);
            RectTransform textRect = CreateRect("ClueText", panel, new Vector2(-54f, -70f));
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            var text = textRect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                UnityEditor.AssetDatabase.GUIDToAssetPath("87290193e0c734ce284e5475615078b6"));
            Assert.That(text.font, Is.Not.Null);
            text.fontSize = 30f;
            text.enableAutoSizing = false;
            text.alignment = TextAlignmentOptions.TopLeft;
            SetField(m_view, "m_clueRect", panel);
            SetField(m_view, "m_clueText", text);
            var player = new GameObject("PersonalClues");
            var viewModel = new InGameHUDViewModel(null, null, null, new InGameClockLogic(), null, null);
            try
            {
                var handler = player.AddComponent<PlayerRoundClueHandler>();
                var clues = RoundClueDistributor.CreateCoreClues(LabKeyIdentity.CardRed, LabKeyIdentity.FloppyBlue, 1050);
                handler.ApplyClues(clues.ToArray());
                typeof(InGameHUDViewModel).GetMethod("BindLocalSources", k_Fields)
                    .Invoke(viewModel, new object[] { null, handler, null });
                m_view.Construct(viewModel);
                float collapsedHeight = panel.rect.height;
                Assert.That(text.text, Does.Contain(RoundClueFormatter.Format(clues[0])));
                Assert.That(text.text, Does.Not.Contain(RoundClueFormatter.Format(clues[3])));
                MethodInfo toggle = typeof(InGameHUDViewModel).GetMethod("HandleClueToggleRequested", k_Fields);
                toggle.Invoke(viewModel, null);
                foreach (var clue in clues)
                    Assert.That(text.text, Does.Contain(RoundClueFormatter.Format(clue)));
                Assert.That(panel.rect.height, Is.GreaterThan(collapsedHeight));
                Assert.That(textRect.rect.height, Is.GreaterThanOrEqualTo(text.GetPreferredValues(text.text, textRect.rect.width, Mathf.Infinity).y - 0.01f));
                toggle.Invoke(viewModel, null);
                Assert.That(panel.rect.height, Is.EqualTo(collapsedHeight).Within(0.01f));
                viewModel.Dispose();
                Assert.That(text.text, Is.Empty);
                Assert.That(panel.rect.height, Is.EqualTo(162f).Within(0.01f));
            }
            finally
            {
                m_view.Construct(null);
                viewModel.Dispose();
                Object.DestroyImmediate(player);
            }
        }

        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(4, false)]
        [TestCase(4, true)]
        public void ResultButtons_MatchDemoResultFlow(int count, bool success)
        {
            var view = CreateResultView(out TMP_Text[] names, out TMP_Text[] amounts,
                out Button details, out Button back, out Button lobby, out Button nextStage);
            var pause = new PauseMenuLogic(null);
            var vm = new RoundResultViewModel(null, null, view, pause);
            var rows = new[]
            {
                new PlayerRoundResultDTO { PlayerId = 19, CharacterId = 2, StageCurrency = 1234, IsEscaped = true },
                new PlayerRoundResultDTO { PlayerId = 2, CharacterId = 0, StageCurrency = 67, IsEscaped = false },
                new PlayerRoundResultDTO { PlayerId = 77, CharacterId = 1, StageCurrency = 8901, IsEscaped = true },
                new PlayerRoundResultDTO { PlayerId = 1, CharacterId = -1, StageCurrency = 0, IsEscaped = false }
            }.Take(count).ToArray();
            var dto = new RoundResultDTO { ObjectivePhase = success ? RoundObjectivePhase.Cleared : RoundObjectivePhase.Arrested,
                TotalParticipants = count, PlayerResults = rows };
            string[] expectedNames = { "강아지 (19)\n탈출", "원숭이 (2)\n체포", "고양이 (77)\n탈출", "알 수 없음 (1)\n체포" };
            string[] expectedAmounts = { "$1,234", "$67", "$8,901", "$0" };
            var previousLock = Cursor.lockState;
            bool previousVisible = Cursor.visible;
            int lobbyRequests = 0;
            view.OnLobbyRequested += () => lobbyRequests++;
            try
            {
                vm.Start();
                typeof(RoundResultViewModel).GetMethod("PresentResult", k_Fields).Invoke(vm, new object[] { dto });
                Assert.That(pause.IsResultInputBlocked, Is.True);
                Assert.That(lobby.interactable, Is.False);
                details.onClick.Invoke();
                Assert.That(vm.IsDetailVisible, Is.EqualTo(success));
                var sequence = (Sequence)typeof(RoundResultView).GetField("m_sequence", k_Fields).GetValue(view);
                typeof(RoundResultView).GetMethod("ShowResultPanel", k_Fields).Invoke(view, null);
                typeof(RoundResultView).GetMethod("EnableResultInteraction", k_Fields).Invoke(view, null);
                Assert.That(lobby.interactable, Is.True);
                for (int index = 0; index < 4; index++)
                {
                    Assert.That(names[index].gameObject.activeSelf, Is.EqualTo(index < count));
                    Assert.That(amounts[index].gameObject.activeSelf, Is.EqualTo(index < count));
                    Assert.That(names[index].text, Is.EqualTo(index < count ? expectedNames[index] : ""));
                    Assert.That(amounts[index].text, Is.EqualTo(index < count ? expectedAmounts[index] : ""));
                }
                Assert.That(names[0].transform.parent.gameObject.activeSelf, Is.EqualTo(success));
                Assert.That(details.gameObject.activeSelf, Is.EqualTo(!success));
                Assert.That(back.gameObject.activeSelf, Is.False);
                Assert.That(nextStage.gameObject.activeSelf, Is.EqualTo(success));
                Assert.That(nextStage.interactable, Is.False);
                if (!success)
                {
                    details.onClick.Invoke();
                    details.onClick.Invoke();
                    Assert.That(vm.IsDetailVisible, Is.True);
                    Assert.That(names[0].gameObject.activeInHierarchy, Is.True);
                    Assert.That(back.gameObject.activeSelf, Is.True);
                    back.onClick.Invoke();
                    back.onClick.Invoke();
                    Assert.That(vm.IsDetailVisible, Is.False);
                    Assert.That(names[0].transform.parent.gameObject.activeSelf, Is.False);
                    Assert.That(pause.IsResultInputBlocked, Is.True);
                    details.onClick.Invoke();
                }
                Assert.That(vm.CurrentResultDTO.PlayerResults, Is.SameAs(rows));
                Assert.That(view.LatestResult.PlayerResults, Is.SameAs(rows));
                Assert.That(typeof(RoundResultView).GetField("m_sequence", k_Fields).GetValue(view), Is.SameAs(sequence));
                lobby.onClick.Invoke();
                lobby.onClick.Invoke();
                Assert.That(lobbyRequests, Is.EqualTo(1));
                Assert.That(lobby.interactable || details.interactable || back.interactable || nextStage.interactable, Is.False);
                bool currentDetail = vm.IsDetailVisible;
                back.onClick.Invoke();
                Assert.That(vm.IsDetailVisible, Is.EqualTo(currentDetail));
                vm.Dispose();
                Assert.That(pause.IsResultInputBlocked, Is.False);
                var callback = typeof(RoundResultView).GetField("OnDetailsRequested", k_Fields).GetValue(view) as System.Delegate;
                Assert.That(callback, Is.Null);
            }
            finally
            {
                vm.Dispose();
                pause.Dispose();
                Object.DestroyImmediate(view.gameObject);
                Cursor.lockState = previousLock;
                Cursor.visible = previousVisible;
            }
        }

        private RoundResultView CreateResultView(out TMP_Text[] names, out TMP_Text[] amounts,
            out Button details, out Button back, out Button lobby, out Button nextStage)
        {
            var root = CreateRect("Result", m_root.transform, new Vector2(1920f, 1080f)).gameObject;
            root.SetActive(false);
            var view = root.AddComponent<RoundResultView>();
            SetField(view, "m_layerCanvasGroup", root.AddComponent<CanvasGroup>());
            var dim = CreateRect("Dim", root.transform, Vector2.one).gameObject.AddComponent<Image>();
            SetField(view, "m_dimmedBackground", dim);
            var intro = CreateRect("Intro", root.transform, Vector2.one).gameObject.AddComponent<CanvasGroup>();
            SetField(view, "m_introCanvasGroup", intro);
            var outcome = CreateRect("Outcome", intro.transform, Vector2.one * 300f).gameObject.AddComponent<TextMeshProUGUI>();
            SetField(view, "m_outcomeText", outcome);
            SetField(view, "m_outcomeTextRect", outcome.rectTransform);
            var panel = CreateRect("ResultAspectFrame", root.transform, new Vector2(1920f, 1080f)).gameObject.AddComponent<CanvasGroup>();
            SetField(view, "m_resultCanvasGroup", panel);
            SetField(view, "m_resultBackground", CreateRect("Background", panel.transform, Vector2.one).gameObject.AddComponent<Image>());
            SetField(view, "m_resultTitle", CreateRect("Title", panel.transform, Vector2.one).gameObject.AddComponent<TextMeshProUGUI>());
            SetField(view, "m_letterboxBackground", CreateRect("Letterbox", root.transform, Vector2.one).gameObject);
            SetField(view, "m_successSprite", m_sprite);
            SetField(view, "m_arrestSprite", m_sprite);
            var cards = CreateRect("PlayerCards", panel.transform, Vector2.one).gameObject;
            var rewards = CreateRect("RewardAmounts", panel.transform, Vector2.one).gameObject;
            SetField(view, "m_playerCards", cards);
            SetField(view, "m_rewardAmounts", rewards);
            names = new TMP_Text[4];
            amounts = new TMP_Text[4];
            for (int index = 0; index < 4; index++)
            {
                names[index] = CreateRect("Character" + index, cards.transform, new Vector2(250f, 360f)).gameObject.AddComponent<TextMeshProUGUI>();
                amounts[index] = CreateRect("Currency" + index, rewards.transform, new Vector2(140f, 66f)).gameObject.AddComponent<TextMeshProUGUI>();
                names[index].text = "이전 참가자";
                amounts[index].text = "$620";
            }
            SetField(view, "m_characterTexts", names);
            SetField(view, "m_currencyTexts", amounts);
            details = CreateRect("Details", panel.transform, Vector2.one).gameObject.AddComponent<Button>();
            back = CreateRect("Back", panel.transform, Vector2.one).gameObject.AddComponent<Button>();
            lobby = CreateRect("Lobby", panel.transform, Vector2.one).gameObject.AddComponent<Button>();
            nextStage = CreateRect("NextStage", panel.transform, Vector2.one).gameObject.AddComponent<Button>();
            SetField(view, "m_detailsButton", details);
            SetField(view, "m_backButton", back);
            SetField(view, "m_lobbyButton", lobby);
            SetField(view, "m_nextStageButton", nextStage);
            root.SetActive(true);
            typeof(RoundResultView).GetMethod("BindButtonEvents", k_Fields).Invoke(view, null);
            return view;
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 size)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            var rect = gameObject.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            return rect;
        }

        private void Invoke(string methodName, params object[] arguments)
        {
            MethodInfo method = typeof(InGameHUDView).GetMethod(methodName, k_Fields);
            Assert.IsNotNull(method, $"InGameHUDView.{methodName} 메서드가 필요합니다.");
            method.Invoke(m_view, arguments);
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, k_Fields);
            Assert.IsNotNull(field, $"{target.GetType().Name}.{fieldName} 필드가 필요합니다.");
            field.SetValue(target, value);
        }

        [Test]
        public void HandleToastRequested_SetsLegacyFeedTextAndActivates()
        {
            var textObj = CreateRect("ToastText", m_root.transform, Vector2.one).gameObject;
            var text = textObj.AddComponent<TextMeshProUGUI>();
            SetField(m_view, "m_legacyEmojiFeedText", text);

            m_view.ShowToast("새 이모지 슬롯이 가득 찼습니다.");

            Assert.That(text.text, Is.EqualTo("새 이모지 슬롯이 가득 찼습니다."));
            Assert.That(textObj.activeSelf, Is.True);
        }
    }
}

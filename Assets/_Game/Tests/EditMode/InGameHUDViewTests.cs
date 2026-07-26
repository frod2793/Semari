using System.Reflection;
using GW_Devpirot.Data;
using GW_Devpirot.UI;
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
    }
}

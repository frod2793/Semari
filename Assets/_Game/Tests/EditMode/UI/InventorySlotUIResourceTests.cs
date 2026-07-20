using System.Reflection;
using GW_Devpirot.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace GW_Devpirot.Tests
{
    public sealed class InventorySlotUIResourceTests
    {
        private GameObject m_slotObject;
        private Texture2D m_defaultTexture;
        private Texture2D m_selectedTexture;
        private Sprite m_defaultSprite;
        private Sprite m_selectedSprite;

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_slotObject);
            Object.DestroyImmediate(m_defaultSprite);
            Object.DestroyImmediate(m_selectedSprite);
            Object.DestroyImmediate(m_defaultTexture);
            Object.DestroyImmediate(m_selectedTexture);
        }

        [Test]
        public void SetSelected_WithDifferentSpriteSizes_PreservesAuthoredSize()
        {
            m_slotObject = new GameObject("InventorySlot", typeof(RectTransform), typeof(Image));
            Image background = m_slotObject.GetComponent<Image>();
            InventorySlotUI slot = m_slotObject.AddComponent<InventorySlotUI>();
            m_defaultSprite = CreateSprite(2, 2, Color.magenta, out m_defaultTexture);
            m_selectedSprite = CreateSprite(8, 4, Color.blue, out m_selectedTexture);

            FieldInfo selectableField = GetField("m_Selectable");
            FieldInfo defaultSpriteField = GetField("m_defaultSlotSprite");
            FieldInfo selectedSpriteField = GetField("m_selectedSlotSprite");

            Assert.That(selectableField, Is.Not.Null);
            Assert.That(defaultSpriteField, Is.Not.Null);
            Assert.That(selectedSpriteField, Is.Not.Null);
            selectableField.SetValue(slot, background);
            defaultSpriteField.SetValue(slot, m_defaultSprite);
            selectedSpriteField.SetValue(slot, m_selectedSprite);

            Vector2 authoredSize = new Vector2(96f, 96f);
            background.rectTransform.sizeDelta = authoredSize;
            background.color = Color.gray;
            background.preserveAspect = false;

            slot.SetSelected(false);
            Assert.That(background.sprite, Is.SameAs(m_defaultSprite));
            Assert.That(background.color, Is.EqualTo(Color.white));
            Assert.That(background.preserveAspect, Is.True);
            Assert.That(background.rectTransform.sizeDelta, Is.EqualTo(authoredSize));

            background.preserveAspect = false;
            slot.SetSelected(true);
            Assert.That(background.sprite, Is.SameAs(m_defaultSprite));
            Assert.That(background.color.a, Is.EqualTo(0f));
            Assert.That(background.preserveAspect, Is.True);
            Assert.That(background.rectTransform.sizeDelta, Is.EqualTo(authoredSize));

            Transform overlayTransform = m_slotObject.transform.Find("SelectionOverlay");
            Assert.That(overlayTransform, Is.Not.Null);
            Image overlay = overlayTransform.GetComponent<Image>();
            Assert.That(overlay, Is.Not.Null);
            Assert.That(overlay.enabled, Is.True);
            Assert.That(overlay.sprite, Is.SameAs(m_selectedSprite));
            Assert.That(overlay.raycastTarget, Is.False);
            Assert.That(overlay.rectTransform.sizeDelta, Is.EqualTo(new Vector2(8f, 4f)));
            Assert.That(overlay.rectTransform.anchoredPosition.y, Is.EqualTo(-46f).Within(0.001f));

            slot.SetSelected(false);
            Assert.That(background.sprite, Is.SameAs(m_defaultSprite));
            Assert.That(background.color, Is.EqualTo(Color.white));
            Assert.That(background.rectTransform.sizeDelta, Is.EqualTo(authoredSize));
            Assert.That(overlay.enabled, Is.False);
        }

        private static FieldInfo GetField(string name)
        {
            return typeof(InventorySlotUI).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        }

        private static Sprite CreateSprite(int width, int height, Color color, out Texture2D texture)
        {
            texture = new Texture2D(width, height);
            Color[] pixels = new Color[width * height];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = color;
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * 0.5f);
        }
    }
}

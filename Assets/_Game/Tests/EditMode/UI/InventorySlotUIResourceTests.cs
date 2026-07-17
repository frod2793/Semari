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
        public void SetSelected_SwapsConfiguredSpritesAndPreservesOriginalColors()
        {
            m_slotObject = new GameObject("InventorySlot", typeof(RectTransform), typeof(Image));
            Image background = m_slotObject.GetComponent<Image>();
            InventorySlotUI slot = m_slotObject.AddComponent<InventorySlotUI>();
            m_defaultSprite = CreateSprite(Color.magenta, out m_defaultTexture);
            m_selectedSprite = CreateSprite(Color.blue, out m_selectedTexture);

            FieldInfo selectableField = GetField("m_Selectable");
            FieldInfo defaultSpriteField = GetField("m_defaultSlotSprite");
            FieldInfo selectedSpriteField = GetField("m_selectedSlotSprite");

            Assert.That(defaultSpriteField, Is.Not.Null, "기본 슬롯 Sprite 직렬화 필드가 필요합니다.");
            Assert.That(selectedSpriteField, Is.Not.Null, "선택 슬롯 Sprite 직렬화 필드가 필요합니다.");
            selectableField.SetValue(slot, background);
            defaultSpriteField.SetValue(slot, m_defaultSprite);
            selectedSpriteField.SetValue(slot, m_selectedSprite);

            background.color = Color.gray;
            background.preserveAspect = false;
            slot.SetSelected(false);
            Assert.That(background.sprite, Is.SameAs(m_defaultSprite));
            Assert.That(background.color, Is.EqualTo(Color.white));
            Assert.That(background.preserveAspect, Is.True, "기본 슬롯도 원본 비율을 유지해야 합니다.");
            Assert.That(background.rectTransform.sizeDelta, Is.EqualTo(new Vector2(2f, 2f)), "기본 슬롯은 Sprite 네이티브 크기를 사용해야 합니다.");

            background.preserveAspect = false;
            background.rectTransform.sizeDelta = Vector2.one;
            slot.SetSelected(true);
            Assert.That(background.sprite, Is.SameAs(m_selectedSprite));
            Assert.That(background.color, Is.EqualTo(Color.white));
            Assert.That(background.preserveAspect, Is.True, "선택 슬롯도 원본 비율을 유지해야 합니다.");
            Assert.That(background.rectTransform.sizeDelta, Is.EqualTo(new Vector2(2f, 2f)), "선택 슬롯은 Sprite 네이티브 크기를 사용해야 합니다.");

            slot.SetSelected(false);
            Assert.That(background.sprite, Is.SameAs(m_defaultSprite));
        }

        private static FieldInfo GetField(string name)
        {
            return typeof(InventorySlotUI).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        }

        private static Sprite CreateSprite(Color color, out Texture2D texture)
        {
            texture = new Texture2D(2, 2);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.one * 0.5f);
        }
    }
}

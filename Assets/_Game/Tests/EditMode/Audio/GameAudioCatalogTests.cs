using NUnit.Framework;
using UnityEngine;

namespace GW_Devpirot.Systems.Audio.Tests
{
    /// <summary>
    /// [기능]: GameAudioCatalog 데이터 무결성 및 계약을 검증하는 EditMode 단위 테스트입니다.
    /// </summary>
    [TestFixture]
    public class GameAudioCatalogTests
    {
        private GameAudioCatalog m_catalog;

        [SetUp]
        public void SetUp()
        {
            m_catalog = ScriptableObject.CreateInstance<GameAudioCatalog>();
        }

        [TearDown]
        public void TearDown()
        {
            if (m_catalog != null)
            {
                Object.DestroyImmediate(m_catalog);
            }
        }

        [Test]
        public void GameAudioCatalog_StageBgm_IsAlwaysNullSlot()
        {
            // StageBgm은 명세상 "가챠 돌리는 중" 원본 미확정으로 null 슬롯이어야 함
            Assert.IsNull(m_catalog.StageBgm);
        }

        [Test]
        public void GameAudioCatalog_WhenClipsAssigned_PropertiesReturnExpectedClips()
        {
            // Arrange
            var clipFootstep = AudioClip.Create("Footstep", 100, 1, 44100, false);
            var clipPickup = AudioClip.Create("Pickup", 100, 1, 44100, false);
            var clipBagStore = AudioClip.Create("BagStore", 100, 1, 44100, false);
            var clipMainTheme = AudioClip.Create("MainTheme", 100, 1, 44100, false);

            var clipEmoji1 = AudioClip.Create("Emoji1", 100, 1, 44100, false);
            var clipEmoji2 = AudioClip.Create("Emoji2", 100, 1, 44100, false);
            var clipEmoji3 = AudioClip.Create("Emoji3", 100, 1, 44100, false);
            var emojiClips = new[] { clipEmoji1, clipEmoji2, clipEmoji3 };

            // Act
            m_catalog.Footstep = clipFootstep;
            m_catalog.Pickup = clipPickup;
            m_catalog.BagStore = clipBagStore;
            m_catalog.MainTheme = clipMainTheme;
            m_catalog.SetEmojiAttachClips(emojiClips);

            // Assert
            Assert.IsNotNull(m_catalog.Footstep);
            Assert.AreEqual(clipFootstep, m_catalog.Footstep);

            Assert.IsNotNull(m_catalog.Pickup);
            Assert.AreEqual(clipPickup, m_catalog.Pickup);

            Assert.IsNotNull(m_catalog.BagStore);
            Assert.AreEqual(clipBagStore, m_catalog.BagStore);

            Assert.IsNotNull(m_catalog.MainTheme);
            Assert.AreEqual(clipMainTheme, m_catalog.MainTheme);

            Assert.AreEqual(3, m_catalog.EmojiAttach.Count);
            Assert.AreEqual(clipEmoji1, m_catalog.EmojiAttach[0]);
            Assert.AreEqual(clipEmoji2, m_catalog.EmojiAttach[1]);
            Assert.AreEqual(clipEmoji3, m_catalog.EmojiAttach[2]);

            // StageBgm은 여전히 null이어야 함
            Assert.IsNull(m_catalog.StageBgm);

            // Clean up test clips
            Object.DestroyImmediate(clipFootstep);
            Object.DestroyImmediate(clipPickup);
            Object.DestroyImmediate(clipBagStore);
            Object.DestroyImmediate(clipMainTheme);
            Object.DestroyImmediate(clipEmoji1);
            Object.DestroyImmediate(clipEmoji2);
            Object.DestroyImmediate(clipEmoji3);
        }
    }
}

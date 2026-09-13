using NUnit.Framework;
using UnityEngine;

namespace GW_Devpirot.Systems.Audio.Tests
{
    /// <summary>
    /// [기능]: GameAudioService의 볼륨 계산, 소유 소스, 설정 연결 및 널 카탈로그 안전 처리를 검증하는 EditMode 단위 테스트입니다.
    /// </summary>
    [TestFixture]
    public class GameAudioServiceTests
    {
        private GameAudioCatalog m_catalog;
        private GameAudioService m_service;

        private AudioClip m_mockMainTheme;
        private AudioClip m_mockFootstep;
        private AudioClip m_mockEmoji1;
        private AudioClip m_mockEmoji2;
        private AudioClip m_mockEmoji3;

        [SetUp]
        public void SetUp()
        {
            m_catalog = ScriptableObject.CreateInstance<GameAudioCatalog>();

            m_mockMainTheme = AudioClip.Create("MainTheme", 100, 1, 44100, false);
            m_mockFootstep = AudioClip.Create("Footstep", 100, 1, 44100, false);
            m_mockEmoji1 = AudioClip.Create("Emoji1", 100, 1, 44100, false);
            m_mockEmoji2 = AudioClip.Create("Emoji2", 100, 1, 44100, false);
            m_mockEmoji3 = AudioClip.Create("Emoji3", 100, 1, 44100, false);

            m_catalog.MainTheme = m_mockMainTheme;
            m_catalog.Footstep = m_mockFootstep;
            m_catalog.SetEmojiAttachClips(new[] { m_mockEmoji1, m_mockEmoji2, m_mockEmoji3 });

            m_service = new GameAudioService(m_catalog);
        }

        [TearDown]
        public void TearDown()
        {
            m_service?.Dispose();
            if (m_catalog != null) Object.DestroyImmediate(m_catalog);
            if (m_mockMainTheme != null) Object.DestroyImmediate(m_mockMainTheme);
            if (m_mockFootstep != null) Object.DestroyImmediate(m_mockFootstep);
            if (m_mockEmoji1 != null) Object.DestroyImmediate(m_mockEmoji1);
            if (m_mockEmoji2 != null) Object.DestroyImmediate(m_mockEmoji2);
            if (m_mockEmoji3 != null) Object.DestroyImmediate(m_mockEmoji3);
        }

        [Test]
        public void EffectiveVolume_Calculation_IsCorrectAndClamped()
        {
            // Arrange
            var settings = new AudioSettingsDTO
            {
                MasterVolume = 0.5f,
                BGMVolume = 0.8f,
                SFXVolume = 0.6f
            };

            // Act
            m_service.ApplySettings(settings);

            // Assert: Master*BGM = 0.5 * 0.8 = 0.4, Master*SFX = 0.5 * 0.6 = 0.3
            Assert.AreEqual(0.4f, m_service.EffectiveBgmVolume, 0.001f);
            Assert.AreEqual(0.3f, m_service.EffectiveSfxVolume, 0.001f);
        }

        [Test]
        public void ApplySettings_ClampsOutOfRangeValues()
        {
            // Arrange
            var settings = new AudioSettingsDTO
            {
                MasterVolume = 1.5f,
                BGMVolume = -0.5f,
                SFXVolume = 2.0f
            };

            // Act
            m_service.ApplySettings(settings);

            // Assert: Master -> 1.0, BGM -> 0.0, SFX -> 1.0
            Assert.AreEqual(0.0f, m_service.EffectiveBgmVolume, 0.001f);
            Assert.AreEqual(1.0f, m_service.EffectiveSfxVolume, 0.001f);
        }

        [Test]
        public void PlayMainTheme_RepeatedCalls_DoesNotDuplicateOrRestart()
        {
            // Act
            m_service.PlayMainTheme();
            Assert.IsTrue(m_service.IsMainThemePlaying);

            // Repeated call
            m_service.PlayMainTheme();
            Assert.IsTrue(m_service.IsMainThemePlaying);

            // Stop
            m_service.StopMainTheme();
            Assert.IsFalse(m_service.IsMainThemePlaying);
        }

        [Test]
        public void PlayFootstep_UsesOwnedSfxSourcePosition()
        {
            // Act
            Vector3 testPos = new Vector3(10f, 5f, 20f);
            m_service.PlayFootstep(testPos);

            // Assert: m_sfxSource position should match testPos
            Assert.IsNotNull(m_service.OwnedSfxSource);
            Assert.AreEqual(testPos, m_service.OwnedSfxSource.transform.position);
        }

        [Test]
        public void AttachSettings_NullAndReattach_BehaviorsCorrectly()
        {
            // Arrange
            var mgrGO = new GameObject("TestSettingsMgr");
            var mgr = mgrGO.AddComponent<GameSettingsManager>();

            // Act: Attach
            m_service.AttachSettings(mgr);
            Assert.AreEqual(mgr, m_service.AttachedSettingsManager);

            // Act: Unbind with null
            m_service.AttachSettings(null);
            Assert.IsNull(m_service.AttachedSettingsManager);

            Object.DestroyImmediate(mgrGO);
        }

        [Test]
        public void NullCatalog_ServiceHandlesMethodsSafelyWithoutException()
        {
            // Arrange
            using var nullCatalogService = new GameAudioService(null);

            // Act & Assert: All calls must be safe no-ops
            Assert.DoesNotThrow(() => nullCatalogService.PlayFootstep(Vector3.zero));
            Assert.DoesNotThrow(() => nullCatalogService.PlayPickup(Vector3.zero));
            Assert.DoesNotThrow(() => nullCatalogService.PlayBagStore(Vector3.zero));
            Assert.DoesNotThrow(() => nullCatalogService.PlayEmojiAttach(Vector3.zero));
            Assert.DoesNotThrow(() => nullCatalogService.PlayMainTheme());
            Assert.DoesNotThrow(() => nullCatalogService.PlayStageBgm());
            Assert.DoesNotThrow(() => nullCatalogService.StopMainTheme());
            Assert.IsFalse(nullCatalogService.IsMainThemePlaying);
            Assert.IsFalse(nullCatalogService.IsStageBgmPlaying);
        }

        [Test]
        public void PlayStageBgm_WhenStageBgmNull_IsNoOp()
        {
            // Arrange: StageBgm is null by default in catalog
            Assert.IsNull(m_catalog.StageBgm);

            // Act
            Assert.DoesNotThrow(() => m_service.PlayStageBgm());

            // Assert: BGM source remains not playing
            Assert.IsFalse(m_service.OwnedBgmSource.isPlaying);
            Assert.IsFalse(m_service.IsStageBgmPlaying);
        }

        [Test]
        public void PlayStageBgm_WhenStageBgmPresent_PlaysLoopingBgmAndDoesNotDuplicate()
        {
            // Arrange
            var mockStageBgm = AudioClip.Create("MockStageBgm", 100, 1, 44100, false);
            m_catalog.StageBgm = mockStageBgm;

            try
            {
                // Act
                m_service.PlayStageBgm();

                // Assert
                Assert.IsTrue(m_service.IsStageBgmPlaying);
                Assert.IsTrue(m_service.OwnedBgmSource.isPlaying);
                Assert.AreEqual(mockStageBgm, m_service.OwnedBgmSource.clip);
                Assert.IsTrue(m_service.OwnedBgmSource.loop);

                // Act: Repeated call does not duplicate or restart
                m_service.PlayStageBgm();
                Assert.IsTrue(m_service.IsStageBgmPlaying);

                // Act: Stop stops playback
                m_service.StopMainTheme();
                Assert.IsFalse(m_service.IsStageBgmPlaying);
            }
            finally
            {
                Object.DestroyImmediate(mockStageBgm);
            }
        }
    }
}

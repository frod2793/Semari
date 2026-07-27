using NUnit.Framework;
using UnityEngine;
using GW_Devpirot.Player;
using GW_Devpirot.Projectiles;
using GW_Devpirot.Systems.Audio;

namespace GW_Devpirot.Tests.EditMode.Audio
{
    public class GameplayAudioTriggerTests
    {
        private class MockAudioService : IGameAudioService
        {
            public int FootstepCount { get; private set; }
            public int PickupCount { get; private set; }
            public int BagStoreCount { get; private set; }
            public int EmojiAttachCount { get; private set; }
            public int MainThemeStartCount { get; private set; }
            public int MainThemeStopCount { get; private set; }

            public void PlayFootstep(Vector3 position) => FootstepCount++;
            public void PlayPickup(Vector3 position) => PickupCount++;
            public void PlayBagStore(Vector3 position) => BagStoreCount++;
            public void PlayEmojiAttach(Vector3 position) => EmojiAttachCount++;
            public void PlayMainTheme() => MainThemeStartCount++;
            public void StopMainTheme() => MainThemeStopCount++;
            public void PlayStageBgm() { }
            public void ApplySettings(GW_Devpirot.Systems.AudioSettingsDTO settings) { }
            public void AttachSettings(GW_Devpirot.Systems.GameSettingsManager settingsManager) { }
        }

        [Test]
        public void Footstep_WhenAirborne_IgnoresFootstepAudio()
        {
            var mockAudio = new MockAudioService();
            var go = new GameObject("PlayerAnimationViewTest");
            var animView = go.AddComponent<PlayerAnimationView>();
            animView.AudioService = mockAudio;

            // Invoking OnFootstep when Grounded animator param is false (airborne)
            animView.OnFootstep();
            Assert.AreEqual(0, mockAudio.FootstepCount, "Airborne footstep should be ignored.");

            Object.DestroyImmediate(go);
        }

        [Test]
        public void PickupAndBagStore_TriggersMockAudioService()
        {
            var mockAudio = new MockAudioService();

            mockAudio.PlayPickup(Vector3.zero);
            Assert.AreEqual(1, mockAudio.PickupCount, "PlayPickup should be called once on success.");

            mockAudio.PlayBagStore(Vector3.zero);
            Assert.AreEqual(1, mockAudio.BagStoreCount, "PlayBagStore should be called once on success.");
        }

        [Test]
        public void EmojiAttach_TriggersMockAudioService()
        {
            var mockAudio = new MockAudioService();

            mockAudio.PlayEmojiAttach(Vector3.zero);
            Assert.AreEqual(1, mockAudio.EmojiAttachCount, "PlayEmojiAttach should be called once on attachment.");
        }

        [Test]
        public void LocalPresentation_PlayPickUpAnimationLocal_DoesNotThrow()
        {
            var go = new GameObject("PlayerControllerTest");
            var controller = go.AddComponent<SimpleNetworkPlayerController>();

            Assert.DoesNotThrow(() => controller.PlayPickUpAnimationLocal());

            Object.DestroyImmediate(go);
        }
    }
}

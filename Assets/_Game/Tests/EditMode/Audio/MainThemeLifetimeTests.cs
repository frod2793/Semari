using NUnit.Framework;
using UnityEngine;
using GW_Devpirot.Systems.Audio;

namespace GW_Devpirot.Tests.EditMode.Audio
{
    public class MainThemeLifetimeTests
    {
        private class MockAudioService : IGameAudioService
        {
            public int PlayMainThemeCallCount { get; private set; }
            public int StopMainThemeCallCount { get; private set; }
            public int PlayStageBgmCallCount { get; private set; }

            public void PlayFootstep(Vector3 position) { }
            public void PlayPickup(Vector3 position) { }
            public void PlayBagStore(Vector3 position) { }
            public void PlayEmojiAttach(Vector3 position) { }
            public void PlayMainTheme() => PlayMainThemeCallCount++;
            public void StopMainTheme() => StopMainThemeCallCount++;
            public void PlayStageBgm() => PlayStageBgmCallCount++;
            public void ApplySettings(GW_Devpirot.Systems.AudioSettingsDTO settings) { }
            public void AttachSettings(GW_Devpirot.Systems.GameSettingsManager settingsManager) { }
        }

        [Test]
        public void EvaluateSceneAudio_TitleScene_StartsMainTheme()
        {
            var mock = new MockAudioService();
            var handler = new MainThemeLifetimeHandler(mock);

            handler.EvaluateSceneAudio(0); // TitleScene (index 0)
            Assert.AreEqual(1, mock.PlayMainThemeCallCount);
            Assert.AreEqual(0, mock.StopMainThemeCallCount);
            Assert.AreEqual(0, mock.PlayStageBgmCallCount);
        }

        [Test]
        public void EvaluateSceneAudio_OutGameScene_KeepsMainTheme()
        {
            var mock = new MockAudioService();
            var handler = new MainThemeLifetimeHandler(mock);

            handler.EvaluateSceneAudio(2); // OutGameScene / Lobby (index 2)
            Assert.AreEqual(1, mock.PlayMainThemeCallCount);
            Assert.AreEqual(0, mock.StopMainThemeCallCount);
            Assert.AreEqual(0, mock.PlayStageBgmCallCount);
        }

        [Test]
        public void EvaluateSceneAudio_GameScene_StopsMainThemeAndPlaysStageBgm()
        {
            var mock = new MockAudioService();
            var handler = new MainThemeLifetimeHandler(mock);

            handler.EvaluateSceneAudio(1); // GameScene (index 1)
            Assert.AreEqual(0, mock.PlayMainThemeCallCount);
            Assert.AreEqual(1, mock.StopMainThemeCallCount);
            Assert.AreEqual(1, mock.PlayStageBgmCallCount);
        }
    }
}

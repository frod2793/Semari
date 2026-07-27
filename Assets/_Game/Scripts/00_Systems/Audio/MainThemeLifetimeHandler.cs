using System;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Unity;

namespace GW_Devpirot.Systems.Audio
{
    /// <summary>
    /// [기능]: 씬 전환 이벤트를 수신하여 TitleScene(0) / OutGameScene(2)과 GameScene(1) 사이의 MainTheme BGM 수명을 제어합니다.
    /// [작성자]: GW_Devpirot Audio Sub-agent
    /// </summary>
    public class MainThemeLifetimeHandler : IInitializable, IDisposable
    {
        private readonly IGameAudioService m_audioService;

        public MainThemeLifetimeHandler(IGameAudioService audioService)
        {
            m_audioService = audioService;
        }

        public void Initialize()
        {
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            SceneManager.sceneLoaded += OnSceneLoaded;

            EvaluateSceneAudio(SceneManager.GetActiveScene().buildIndex);
        }

        public void Dispose()
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnActiveSceneChanged(Scene current, Scene next)
        {
            EvaluateSceneAudio(next.buildIndex);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EvaluateSceneAudio(scene.buildIndex);
        }

        public void EvaluateSceneAudio(int buildIndex)
        {
            if (m_audioService == null)
            {
                return;
            }

            // TitleScene = 0, OutGameScene = 2 (Lobby/Room) -> MainTheme persistent loop
            // GameScene = 1 -> Stop MainTheme
            if (buildIndex == 0 || buildIndex == 2)
            {
                m_audioService.PlayMainTheme();
            }
            else if (buildIndex == 1)
            {
                m_audioService.StopMainTheme();
            }
        }
    }
}

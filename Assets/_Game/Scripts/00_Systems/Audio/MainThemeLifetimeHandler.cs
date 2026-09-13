using System;
using UnityEngine.SceneManagement;
using VContainer;
using VContainer.Unity;
using GW_Devpirot.Network;

namespace GW_Devpirot.Systems.Audio
{
    /// <summary>
    /// [기능]: activeSceneChanged 단일 이벤트를 수신하여 Title/OutGame(0, 2)과 GameScene(1) 사이의 MainTheme BGM 수명을 제어합니다.
    /// [작성자]: GW_Devpirot Audio Sub-agent
    /// </summary>
    public class MainThemeLifetimeHandler : IInitializable, IDisposable
    {
        public const int TitleSceneIndex = 0;
        public const int DefaultGameSceneIndex = 1;
        public const int OutGameSceneIndex = 2;

        private readonly IGameAudioService m_audioService;
        private readonly NetworkManager m_networkManager;

        public MainThemeLifetimeHandler(IGameAudioService audioService, NetworkManager networkManager = null)
        {
            m_audioService = audioService;
            m_networkManager = networkManager;
        }

        public void Initialize()
        {
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            EvaluateSceneAudio(SceneManager.GetActiveScene().buildIndex);
        }

        public void Dispose()
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        }

        private void OnActiveSceneChanged(Scene current, Scene next)
        {
            EvaluateSceneAudio(next.buildIndex);
        }

        public void EvaluateSceneAudio(int buildIndex)
        {
            if (m_audioService == null)
            {
                return;
            }

            int targetGameIndex = m_networkManager != null ? m_networkManager.GameSceneIndex : DefaultGameSceneIndex;

            if (buildIndex == targetGameIndex)
            {
                m_audioService.StopMainTheme();
                m_audioService.PlayStageBgm();
            }
            else
            {
                m_audioService.PlayMainTheme();
            }
        }
    }
}

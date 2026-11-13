#if UNITY_WEBGL && SEMARI_WEB_METRICS
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Semari.Adapters.Diagnostics
{
    /// <summary>측정 빌드에서만 실행 API와 Level01의 실제 게임 프레임을 기록합니다.</summary>
    public sealed class WebBuildMetrics : MonoBehaviour
    {
        private int m_frames;
        private float m_elapsed;

        /// <summary>외부 빌드 옵션의 SEMARI_WEB_METRICS 심볼로만 측정을 시작합니다.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            Debug.Log($"[WebBuildMetrics] api={SystemInfo.graphicsDeviceType}; device={SystemInfo.graphicsDeviceName}; compute={SystemInfo.supportsComputeShaders}; quality={QualitySettings.names[QualitySettings.GetQualityLevel()]}; pipeline={UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name}; initializedSeconds={Time.realtimeSinceStartup:F3}");
            var owner = new GameObject(nameof(WebBuildMetrics));
            DontDestroyOnLoad(owner);
            owner.AddComponent<WebBuildMetrics>();
        }

        /// <summary>Level01에서 5초 간격으로 실제 Update 호출 수와 경과 시간을 기록합니다.</summary>
        private void Update()
        {
            if (SceneManager.GetActiveScene().name != "Level01")
            {
                m_frames = 0;
                m_elapsed = 0;
                return;
            }

            m_frames++;
            m_elapsed += Time.unscaledDeltaTime;
            if (m_elapsed < 5f)
                return;

            Debug.Log($"[WebBuildMetrics] scene=Level01; frames={m_frames}; seconds={m_elapsed:F3}; fps={m_frames / m_elapsed:F2}; api={SystemInfo.graphicsDeviceType}");
            m_frames = 0;
            m_elapsed = 0;
        }
    }
}
#endif

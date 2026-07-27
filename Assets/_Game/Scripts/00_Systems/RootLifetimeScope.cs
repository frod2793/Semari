using VContainer;
using GW_Devpirot.Systems;
using GW_Devpirot.Systems.Audio;
using GW_Devpirot.Network;
using GW_Devpirot.UI;
using UnityEngine;
using VContainer.Unity;

namespace GW_Devpirot
{
    /// <summary>
    /// [기능]: 프로젝트 전역(Root)에서 유지되는 싱글톤 의존성 및 서비스를 구성하는 스코프 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class RootLifetimeScope : LifetimeScope
    {
        #region UI 참조 (Inspector)
        [Header("전역 서비스")]
        [SerializeField] private Network.NetworkManager m_networkManager;
        [SerializeField] private GameAudioCatalog m_audioCatalog;
        #endregion

        #region 의존성 구성 (Dependency Configuration)
        /// <summary>
        /// [기능]: 전역 컨테이너에 공통 서비스 및 네트워크 매니저를 등록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-27
        /// [마지막 수정 작성자]: GW_Devpirot Audio Sub-agent
        /// [수정 내용]: 게임 오디오 서비스 및 카탈로그 의존성 등록 추가
        /// </summary>
        /// <param name="builder">VContainer 빌더 객체</param>
        protected override void Configure(IContainerBuilder builder)
        {
            // [Service]: 씬 전환 시에도 유지되어야 하는 세션 컨텍스트 서비스를 싱글톤으로 등록합니다.
            builder.Register<SessionContextService>(Lifetime.Singleton);
            builder.Register<NetworkConnectionStateModel>(Lifetime.Singleton);
            builder.Register<RoomAccessValidator>(Lifetime.Singleton).As<IRoomAccessValidator>();
            builder.Register<SplashSessionState>(Lifetime.Singleton);

            // [Audio]: Audio Catalog 및 Audio Service 등록 (Factory를 이용해 null catalog 안전 캡처 및 null instance registration 예외 방지)
            if (m_audioCatalog == null)
            {
                Debug.LogWarning("[RootLifetimeScope] GameAudioCatalog가 할당되지 않았습니다. 오디오 서비스는 no-op 상태로 동작합니다.");
            }

            var catalogRef = m_audioCatalog;
            builder.Register<GameAudioService>(resolver => new GameAudioService(catalogRef), Lifetime.Singleton)
                   .As<IGameAudioService>()
                   .AsSelf();

            builder.RegisterEntryPoint<MainThemeLifetimeHandler>();

            // [Network]: 전역에서 공유되는 NetworkManager를 등록합니다.
            if (m_networkManager != null)
            {
                builder.RegisterComponent(m_networkManager).AsSelf().AsImplementedInterfaces();
                Debug.Log($"[RootLifetimeScope] NetworkManager 전역 등록 성공: {m_networkManager.name}");
            }
            else
            {
                Debug.LogWarning("[RootLifetimeScope] NetworkManager가 할당되지 않았습니다. 인스펙터 확인이 필요합니다.");
            }

            ConfigureMultiplayerTest(builder);
        }

        /// <summary>
        /// [기능]: 에디터 또는 Development Build에서만 멀티 프로세스 테스트 진입점을 등록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 일반 실행에 영향을 주지 않는 명령행 기반 멀티플레이 테스트 진입점을 추가했습니다.
        /// </summary>
        /// <param name="builder">VContainer 빌더 객체</param>
        private static void ConfigureMultiplayerTest(IContainerBuilder builder)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            builder.RegisterEntryPoint<Automation.Multiplayer.MultiplayerTestAgent>();
#endif
        }
        #endregion
    }
}

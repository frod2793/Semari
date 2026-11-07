using Semari.Adapters.Network.Photon;
using Semari.Adapters.Platform;
using Semari.Adapters.P2P.Link;
using Semari.Adapters.P2P.Rtc;
#if UNITY_WEBGL && !UNITY_EDITOR
using Semari.Adapters.P2P.Rtc.Browser;
#else
using Semari.Adapters.P2P.Rtc.Native;
#endif
using Semari.Core.Ports;
using Semari.Core.Domain;
using Semari.Presentation.Lobby;
using Semari.Core.UseCases;
using VContainer;
using VContainer.Unity;
using UnityEngine;

namespace Semari.Composition
{
    /// <summary>
    /// [기능]: 앱 수명 Composition Root. Port 바인딩과 세션 UseCase만 등록한다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-10-29
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: ILobbyPort, LobbyUseCase, SessionStateRelay 및 BuildCallback 등록
    /// </summary>
    public sealed class SemariRootLifetimeScope : LifetimeScope
    {
        /// <summary>
        /// [기능]: 기능별 등록 메서드를 호출한다.
        /// [작성자]: 윤승종
        /// </summary>
        protected override void Configure(IContainerBuilder builder)
        {
            ConfigurePorts(builder);
            ConfigureSessionUseCases(builder);
        }

        #region 등록 (Registrations)
        /// <summary>
        /// [기능]: Port → Adapter 바인딩 (유일한 구체 구현 인지 지점). IDisposable은 스코프 파괴 시 VContainer가 호출한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void ConfigurePorts(IContainerBuilder builder)
        {
            builder.Register(_ => new RoomEntryAdapter(), Lifetime.Singleton).As<IRoomEntryPort>();
            builder.Register<LocalUiStateAdapter>(Lifetime.Singleton).As<ILocalUiStatePort>();
            builder.Register(_ => new P2PLinkHub(CreateRtcDriver(),
                () => Time.realtimeSinceStartupAsDouble, TurnDevCredentialSource.Load(false)), Lifetime.Singleton)
                .AsSelf().As<IGameChannel>();
            builder.Register(resolver => new PhotonP2PSessionAdapter(resolver.Resolve<P2PLinkHub>()), Lifetime.Singleton)
                .As<ISessionPort, ILobbyPort, ILevelFlowPort, ILobbyUiPort>().As<ILoadingStatusPort>();
        }

        /// <summary>[기능]: Hub가 단독 소유할 플랫폼 RTC 드라이버를 한 번 만든다. [작성자]: 윤승종</summary>
        private static IRtcDriver CreateRtcDriver()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return new BrowserRtcDriver();
#else
            return new NativeRtcDriver();
#endif
        }

        /// <summary>
        /// [기능]: 앱 수명 세션 규칙과 UseCase. Level Port를 받는 UseCase는 여기 두지 않는다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void ConfigureSessionUseCases(IContainerBuilder builder)
        {
            builder.Register(_ => new StageCatalog(), Lifetime.Singleton);
            builder.Register<SessionCoordinator>(Lifetime.Singleton);
            builder.Register<CreateRoomUseCase>(Lifetime.Singleton);
            builder.Register<JoinRoomUseCase>(Lifetime.Singleton);
            builder.Register<LeaveSessionUseCase>(Lifetime.Singleton);
            builder.Register<LobbyUseCase>(Lifetime.Singleton);
            builder.Register<LobbyUiUseCase>(Lifetime.Singleton);
            builder.Register<LoadingOverlayViewModel>(Lifetime.Singleton);
            builder.RegisterComponentInHierarchy<LoadingOverlayView>();
            builder.Register<SessionStateRelay>(Lifetime.Singleton);
            builder.RegisterBuildCallback(resolver => resolver.Resolve<SessionStateRelay>());
        }
        #endregion
    }
}

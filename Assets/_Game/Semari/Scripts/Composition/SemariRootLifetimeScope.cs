using Semari.Adapters.Network;
using Semari.Core.Ports;
using Semari.Core.UseCases;
using VContainer;
using VContainer.Unity;

namespace Semari.Composition
{
    /// <summary>
    /// [기능]: 앱 수명 Composition Root. Port 바인딩과 세션 UseCase만 등록한다. 씬 Scoped 타입을 여기 등록하지 않는다
    ///         (Singleton 생성자는 Scoped 타입을 받지 않는다).
    /// [작성자]: 윤승종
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
            builder.Register<FusionSessionAdapter>(Lifetime.Singleton).As<ISessionPort>();
        }

        /// <summary>
        /// [기능]: 앱 수명 세션 규칙과 UseCase. Level Port를 받는 UseCase는 여기 두지 않는다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void ConfigureSessionUseCases(IContainerBuilder builder)
        {
            builder.Register<SessionCoordinator>(Lifetime.Singleton);
            builder.Register<CreateRoomUseCase>(Lifetime.Singleton);
            builder.Register<JoinRoomUseCase>(Lifetime.Singleton);
            builder.Register<LeaveSessionUseCase>(Lifetime.Singleton);
        }
        #endregion
    }
}

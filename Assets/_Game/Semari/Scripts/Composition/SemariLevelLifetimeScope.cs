using Semari.Adapters.Input;
using Semari.Adapters.Level;
using Semari.Core.Ports;
using Semari.Core.UseCases;
using Semari.Presentation.Level;
using VContainer;
using VContainer.Unity;

namespace Semari.Composition
{
    /// <summary>[기능]: 레벨 수명 상태·동기화·입력·HUD를 Root의 공통 Port에 연결한다. [작성자]: 윤승종</summary>
    public sealed class SemariLevelLifetimeScope : LifetimeScope
    {
        /// <summary>[기능]: Scoped 상태와 hierarchy 컴포넌트 6개를 등록한다. [작성자]: 윤승종</summary>
        protected override void Configure(IContainerBuilder builder)
        {
            builder.Register<LevelStateBridge>(Lifetime.Scoped).AsSelf().As<ILevelStatePort>();
            builder.Register<LevelSessionUseCase>(Lifetime.Scoped);
            builder.Register<LevelHudViewModel>(Lifetime.Scoped);
            builder.RegisterComponentInHierarchy<LevelHudView>();
            builder.RegisterComponentInHierarchy<LevelNetSync>();
            builder.RegisterComponentInHierarchy<SemariInputCollector>();
        }
    }
}

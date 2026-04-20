using VContainer;
using GW_Devpirot.Systems;

using VContainer.Unity;

namespace GW_Devpirot
{
    public class RootLifetimeScope : LifetimeScope
    {
        protected override void Configure(IContainerBuilder builder)
        {
            // [Service]: 씬 전환 시에도 유지되어야 하는 세션 컨텍스트 서비스를 싱글톤으로 등록합니다.
            builder.Register<SessionContextService>(Lifetime.Singleton);
        }

    }
}

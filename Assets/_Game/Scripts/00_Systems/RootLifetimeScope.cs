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

            // [Network]: 전역에서 공유되는 NetworkManager를 찾아서 등록합니다.
            var netManager = UnityEngine.Object.FindAnyObjectByType<GW_Devpirot.Network.NetworkManager>();
            if (netManager != null)
            {
                builder.RegisterComponent(netManager).AsSelf().AsImplementedInterfaces();
                UnityEngine.Debug.Log($"[RootLifetimeScope] NetworkManager 전역 등록 성공: {netManager.name}");

                // [New]: 동일한 오브젝트에 부착된 NetworkObjectInjector도 함께 전역 등록합니다.
                var injector = netManager.GetComponent<NetworkObjectInjector>();
                if (injector != null)
                {
                    builder.RegisterComponent(injector).AsSelf();
                    UnityEngine.Debug.Log($"[RootLifetimeScope] NetworkObjectInjector 전역 등록 성공: {injector.name}");
                }
                else
                {
                    UnityEngine.Debug.LogError("[RootLifetimeScope] NetworkManager와 동일한 오브젝트에서 NetworkObjectInjector를 찾을 수 없습니다!");
                }
            }
            else
            {
                UnityEngine.Debug.LogWarning("[RootLifetimeScope] 현재 씬에서 NetworkManager를 찾을 수 없습니다. 하위 스코프에서 폴백이 필요할 수 있습니다.");
            }
        }

    }
}

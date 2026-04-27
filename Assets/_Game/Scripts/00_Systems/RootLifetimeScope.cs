using VContainer;
using GW_Devpirot.Systems;
using UnityEngine;
using VContainer.Unity;

namespace GW_Devpirot
{
    public class RootLifetimeScope : LifetimeScope
    {
        [Header("전역 서비스")]
        [SerializeField] private Network.NetworkManager m_networkManager;

        protected override void Configure(IContainerBuilder builder)
        {
            // [Service]: 씬 전환 시에도 유지되어야 하는 세션 컨텍스트 서비스를 싱글톤으로 등록합니다.
            builder.Register<SessionContextService>(Lifetime.Singleton);

            // [Network]: 전역에서 공유되는 NetworkManager를 등록합니다.
            if (m_networkManager != null)
            {
                builder.RegisterComponent(m_networkManager).AsSelf().AsImplementedInterfaces();
                UnityEngine.Debug.Log($"[RootLifetimeScope] NetworkManager 전역 등록 성공: {m_networkManager.name}");
            }
            else
            {
                UnityEngine.Debug.LogWarning("[RootLifetimeScope] NetworkManager가 할당되지 않았습니다. 인스펙터 확인이 필요합니다.");
            }
        }
    }
}

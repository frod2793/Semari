using UnityEngine;
using Fusion;
using VContainer;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: VContainer를 Fusion NetworkObject 생성(Spawn)에 통합하여,
    ///         스폰 시점에 즉각적인 의존성 주입(DI)을 보장하는 커스텀 Provider입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class VContainerNetworkObjectProvider : NetworkObjectProviderDefault
    {
        private IObjectResolver m_resolver;

        [Inject]
        public void Construct(IObjectResolver resolver)
        {
            m_resolver = resolver;
            Debug.Log("[VContainerNetworkObjectProvider] IObjectResolver 주입 완료.");
        }

        protected override NetworkObject InstantiatePrefab(NetworkRunner runner, NetworkObject prefab)
        {
            NetworkObject instance = base.InstantiatePrefab(runner, prefab);

            if (m_resolver != null)
            {
                var comps = instance.GetComponentsInChildren<MonoBehaviour>(true);
                int count = 0;
                foreach (var comp in comps)
                {
                    if (comp == null) continue;
                    try
                    {
                        m_resolver.Inject(comp);
                        count++;
                    }
                    catch (System.Exception)
                    {
                        // VContainer에 등록되지 않은 컴포넌트는 무시합니다.
                    }
                }
                Debug.Log($"[VContainerNetworkObjectProvider] 스폰된 프리팹({instance.gameObject.name})에 {count}개 컴포넌트 DI 강제 주입 완료.");
            }
            else
            {
                Debug.LogWarning("[VContainerNetworkObjectProvider] IObjectResolver가 null입니다. 주입을 건너뜁니다.");
            }

            return instance;
        }
    }
}

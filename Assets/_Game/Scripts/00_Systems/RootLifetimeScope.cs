using VContainer;
using GW_Devpirot.Systems;
using GW_Devpirot.Network;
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
        #endregion

        #region 의존성 구성 (Dependency Configuration)
        /// <summary>
        /// [기능]: 전역 컨테이너에 공통 서비스 및 네트워크 매니저를 등록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 초기 구현 및 XML 주석, 리전 구조화
        /// </summary>
        /// <param name="builder">VContainer 빌더 객체</param>
        protected override void Configure(IContainerBuilder builder)
        {
            // [Service]: 씬 전환 시에도 유지되어야 하는 세션 컨텍스트 서비스를 싱글톤으로 등록합니다.
            builder.Register<SessionContextService>(Lifetime.Singleton);
            builder.Register<NetworkConnectionStateModel>(Lifetime.Singleton);
            builder.Register<RoomAccessValidator>(Lifetime.Singleton).As<IRoomAccessValidator>();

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
        }
        #endregion
    }
}

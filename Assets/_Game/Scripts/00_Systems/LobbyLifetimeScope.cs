using UnityEngine;
using VContainer;
using VContainer.Unity;
using GW_Devpirot.UI;
using GW_Devpirot.Network;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [설명]: 로비 및 타이틀 통합 UI 시스템의 레이어별 의존성을 관리하는 스코프 클래스입니다.
    /// VContainer를 사용하여 뷰모델과 뷰 간의 결합도를 낮춥니다.
    /// </summary>
    public class LobbyLifetimeScope : LifetimeScope
    {
        #region 에디터 설정
        [Header("UI 구성 요소")]
        [SerializeField] private LobbyUIView m_lobbyUIView;
        [SerializeField] private SettingsView m_settingsView;
        #endregion

        protected override void Configure(IContainerBuilder builder)
        {
            Debug.Log("[LobbyLifetimeScope] 통합 UI 구성 시작");

            // [기본 시스템]
            builder.RegisterComponentInHierarchy<GameSettingsManager>().AsSelf();

            // [네트워크 서비스]
            // 상위 GameLifetimeScope로부터 주입받거나, Hierarchy에서 찾습니다.
            builder.RegisterComponentInHierarchy<NetworkManager>().AsSelf();

            // [뷰모델]
            builder.Register<LobbyViewModel>(Lifetime.Scoped);
            
            // [뷰]
            if (m_lobbyUIView != null) 
            {
                builder.RegisterComponent(m_lobbyUIView).AsSelf();
            }
            else 
            {
                builder.RegisterComponentInHierarchy<LobbyUIView>().AsSelf();
            }

            if (m_settingsView != null)
            {
                builder.RegisterComponent(m_settingsView).AsSelf();
            }
            else
            {
                builder.RegisterComponentInHierarchy<SettingsView>().AsSelf();
            }
            
            // 전역 스코프 자동 주입 설정 (속성 주입 대상들)
            builder.RegisterBuildCallback(container =>
            {
                Debug.Log("[LobbyLifetimeScope] 의존성 빌드 완료");
            });
        }
    }
}

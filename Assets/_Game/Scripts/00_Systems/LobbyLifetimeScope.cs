using UnityEngine;
using VContainer;
using VContainer.Unity;
using GW_Devpirot.UI;
using GW_Devpirot.Network;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 로비 및 타이틀 통합 UI 시스템의 레이어별 의존성을 관리하는 스코프 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class LobbyLifetimeScope : LifetimeScope
    {
        #region 에디터 설정
        [Header("UI 구성 요소")]
        [SerializeField] private LobbyUIView m_lobbyUIView;
        [SerializeField] private SettingsView m_settingsView;
        #endregion

        /// <summary>
        /// [기능]: 의존성 주입 컨테이너를 설정하고 클래스별 수명을 등록합니다.
        /// [작성자]: 윤승종
        /// </summary>
        protected override void Configure(IContainerBuilder builder)
        {
            Debug.Log("[LobbyLifetimeScope] 통합 UI 구성 시작");

            builder.RegisterComponentInHierarchy<GameSettingsManager>().AsSelf();

            // 데이터 모델 및 최상위 뷰모델
            builder.Register<LobbyUIModel>(Lifetime.Scoped);
            builder.Register<LobbyViewModel>(Lifetime.Scoped);
            
            // [Refactor]: 방 대기실과 로딩 화면 전용 뷰모델 등록
            builder.Register<RoomWaitingPanelViewModel>(Lifetime.Scoped);
            builder.Register<LoadingPanelViewModel>(Lifetime.Scoped);
            
            // 컴포넌트 뷰 등록
            builder.RegisterComponentInHierarchy<RoomWaitingPanelView>().AsSelf();
            builder.RegisterComponentInHierarchy<LoadingPanelView>().AsSelf();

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
        }
    }
}

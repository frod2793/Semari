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
        private System.IDisposable m_voiceBinding;

        #region 의존성 구성 (Dependency Configuration)
        /// <summary>
        /// [기능]: 의존성 주입 컨테이너를 설정하고 클래스별 수명을 등록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 뷰(View)의 RegisterComponentInHierarchy 강제 규칙에 의거하여 SerializeField를 이용한 직접 참조 등록 방식 제거 및 주석 표준화
        /// </summary>
        /// <param name="builder">VContainer 빌더 객체</param>
        protected override void Configure(IContainerBuilder builder)
        {
            Debug.Log("[LobbyLifetimeScope] 통합 UI 구성 시작");

            builder.RegisterComponentInHierarchy<GameSettingsManager>().AsSelf();

            // 데이터 모델 및 최상위 뷰모델
            builder.Register<LobbyUIModel>(Lifetime.Scoped);
            builder.Register<LobbyViewModel>(Lifetime.Scoped);
            builder.Register<QuickJoinPolicy>(Lifetime.Scoped).As<IQuickJoinPolicy>();
            
            // [Refactor]: 방 대기실과 로딩 화면 전용 뷰모델 등록
            builder.Register<RoomWaitingPanelViewModel>(Lifetime.Scoped);
            builder.Register<LoadingPanelViewModel>(Lifetime.Scoped);
            
            // 컴포넌트 뷰 등록 (씬 하이어라키에서 자동 탐색하여 주입하도록 통일)
            builder.RegisterComponentInHierarchy<RoomWaitingPanelView>().AsSelf();
            builder.RegisterComponentInHierarchy<LoadingPanelView>().AsSelf();
            builder.RegisterComponentInHierarchy<RoomPasswordPanelView>().AsSelf();
            builder.RegisterComponentInHierarchy<LobbyUIView>().AsSelf();
            builder.RegisterComponentInHierarchy<SplashPanelView>().AsSelf();
            builder.RegisterComponentInHierarchy<SettingsView>().AsSelf();
            // Factory 등록은 수동 Inject와 달리 컨테이너의 IDisposable 추적 대상입니다.
            builder.Register<GW_Devpirot.Network.Voice.VoiceSettingsBinding>(resolver =>
                resolver.Resolve<SettingsView>().GetComponentInChildren<GW_Devpirot.Network.Voice.VoiceSettingsBinding>(true), Lifetime.Scoped);

            // [Audio Settings Binding]: 로비 씬 진입 시 전역 GameAudioService에 로비의 GameSettingsManager 연결
            builder.RegisterBuildCallback(resolver =>
            {
                // 기존 등록된 SettingsView 아래의 음성 조립 객체만 주입합니다.
                if (resolver.TryResolve<SettingsView>(out var settingsView) && settingsView != null)
                {
                    var voiceBinding = resolver.Resolve<GW_Devpirot.Network.Voice.VoiceSettingsBinding>();
                    if (voiceBinding != null)
                    {
                        m_voiceBinding = voiceBinding;
                        resolver.Inject(voiceBinding);
                    }
                }
                if (resolver.TryResolve<GameSettingsManager>(out var settingsMgr) &&
                    resolver.TryResolve<GW_Devpirot.Systems.Audio.GameAudioService>(out var audioService))
                {
                    audioService.AttachSettings(settingsMgr);
                }
            });
        }

        /// <summary>[기능]: 씬 종료 시 관리 참조로 음성 구독을 정리하고 기존 오디오 수명을 종료합니다. [작성자]: 윤승종</summary>
        protected override void OnDestroy()
        {
            m_voiceBinding?.Dispose();
            m_voiceBinding = null;
            if (Container != null && Container.TryResolve<GW_Devpirot.Systems.Audio.GameAudioService>(out var audioService))
            {
                audioService.AttachSettings(null);
            }
            base.OnDestroy();
        }
        #endregion
    }
}

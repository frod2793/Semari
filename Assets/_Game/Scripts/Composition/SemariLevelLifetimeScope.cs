using Semari.Adapters.Input;
using Semari.Adapters.Level;
using Semari.Core.Ports;
using Semari.Core.UseCases;
using Semari.Presentation.Level;
using VContainer;
using VContainer.Unity;

namespace Semari.Composition
{
    /// <summary>[기능]: 레벨 수명 상태·동기화·입력·HUD를 Root의 공통 Port에 연결한다. [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: HUD 커서 잠금 요청을 입력 수집기에 연결</summary>
    public sealed class SemariLevelLifetimeScope : LifetimeScope
    {
        private LevelHudViewModel m_hud;
        private LevelNetSync m_sync;
        private SemariInputCollector m_input;
        /// <summary>[기능]: Scoped 상태와 hierarchy 컴포넌트 6개를 등록한다. [작성자]: 윤승종</summary>
        protected override void Configure(IContainerBuilder builder)
        {
            builder.Register<LevelStateBridge>(Lifetime.Scoped).AsSelf().As<ILevelStatePort>();
            builder.Register<LevelSessionUseCase>(Lifetime.Scoped);
            builder.Register<EmojiChannelAdapter>(Lifetime.Scoped).As<IEmojiPort>();
            builder.Register<LevelHudViewModel>(Lifetime.Scoped);
            builder.RegisterComponentInHierarchy<LevelHudView>();
            builder.RegisterComponentInHierarchy<LevelNetSync>();
            builder.RegisterComponentInHierarchy<SemariInputCollector>();
            builder.RegisterBuildCallback(resolver =>
            {
                m_hud = resolver.Resolve<LevelHudViewModel>();
                m_sync = resolver.Resolve<LevelNetSync>();
                m_hud.CameraModeChanged += m_sync.ApplyCameraMode;
                m_sync.InteractionChanged += m_hud.SetInteraction;
                m_input = resolver.Resolve<SemariInputCollector>();
                m_hud.LookCaptureRequested += m_input.SetLookCapture;
                m_hud.PublishCurrent();
            });
        }

        /// <summary>[기능]: 스코프 종료 시 카메라·커서 잠금 이벤트를 해제한다. [작성자]: 윤승종</summary>
        protected override void OnDestroy()
        {
            if (m_hud != null && m_sync != null)
            {
                m_hud.CameraModeChanged -= m_sync.ApplyCameraMode;
                m_sync.InteractionChanged -= m_hud.SetInteraction;
            }
            if (m_hud != null && m_input != null) m_hud.LookCaptureRequested -= m_input.SetLookCapture;
            base.OnDestroy();
        }
    }
}

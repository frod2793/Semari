using Semari.Presentation.Lobby;
using VContainer;
using VContainer.Unity;

namespace Semari.Composition
{
    /// <summary>
    /// [기능]: 로비 씬 스코프(부모 = VContainerSettings의 Root). ViewModel은 Scoped, View는 RegisterComponentInHierarchy (SerializeField 등록 금지).
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SemariLobbyLifetimeScope : LifetimeScope
    {
        /// <summary>
        /// [기능]: 로비 ViewModel·View를 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        protected override void Configure(IContainerBuilder builder)
        {
            builder.Register<LobbyViewModel>(Lifetime.Scoped);
            builder.Register<StageSelectionViewModel>(Lifetime.Scoped);
            builder.RegisterComponentInHierarchy<StageSelectionView>();
            builder.RegisterComponentInHierarchy<LobbyView>();
        }
    }
}

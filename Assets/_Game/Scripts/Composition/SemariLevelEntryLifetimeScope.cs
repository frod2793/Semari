using Semari.Presentation.LevelEntry;
using VContainer;
using VContainer.Unity;

namespace Semari.Composition
{
    /// <summary>
    /// [기능]: 레벨 진입 씬 스코프(부모 = VContainerSettings의 Root).
    ///         ViewModel은 Scoped, View는 RegisterComponentInHierarchy (SerializeField 등록 금지).
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SemariLevelEntryLifetimeScope : LifetimeScope
    {
        /// <summary>
        /// [기능]: 레벨 진입 ViewModel 및 View를 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        protected override void Configure(IContainerBuilder builder)
        {
            builder.Register<LevelEntryViewModel>(Lifetime.Scoped);
            builder.RegisterComponentInHierarchy<LevelEntryView>();
        }
    }
}

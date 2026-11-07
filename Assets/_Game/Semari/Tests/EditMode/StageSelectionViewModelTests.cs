using NUnit.Framework;
using Semari.Core.Domain;
using Semari.Presentation.Lobby;
namespace Semari.Tests.EditMode
{
    public sealed class StageSelectionViewModelTests
    {
        [Test]
        public void CatalogShowsSevenStagesWithOnlyFirstPlayable()
        {
            using (var vm = new StageSelectionViewModel(new FakeLobbyPort(), new FakeLobbyUiPort(), new FakeLocalUiStatePort()))
            {
                Assert.AreEqual(7, vm.Catalog.Stages.Count);
                Assert.IsTrue(vm.Catalog.Stages[0].IsPlayable);
                for (int i = 1; i < 7; i++) Assert.IsFalse(vm.Catalog.Stages[i].IsPlayable);
            }
        }
    }
}

using NUnit.Framework;
using Semari.Core.Domain;
using Semari.Presentation.Lobby;
namespace Semari.Tests.EditMode
{
    public sealed class LoadingOverlayViewModelTests
    {
        [Test]
        public void LocalCompleteDoesNotEndRemoteWaitAndDisposeUnsubscribes()
        {
            var port = new FakeLoadingStatusPort();
            var vm = new LoadingOverlayViewModel(port);
            int count = 0;
            vm.Changed += _ => count++;
            port.Publish(new LoadingStatus(1, 1, 1f, 2, true, false));
            Assert.IsTrue(vm.Current.IsWaiting);
            Assert.AreEqual(2, vm.Current.ReadyCount);
            vm.Dispose();
            port.Publish(new LoadingStatus(1, 1, 1f, 3, false, false));
            Assert.AreEqual(1, count);
        }
    }
}

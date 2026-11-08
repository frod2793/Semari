using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Semari.Adapters.Platform;
using Semari.Core.Ports;

namespace Semari.Tests.EditMode
{
    public sealed class RoomEntryAdapterTests
    {
        [Test]
        public async Task DeniedIsNotReportedAsCopied()
        {
            int cancelled = 0;
            using (var adapter = new RoomEntryAdapter((id, text) => 2, id => 0, id => cancelled++))
            {
                Assert.AreEqual(InviteCopyResult.Denied, await adapter.CopyRoomCodeAsync("ABC", CancellationToken.None));
                Assert.AreEqual(1, cancelled);
            }
        }

        [Test]
        public async Task CancelledBeforeCopyDoesNotBegin()
        {
            int started = 0;
            using (var token = new CancellationTokenSource())
            using (var adapter = new RoomEntryAdapter((id, text) => { started++; return 1; }, id => 1, id => { }))
            {
                token.Cancel();
                Assert.AreEqual(InviteCopyResult.Cancelled, await adapter.CopyRoomCodeAsync("ABC", token.Token));
                Assert.AreEqual(0, started);
            }
        }
    }
}

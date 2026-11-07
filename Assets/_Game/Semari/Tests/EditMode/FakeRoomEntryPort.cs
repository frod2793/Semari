using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;
using Semari.Core.Ports;

namespace Semari.Tests.EditMode
{
    public sealed class FakeRoomEntryPort : IRoomEntryPort
    {
        public RoomEntryRequest Current { get; set; }
        public event Action<RoomEntryRequest> Received;
        public UniTaskCompletionSource<InviteCopyResult> Pending;
        public string GetInviteText(string roomCode) => string.Empty;
        public UniTask<InviteCopyResult> CopyInviteAsync(string roomCode, CancellationToken cancellationToken) => Pending.Task;
        public UniTask<InviteCopyResult> CopyRoomCodeAsync(string roomCode, CancellationToken cancellationToken) => Pending.Task;
        public void Raise(RoomEntryRequest value) => Received?.Invoke(value);
    }
}

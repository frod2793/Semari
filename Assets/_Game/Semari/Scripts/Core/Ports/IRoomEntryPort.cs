using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;

namespace Semari.Core.Ports
{
    public enum InviteCopyResult
    {
        Copied = 1,
        Denied = 2,
        InsecureContext = 3,
        Unsupported = 4,
        Failed = 5,
        Cancelled = 6,
        TimedOut = 7,
        InviteUrlUnavailable = 8
    }

    /// <summary>[기능]: 플랫폼 진입 요청과 비동기 초대 복사 결과를 제공한다. [작성자]: 윤승종</summary>
    public interface IRoomEntryPort
    {
        RoomEntryRequest Current { get; }

        string GetInviteText(string roomCode);
        event Action<RoomEntryRequest> Received;
        UniTask<InviteCopyResult> CopyInviteAsync(string roomCode, CancellationToken cancellationToken);
        UniTask<InviteCopyResult> CopyRoomCodeAsync(string roomCode, CancellationToken cancellationToken);
    }
}

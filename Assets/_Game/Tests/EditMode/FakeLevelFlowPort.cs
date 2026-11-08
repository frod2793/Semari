using System;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;
using Semari.Core.Ports;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: HUD·로비 표시 및 전환 결과를 제어하는 순수 테스트 포트.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class FakeLevelFlowPort : ILevelFlowPort
    {
        public LevelLoadContext CurrentLevelLoad { get; set; }
        public LinkStatus[] Links { get; } = new LinkStatus[4];
        public event Action LinkStatusChanged;
        public int RestartCount;
        public int ReturnCount;
        public SessionResult Result = SessionResult.Success;
        public UniTaskCompletionSource<SessionResult> Pending;
        public Exception Exception;

        public UniTask<SessionResult> RestartLevelAsync()
        {
            RestartCount++;
            return NextResult();
        }

        public UniTask<SessionResult> ReturnToRoomAsync()
        {
            ReturnCount++;
            return NextResult();
        }

        public LinkStatus GetLinkStatus(int playerId) => Links[playerId];
        public void RaiseLinkStatusChanged() => LinkStatusChanged?.Invoke();

        private UniTask<SessionResult> NextResult()
        {
            if (Exception != null) { throw Exception; }
            return Pending != null ? Pending.Task : UniTask.FromResult(Result);
        }
    }

    /// <summary>
    /// [기능]: 레벨 상태 이벤트 및 UseCase 요청을 기록하는 테스트 포트.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class FakeHudLevelStatePort : ILevelStatePort
    {
        public LevelSnapshot Current { get; private set; }
        public event Action<LevelSnapshot> Changed;
        public int RestartCount;
        public int ReturnCount;

        public void Publish(LevelSnapshot snapshot)
        {
            Current = snapshot;
            Changed?.Invoke(snapshot);
        }

        public void RequestRestart() => RestartCount++;
        public void RequestReturnToRoom() => ReturnCount++;
    }
}

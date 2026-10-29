using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;
using Semari.Core.Ports;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: ISessionPort 수제 더블. 다음 결과를 미리 지정하고 호출 횟수를 기록한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class FakeSessionPort : ISessionPort
    {
        #region 테스트 제어 (Test Controls)
        public SessionResult NextResult = SessionResult.Success;
        public UniTaskCompletionSource<SessionResult> PendingStart;
        public Exception StartException;
        public int HostStartCount;
        public int ClientStartCount;
        public int ShutdownCount;
        #endregion

        public event Action<RoomState> RoomChanged;
        public event Action SessionEnded;

        /// <summary>
        /// [기능]: 호스트 시작 호출을 기록하고 지정된 결과(또는 PendingStart·StartException)를 돌려준다.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask<SessionResult> StartHostAsync(string roomCode, CancellationToken cancellationToken)
        {
            HostStartCount++;
            return NextStart();
        }

        /// <summary>
        /// [기능]: 클라이언트 시작 호출을 기록하고 지정된 결과를 돌려준다.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask<SessionResult> StartClientAsync(string roomCode, CancellationToken cancellationToken)
        {
            ClientStartCount++;
            return NextStart();
        }

        /// <summary>
        /// [기능]: 종료 호출을 기록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public UniTask ShutdownAsync()
        {
            ShutdownCount++;
            return UniTask.CompletedTask;
        }

        /// <summary>
        /// [기능]: 테스트에서 RoomChanged를 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void RaiseRoomChanged(RoomState state) => RoomChanged?.Invoke(state);

        /// <summary>
        /// [기능]: 테스트에서 SessionEnded를 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void RaiseSessionEnded() => SessionEnded?.Invoke();

        /// <summary>
        /// [기능]: 지정된 예외 → PendingStart → NextResult 순으로 시작 결과를 만든다.
        /// [작성자]: 윤승종
        /// </summary>
        private UniTask<SessionResult> NextStart()
        {
            if (StartException != null)
            {
                throw StartException;
            }
            return PendingStart != null ? PendingStart.Task : UniTask.FromResult(NextResult);
        }
    }
}

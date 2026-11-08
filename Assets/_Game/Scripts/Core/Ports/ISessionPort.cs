using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;

namespace Semari.Core.Ports
{
    /// <summary>
    /// [기능]: Port 호출의 외부 결과. 취소는 호출자 대기 취소를 뜻하며 원작업 중단을 보장하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum SessionResult
    {
        Success,
        Failed,
        Cancelled,
        RoomCodeCollision
    }

    /// <summary>
    /// [기능]: 네트워크 세션 외부 경계. Adapters가 구현하며 시그니처에 엔진·Fusion 타입을 두지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public interface ISessionPort
    {
        /// <summary>
        /// [기능]: 방 코드로 호스트 세션을 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        UniTask<SessionResult> StartHostAsync(string roomCode, CancellationToken cancellationToken);

        /// <summary>
        /// [기능]: 방 코드로 클라이언트 세션에 참가한다.
        /// [작성자]: 윤승종
        /// </summary>
        UniTask<SessionResult> StartClientAsync(string roomCode, CancellationToken cancellationToken);

        /// <summary>
        /// [기능]: 현재 세션을 종료한다. 자발적 종료는 SessionEnded를 발행하지 않는다.
        /// [작성자]: 윤승종
        /// </summary>
        UniTask ShutdownAsync();

        /// <summary>
        /// [기능]: 성립된 세션의 인원·호스트 여부가 바뀔 때 발행된다.
        /// [작성자]: 윤승종
        /// </summary>
        event Action<RoomState> RoomChanged;

        /// <summary>
        /// [기능]: 성립된 세션이 외부 요인(호스트 이탈·연결 끊김)으로 끝났을 때만 발행된다.
        /// [작성자]: 윤승종
        /// </summary>
        event Action SessionEnded;
    }
}

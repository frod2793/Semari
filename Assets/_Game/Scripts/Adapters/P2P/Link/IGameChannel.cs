using System;
using Semari.Adapters.P2P.Wire;

namespace Semari.Adapters.P2P.Link
{
    /// <summary>
    /// [기능]: P2P 게임 채널에서 수신된 바이너리 메시지를 전달하는 콜백 대리자.
    ///         주의: msg(ReadOnlySpan)는 호출자(폴링 루프) 소유의 일시 버퍼이므로 콜백 반환 이후 참조나 복사 없는 보관을 금지한다.
    /// [작성자]: 윤승종
    /// </summary>
    public delegate void GameMessageHandler(int fromActor, WireChannel ch, ReadOnlySpan<byte> msg);

    /// <summary>
    /// [기능]: Level Scoped 소비자(LevelNetSync, LevelStateBridge 등)가 구독·송신하는 Root P2P 송수신 창구.
    ///         Root는 Scoped 구체 타입을 참조하지 않으며, Scoped 소비자가 생성 시 구독하고 Dispose에서 해제한다.
    /// [작성자]: 윤승종
    /// </summary>
    public interface IGameChannel
    {
        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 현재 로컬 피어가 세션 호스트(권위)인지 여부.
        /// [작성자]: 윤승종
        /// </summary>
        bool IsHost { get; }

        /// <summary>
        /// [기능]: 현재 로컬 피어의 Photon ActorNumber.
        /// [작성자]: 윤승종
        /// </summary>
        int LocalActor { get; }
        #endregion

        #region 이벤트 (Events)
        /// <summary>
        /// [기능]: 원격 피어로부터 DataChannel 메시지를 수신했을 때 발행된다 (콜백 내 버퍼 보관 금지).
        /// [작성자]: 윤승종
        /// </summary>
        event GameMessageHandler MessageReceived;

        /// <summary>
        /// [기능]: attempt별 Welcome 경계에서 피어 준비를 한 번 알린다.
        ///         호스트는 Welcome 송신 직후, 클라이언트는 Welcome 검증 직후 발행하며 Scoped 소비자가 입력 스트림을 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        event Action<int> PeerReady;

        /// <summary>
        /// [기능]: 원격 피어가 이탈하거나 링크가 영구 단절되었을 때 해당 ActorNumber와 함께 발행된다.
        /// [작성자]: 윤승종
        /// </summary>
        event Action<int> PeerLeft;
        #endregion

        #region 메서드 (Methods)
        /// <summary>
        /// [기능]: 지정한 ActorNumber 피어에게 지정 채널로 바이너리 메시지를 전송한다.
        /// [작성자]: 윤승종
        /// </summary>
        bool Send(int actor, WireChannel ch, ReadOnlySpan<byte> msg);

        /// <summary>
        /// [기능]: 연결된 모든 원격 피어에게 지정 채널로 바이너리 메시지를 브로드캐스트한다.
        /// [작성자]: 윤승종
        /// </summary>
        void Broadcast(WireChannel ch, ReadOnlySpan<byte> msg);
        #endregion
    }
}

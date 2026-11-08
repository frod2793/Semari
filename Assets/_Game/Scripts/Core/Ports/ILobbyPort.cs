using System;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;

namespace Semari.Core.Ports
{
    /// <summary>
    /// [기능]: 로비 슬롯·동물·준비·시작 제어를 위한 네트워크 통신 추상화 Port.
    ///         Core는 이 인터페이스만 보며 Photon Fusion을 직접 참조하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public interface ILobbyPort
    {
        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 가장 최근에 수신/확정된 로비 스냅샷.
        /// [작성자]: 윤승종
        /// </summary>
        LobbySnapshot Current { get; }

        /// <summary>
        /// [기능]: 현재 로컬 플레이어의 RawEncoded ID (0이면 None/미참가).
        /// [작성자]: 윤승종
        /// </summary>
        int LocalPlayerId { get; }
        #endregion

        #region 이벤트 (Events)
        /// <summary>
        /// [기능]: 로비 스냅샷이 갱신되었을 때 발행된다.
        /// [작성자]: 윤승종
        /// </summary>
        event Action<LobbySnapshot> LobbyChanged;
        #endregion

        #region 메서드 (Methods)
        /// <summary>
        /// [기능]: 동물 선택을 요청한다 (fire-and-forget, 확정은 LobbyChanged로 반영).
        /// [작성자]: 윤승종
        /// </summary>
        void RequestSelectAnimal(Animal animal);

        /// <summary>
        /// [기능]: 준비 상태 변경을 요청한다 (fire-and-forget, 확정은 LobbyChanged로 반영).
        /// [작성자]: 윤승종
        /// </summary>
        void RequestSetReady(bool isReady);

        /// <summary>
        /// [기능]: 호스트가 레벨 진입 씬으로의 전환을 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        UniTask<SessionResult> StartLevelAsync();
        #endregion
    }
}

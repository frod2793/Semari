using System;
using Semari.Core.Domain;

namespace Semari.Core.Ports
{
    /// <summary>
    /// [기능]: 인게임 레벨 공유 상태 조회 및 재시작·방 복귀 요청을 위한 Port.
    ///         Core·Presentation은 이 인터페이스만 보며 네트워크·엔진 타입을 참조하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public interface ILevelStatePort
    {
        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 가장 최근에 수신/확정된 레벨 상태 스냅샷.
        /// [작성자]: 윤승종
        /// </summary>
        LevelSnapshot Current { get; }
        #endregion

        #region 이벤트 (Events)
        /// <summary>
        /// [기능]: 레벨 상태 스냅샷이 변경되었을 때 발행된다.
        /// [작성자]: 윤승종
        /// </summary>
        event Action<LevelSnapshot> Changed;
        #endregion

        #region 메서드 (Methods)
        /// <summary>
        /// [기능]: 레벨 다시하기를 요청한다 (호스트가 재검증 후 실행).
        /// [작성자]: 윤승종
        /// </summary>
        void RequestRestart();

        /// <summary>
        /// [기능]: 로비 방으로의 복귀를 요청한다 (호스트만 실행).
        /// [작성자]: 윤승종
        /// </summary>
        void RequestReturnToRoom();
        #endregion
    }
}

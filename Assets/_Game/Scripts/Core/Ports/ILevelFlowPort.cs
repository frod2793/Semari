using System;
using Cysharp.Threading.Tasks;
using Semari.Core.Domain;

namespace Semari.Core.Ports
{
    /// <summary>
    /// [기능]: 레벨 재시작·방 복귀·로드 세대 조회 및 피어별 P2P 링크 상태 표시를 위한 외부 경계 Port.
    ///         기존 ILobbyPort 시그니처를 변경하지 않고 분리하여 보존된 Adapter와의 호환성을 유지한다.
    /// [작성자]: 윤승종
    /// </summary>
    public interface ILevelFlowPort
    {
        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 현재 레벨 로드 세대 및 재시작 횟수 컨텍스트(씬 작업 진행 중에는 예정값, 아니면 확정값).
        /// [작성자]: 윤승종
        /// </summary>
        LevelLoadContext CurrentLevelLoad { get; }
        #endregion

        #region 이벤트 (Events)
        /// <summary>
        /// [기능]: 피어별 P2P 링크 연결 상태가 변경되었을 때 발행된다.
        /// [작성자]: 윤승종
        /// </summary>
        event Action LinkStatusChanged;
        #endregion

        #region 메서드 (Methods)
        /// <summary>
        /// [기능]: 현재 레벨을 재시작한다 (단조 발급된 예정 세대·예정 RetryCount+1 → 성공 시 커밋, 실패 시 예정 세대는 폐기하되 번호는 재사용하지 않고 확정 RetryCount는 불변 유지).
        /// [작성자]: 윤승종
        /// </summary>
        UniTask<SessionResult> RestartLevelAsync();

        /// <summary>
        /// [기능]: 레벨에서 로비 방으로 전원 복귀한다 (성공 확정 후에만 로비 단계 및 방 개방 상태를 커밋).
        /// [작성자]: 윤승종
        /// </summary>
        UniTask<SessionResult> ReturnToRoomAsync();

        /// <summary>
        /// [기능]: 지정한 플레이어 ID의 현재 P2P 링크 연결 상태를 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        LinkStatus GetLinkStatus(int playerId);
        #endregion
    }
}

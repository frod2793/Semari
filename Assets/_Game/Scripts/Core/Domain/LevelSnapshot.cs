namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 인게임 레벨 진행 단계.
    /// [작성자]: 윤승종
    /// </summary>
    public enum LevelPhase : byte
    {
        None = 0,
        Loading = 1,
        Playing = 2,
        Cleared = 3,
        Aborted = 4,
        Restarting = 5
    }

    /// <summary>
    /// [기능]: 레벨 중단(`LevelPhase.Aborted`) 사유.
    /// [작성자]: 윤승종
    /// </summary>
    public enum AbortReason : byte
    {
        None = 0,
        PlayerLeft = 1,
        LoadFailed = 2
    }

    /// <summary>
    /// [기능]: 인게임 레벨 공유 상태 스냅샷 DTO. 불변 struct.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 사양서 v0.1 5쪽 장치 상태 DeviceMask 추가
    /// </summary>
    public readonly struct LevelSnapshot
    {
        #region 상수 및 정적 (Constants and Statics)
        public static readonly LevelSnapshot Empty = default;
        #endregion

        #region 필드 (Fields)
        public readonly LevelPhase Phase;
        public readonly bool IsDoorOpen;
        public readonly int KeyHolderPlayerId;
        public readonly byte ExitMask;
        public readonly int RetryCount;
        public readonly AbortReason AbortReason;
        /// <summary>레벨 장치 상태 비트(최대 16개, 비트 = 발판 활성 또는 유리 파손). 장치 없는 레벨은 0.</summary>
        public readonly ushort DeviceMask;
        #endregion

        /// <summary>
        /// [기능]: 레벨 스냅샷의 모든 필드를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public LevelSnapshot(
            LevelPhase phase,
            bool isDoorOpen,
            int keyHolderPlayerId,
            byte exitMask,
            int retryCount,
            AbortReason abortReason,
            ushort deviceMask = 0)
        {
            Phase = phase;
            IsDoorOpen = isDoorOpen;
            KeyHolderPlayerId = keyHolderPlayerId;
            ExitMask = exitMask;
            RetryCount = retryCount;
            AbortReason = abortReason;
            DeviceMask = deviceMask;
        }
    }
}

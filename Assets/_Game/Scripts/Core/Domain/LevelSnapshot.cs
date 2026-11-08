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
            AbortReason abortReason)
        {
            Phase = phase;
            IsDoorOpen = isDoorOpen;
            KeyHolderPlayerId = keyHolderPlayerId;
            ExitMask = exitMask;
            RetryCount = retryCount;
            AbortReason = abortReason;
        }
    }
}

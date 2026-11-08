namespace Semari.Core.Domain
{
    /// <summary>[기능]: 로컬 진행과 호스트의 준비 집계를 전달한다. [작성자]: 윤승종</summary>
    public readonly struct LoadingStatus
    {
        public int Generation { get; }
        public ushort StageId { get; }
        public float LocalProgress { get; }
        public int ReadyCount { get; }
        public bool IsWaiting { get; }
        public bool HasFailed { get; }

        public LoadingStatus(int generation, ushort stageId, float localProgress, int readyCount, bool isWaiting, bool hasFailed)
        {
            Generation = generation;
            StageId = stageId;
            LocalProgress = localProgress;
            ReadyCount = readyCount;
            IsWaiting = isWaiting;
            HasFailed = hasFailed;
        }
    }
}

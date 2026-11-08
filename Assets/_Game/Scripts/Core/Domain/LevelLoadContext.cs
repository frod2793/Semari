namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 세션 수명 동안 유지되는 레벨 로드 세대 및 재시작 횟수 컨텍스트 DTO.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct LevelLoadContext
    {
        #region 필드 (Fields)
        public readonly int Generation;
        public readonly int RetryCount;
        #endregion

        /// <summary>
        /// [기능]: 로드 세대와 재시작 횟수를 초기화한다.
        /// [작성자]: 윤승종
        /// </summary>
        public LevelLoadContext(int generation, int retryCount)
        {
            Generation = generation;
            RetryCount = retryCount;
        }
    }
}

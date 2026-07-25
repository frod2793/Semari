namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 이모지의 다음 표면 부착 횟수와 폭발 여부를 전달합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct EmojiAttachmentLifetimeResult
    {
        /// <summary>
        /// [기능]: 이모지 부착 수명 판정 결과를 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="nextAttachmentCount">이번 충돌을 포함한 누적 부착 횟수</param>
        /// <param name="shouldExplode">최대 부착 횟수 도달 여부</param>
        public EmojiAttachmentLifetimeResult(int nextAttachmentCount, bool shouldExplode)
        {
            NextAttachmentCount = nextAttachmentCount;
            ShouldExplode = shouldExplode;
        }

        public int NextAttachmentCount { get; }
        public bool ShouldExplode { get; }
    }

    /// <summary>
    /// [기능]: 이모지 표면 부착 수명을 계산하는 순수 C# 규칙입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class EmojiAttachmentLifetimeRules
    {
        /// <summary>
        /// [기능]: 다음 유효 표면 부착 횟수와 폭발 여부를 계산합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="currentAttachmentCount">현재까지 완료된 표면 부착 횟수</param>
        /// <param name="configuredMaximum">카드 데이터에 설정된 최대 부착 횟수</param>
        /// <returns>이번 충돌을 반영한 수명 판정 결과</returns>
        public static EmojiAttachmentLifetimeResult ResolveNextAttachment(
            int currentAttachmentCount,
            int configuredMaximum)
        {
            int safeCurrentCount = currentAttachmentCount < 0 ? 0 : currentAttachmentCount;
            int safeMaximum = configuredMaximum < 1 ? 1 : configuredMaximum;
            int nextCount = safeCurrentCount + 1;

            return new EmojiAttachmentLifetimeResult(nextCount, nextCount >= safeMaximum);
        }
    }
}

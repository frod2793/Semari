namespace GW_Devpirot.Systems
{
    public readonly struct BagHudState
    {
        public string WeightText { get; }
        public string SpeedText { get; }
        public float SpeedMultiplier { get; }
        public bool IsSlowed { get; }
        public float FillAmount { get; }
        public bool IsWarning { get; }

        public BagHudState(
            string weightText,
            string speedText,
            float speedMultiplier,
            bool isSlowed,
            float fillAmount,
            bool isWarning)
        {
            WeightText = weightText;
            SpeedText = speedText;
            SpeedMultiplier = speedMultiplier;
            IsSlowed = isSlowed;
            FillAmount = fillAmount;
            IsWarning = isWarning;
        }

        public static BagHudState Create(
            IBagCapacityPolicy policy,
            int usedCapacity,
            int maxCapacity,
            float currentWeight = 0f,
            float maxWeight = 0f)
        {
            float effectiveMaxWeight = maxWeight > 0f ? maxWeight : maxCapacity;
            int displayWeight = UnityEngine.Mathf.FloorToInt(currentWeight > 0f ? currentWeight : usedCapacity);
            int displayMaxWeight = UnityEngine.Mathf.FloorToInt(effectiveMaxWeight);
            string weightText = $"무게 {displayWeight} / {displayMaxWeight}";

            float speedMult = policy != null ? policy.CalculateSpeedMultiplier(usedCapacity, maxCapacity) : 1.0f;
            bool isSlowed = speedMult < 0.999f;
            int speedPercent = UnityEngine.Mathf.RoundToInt(speedMult * 100f);
            string speedText = isSlowed ? $"이동 속도 {speedPercent}%" : string.Empty;

            float fill = policy != null ? policy.CalculateUsageRatio(usedCapacity, maxCapacity) : 0f;
            bool warning = policy != null && policy.IsWarning(usedCapacity, maxCapacity);

            return new BagHudState(weightText, speedText, speedMult, isSlowed, fill, warning);
        }
    }

    public readonly struct BagCapacityHudState
    {
        public float FillAmount { get; }
        public bool IsWarning { get; }

        private BagCapacityHudState(float fillAmount, bool isWarning)
        {
            FillAmount = fillAmount;
            IsWarning = isWarning;
        }

        public static BagCapacityHudState Create(
            IBagCapacityPolicy policy,
            int usedCapacity,
            int maxCapacity)
        {
            if (policy == null)
            {
                return new BagCapacityHudState(0.0f, false);
            }

            return new BagCapacityHudState(
                policy.CalculateUsageRatio(usedCapacity, maxCapacity),
                policy.IsWarning(usedCapacity, maxCapacity));
        }
    }

    public interface IBagCapacityPolicy
    {
        float CalculateUsageRatio(int usedCapacity, int maxCapacity);
        float CalculateSpeedMultiplier(int usedCapacity, int maxCapacity);
        bool IsWarning(int usedCapacity, int maxCapacity);
    }

    public sealed class LinearBagCapacityPolicy : IBagCapacityPolicy
    {
        private const float k_MinSpeedMultiplier = 0.6f;
        private const float k_WarningThreshold = 0.8f;

        public float CalculateUsageRatio(int usedCapacity, int maxCapacity)
        {
            if (maxCapacity <= 0) return 1f;
            return UnityEngine.Mathf.Clamp01((float)usedCapacity / maxCapacity);
        }

        public float CalculateSpeedMultiplier(int usedCapacity, int maxCapacity)
        {
            return UnityEngine.Mathf.Lerp(1f, k_MinSpeedMultiplier, CalculateUsageRatio(usedCapacity, maxCapacity));
        }

        public bool IsWarning(int usedCapacity, int maxCapacity)
        {
            return CalculateUsageRatio(usedCapacity, maxCapacity) >= k_WarningThreshold;
        }
    }

    /// <summary>
    /// [기능]: 게임 내 시간 환산과 시간 단서 경고 구간을 계산합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class InGameClockLogic
    {
        /// <summary>
        /// [기능]: 시작 시각과 경과 분을 하루 범위의 총 분으로 정규화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 24시간 순환 계산을 구현했습니다.
        /// </summary>
        public int CalculateTotalMinutes(int startHour, int startMinute, int elapsedMinutes)
        {
            int totalMinutes = (startHour * 60) + startMinute + elapsedMinutes;
            totalMinutes %= 24 * 60;
            return totalMinutes < 0 ? totalMinutes + (24 * 60) : totalMinutes;
        }

        /// <summary>
        /// [기능]: 정규화된 총 분에서 시 값을 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: HUD 시 표시 계산을 구현했습니다.
        /// </summary>
        public int CalculateHour(int totalMinutes)
        {
            return totalMinutes / 60;
        }

        /// <summary>
        /// [기능]: 정규화된 총 분에서 분 값을 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: HUD 분 표시 계산을 구현했습니다.
        /// </summary>
        public int CalculateMinute(int totalMinutes)
        {
            return totalMinutes % 60;
        }

        /// <summary>
        /// [기능]: 시간 단서 목표가 현재 게임 시각 기준 30분 이내인지 계산합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 붉은 점멸 경고 구간 판정을 구현했습니다.
        /// </summary>
        public bool IsWarningActive(int elapsedGameMinutes, int targetRealSeconds)
        {
            if (targetRealSeconds < 0)
            {
                return false;
            }

            int targetGameMinutes = (targetRealSeconds + 1) / 2;
            int remainingGameMinutes = targetGameMinutes - elapsedGameMinutes;
            return remainingGameMinutes >= 0 && remainingGameMinutes <= 30;
        }
    }

    /// <summary>
    /// [기능]: 플레이어별 최근 이모지 사용 내역을 고정 크기 버퍼에 최신순으로 보관합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class EmojiFeedHistory
    {
        #region 내부 필드 (Private Fields)
        private readonly int[] m_playerRawIds;
        private readonly int[] m_emojiCounts;
        private readonly int[,] m_itemIds;
        private int m_count;
        #endregion

        #region 프로퍼티 (Properties)
        public int Count => m_count;
        public int PlayerCapacity => m_playerRawIds.Length;
        public int EmojiCapacity => m_itemIds.GetLength(1);
        #endregion

        #region 초기화 (Initialization)
        /// <summary>
        /// [기능]: 지정한 플레이어 수와 플레이어별 이모지 수로 히스토리를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 사용자별 최근 이모지를 묶는 고정 버퍼로 확장했습니다.
        /// </summary>
        /// <param name="playerCapacity">표시할 최대 플레이어 수입니다.</param>
        /// <param name="emojiCapacity">플레이어별 표시할 최대 이모지 수입니다.</param>
        public EmojiFeedHistory(int playerCapacity, int emojiCapacity)
        {
            int validPlayerCapacity = playerCapacity > 0 ? playerCapacity : 1;
            int validEmojiCapacity = emojiCapacity > 0 ? emojiCapacity : 1;
            m_playerRawIds = new int[validPlayerCapacity];
            m_emojiCounts = new int[validPlayerCapacity];
            m_itemIds = new int[validPlayerCapacity, validEmojiCapacity];
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 플레이어의 최근 이모지를 갱신하고 해당 플레이어 행을 가장 앞으로 이동합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 동일 사용자의 이모지를 한 행에 묶고 최근 사용자 순서를 보존합니다.
        /// </summary>
        /// <param name="playerRawId">이모지를 사용한 플레이어 식별자입니다.</param>
        /// <param name="itemId">사용한 이모지 카드 아이템 식별자입니다.</param>
        public void Add(int playerRawId, int itemId)
        {
            int playerIndex = FindPlayerIndex(playerRawId);
            if (playerIndex < 0)
            {
                playerIndex = m_count < m_playerRawIds.Length ? m_count : m_playerRawIds.Length - 1;
                ClearPlayerRow(playerIndex);
                m_playerRawIds[playerIndex] = playerRawId;

                if (m_count < m_playerRawIds.Length)
                {
                    m_count++;
                }
            }

            int lastEmojiIndex = m_emojiCounts[playerIndex] < EmojiCapacity
                ? m_emojiCounts[playerIndex]
                : EmojiCapacity - 1;
            for (int emojiIndex = lastEmojiIndex; emojiIndex > 0; emojiIndex--)
            {
                m_itemIds[playerIndex, emojiIndex] = m_itemIds[playerIndex, emojiIndex - 1];
            }

            m_itemIds[playerIndex, 0] = itemId;
            if (m_emojiCounts[playerIndex] < EmojiCapacity)
            {
                m_emojiCounts[playerIndex]++;
            }

            for (int index = playerIndex; index > 0; index--)
            {
                SwapPlayerRows(index, index - 1);
            }
        }

        /// <summary>
        /// [기능]: 최신 사용자 순서에 해당하는 플레이어 식별자를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 사용자별 행을 조회하도록 API를 변경했습니다.
        /// </summary>
        /// <param name="playerIndex">최근 사용자가 0인 행 인덱스입니다.</param>
        /// <returns>플레이어 네트워크 식별자입니다.</returns>
        public int GetPlayerRawId(int playerIndex)
        {
            if (playerIndex < 0 || playerIndex >= m_count)
            {
                return 0;
            }

            return m_playerRawIds[playerIndex];
        }

        /// <summary>
        /// [기능]: 지정한 플레이어 행에 저장된 이모지 수를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 말풍선 내 이미지 슬롯 활성화 수를 제공하도록 추가했습니다.
        /// </summary>
        /// <param name="playerIndex">조회할 플레이어 행 인덱스입니다.</param>
        /// <returns>저장된 이모지 수입니다.</returns>
        public int GetEmojiCount(int playerIndex)
        {
            if (playerIndex < 0 || playerIndex >= m_count)
            {
                return 0;
            }

            return m_emojiCounts[playerIndex];
        }

        /// <summary>
        /// [기능]: 지정한 플레이어의 최근 이모지 아이템 식별자를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 사용자별 이모지 순서를 ViewModel이 조회하도록 추가했습니다.
        /// </summary>
        /// <param name="playerIndex">조회할 플레이어 행 인덱스입니다.</param>
        /// <param name="emojiIndex">최신 이모지가 0인 슬롯 인덱스입니다.</param>
        /// <returns>이모지 카드 아이템 식별자입니다.</returns>
        public int GetItemId(int playerIndex, int emojiIndex)
        {
            if (playerIndex < 0 || playerIndex >= m_count || emojiIndex < 0 || emojiIndex >= m_emojiCounts[playerIndex])
            {
                return 0;
            }

            return m_itemIds[playerIndex, emojiIndex];
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        /// <summary>
        /// [기능]: 플레이어 식별자에 해당하는 행 인덱스를 탐색합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 작은 고정 버퍼를 할당 없이 선형 탐색합니다.
        /// </summary>
        private int FindPlayerIndex(int playerRawId)
        {
            for (int index = 0; index < m_count; index++)
            {
                if (m_playerRawIds[index] == playerRawId)
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>
        /// [기능]: 재사용할 플레이어 행의 데이터를 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 오래된 사용자 행을 안전하게 재사용하도록 추가했습니다.
        /// </summary>
        private void ClearPlayerRow(int playerIndex)
        {
            m_playerRawIds[playerIndex] = 0;
            m_emojiCounts[playerIndex] = 0;
            for (int emojiIndex = 0; emojiIndex < EmojiCapacity; emojiIndex++)
            {
                m_itemIds[playerIndex, emojiIndex] = 0;
            }
        }

        /// <summary>
        /// [기능]: 두 플레이어 행의 식별자와 이모지 버퍼를 교환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 최근 사용자를 최상단으로 이동하기 위한 인플레이스 교환을 구현했습니다.
        /// </summary>
        private void SwapPlayerRows(int firstIndex, int secondIndex)
        {
            int playerRawId = m_playerRawIds[firstIndex];
            m_playerRawIds[firstIndex] = m_playerRawIds[secondIndex];
            m_playerRawIds[secondIndex] = playerRawId;

            int emojiCount = m_emojiCounts[firstIndex];
            m_emojiCounts[firstIndex] = m_emojiCounts[secondIndex];
            m_emojiCounts[secondIndex] = emojiCount;

            for (int emojiIndex = 0; emojiIndex < EmojiCapacity; emojiIndex++)
            {
                int itemId = m_itemIds[firstIndex, emojiIndex];
                m_itemIds[firstIndex, emojiIndex] = m_itemIds[secondIndex, emojiIndex];
                m_itemIds[secondIndex, emojiIndex] = itemId;
            }
        }
        #endregion
    }
}

using System.Collections.Generic;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 미션 분배 전에 활성 플레이어의 준비 완료 여부를 판정합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class MissionDistributionReadiness
    {
        /// <summary>
        /// [기능]: 모든 활성 플레이어만 준비 처리를 완료했는지 판정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 활성 플레이어와 준비 처리자의 집합 일치 규칙을 추가했습니다.
        /// </summary>
        /// <param name="activePlayerIds">현재 활성 상태인 플레이어 식별자 컬렉션입니다.</param>
        /// <param name="readyHandlerIds">준비 처리를 완료한 플레이어 식별자 컬렉션입니다.</param>
        /// <returns>활성 플레이어가 한 명 이상이고 두 식별자 집합이 정확히 같으면 true입니다.</returns>
        public static bool AreAllPlayersReady(
            IReadOnlyCollection<int> activePlayerIds,
            IReadOnlyCollection<int> readyHandlerIds)
        {
            if (activePlayerIds == null || readyHandlerIds == null)
            {
                return false;
            }

            HashSet<int> activePlayers = new HashSet<int>(activePlayerIds);
            HashSet<int> readyHandlers = new HashSet<int>(readyHandlerIds);

            return activePlayers.Count > 0 && activePlayers.SetEquals(readyHandlers);
        }
    }
}

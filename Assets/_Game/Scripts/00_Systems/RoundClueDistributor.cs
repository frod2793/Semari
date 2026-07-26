using System;
using System.Collections.Generic;
using GW_Devpirot.Data;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 세 개의 핵심 단서를 정렬된 플레이어 순서에 따라 결정적으로 분배합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class RoundClueDistributor
    {
        /// <summary>
        /// [기능]: 플레이어별 핵심 단서 목록을 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 핵심 단서의 결정적 분배 규칙을 구현했습니다.
        /// </summary>
        public static IReadOnlyDictionary<int, IReadOnlyList<RoundClueDTO>> Distribute(
            IReadOnlyList<int> playerIds,
            IReadOnlyList<RoundClueDTO> clues)
        {
            if (playerIds == null || playerIds.Count == 0)
            {
                throw new ArgumentException("플레이어가 한 명 이상 필요합니다.", nameof(playerIds));
            }

            if (clues == null || clues.Count < 3)
            {
                throw new ArgumentException("핵심 단서는 세 개 이상이어야 합니다.", nameof(clues));
            }

            var sortedPlayerIds = new List<int>(playerIds);
            sortedPlayerIds.Sort();
            for (int index = 1; index < sortedPlayerIds.Count; index++)
            {
                if (sortedPlayerIds[index - 1] == sortedPlayerIds[index])
                {
                    throw new ArgumentException("플레이어 ID는 중복될 수 없습니다.", nameof(playerIds));
                }
            }

            var result = new Dictionary<int, IReadOnlyList<RoundClueDTO>>(sortedPlayerIds.Count);
            var assignments = new List<RoundClueDTO>[sortedPlayerIds.Count];
            for (int index = 0; index < sortedPlayerIds.Count; index++)
            {
                assignments[index] = new List<RoundClueDTO>();
            }

            for (int index = 0; index < clues.Count; index++)
            {
                int playerIndex = index % sortedPlayerIds.Count;
                assignments[playerIndex].Add(clues[index]);
            }

            for (int index = 0; index < sortedPlayerIds.Count; index++)
            {
                result.Add(sortedPlayerIds[index], assignments[index]);
            }

            return result;
        }
    }
}

using System.Collections.Generic;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 미션 분배 준비가 완료되지 않은 구체적인 원인을 표현합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum MissionDistributionReadinessFailure
    {
        None,
        NoStateAuthority,
        NoActivePlayers,
        PlayerObjectNotReady,
        MissionHandlerMissing,
        MissionHandlerInvalid,
        DuplicateHandler,
        DuplicateAuthority,
        AuthorityMismatch,
        DistributionGenerationFailed
    }

    /// <summary>
    /// [기능]: 미션 분배 전에 활성 플레이어의 준비 완료 여부를 판정합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class MissionDistributionReadiness
    {
        /// <summary>
        /// [기능]: 준비 실패를 이번 호출에서 경고해야 하는지 판정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 자동 틱 로그 중복은 막고 명시적 호출 실패는 항상 진단하도록 정책을 추가했습니다.
        /// </summary>
        /// <param name="previousFailure">직전에 관찰한 준비 실패 원인입니다.</param>
        /// <param name="currentFailure">현재 관찰한 준비 실패 원인입니다.</param>
        /// <param name="isExplicitRequest">공개 콜백을 통한 명시적 요청인지 여부입니다.</param>
        /// <returns>현재 실패가 있고 명시적 요청이거나 실패 원인이 바뀌었으면 true입니다.</returns>
        public static bool ShouldReportFailure(
            MissionDistributionReadinessFailure previousFailure,
            MissionDistributionReadinessFailure currentFailure,
            bool isExplicitRequest)
        {
            return currentFailure != MissionDistributionReadinessFailure.None
                && (isExplicitRequest || previousFailure != currentFailure);
        }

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

        /// <summary>
        /// [기능]: 제공된 집합 버퍼를 재사용하여 모든 활성 플레이어만 준비 처리를 완료했는지 판정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 고빈도 네트워크 틱에서 준비 상태 판정 시 컬렉션 할당이 발생하지 않도록 버퍼 오버로드를 추가했습니다.
        /// </summary>
        /// <param name="activePlayerIds">현재 활성 상태인 플레이어 식별자 컬렉션입니다.</param>
        /// <param name="readyHandlerIds">준비 처리를 완료한 플레이어 식별자 컬렉션입니다.</param>
        /// <param name="activeBuffer">활성 플레이어 집합을 수집할 재사용 버퍼입니다.</param>
        /// <param name="readyBuffer">준비 처리자 집합을 수집할 재사용 버퍼입니다.</param>
        /// <returns>입력과 버퍼가 유효하고 활성 플레이어가 한 명 이상이며 두 식별자 집합이 정확히 같으면 true입니다.</returns>
        public static bool AreAllPlayersReady(
            List<int> activePlayerIds,
            List<int> readyHandlerIds,
            HashSet<int> activeBuffer,
            HashSet<int> readyBuffer)
        {
            if (activePlayerIds == null || readyHandlerIds == null || activeBuffer == null || readyBuffer == null)
            {
                return false;
            }

            activeBuffer.Clear();
            readyBuffer.Clear();

            for (int index = 0; index < activePlayerIds.Count; index++)
            {
                activeBuffer.Add(activePlayerIds[index]);
            }

            for (int index = 0; index < readyHandlerIds.Count; index++)
            {
                readyBuffer.Add(readyHandlerIds[index]);
            }

            return activeBuffer.Count > 0 && activeBuffer.SetEquals(readyBuffer);
        }
    }
}

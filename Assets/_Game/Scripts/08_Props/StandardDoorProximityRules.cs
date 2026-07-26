using System;
using System.Collections.Generic;

namespace GW_Devpirot.Props
{
    /// <summary>
    /// [기능]: 문 근접 판정 및 비트마스크 계산 규칙을 제공하는 순수 C# 정적 유틸리티 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class StandardDoorProximityRules
    {
        /// <summary>
        /// 처리 가능한 최대 문 개수입니다.
        /// </summary>
        public const int MaxDoorCount = 32;

        /// <summary>
        /// 허용되는 최소 문 개방 거리(m)입니다.
        /// </summary>
        public const float MinimumOpenDistance = 0.1f;

        private const string ErrorNullList = "일반문 거리 목록이 필요합니다.";
        private const string ErrorExceedMaxDoorCount = "일반문 설정 수가 최대 지원 수량(32개)을 초과했습니다.";

        /// <summary>
        /// [기능]: 각 문과 가장 가까운 플레이어의 제곱거리 목록을 기반으로 문 개방 비트마스크를 계산합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="nearestPlayerSquaredDistances">문별 가장 가까운 플레이어와의 제곱거리 목록 (null인 경우 미감지)</param>
        /// <param name="openDistance">문 개방 판정 거리 기준</param>
        /// <param name="openMask">계산된 문 개방 비트마스크 (성공 시 비트 연산 결과, 실패 시 0)</param>
        /// <param name="error">오류 발생 시 원인 메시지 (성공 시 string.Empty)</param>
        /// <returns>비트마스크 계산 성공 여부</returns>
        public static bool TryCalculateOpenMask(
            IReadOnlyList<float?> nearestPlayerSquaredDistances,
            float openDistance,
            out uint openMask,
            out string error)
        {
            openMask = 0u;
            error = string.Empty;

            if (nearestPlayerSquaredDistances == null)
            {
                error = ErrorNullList;
                return false;
            }

            int count = nearestPlayerSquaredDistances.Count;
            if (count > MaxDoorCount)
            {
                error = ErrorExceedMaxDoorCount;
                return false;
            }

            float safeDistance = Math.Max(MinimumOpenDistance, openDistance);
            float openDistanceSquared = safeDistance * safeDistance;
            uint calculatedMask = 0u;

            for (int i = 0; i < count; i++)
            {
                float? squaredDistance = nearestPlayerSquaredDistances[i];
                if (squaredDistance.HasValue && squaredDistance.Value <= openDistanceSquared)
                {
                    calculatedMask |= (1u << i);
                }
            }

            openMask = calculatedMask;
            return true;
        }

        /// <summary>
        /// [기능]: 서버 권위 보유 여부 및 비트마스크 변경 여부를 확인하여 네트워크 비트마스크 갱신 쓰기가 필요한지 판정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="hasServerAuthority">서버 권위 보유 여부</param>
        /// <param name="currentMask">현재 설정되어 있는 네트워크 비트마스크</param>
        /// <param name="calculatedMask">새로 계산된 비트마스크</param>
        /// <returns>네트워크 쓰기 수행 필요 여부</returns>
        public static bool ShouldWriteNetworkMask(
            bool hasServerAuthority,
            uint currentMask,
            uint calculatedMask)
        {
            return hasServerAuthority && (currentMask != calculatedMask);
        }
    }
}

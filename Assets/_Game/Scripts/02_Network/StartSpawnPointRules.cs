using System.Collections.Generic;
using UnityEngine;

namespace GW_Devpirot.Network
{
    public static class StartSpawnPointRules
    {
        public static int ResolveIndex(int playerIndex, int pointCount)
        {
            if (playerIndex >= 0 && playerIndex < pointCount)
            {
                return playerIndex;
            }
            return -1;
        }

        public static bool ValidateLayout(
            IReadOnlyList<Vector3> points,
            Vector3 exit,
            float maxExitDistance,
            float minSpacing,
            out string error)
        {
            error = string.Empty;
            if (points == null || points.Count == 0)
            {
                error = "시작 지점이 없습니다.";
                return false;
            }

            for (int i = 0; i < points.Count; i++)
            {
                if (Vector3.Distance(points[i], exit) > maxExitDistance)
                {
                    error = $"시작 지점 [{i}]가 출구로부터 최대 승인 거리({maxExitDistance}m)를 초과합니다.";
                    return false;
                }

                for (int j = i + 1; j < points.Count; j++)
                {
                    if (Vector3.Distance(points[i], points[j]) < minSpacing)
                    {
                        error = $"시작 지점 [{i}]와 [{j}] 사이의 간격이 최소 요구 간격({minSpacing}m) 미만입니다.";
                        return false;
                    }
                }
            }

            return true;
        }
    }
}

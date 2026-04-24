using UnityEngine;

namespace GW_Devpirot.Projectiles
{
    /// <summary>
    /// [기능]: 코너 및 엣지에서의 정밀 벤딩 정보를 계산하는 유틸리티 클래스입니다.
    /// </summary>
    public static class DecalColliderExtensions
    {
        /// <summary>
        /// [기능]: 정확한 충돌 정보를 기반으로 엣지 벤딩(이등분선/삼등분선) 정보를 계산합니다.
        /// </summary>
        public static bool TryGetEdgeBendingInfo(
            Collider targetCollider,
            Vector3 impactPoint,
            Vector3 surfaceNormal,
            Vector3 sampleRight,
            Vector3 sampleUp,
            LayerMask mask,
            out Vector3 bendingNormal,
            out Vector3 worldPositionOffset,
            float angleThreshold = 5.0f)
        {
            bendingNormal = surfaceNormal;
            worldPositionOffset = Vector3.zero;

            if (targetCollider == null) return false;

            float sampleDist = 0.7f;
            Vector3[] sampleDirs = { 
                sampleRight, -sampleRight, sampleUp, -sampleUp, 
                (sampleRight + sampleUp).normalized, (sampleRight - sampleUp).normalized, 
                (-sampleRight + sampleUp).normalized, (-sampleRight - sampleUp).normalized 
            };

            Vector3 bestNeighborNormal = surfaceNormal;
            Vector3 neighborHitPoint = Vector3.zero;
            Vector3 bestEdgeDir = Vector3.zero;
            bool foundEdge = false;
            float maxAngle = 0f;

            foreach (var dir in sampleDirs)
            {
                bool hitDetected = false;
                Vector3 hitP = Vector3.zero, hitN = Vector3.zero;

                // [Concave Check]
                Vector3 concaveOrigin = impactPoint + surfaceNormal * 0.05f;
                if (Physics.Raycast(concaveOrigin, dir, out RaycastHit concaveHit, sampleDist, mask))
                {
                    hitP = concaveHit.point; hitN = concaveHit.normal; hitDetected = true;
                }
                else
                {
                    // [Convex Check]
                    Vector3 convexOrigin = impactPoint + surfaceNormal * 0.05f + dir * sampleDist;
                    Vector3 convexDir = (-surfaceNormal - dir).normalized; 
                    if (Physics.Raycast(convexOrigin, convexDir, out RaycastHit convexHit, sampleDist * 1.5f, mask))
                    {
                        hitP = convexHit.point; hitN = convexHit.normal; hitDetected = true;
                    }
                }

                if (hitDetected)
                {
                    float angle = Vector3.Angle(surfaceNormal, hitN);
                    if (angle > angleThreshold && angle > maxAngle)
                    {
                        maxAngle = angle; bestNeighborNormal = hitN; neighborHitPoint = hitP; bestEdgeDir = dir; foundEdge = true;
                    }
                }
            }

            if (foundEdge)
            {
                float denominator = Vector3.Dot(bestNeighborNormal, bestEdgeDir);
                Vector3 edgePt = (Mathf.Abs(denominator) > 0.001f) 
                    ? impactPoint + bestEdgeDir * (Vector3.Dot(bestNeighborNormal, neighborHitPoint - impactPoint) / denominator)
                    : neighborHitPoint;

                worldPositionOffset = edgePt - impactPoint;
                bendingNormal = Vector3.Slerp(surfaceNormal, bestNeighborNormal, 0.5f).normalized;
                return true;
            }

            return false;
        }
    }
}

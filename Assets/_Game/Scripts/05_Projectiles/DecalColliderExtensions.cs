using UnityEngine;
using DecalCollider.Runtime;

namespace GW_Devpirot.Projectiles
{
    /// <summary>
    /// [기능]: 서드파티 DecalCollider 패키지의 누락된 엣지 벤딩 API를 보완하는 확장 메서드 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class DecalColliderExtensions
    {
        #region 공개 메서드
        
        /// <summary>
        /// [기능]: 현재 데칼의 위치를 기준으로 엣지 벤딩 정보를 계산합니다.
        /// </summary>
        public static bool TryGetEdgeBendingInfo(
            this DecalCollider.Runtime.DecalCollider self, 
            out Vector3 bisectorNormal, 
            out Vector3 positionOffset, 
            float angleThreshold = 25.0f, 
            float cornerOffsetRatio = 0.5f)
        {
            return self.TryGetEdgeBendingInfo(self.transform.position, -self.transform.up, out bisectorNormal, out positionOffset, angleThreshold, cornerOffsetRatio);
        }

        /// <summary>
        /// [기능]: 특정 월드 좌표와 투사 방향을 기준으로 엣지 벤딩 정보를 계산합니다.
        /// </summary>
        public static bool TryGetEdgeBendingInfo(
            this DecalCollider.Runtime.DecalCollider self, 
            Vector3 worldPosition, 
            Vector3 projectionForward, 
            out Vector3 bisectorNormal, 
            out Vector3 positionOffset, 
            float angleThreshold = 5.0f,
            float cornerOffsetRatio = 0.5f)
        {
            bisectorNormal = Vector3.up;
            positionOffset = Vector3.zero;

            if (self == null) return false;

            LayerMask mask = self.wrapMask;

            // 1. 현재 중심점 및 타겟 콜라이더 정보 획득
            if (!Physics.Raycast(worldPosition - projectionForward * 0.2f, projectionForward, out RaycastHit centerHit, 1.0f, mask))
            {
                return false;
            }
            
            Vector3 centerNormal = centerHit.normal;
            Collider targetCollider = centerHit.collider;

            // 2. [Box-Aware] 정육면체(BoxCollider) 수학적 최적화 로직
            if (targetCollider is BoxCollider box)
            {
                // 로컬 좌표계로 변환하여 수학적 모서리 좌표 도출
                Vector3 localHit = box.transform.InverseTransformPoint(centerHit.point);
                Vector3 extents = box.size * 0.5f;
                Vector3 center = box.center;

                // 각 축별 표면(Boundary)까지의 거리 계산
                float distToX = extents.x - Mathf.Abs(localHit.x - center.x);
                float distToY = extents.y - Mathf.Abs(localHit.y - center.y);
                float distToZ = extents.z - Mathf.Abs(localHit.z - center.z);

                // 가장 가까운 두 면(축)을 찾아 모서리 판정
                int primaryAxis = (distToX < distToY && distToX < distToZ) ? 0 : (distToY < distToZ ? 1 : 2);
                int secondaryAxis;
                if (primaryAxis == 0) secondaryAxis = distToY < distToZ ? 1 : 2;
                else if (primaryAxis == 1) secondaryAxis = distToX < distToZ ? 0 : 2;
                else secondaryAxis = distToX < distToY ? 0 : 1;

                // 엣지 감지 임계값 (0.3m 이내면 모서리로 간주)
                if (distToX < 0.3f || distToY < 0.3f || distToZ < 0.3f)
                {
                    // 수학적 엣지 좌표 계산 (로컬)
                    Vector3 localEdge = localHit;
                    localEdge[primaryAxis] = center[primaryAxis] + extents[primaryAxis] * Mathf.Sign(localHit[primaryAxis] - center[primaryAxis]);
                    localEdge[secondaryAxis] = center[secondaryAxis] + extents[secondaryAxis] * Mathf.Sign(localHit[secondaryAxis] - center[secondaryAxis]);

                    // 법선 도출 (로컬 -> 월드)
                    Vector3 localN1 = Vector3.zero; localN1[primaryAxis] = Mathf.Sign(localHit[primaryAxis] - center[primaryAxis]);
                    Vector3 localN2 = Vector3.zero; localN2[secondaryAxis] = Mathf.Sign(localHit[secondaryAxis] - center[secondaryAxis]);
                    
                    Vector3 n1 = box.transform.TransformDirection(localN1);
                    Vector3 n2 = box.transform.TransformDirection(localN2);
                    
                    // 결과 대입
                    Vector3 edgeWorldPoint = box.transform.TransformPoint(localEdge);
                    bisectorNormal = Vector3.Slerp(n1, n2, cornerOffsetRatio).normalized;
                    
                    Vector3 worldOffset = edgeWorldPoint - worldPosition;
                    positionOffset = self.transform.parent != null ? self.transform.parent.InverseTransformVector(worldOffset) : worldOffset;

                    Debug.Log($"[EdgeBending] Box-Aware Success! Edge snapped to mathematical corner.");
                    return true;
                }
            }

            // 3. [Fallback] 일반 레이캐스트 기반 탐색 (곡면/불규칙 메쉬용)
            float sampleDist = 0.7f; 
            Vector3 right = self.transform.right;
            Vector3 up = self.transform.up;

            Vector3[] sampleDirs = { 
                right, -right, up, -up,
                (right + up).normalized, (right - up).normalized, 
                (-right + up).normalized, (-right - up).normalized 
            };

            Vector3 bestNeighborNormal = centerNormal;
            Vector3 neighborHitPoint = Vector3.zero;
            Vector3 edgeDirection = Vector3.zero;
            bool foundEdge = false;
            float maxAngle = 0f;

            foreach (var dir in sampleDirs)
            {
                Vector3 hitP = Vector3.zero;
                Vector3 hitN = Vector3.zero;
                bool hitDetected = false;

                if (Physics.Raycast(worldPosition + centerNormal * 0.05f, dir, out RaycastHit concaveHit, sampleDist, mask))
                {
                    hitP = concaveHit.point;
                    hitN = concaveHit.normal;
                    hitDetected = true;
                }
                else
                {
                    Vector3 testOrigin = worldPosition + dir * sampleDist - centerNormal * 0.1f;
                    if (Physics.Raycast(testOrigin, -dir, out RaycastHit convexHit, sampleDist, mask))
                    {
                        hitP = convexHit.point;
                        hitN = convexHit.normal;
                        hitDetected = true;
                    }
                }

                if (hitDetected)
                {
                    float angle = Vector3.Angle(centerNormal, hitN);
                    if (angle > angleThreshold && angle > maxAngle)
                    {
                        maxAngle = angle;
                        bestNeighborNormal = hitN;
                        neighborHitPoint = hitP;
                        edgeDirection = dir;
                        foundEdge = true;
                    }
                }
            }

            if (!foundEdge) return false;

            // [Cube-Aware Fallback] (BoxCollider는 아니지만 정육면체 형태인 메쉬 대응)
            if (maxAngle > 75f && maxAngle < 105f)
            {
                centerNormal = SnapToCardinal(centerNormal);
                bestNeighborNormal = SnapToCardinal(bestNeighborNormal);
            }

            // 평면 교차 도출
            float denominator = Vector3.Dot(bestNeighborNormal, edgeDirection);
            Vector3 edgePt;
            if (Mathf.Abs(denominator) > 0.001f)
            {
                float t = Vector3.Dot(bestNeighborNormal, neighborHitPoint - worldPosition) / denominator;
                edgePt = worldPosition + edgeDirection * t;
            }
            else
            {
                edgePt = neighborHitPoint;
            }

            Vector3 worldOff = edgePt - worldPosition;
            positionOffset = self.transform.parent != null ? self.transform.parent.InverseTransformVector(worldOff) : worldOff;
            bisectorNormal = Vector3.Slerp(centerNormal, bestNeighborNormal, cornerOffsetRatio).normalized;

            Debug.Log($"[EdgeBending] Raycast-Aware Success! Angle: {maxAngle:F1}");
            return true;
        }

        /// <summary>
        /// 벡터를 가장 가까운 월드 축 방향(X, Y, Z)으로 정렬합니다.
        /// </summary>
        private static Vector3 SnapToCardinal(Vector3 v)
        {
            float x = Mathf.Abs(v.x);
            float y = Mathf.Abs(v.y);
            float z = Mathf.Abs(v.z);
            if (x > y && x > z) return new Vector3(Mathf.Sign(v.x), 0, 0);
            if (y > x && y > z) return new Vector3(0, Mathf.Sign(v.y), 0);
            return new Vector3(0, 0, Mathf.Sign(v.z));
        }

        #endregion
    }
}

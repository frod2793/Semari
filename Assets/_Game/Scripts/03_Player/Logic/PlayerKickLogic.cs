using Fusion;
using UnityEngine;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어의 발차기 로직을 처리하는 비헤이비어리스(POCO) 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerKickLogic
    {
        #region 내부 필드
        private readonly LayerMask m_kickLayer;
        
        // 발차기 범위 설정
        private const float k_KickRadius = 1.0f;
        private const float k_KickDistance = 1.5f;
        
        // 쿨다운 설정
        private float m_lastKickTime;
        private const float k_KickCooldown = 0.5f;

        // 밀어내기 힘
        private const float k_NormalPushForce = 500f;
        private const float k_StrongPushForce = 1000f;
        #endregion

        #region 초기화
        /// <summary>
        /// [기능]: 생성자를 통해 발차기에 영향을 받을 레이어를 주입받습니다.
        /// </summary>
        /// <param name="kickLayer">밀어낼 수 있는 레이어 마스크</param>
        public PlayerKickLogic(LayerMask kickLayer)
        {
            m_kickLayer = kickLayer;
            m_lastKickTime = -k_KickCooldown; // 즉시 발차기 가능하도록 초기화
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 현재 시점에서 발차기가 가능한지 쿨다운을 검사합니다.
        /// </summary>
        /// <param name="currentTime">현재 시뮬레이션 시간</param>
        /// <returns>발차기 가능 여부</returns>
        public bool CanKick(float currentTime)
        {
            return (currentTime - m_lastKickTime) >= k_KickCooldown;
        }

        /// <summary>
        /// [기능]: 발차기를 실행하여 범위 내의 물리 객체를 밀어냅니다.
        /// </summary>
        /// <param name="origin">발차기 시작 위치 (보통 플레이어의 가슴 높이)</param>
        /// <param name="direction">발차기 방향</param>
        /// <param name="currentTime">현재 시뮬레이션 시간</param>
        /// <param name="runner">네트워크 러너 (물리 씬 접근용)</param>
        /// <param name="playerTransform">플레이어 트랜스폼 (자신 제외용)</param>
        /// <param name="isStrongKick">강력 발차기 여부</param>
        public void ExecuteKick(Vector3 origin, Vector3 direction, float currentTime, NetworkRunner runner, Transform playerTransform, bool isStrongKick)
        {
            // 쿨다운 갱신
            m_lastKickTime = currentTime;

            // 판정 중심점 계산
            Vector3 hitCenter = origin + direction * k_KickDistance;
            
            // 힘 결정
            float appliedForce = isStrongKick ? k_StrongPushForce : k_NormalPushForce;

            // 오버랩 구체를 위한 배열 (가비지 최소화를 위해 정적 배열 사용을 권장하지만, 임시 구현)
            Collider[] hits = new Collider[10];
            int hitCount = runner.GetPhysicsScene().OverlapSphere(hitCenter, k_KickRadius, hits, m_kickLayer, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = hits[i];
                
                // 자기 자신은 제외
                if (hit != null && hit.transform.root == playerTransform.root) continue;

                if (hit != null)
                {
                    Rigidbody rb = hit.attachedRigidbody;
                    if (rb != null && !rb.isKinematic)
                    {
                        // 수평 방향으로만 힘 적용
                        Vector3 pushDirection = direction;
                        pushDirection.y = 0; // 수직 힘 제거
                        pushDirection.Normalize();

                        // 약간의 띄우는 힘 추가 (원한다면)
                        pushDirection += Vector3.up * 0.2f;

                        // 힘 적용
                        rb.AddForce(pushDirection * appliedForce, ForceMode.Impulse);
                    }
                }
            }
        }
        #endregion
    }
}

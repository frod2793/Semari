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

        // 발차기 설정 (생성 시 주입됨)
        private readonly float m_normalPushForce;
        private readonly float m_strongPushForce;
        private readonly float m_normalDamage;
        private readonly float m_strongDamage;

        // 발차기 범위 설정 (필요 시 주입 가능하도록 확장성 유지)
        private const float k_KickRadius = 1.0f;
        private const float k_KickDistance = 1.5f;
        
        // 쿨다운 설정
        private float m_lastKickTime;
        private const float k_KickCooldown = 0.5f;
        private readonly Collider[] m_hitBuffer = new Collider[10];
        private readonly Transform[] m_processedRootsBuffer = new Transform[10];
        #endregion

        #region 초기화
        /// <summary>
        /// [기능]: 생성자를 통해 발차기에 영향을 받을 레이어와 물리 수치를 주입받습니다.
        /// </summary>
        public PlayerKickLogic(LayerMask kickLayer, float normalForce, float strongForce, float normalDamage, float strongDamage)
        {
            m_kickLayer = kickLayer;
            m_normalPushForce = normalForce;
            m_strongPushForce = strongForce;
            m_normalDamage = normalDamage;
            m_strongDamage = strongDamage;
            m_lastKickTime = -k_KickCooldown; 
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
        /// [기능]: 발차기를 실행하여 범위 내의 물리 객체를 밀어내거나 파괴 가능한 오브젝트에 피해를 입힙니다.
        /// </summary>
        /// <param name="origin">발차기 시작 위치 (보통 플레이어의 가슴 높이)</param>
        /// <param name="direction">발차기 방향</param>
        /// <param name="currentTime">현재 시뮬레이션 시간</param>
        /// <param name="runner">네트워크 러너 (물리 씬 접근용)</param>
        /// <param name="playerTransform">플레이어 트랜스폼 (자신 제외용)</param>
        /// <param name="isStrongKick">강력 발차기 여부</param>
        /// <returns>적용된 고유 타겟 수 (int)를 반환합니다.</returns>
        public int ExecuteKick(Vector3 origin, Vector3 direction, float currentTime, NetworkRunner runner, Transform playerTransform, bool isStrongKick)
        {
            // 쿨다운 갱신
            m_lastKickTime = currentTime;

            Vector3 normalizedDir = direction.normalized;
            if (normalizedDir == Vector3.zero) normalizedDir = Vector3.forward;

            // 판정 중심점 계산
            Vector3 hitCenter = origin + normalizedDir * k_KickDistance;
            
            // 힘 및 피해량 결정 (주입된 값 사용)
            float appliedForce = isStrongKick ? m_strongPushForce : m_normalPushForce;
            float damageAmount = isStrongKick ? m_strongDamage : m_normalDamage;

            int hitCount = runner != null && runner.IsRunning
                ? runner.GetPhysicsScene().OverlapSphere(hitCenter, k_KickRadius, m_hitBuffer, m_kickLayer, QueryTriggerInteraction.Ignore)
                : Physics.OverlapSphereNonAlloc(hitCenter, k_KickRadius, m_hitBuffer, m_kickLayer, QueryTriggerInteraction.Ignore);

            int processedRootCount = 0;
            int processedTargetCount = 0;

            for (int i = 0; i < hitCount; i++)
            {
                Collider hit = m_hitBuffer[i];
                m_hitBuffer[i] = null;
                
                if (hit == null)
                {
                    continue;
                }

                Transform root = hit.transform.root;
                if (playerTransform != null && root == playerTransform.root)
                {
                    continue;
                }

                bool alreadyProcessed = false;
                for (int r = 0; r < processedRootCount; r++)
                {
                    if (m_processedRootsBuffer[r] == root)
                    {
                        alreadyProcessed = true;
                        break;
                    }
                }
                if (alreadyProcessed)
                {
                    continue;
                }

                if (processedRootCount < m_processedRootsBuffer.Length)
                {
                    m_processedRootsBuffer[processedRootCount++] = root;
                }

                processedTargetCount++;

                // 1. 물리적 충격 적용 (Rigidbody 또는 CharacterController 기반 플레이어)
                Rigidbody rb = hit.attachedRigidbody;
                if (rb != null && !rb.isKinematic)
                {
                    // 수평 방향으로만 힘 적용
                    Vector3 pushDirection = normalizedDir;
                    pushDirection.y = 0; 
                    if (pushDirection.sqrMagnitude > 0.001f)
                    {
                        pushDirection.Normalize();
                    }
                    else
                    {
                        pushDirection = Vector3.forward;
                    }

                    // 약간의 띄우는 힘 추가
                    pushDirection += Vector3.up * 0.2f;

                    // 힘 적용 (질량 고려)
                    rb.AddForce(pushDirection * appliedForce, ForceMode.Impulse);
                }
                else
                {
                    SimpleNetworkPlayerController targetPlayer = hit.GetComponentInParent<SimpleNetworkPlayerController>();
                    if (targetPlayer != null && (playerTransform == null || targetPlayer.transform.root != playerTransform.root))
                    {
                        Vector3 pushDirection = normalizedDir;
                        pushDirection.y = 0;
                        if (pushDirection.sqrMagnitude > 0.001f)
                        {
                            pushDirection.Normalize();
                        }
                        else
                        {
                            pushDirection = Vector3.forward;
                        }

                        pushDirection += Vector3.up * 0.2f;
                        targetPlayer.ApplyKickImpulse(pushDirection * appliedForce);
                    }
                }

                // 2. 파괴 가능한 오브젝트 처리 (IDestructible)
                IDestructible destructible = hit.GetComponentInParent<IDestructible>();
                if (destructible != null)
                {
                    destructible.OnDamage(damageAmount, hit.ClosestPoint(hitCenter), normalizedDir);
                }
            }

            for (int r = 0; r < processedRootCount; r++)
            {
                m_processedRootsBuffer[r] = null;
            }

            return processedTargetCount;
        }
        #endregion
    }
}

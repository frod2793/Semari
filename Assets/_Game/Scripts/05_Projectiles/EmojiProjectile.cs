using UnityEngine;
using Fusion;
using Cysharp.Threading.Tasks;

namespace GW_Devpirot.Projectiles
{
    /// <summary>
    /// [기능]: 이모지 카드의 물리 동작(투척, 부착)을 처리하는 네트워크 객체입니다.
    /// [작성자]: 윤승종
    /// [수정]: AntiGravity (Collision Layer Auto-Fix & Optimization)
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(NetworkTransform))]
    public class EmojiProjectile : NetworkBehaviour
    {
        [Header("물리 설정")]
        [SerializeField] private float m_stickOffset = 0.15f; // 벽에 파고들지 않도록 띄우는 거리 (0.1 -> 0.15로 상향 조정)
        [SerializeField] private LayerMask m_collisionLayer;

        [Networked] private NetworkBool IsStuck { get; set; }

        private Rigidbody m_rb;
        private Collider m_collider;

        // [Optimization] 부착 후 물리 연산 중단
        public override void Spawned()
        {
            m_rb = GetComponent<Rigidbody>();
            m_collider = GetComponent<Collider>();

            // [Fix]: 퓨전 오브젝트 풀링 시 이전 (회수 시점)에 꺼진 콜라이더 복구
            if (m_collider != null)
            {
                m_collider.enabled = true;
            }

            // [Safety] 충돌 레이어가 'Nothing'인 경우 'Everything'으로 강제 설정하여 오동작 방지
            if (m_collisionLayer.value == 0)
            {
                Debug.LogWarning($"[EmojiProjectile] m_collisionLayer가 설정되지 않았습니다(Nothing). 'Everything'으로 임시 설정합니다. 프리팹을 확인해주세요. (Object: {gameObject.name})");
                m_collisionLayer = ~0;
            }

            // [Optimization] 빠른 투사체 터널링 방지
            if (m_rb != null)
            {
                m_rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                m_rb.isKinematic = false; // 풀링 복구 시 물리 상태 초기화
            }

            // 초기 상태 동기화
            if (IsStuck)
            {
                SetStuckState(true);
            }
        }

        public override void FixedUpdateNetwork()
        {
            // 이미 부착된 상태면 물리 연산 생략
            if (IsStuck) return;
        }

        public override void Render()
        {
            // [Fix]: IsStuck 상태 변화를 모든 클라이언트의 물리 엔진에 실시간으로 반영
            // (FixedUpdateNetwork은 시뮬레이션 용이지만, isKinematic은 렌더링 시각 동기화를 위해서도 중요)
            if (m_rb != null && m_rb.isKinematic != IsStuck)
            {
                SetStuckState(IsStuck);
                
                if (IsStuck)
                {
                    Debug.Log($"[EmojiProjectile] 시각적 부착상태 동기화: {gameObject.name}");
                }
            }
        }
        
        // [Note] Fusion에서 물리 충돌은 FixedUpdateNetwork 내에서 처리하거나, 
        // 일반 Unity OnCollisionEnter를 사용하되 StateAuthority 확인이 필요함.
        private void OnCollisionEnter(Collision collision)
        {
            if (!HasStateAuthority || IsStuck) return;

            // [Filter 1] 플레이어 자신 또는 다른 플레이어 무시
            if (collision.gameObject.CompareTag("Player")) return;

            // [Filter 2] 트리거 콜라이더 무시 (공중에 배치된 보이지 않는 트리거 방지)
            if (collision.collider.isTrigger) return;

            // [Filter 3] 충돌 레이어 확인
            // LayerMask 연산: (1 << layer)가 마스크에 포함되는지 확인
            if (((1 << collision.gameObject.layer) & m_collisionLayer) == 0) return;

            Debug.Log($"[EmojiProjectile] 충돌 감지! 대상: {collision.gameObject.name} (Layer: {collision.gameObject.layer})");

            // 부착 처리
            IsStuck = true;

            // 위치 및 회전 보정 (전단지 스타일)
            if (collision.contactCount > 0)
            {
                ContactPoint contact = collision.contacts[0];
                Vector3 surfaceNormal = contact.normal;

                // [Action] 위치 설정 (표면 법선 방향으로 약간 띄움)
                transform.position = contact.point + (surfaceNormal * m_stickOffset);

                // [Action] 회전 설정 (전단지 스타일 고도화 정렬)
                // 카드의 넓은 면(로컬 Y축)이 표면 법선을 향하도록 설정
                
                // 1. 표면 법선에 맞춰서 눕히기 (로컬 Y축이 법선 방향을 보게 함)
                // FromToRotation을 사용하여 현재 로컬 Up(Y)을 법선 방향으로 회전시킴
                Quaternion surfaceRotation = Quaternion.FromToRotation(Vector3.up, surfaceNormal);

                // 2. 상단 방향(Z축) 정렬
                Vector3 targetUp;
                if (Mathf.Abs(Vector3.Dot(surfaceNormal, Vector3.up)) < 0.8f) // 벽면인 경우
                {
                    // 벽면에서는 세계의 Up 방향을 카드의 상단(Z) 목표로 설정
                    targetUp = Vector3.up;
                }
                else // 바닥이나 천장인 경우
                {
                    // 투척 방향의 전방을 유지
                    targetUp = transform.forward;
                }

                // 법선에 수직인 평면상으로 targetUp을 투영하여 최종 상단 벡터 계산 (Z축이 위를 보게 함)
                Vector3 finalUp = Vector3.ProjectOnPlane(targetUp, surfaceNormal).normalized;
                if (finalUp == Vector3.zero) finalUp = Vector3.forward;

                // LookAt 스타일로 최종 회전 결정 (Forward는 법선에 수직인 finalUp, Up은 법선 자체)
                // 이렇게 하면 로컬 Z가 finalUp을 보고, 로컬 Y가 surfaceNormal(Up 역할)을 보게 됨
                transform.rotation = Quaternion.LookRotation(finalUp, surfaceNormal);
            }
            
            SetStuckState(true);
        }

        private void SetStuckState(bool isStuck)
        {
            if (m_rb == null) m_rb = GetComponent<Rigidbody>();
            
            if (isStuck)
            {
                // [Fix]: kinematic 설정 전에 속도 초기화 (순서 오류 수정 및 경고 해결)
                m_rb.linearVelocity = Vector3.zero;
                m_rb.angularVelocity = Vector3.zero;
                m_rb.isKinematic = true;
            }
            else
            {
                m_rb.isKinematic = false;
            }
        }
    }
}

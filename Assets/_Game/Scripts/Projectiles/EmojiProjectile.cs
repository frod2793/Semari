using UnityEngine;
using Fusion;
using Cysharp.Threading.Tasks;

namespace GW_Devpirot.Projectiles
{
    /// <summary>
    /// [기능]: 이모지 카드의 물리 동작(투척, 부착)을 처리하는 네트워크 객체입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(NetworkTransform))]
    public class EmojiProjectile : NetworkBehaviour
    {
        [Header("물리 설정")]
        [SerializeField] private float m_stickOffset = 0.05f; // 벽에 파고들지 않도록 띄우는 거리
        [SerializeField] private LayerMask m_collisionLayer;

        [Networked] private NetworkBool IsStuck { get; set; }

        private Rigidbody m_rb;
        private Collider m_collider;
        
        // [Optimization] 부착 후 물리 연산 중단
        public override void Spawned()
        {
            m_rb = GetComponent<Rigidbody>();
            m_collider = GetComponent<Collider>();
            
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
            
            // [권한] 서버 또는 StateAuthority가 충돌 처리
            // (Client Prediction을 위해 클라이언트도 로컬 물리 시뮬레이션은 돌지만, 최종 상태는 서버 결정)
            // 여기선 간단하게 Runner.IsServer 체크 또는 시뮬레이션 콜백 활용
        }
        
        // [Note] Fusion에서 물리 충돌은 FixedUpdateNetwork 내에서 처리하거나, 
        // 일반 Unity OnCollisionEnter를 사용하되 StateAuthority 확인이 필요함.
        private void OnCollisionEnter(Collision collision)
        {
            if (!HasStateAuthority || IsStuck) return;

            // [Filter] 충돌 레이어 확인
            if (((1 << collision.gameObject.layer) & m_collisionLayer) == 0) return;

            Debug.Log($"[EmojiProjectile] 충돌 감지! 대상: {collision.gameObject.name}");
            
            // 부착 처리
            IsStuck = true; 
            
            // 위치 보정 (표면 법선 방향으로 약간 띄움)
            ContactPoint contact = collision.contacts[0];
            transform.position = contact.point + (contact.normal * m_stickOffset);
            
            // 회전 정렬 (표면에 평평하게 붙도록)
            // 카드의 앞면(-Z or +Z)이 보이도록 법선 반대 방향을 바라보게 설정
            transform.rotation = Quaternion.LookRotation(-contact.normal);
            
            SetStuckState(true);
        }

        private void SetStuckState(bool isStuck)
        {
            if (m_rb == null) m_rb = GetComponent<Rigidbody>();
            
            if (isStuck)
            {
                m_rb.isKinematic = true;
                m_rb.linearVelocity = Vector3.zero;
                m_rb.angularVelocity = Vector3.zero;
            }
            else
            {
                m_rb.isKinematic = false;
            }
        }
    }
}

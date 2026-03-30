using UnityEngine;
using Fusion;

namespace GW_Devpirot.Props
{
    /// <summary>
    /// [설명]: 상호작용 및 파괴가 가능한 일반 사물 프로토타입 클래스입니다.
    /// IPickable, IDestructible 인터페이스를 구현하며 네트워크 동기화를 지원합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(Rigidbody))]
    public class InteractableProp : NetworkBehaviour, IPickable, IDestructible
    {
        #region 에디터 설정
        [Header("사물 설정")]
        [SerializeField] private float m_maxHealth = 100f;
        [SerializeField] private GameObject m_destroyEffectPrefab;
        [SerializeField] private float m_explosionForce = 4.0f;
        [SerializeField] private float m_explosionRadius = 1.5f;
        #endregion

        #region 내부 상수 및 필드
        [Networked] private float CurrentHealth { get; set; }
        [Networked] public bool IsPicked { get; set; }
        
        [Networked, OnChangedRender(nameof(OnExplodedChanged))] 
        private bool IsExploded { get; set; }
        [Networked] private Vector3 ExplosionPoint { get; set; }
        [Networked] private TickTimer DespawnTimer { get; set; }

        private Rigidbody m_rigidbody;
        private bool m_localExplosionDone = false;
        #endregion

        #region 유니티 생명주기
        public override void Spawned()
        {
            m_rigidbody = GetComponent<Rigidbody>();
            if (HasStateAuthority)
            {
                CurrentHealth = m_maxHealth;
                IsPicked = false;
                IsExploded = false;
            }
        }

        public override void FixedUpdateNetwork()
        {
            // 서버에서만 제거 타이머를 체크합니다.
            if (HasStateAuthority && DespawnTimer.Expired(Runner))
            {
                Runner.Despawn(Object);
            }
        }
        #endregion

        #region IPickable 구현
        public void OnPickedUp(Transform parent)
        {
            if (!HasStateAuthority) return;

            IsPicked = true;
            if (m_rigidbody != null)
            {
                m_rigidbody.isKinematic = true;
                m_rigidbody.useGravity = false;
                m_rigidbody.linearVelocity = Vector3.zero;
                m_rigidbody.angularVelocity = Vector3.zero;
            }

            // 부모 설정은 PlayerInteractionController에서 Transform을 업데이트하므로 
            // 여기서는 물리 상태만 제어합니다.
        }

        public void OnDropped(Vector3 force)
        {
            if (!HasStateAuthority) return;

            IsPicked = false;
            if (m_rigidbody != null)
            {
                m_rigidbody.isKinematic = false;
                m_rigidbody.useGravity = true;
                m_rigidbody.AddForce(force, ForceMode.Impulse);
            }
        }
        #endregion

        #region IDestructible 구현
        public void OnDamage(float amount, Vector3 point, Vector3 direction)
        {
            if (!HasStateAuthority || IsExploded) return;

            CurrentHealth -= amount;
            if (CurrentHealth <= 0)
            {
                // 상태 동기화를 위해 즉시 제거하지 않고 IsExploded를 true로 설정합니다.
                ExplosionPoint = point;
                IsExploded = true;
                
                // 모든 클라이언트가 Render에서 변화를 감지할 시간을 줍니다. (0.2초면 충분)
                DespawnTimer = TickTimer.CreateFromSeconds(Runner, 0.2f);
            }
        }

        /// <summary>
        /// [설명]: IsExploded 속성이 변경될 때 모든 클라이언트에서 실행됩니다. (Fusion 2 OnChangedRender 표준)
        /// </summary>
        private void OnExplodedChanged()
        {
            TryPlayExplosionEffect();
        }

        private void TryPlayExplosionEffect()
        {
            if (m_localExplosionDone || m_destroyEffectPrefab == null) return;
            m_localExplosionDone = true;

            // 이미 자식들이 비활성화 되었거나 파괴 중일 수 있으므로 로컬 렌더러 등을 먼저 숨깁니다.
            foreach (var renderer in GetComponentsInChildren<Renderer>())
            {
                renderer.enabled = false;
            }

            // 파편(Debris) 생성 및 물리 적용
            var effect = Instantiate(m_destroyEffectPrefab, transform.position, transform.rotation);
            effect.transform.localScale = transform.localScale;

            var rigidbodies = effect.GetComponentsInChildren<Rigidbody>();
            foreach (var rb in rigidbodies)
            {
                rb.AddExplosionForce(m_explosionForce, ExplosionPoint, m_explosionRadius, 0f, ForceMode.Impulse);
            }
        }
        #endregion
    }
}

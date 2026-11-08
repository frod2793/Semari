using Semari.Adapters.P2P.Protocol;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 호스트만 이동·NonAlloc 접지·점프를 수행하며 슬롯·동물 입력 권위를 유지한다. [작성자]: 윤승종</summary>
    public sealed class AnimalMotor : MonoBehaviour
    {
        [SerializeField] private AnimalProfile m_profile;
        [SerializeField] private NetEntity m_entity;
        [SerializeField] private CapsuleCollider m_capsule;
        [SerializeField] private GameObject m_pouchVisual;
        private readonly RaycastHit[] m_groundHits = new RaycastHit[16];
        private readonly Collider[] m_pushHits = new Collider[16];
        private Vector3 m_spawnPosition;
        private Quaternion m_spawnRotation;
        private bool m_isRiding;
        public int OwnerActor { get; private set; }
        public int Slot { get; private set; } = -1;
        public Animal Animal => m_profile != null ? m_profile.Animal : Animal.None;
        public AnimalTraits Traits => AnimalCatalog.Get(Animal);
        public NetEntity Entity => m_entity;
        public bool IsRiding => m_isRiding;
        /// <summary>[기능]: 권위와 무관하게 현재 플레이 표현 가능 단계를 읽는다. [작성자]: 윤승종</summary>
        public bool IsPlaying => m_isPlaying;
        public bool CanAct => m_entity != null && m_entity.IsHost && m_isPlaying;
        public float Radius => m_profile.CapsuleRadius;
        public float Height => m_profile.CapsuleHeight;
        public Vector3 MountOffset => m_profile.MountOffset;
        private bool m_isPlaying;

        /// <summary>[기능]: N6 빌더가 프로필·물리·볼주머니 표시를 지정한다. [작성자]: 윤승종</summary>
        public void Configure(AnimalProfile profile, NetEntity entity, CapsuleCollider capsule, GameObject pouchVisual = null)
        {
            m_profile = profile; m_entity = entity; m_capsule = capsule; m_pouchVisual = pouchVisual;
        }

        /// <summary>[기능]: 검증된 로비 슬롯을 동물 인스턴스에 바인딩한다. [작성자]: 윤승종</summary>
        public bool Initialize(int actor, int slot, Animal animal)
        {
            if (actor <= 0 || slot < 0 || slot > 2 || m_profile == null || !m_profile.IsValid || m_profile.Animal != animal || m_entity == null || m_entity.Body == null || m_capsule == null) { return false; }
            OwnerActor = actor; Slot = slot;
            m_entity.Body.mass = m_profile.Mass;
            m_entity.Body.constraints = RigidbodyConstraints.FreezeRotation;
            m_capsule.radius = m_profile.CapsuleRadius; m_capsule.height = m_profile.CapsuleHeight;
            m_capsule.direction = 1;
            m_capsule.center = Vector3.up * (m_profile.CapsuleHeight * 0.5f);
            m_spawnPosition = m_entity.Body.position; m_spawnRotation = m_entity.Body.rotation;
            SetPouchVisible(false);
            return true;
        }

        /// <summary>[기능]: 동물의 레벨 플레이 단계를 지정한다. [작성자]: 윤승종</summary>
        internal void SetPlaying(bool isPlaying) { m_isPlaying = isPlaying; }

        /// <summary>[기능]: 클램프 입력으로 수평 이동·점프·상자 밀기를 한 fixed step 적용한다. [작성자]: 윤승종</summary>
        public void Apply(in ProcessedInputStep input)
        {
            if (!CanAct || m_isRiding || !m_entity.CanSimulate) { return; }
            Vector2 move = Vector2.ClampMagnitude(new Vector2(input.MoveX, input.MoveY), 1);
            Vector3 direction = Quaternion.Euler(0, input.YawDegrees, 0) * new Vector3(move.x, 0, move.y);
            Vector3 velocity = m_entity.Body.linearVelocity;
            velocity.x = direction.x * m_profile.MoveSpeed; velocity.z = direction.z * m_profile.MoveSpeed;
            m_entity.Body.linearVelocity = velocity;
            if (direction.sqrMagnitude > 0.001f) { m_entity.Body.MoveRotation(Quaternion.LookRotation(direction)); }
            if (input.JumpPressed && IsGrounded()) { m_entity.Body.AddForce(Vector3.up * m_profile.JumpImpulse, ForceMode.Impulse); }
            if ((input.HeldFlags & (byte)InputHeldFlags.Push) != 0 && direction.sqrMagnitude > 0.001f) { PushNearby(direction); }
        }

        /// <summary>[기능]: 본인 콜라이더를 제외하고 발 아래 접촉의 위쪽 법선만 접지로 인정한다. [작성자]: 윤승종</summary>
        private bool IsGrounded()
        {
            Vector3 foot = m_entity.Body.position;
            int count = Physics.SphereCastNonAlloc(foot + Vector3.up * (Radius + 0.08f), Radius * 0.9f, Vector3.down, m_groundHits, 0.18f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = m_groundHits[i];
                if (hit.collider != null && hit.collider.attachedRigidbody != m_entity.Body && hit.normal.y >= 0.5f) { return true; }
            }
            return false;
        }

        /// <summary>[기능]: 접촉 거리 내 상자를 Core 능력과 미는 방향으로 검증한다. [작성자]: 윤승종</summary>
        private void PushNearby(Vector3 direction)
        {
            Vector3 center = m_entity.Body.position + Vector3.up * (Height * 0.5f);
            int count = Physics.OverlapCapsuleNonAlloc(center + Vector3.up * (Height * 0.5f - Radius), center - Vector3.up * (Height * 0.5f - Radius), Radius + 0.06f, m_pushHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = m_pushHits[i];
                if (hit == null || hit.attachedRigidbody == m_entity.Body) { continue; }
                PushableBox box = hit.GetComponentInParent<PushableBox>();
                if (box != null) { box.TryPush(this, direction, m_profile.MoveSpeed, hit.ClosestPoint(center)); }
            }
        }

        /// <summary>[기능]: 탑승 중 콜라이더와 동적 물리를 정지한다. [작성자]: 윤승종</summary>
        internal void SetRiding(bool isRiding)
        {
            m_isRiding = isRiding;
            if (m_capsule != null) { m_capsule.enabled = !isRiding; }
            m_entity.SetMounted(isRiding);
        }

        /// <summary>[기능]: 보유 열쇠의 햄스터 볼주머니 프록시를 표시한다. [작성자]: 윤승종</summary>
        internal void SetPouchVisible(bool isVisible)
        {
            if (m_pouchVisual != null) { m_pouchVisual.SetActive(isVisible && Animal == Animal.Hamster); }
        }

        /// <summary>[기능]: 호스트가 스폰 지점으로 즉시 복귀한다. [작성자]: 윤승종</summary>
        public void Respawn()
        {
            if (CanAct) { m_entity.Teleport(m_spawnPosition, m_spawnRotation); }
        }
    }
}

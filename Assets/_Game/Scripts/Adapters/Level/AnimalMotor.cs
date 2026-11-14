using Semari.Adapters.P2P.Protocol;
using Semari.Adapters.P2P.Wire;
using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 호스트만 이동·NonAlloc 접지·점프를 수행하며 슬롯·동물 입력 권위를 유지한다. [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 사양서 v0.1 단계 1 — 가감속·공중 가속, 최고점 기준 점프, 점프 버퍼·유예, 턱 오르기, 40° 경사 제한</summary>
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
        private double m_remountAt;
        internal bool CanRemount => Time.fixedTimeAsDouble >= m_remountAt;

        /// <summary>[기능]: 하차한 탑승자의 모든 운반자에 대한 즉시 재탑승을 억제한다. [작성자]: 윤승종</summary>
        internal void DelayRemount() { m_remountAt = Time.fixedTimeAsDouble + InteractionRules.RemountDelaySeconds; }
        private bool m_isJumpRising;
        private bool m_isGrounded;
        private bool m_isCarrying;
        private Vector3 m_externalVelocity;
        private Vector3 m_appliedExternalVelocity;
        private AnimalMotion.JumpTimers m_jumpTimers;
        private AnimalActionState m_action;
        private float m_kickSeconds = 1, m_punchSeconds = 1;
        public int OwnerActor { get; private set; }
        public int Slot { get; private set; } = -1;
        public Animal Animal => m_profile != null ? m_profile.Animal : Animal.None;
        public AnimalTraits Traits => AnimalCatalog.Get(Animal);
        public NetEntity Entity => m_entity;
        public bool IsRiding => m_isRiding;
        /// <summary>[기능]: 마지막 Apply 스텝에서 구한 접지 여부(40° 이내 면, 점프 상승 중 제외). [작성자]: 윤승종</summary>
        internal bool IsGrounded => m_isGrounded;
        /// <summary>[기능]: 햄스터를 태운 운반자인지 여부. RiderMount가 갱신한다. [작성자]: 윤승종</summary>
        internal bool IsCarrying => m_isCarrying;
        /// <summary>[기능]: 현재 입력·물리 적용 가능 단계를 읽는다. [작성자]: 윤승종</summary>
        public bool IsPlaying => m_isPlaying;
        /// <summary>[기능]: 창 포커스와 독립적인 애니메이션 재생 가능 단계를 읽는다. [작성자]: 윤승종</summary>
        public bool IsPresentationPlaying => m_isPresentationPlaying;
        public bool CanAct => m_entity != null && m_entity.IsHost && m_isPlaying;
        public float Radius => m_profile.CapsuleRadius;
        public float Height => m_profile.CapsuleHeight;
        public Vector3 MountOffset => m_profile.MountOffset;
        private bool m_isPlaying;
        private bool m_isPresentationPlaying;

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
            Animator animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.runtimeAnimatorController != null)
            {
                foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                {
                    if (clip.name.StartsWith("Kick")) { m_kickSeconds = clip.length; }
                    if (clip.name.StartsWith("Punch")) { m_punchSeconds = clip.length; }
                }
            }
            SetPouchVisible(false);
            return true;
        }

        /// <summary>[기능]: 동물의 레벨 플레이 단계를 지정한다. [작성자]: 윤승종</summary>
        internal void SetPlaying(bool isPlaying) { m_isPlaying = isPlaying; m_isPresentationPlaying = isPlaying; if (!isPlaying) { CancelAction(); m_isJumpRising = false; m_jumpTimers.Reset(); } }

        /// <summary>[기능]: 창 포커스와 독립적으로 네트워크 동물 표현 단계를 지정한다. [작성자]: 윤승종</summary>
        internal void SetPresentationPlaying(bool isPlaying) { m_isPresentationPlaying = isPlaying; }

        /// <summary>[기능]: 클램프 입력으로 수평 가감속·점프·턱 오르기·상자 밀기를 한 fixed step 적용한다. [작성자]: 윤승종
        /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 즉시 속도 대입을 AnimalMotion 축별 가감속으로, 임펄스 점프를 최고점 보정 속도 대입과 버퍼·유예로 교체. 운반 중 LevelRules.Loaded* 보정 적용. 장치 외부 속도(바람) 합산. 1인칭(FaceLook)이면 정지 중에도 몸이 시선 yaw를 따름</summary>
        public void Apply(in ProcessedInputStep input)
        {
            if (!CanAct || m_isRiding || !m_entity.CanSimulate) { m_action.Tick(input.HeldFlags, false, Time.fixedTimeAsDouble, m_kickSeconds, m_punchSeconds); CancelAction(); m_isGrounded = false; m_jumpTimers.Reset(); m_externalVelocity = m_appliedExternalVelocity = Vector3.zero; return; }
            float deltaTime = Time.fixedDeltaTime;
            Vector2 move = Vector2.ClampMagnitude(new Vector2(input.MoveX, input.MoveY), 1);
            Vector3 direction = Quaternion.Euler(0, input.YawDegrees, 0) * new Vector3(move.x, 0, move.y);
            bool hasMove = direction.sqrMagnitude > 0.001f;
            Vector3 velocity = m_entity.Body.linearVelocity;
            // 지난 틱의 외부 성분(바람)을 빼고 자기 이동만 가감속한 뒤 이번 틱 외부 성분을 다시 더한다.
            velocity.x -= m_appliedExternalVelocity.x; velocity.z -= m_appliedExternalVelocity.z;
            if (m_isJumpRising && velocity.y <= 0) { m_isJumpRising = false; }
            bool isGrounded = !m_isJumpRising && ProbeGround(); m_isGrounded = isGrounded;
            float maxSpeed = m_isCarrying ? LevelRules.LoadedMaxSpeed(Animal, m_profile.MoveSpeed) : m_profile.MoveSpeed;
            float jumpHeight = m_isCarrying ? LevelRules.LoadedJumpHeight(Animal, m_profile.JumpHeight) : m_profile.JumpHeight;
            float rate = isGrounded ? (hasMove ? m_profile.GroundAcceleration : m_profile.GroundDeceleration) : m_profile.AirAcceleration;
            velocity.x = AnimalMotion.Approach(velocity.x, direction.x * maxSpeed, rate * deltaTime);
            velocity.z = AnimalMotion.Approach(velocity.z, direction.z * maxSpeed, rate * deltaTime);
            if (m_jumpTimers.Tick(input.JumpPressed, isGrounded, deltaTime))
            {
                velocity.y = AnimalMotion.JumpVelocity(-Physics.gravity.y, jumpHeight, deltaTime); m_isJumpRising = true;
            }
            else if (isGrounded && hasMove) { TryStepUp(direction); }
            velocity.x += m_externalVelocity.x; velocity.z += m_externalVelocity.z;
            m_appliedExternalVelocity = m_externalVelocity; m_externalVelocity = Vector3.zero;
            m_entity.Body.linearVelocity = velocity;
            if (LookRules.TryBodyYaw(input.HeldFlags, hasMove, input.YawDegrees, Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg, out float bodyYaw))
            {
                m_entity.Body.MoveRotation(Quaternion.Euler(0, bodyYaw, 0));
            }
            if ((input.HeldFlags & (byte)InputHeldFlags.Push) != 0 && hasMove) { PushNearby(direction); }
            m_action.Tick(input.HeldFlags, AnimalActionRules.CanStart(IsPlaying, isGrounded, IsRiding, m_isJumpRising || input.JumpPressed, input.InteractPressed),
                Time.fixedTimeAsDouble, m_kickSeconds, m_punchSeconds);
            m_entity.SetPresentationFlags(m_action.Flags);
        }

        private void CancelAction() { m_action.Cancel(); if (m_entity != null) { m_entity.SetPresentationFlags(m_action.Flags); } }

        /// <summary>[기능]: 앞쪽 낮은 턱이 프로필 턱 높이 이하이고 위가 비어 있으면 몸체를 턱 위로 올린다. [작성자]: 윤승종</summary>
        private void TryStepUp(Vector3 direction)
        {
            // ponytail: 중심선 레이 1줄만 검사한다. 모서리 끼임이 보이면 캡슐 폭 좌우 레이를 추가한다.
            float step = m_profile.StepHeight;
            if (step <= 0) { return; }
            Vector3 foot = m_entity.Body.position; Vector3 forward = direction.normalized; float reach = Radius + 0.05f;
            if (!Physics.Raycast(foot + Vector3.up * 0.02f, forward, out RaycastHit low, reach, ~0, QueryTriggerInteraction.Ignore)) { return; }
            if (low.rigidbody == m_entity.Body || AnimalMotion.IsWalkable(low.normal.y, AnimalMotion.MaxSlopeDegrees)) { return; }
            if (Physics.Raycast(foot + Vector3.up * (step + 0.02f), forward, reach, ~0, QueryTriggerInteraction.Ignore)) { return; }
            if (!Physics.Raycast(foot + forward * reach + Vector3.up * (step + 0.02f), Vector3.down, out RaycastHit top, step + 0.02f, ~0, QueryTriggerInteraction.Ignore)) { return; }
            float rise = top.point.y - foot.y;
            if (!AnimalMotion.IsWalkable(top.normal.y, AnimalMotion.MaxSlopeDegrees) || !AnimalMotion.CanStepUp(rise, step)) { return; }
            m_entity.Body.position = foot + Vector3.up * (rise + 0.01f);
        }

        /// <summary>[기능]: 본인 콜라이더를 제외하고 발 아래 접촉 중 40° 이내 법선만 접지로 인정한다. [작성자]: 윤승종
        /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 접지 법선 기준을 60°에서 사양 40°로 변경</summary>
        private bool ProbeGround()
        {
            Vector3 foot = m_entity.Body.position;
            int count = Physics.SphereCastNonAlloc(foot + Vector3.up * (Radius + 0.08f), Radius * 0.9f, Vector3.down, m_groundHits, 0.18f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = m_groundHits[i];
                if (hit.collider != null && hit.collider.attachedRigidbody != m_entity.Body && AnimalMotion.IsWalkable(hit.normal.y, AnimalMotion.MaxSlopeDegrees)) { return true; }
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

        /// <summary>[기능]: 호스트 장치(트램폴린·시소)가 지정 최고점까지 튀어 오르도록 수직 속도를 대입한다. [작성자]: 윤승종</summary>
        internal void Launch(float apexHeight)
        {
            if (!CanAct || m_isRiding || !m_entity.CanSimulate || apexHeight <= 0) { return; }
            Vector3 velocity = m_entity.Body.linearVelocity;
            CancelAction();
            velocity.y = AnimalMotion.JumpVelocity(-Physics.gravity.y, apexHeight, Time.fixedDeltaTime);
            m_entity.Body.linearVelocity = velocity;
            m_isJumpRising = true; m_isGrounded = false; m_jumpTimers.Reset();
        }

        /// <summary>[기능]: 호스트 장치(선풍기)가 이번 틱에만 더할 수평 외부 속도를 지정한다. 다음 Apply에서 소모된다. [작성자]: 윤승종</summary>
        internal void SetExternalVelocity(Vector3 velocity) { m_externalVelocity = new Vector3(velocity.x, 0, velocity.z); }

        /// <summary>[기능]: RiderMount가 운반 상태를 알려 태운 고양이 보정(사양서 v0.1 4쪽)을 켜고 끈다. [작성자]: 윤승종</summary>
        internal void SetCarrying(bool isCarrying) { m_isCarrying = isCarrying; }

        /// <summary>[기능]: 탑승 중 콜라이더와 동적 물리를 정지한다. [작성자]: 윤승종</summary>
        internal void SetRiding(bool isRiding)
        {
            if (isRiding) { CancelAction(); }
            m_isRiding = isRiding; m_isJumpRising = false; m_jumpTimers.Reset();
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
            if (CanAct) { CancelAction(); m_entity.Teleport(m_spawnPosition, m_spawnRotation); m_isJumpRising = false; m_jumpTimers.Reset(); }
        }
    }
}

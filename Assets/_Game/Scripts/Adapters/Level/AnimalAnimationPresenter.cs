using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 호스트 물리와 원격 보간의 실제 이동을 읽어 동물 애니메이션만 표현한다. [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 표시 접지 기준을 모터와 같은 40°(AnimalMotion.IsWalkable)로 통일</summary>
    [DisallowMultipleComponent]
    public sealed class AnimalAnimationPresenter : MonoBehaviour
    {
        [SerializeField] private AnimalMotor m_motor;
        [SerializeField] private Animator m_animator;
        [SerializeField] private AnimalProfile m_profile;
        [SerializeField] private CapsuleCollider m_capsule;

        private static readonly int m_speedHash = Animator.StringToHash("Speed");
        private static readonly int m_verticalSpeedHash = Animator.StringToHash("VerticalSpeed");
        private static readonly int m_groundedHash = Animator.StringToHash("Grounded");
        private static readonly int m_ridingHash = Animator.StringToHash("IsRiding");
        private static readonly int m_idleStateHash = Animator.StringToHash("Base Layer.Idle");
        private static readonly int m_fallingStateHash = Animator.StringToHash("Base Layer.Falling");
        private readonly RaycastHit[] m_groundHits = new RaycastHit[16];
        private static readonly int m_crawlHash = Animator.StringToHash("Crawl");
        private static readonly int m_kickStateHash = Animator.StringToHash("Base Layer.Kick");
        private static readonly int m_punchStateHash = Animator.StringToHash("Base Layer.Punch");
        private byte m_actionFlags;
        private Rigidbody m_body;
        private Vector3 m_lastPosition;
        private float m_verticalSpeed;
        private float m_stillTime;
        private float m_groundCandidateTime;
        private bool m_grounded = true;
        private bool m_groundCandidate = true;
        private bool m_hasObservation;
        private bool m_wasRiding;
        private bool m_wasPlaying;
        private bool m_hasReportedMissingReferences;

        /// <summary>[기능]: 에셋 빌더가 표현에 필요한 기존 컴포넌트와 새 Animator를 연결한다. [작성자]: 윤승종</summary>
        public void Configure(AnimalMotor motor, Animator animator, AnimalProfile profile, CapsuleCollider capsule)
        {
            m_motor = motor;
            m_animator = animator;
            m_profile = profile;
            m_capsule = capsule;
            m_body = null;
            m_hasObservation = false;
            m_hasReportedMissingReferences = false;
        }

        /// <summary>[기능]: 재활성화 전 위치를 다음 이동으로 해석하지 않도록 관측 상태를 초기화한다. [작성자]: 윤승종</summary>
        private void OnEnable()
        {
            m_hasObservation = false;
            m_wasPlaying = false;
            m_wasRiding = false;
        }

        /// <summary>[기능]: 네트워크 Update의 보간 뒤 실제 위치 변화와 발밑 접촉을 Animator에 전달한다. [작성자]: 윤승종
        /// [수정 날짜]: 2026-11-13 [마지막 수정 작성자]: 윤승종 [수정 내용]: 호스트 Interpolate 시 물리 위치 대신 보간 Transform 위치로 속도 관측 — 고프레임 Speed 과소 수정</summary>
        private void LateUpdate()
        {
            if (!TryResolveReferences())
            {
                return;
            }

            Vector3 position = m_body.transform.position;
            bool isPlaying = m_motor.IsPresentationPlaying;
            bool isRiding = m_motor.IsRiding;
            m_animator.speed = isPlaying ? 1 : 0;
            m_animator.SetBool(m_ridingHash, isRiding);
            if (!isPlaying)
            {
                m_lastPosition = position;
                m_hasObservation = false;
                m_wasPlaying = false;
                m_wasRiding = isRiding;
                SetMotion(0, 0, 0);
                ApplyAction(0, true);
                return;
            }

            float deltaTime = Time.deltaTime;
            Vector3 delta = position - m_lastPosition;
            float teleportDistance = m_profile.MoveSpeed * deltaTime * 3 + m_profile.CapsuleHeight;
            if (!m_hasObservation || !m_wasPlaying || m_wasRiding != isRiding || deltaTime <= 0 || deltaTime > 0.2f || delta.sqrMagnitude > teleportDistance * teleportDistance)
            {
                ResetObservation(position, isRiding);
                ApplyAction(isRiding ? (byte)0 : m_motor.Entity.PresentationFlags, true);
                return;
            }

            m_lastPosition = position;
            ApplyAction(isRiding ? (byte)0 : m_motor.Entity.PresentationFlags, false);
            if (isRiding)
            {
                SetMotion(0, 0, 0);
                return;
            }

            float horizontalDistanceSquared = delta.x * delta.x + delta.z * delta.z;
            m_stillTime = horizontalDistanceSquared < 0.00000001f ? m_stillTime + deltaTime : 0;
            float speed = Mathf.Clamp01(Mathf.Sqrt(horizontalDistanceSquared) / (deltaTime * m_profile.MoveSpeed));
            // FixedUpdate 사이의 정지 프레임을 상승 종료로 오해하지 않도록 표시 수직 속도를 평활화한다.
            m_verticalSpeed = Mathf.Lerp(m_verticalSpeed, delta.y / deltaTime, 1 - Mathf.Exp(-deltaTime / 0.06f));
            StabilizeGrounded(ReadGrounded(position), deltaTime);
            SetMotion(m_stillTime >= 0.08f ? 0 : speed, m_verticalSpeed, m_stillTime >= 0.08f ? 0 : deltaTime);
        }

        // 스냅숏은 이벤트 순번을 포함해 같은 발차기의 반복 수신으로 재시작하지 않는다.
        private void ApplyAction(byte flags, bool force)
        {
            if (!force && flags == m_actionFlags) { return; }
            AnimalActionKind previous = AnimalActionRules.Kind(m_actionFlags);
            AnimalActionKind kind = AnimalActionRules.Kind(flags);
            m_actionFlags = flags;
            m_animator.SetBool(m_crawlHash, kind == AnimalActionKind.Crawl);
            if (kind == AnimalActionKind.Kick || kind == AnimalActionKind.Punch)
            { m_animator.Play(kind == AnimalActionKind.Kick ? m_kickStateHash : m_punchStateHash, 0, 0); }
            else if (previous == AnimalActionKind.Kick || previous == AnimalActionKind.Punch)
            { m_animator.Play(m_grounded ? m_idleStateHash : m_fallingStateHash, 0, 0); }
        }

        /// <summary>[기능]: 직렬화 또는 초기화가 아직 끝나지 않은 참조를 안전하게 확인한다. [작성자]: 윤승종</summary>
        private bool TryResolveReferences()
        {
            if (m_motor != null && m_motor.Entity != null && m_body == null)
            {
                m_body = m_motor.Entity.Body;
            }

            if (m_motor != null && m_animator != null && m_animator.runtimeAnimatorController != null && m_profile != null && m_profile.IsValid && m_capsule != null && m_body != null)
            {
                return true;
            }

            if (!m_hasReportedMissingReferences)
            {
                Debug.LogError("[AnimalAnimationPresenter] 동물 표현 참조가 누락되어 애니메이션 관측을 보류합니다.", this);
                m_hasReportedMissingReferences = true;
            }

            if (m_animator != null)
            {
                m_animator.speed = 0;
            }

            m_hasObservation = false;
            return false;
        }

        /// <summary>[기능]: 스폰·순간이동·재개·탑승 전환에서 속도와 포즈의 관측 기준을 다시 잡는다. [작성자]: 윤승종</summary>
        private void ResetObservation(Vector3 position, bool isRiding)
        {
            m_lastPosition = position;
            m_verticalSpeed = 0;
            m_stillTime = 0;
            m_groundCandidateTime = 0;
            m_grounded = isRiding || ReadGrounded(position);
            m_groundCandidate = m_grounded;
            m_hasObservation = true;
            m_wasPlaying = true;
            m_wasRiding = isRiding;
            m_animator.SetBool(m_groundedHash, m_grounded);
            SetMotion(0, 0, 0);
            if (!isRiding)
            {
                m_animator.Play(m_grounded ? m_idleStateHash : m_fallingStateHash, 0, 0);
            }
        }

        /// <summary>[기능]: 자기 물리 루트와 트리거를 제외하고 기존 Motor와 같은 기준으로 접지를 읽는다. [작성자]: 윤승종</summary>
        private bool ReadGrounded(Vector3 position)
        {
            float radius = m_capsule.radius;
            int count = Physics.SphereCastNonAlloc(position + Vector3.up * (radius + 0.08f), radius * 0.9f, Vector3.down, m_groundHits, 0.18f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = m_groundHits[i];
                if (hit.collider != null && hit.collider.attachedRigidbody != m_body && AnimalMotion.IsWalkable(hit.normal.y, AnimalMotion.MaxSlopeDegrees))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>[기능]: 접지와 비접지가 연속 유지될 때만 상태를 전환하여 지면 떨림을 제거한다. [작성자]: 윤승종</summary>
        private void StabilizeGrounded(bool isGrounded, float deltaTime)
        {
            if (m_groundCandidate != isGrounded)
            {
                m_groundCandidate = isGrounded;
                m_groundCandidateTime = 0;
            }

            m_groundCandidateTime += deltaTime;
            if (m_groundCandidateTime >= 0.06f)
            {
                m_grounded = m_groundCandidate;
            }

            m_animator.SetBool(m_groundedHash, m_grounded);
        }

        /// <summary>[기능]: 캐시한 파라미터 식별자로 표시 속도만 갱신한다. [작성자]: 윤승종</summary>
        private void SetMotion(float speed, float verticalSpeed, float deltaTime)
        {
            if (deltaTime > 0)
            {
                m_animator.SetFloat(m_speedHash, speed, 0.1f, deltaTime);
            }
            else
            {
                m_animator.SetFloat(m_speedHash, speed);
            }

            m_animator.SetFloat(m_verticalSpeedHash, verticalSpeed);
        }

        /// <summary>[기능]: 비활성화 중 애니메이션을 정지하고 재개 때 이전 위치를 버린다. [작성자]: 윤승종</summary>
        private void OnDisable()
        {
            m_hasObservation = false;
            if (m_animator != null)
            {
                m_animator.speed = 0;
            }
        }
    }
}

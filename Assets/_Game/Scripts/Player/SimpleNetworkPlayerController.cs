using Fusion;
using UnityEngine;
using GW_Devpirot.Systems;
using GW_Devpirot.Network;

namespace GW_Devpirot.Player
{
    /// <summary>
/// [기능]: Fusion 네트워크 기반의 플레이어 이동 컨트롤러입니다.
/// CharacterController를 사용하여 이동, 점프, 중력 로직을 제어하며 가변 중력 시스템을 지원합니다.
/// [작성자]: 윤승종
/// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class SimpleNetworkPlayerController : NetworkBehaviour, IGravityObject
    {
        #region 설정 변수 (Inspector)
        [Header("이동 설정")]
        [SerializeField] private float m_moveSpeed = 4.0f;
        [SerializeField] private float m_sprintSpeed = 7.0f;
        [SerializeField] private float m_jumpHeight = 1.0f;
        [SerializeField] private float m_baseGravity = -15.0f;

        [Header("중력 시스템")]
        [Tooltip("중력 계수 (1.0 = 100%, 0 = 무중력)")]
        [Range(0f, 5f)]
        [SerializeField] private float m_initialGravityScale = 1.0f;
        [SerializeField] private bool m_useFixedGravity = false;
        [SerializeField] private float m_fixedGravityValue = -9.81f;
        [SerializeField] private LayerMask m_groundLayer;

        [Header("상호작용")]
        [SerializeField] private float m_pushPower = 2.0f;

        [Header("컴포넌트 참조")]
        [SerializeField] private NetworkCharacterBridge m_networkBridge;
        #endregion

        #region 내부 변수
        private CharacterController m_controller;
        private Animator m_animator;
        private GlobalPhysicsManager m_physicsManager;
        private PlayerMovementLogic m_movementLogic;
        
        private LayerMask m_finalGroundMask;
        #endregion

        #region 상수
        private const float k_RotationThreshold = 0.01f;
        private const float k_AnimDampingTime = 0.15f;
        #endregion

        #region 네트워크 프로퍼티
        [Networked] private Vector3 Velocity { get; set; }
        [Networked] private NetworkBool IsGrounded { get; set; }
        [Networked] public float GravityScale { get; set; }
        [Networked] private NetworkButtons m_prevButtons { get; set; }
        #endregion

        #region 애니메이션 ID
        private int m_animIDSpeed;
        private int m_animIDGrounded;
        private int m_animIDJump;
        private int m_animIDFreeFall;
        private int m_animIDMotionSpeed;
        #endregion

        #region IGravityObject 인터페이스 구현
        public bool UseFixedGravity => m_useFixedGravity;
        public float FixedGravityValue => m_fixedGravityValue;
        public float CurrentGravity { get; private set; }
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            m_controller = GetComponent<CharacterController>();
            m_animator = GetComponentInChildren<Animator>();
            m_movementLogic = new PlayerMovementLogic();

            if (m_networkBridge == null)
                m_networkBridge = GetComponent<NetworkCharacterBridge>();

            AssignAnimationIDs();
        }

        public override void Spawned()
        {
            if (GlobalPhysicsManager.Instance != null)
                m_physicsManager = GlobalPhysicsManager.Instance;

            m_finalGroundMask = m_groundLayer == 0 ? (LayerMask)1 : m_groundLayer;

            if (HasStateAuthority)
            {
                GravityScale = m_initialGravityScale;
            }
        }
        #endregion

        #region 네트워크 시뮬레이션
        /// <summary>
        /// [기능]: 고정 시간 간격으로 실행되는 네트워크 시뮬레이션 콜백입니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: POCO 기반 이동 로직 연동
        /// </summary>
        public override void FixedUpdateNetwork()
        {
            if (GetInput(out NetworkInputData data))
            {
                ProcessMovement(data);
                m_prevButtons = data.buttons;
            }
        }

        /// <summary>
        /// [기능]: 입력 데이터를 바탕으로 이동 및 물리 로직을 처리합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: PlayerMovementLogic 클래스를 활용하도록 리팩토링
        /// </summary>
        private void ProcessMovement(NetworkInputData data)
        {
            // 1. 회전 처리
            Quaternion lookRotation = Quaternion.Euler(0, data.yaw, 0);
            HandleRotation(data, lookRotation);

            // 2. 물리 계수 업데이트 (GlobalPhysicsManager 연동)
            float currentGravity = m_baseGravity;
            float currentJumpHeight = m_jumpHeight;
            float speedMultiplier = 1.0f;

            if (m_physicsManager != null && m_physicsManager.Object.IsValid)
            {
                currentGravity = m_physicsManager.CurrentGravity;
                currentJumpHeight = m_physicsManager.JumpHeight;
                speedMultiplier = m_physicsManager.GlobalSpeedMultiplier;
            }

            // 3. 중력 값 결정
            if (m_useFixedGravity)
                currentGravity = m_fixedGravityValue;
            else
                currentGravity *= GravityScale;

            CurrentGravity = currentGravity;

            // 4. 이동 속도 결정
            float targetSpeed = data.buttons.IsSet(MyButtons.Sprint) ? m_sprintSpeed : m_moveSpeed;
            targetSpeed *= speedMultiplier;
            if (data.Move == Vector2.zero) targetSpeed = 0.0f;

            // 5. 접지 판정 (Ground Check)
            CheckGrounded();

            // 6. 이동 및 중력 적용
            Vector3 horizontalVelocity = m_movementLogic.CalculateHorizontalVelocity(data.Move, lookRotation, targetSpeed);
            float verticalVelocity = Velocity.y;

            if (IsGrounded && data.buttons.WasPressed(m_prevButtons, MyButtons.Jump))
            {
                // 점프 높이는 캐릭터 키만큼 설정하는 기존 정책 유지
                verticalVelocity = m_movementLogic.CalculateJumpVelocity(m_controller.height, currentGravity);
                IsGrounded = false;
            }
            else
            {
                verticalVelocity = m_movementLogic.ApplyGravity(verticalVelocity, currentGravity, IsGrounded, Runner.DeltaTime);
            }

            // 7. 최종 속도 적용 및 이동
            Vector3 finalVelocity = horizontalVelocity;
            finalVelocity.y = verticalVelocity;
            Velocity = finalVelocity;

            m_controller.Move(finalVelocity * Runner.DeltaTime);
        }

        /// <summary>
        /// [기능]: 입력 Yaw 값 또는 이동 방향에 따라 캐릭터의 배향을 설정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 초기 구현
        /// </summary>
        private void HandleRotation(NetworkInputData data, Quaternion lookRotation)
        {
            if (data.Move.sqrMagnitude > k_RotationThreshold)
            {
                transform.rotation = lookRotation;
            }
            else
            {
                float targetYaw = m_movementLogic.CalculateBodyRotation(transform.rotation.eulerAngles.y, data.yaw);
                transform.rotation = Quaternion.Euler(0, targetYaw, 0);
            }
        }

        /// <summary>
        /// [기능]: CharacterController의 접지 상태와 추가적인 레이캐스트 검사를 통해 접지 여부를 판정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 레이캐스트 기반 정밀 접지 체크 추가
        /// </summary>
        private void CheckGrounded()
        {
            bool grounded = m_controller.isGrounded;
            if (!grounded)
            {
                float radius = m_controller.radius;
                Vector3 spherePos = transform.position + Vector3.down * (radius * 0.2f);
                grounded = Physics.CheckSphere(spherePos, radius * 0.9f, m_finalGroundMask, QueryTriggerInteraction.Ignore);
            }
            IsGrounded = grounded;
        }
        #endregion

        #region 렌더링 및 애니메이션
        /// <summary>
        /// [기능]: 프레임별 렌더링을 처리하며 애니메이터 파라미터를 업데이트합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 애니메이션 블렌딩 최적화
        /// </summary>
        public override void Render()
        {
            if (m_animator == null) return;

            // 평면 속도 계산 (애니메이션 블렌딩용)
            Vector3 flatVel = Velocity;
            flatVel.y = 0;
            float speed = flatVel.magnitude;

            m_animator.SetFloat(m_animIDSpeed, speed, k_AnimDampingTime, Runner.DeltaTime);
            m_animator.SetFloat(m_animIDMotionSpeed, 1.0f);
            m_animator.SetBool(m_animIDGrounded, IsGrounded);
            
            // 공중 상태 추론
            bool isJumping = !IsGrounded && Velocity.y > 0.1f;
            m_animator.SetBool(m_animIDJump, isJumping);
            m_animator.SetBool(m_animIDFreeFall, !IsGrounded && Velocity.y <= 0);
        }

        /// <summary>
        /// [기능]: 애니메이터 파라미터 제어를 위한 해시 ID를 할당합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 초기 구현
        /// </summary>
        private void AssignAnimationIDs()
        {
            m_animIDSpeed = Animator.StringToHash("Speed");
            m_animIDGrounded = Animator.StringToHash("Grounded");
            m_animIDJump = Animator.StringToHash("Jump");
            m_animIDFreeFall = Animator.StringToHash("FreeFall");
            m_animIDMotionSpeed = Animator.StringToHash("MotionSpeed");
        }
        #endregion

        #region 물리 상호작용 및 디버깅
        /// <summary>
        /// [기능]: 캐릭터 컨트롤러가 물리 객체와 충돌했을 때 물리적인 힘을 가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 플레이어 중력 계수에 따른 가변 밀기 힘 적용
        /// </summary>
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            Rigidbody body = hit.collider.attachedRigidbody;
            if (body == null || body.isKinematic) return;
            if (hit.moveDirection.y < -0.3f) return;

            // 중력 계수에 따른 가변 미는 힘 계산
            float finalPushPower = m_movementLogic.CalculatePushPower(m_pushPower, GravityScale);
            Vector3 pushDir = new Vector3(hit.moveDirection.x, 0, hit.moveDirection.z);

            body.AddForce(pushDir * finalPushPower, ForceMode.Impulse);
        }

        private void OnDrawGizmosSelected()
        {
            if (m_controller != null)
            {
                float radius = m_controller.radius;
                Vector3 spherePos = transform.position + Vector3.down * (radius * 0.2f);
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(spherePos, radius * 0.9f);
            }
        }

        /// <summary>
        /// [기능]: 캐릭터의 중력 스케일을 변경합니다. (호스트 권한 필요)
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 기존 'Gravity' 매서드 대체 및 최적화
        /// </summary>
        /// <param name="scale">설정할 중력 배수</param>
        public void SetGravityScale(float scale)
        {
            if (HasStateAuthority)
            {
                GravityScale = scale;
            }
        }
        #endregion
    }
}

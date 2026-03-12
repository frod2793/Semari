using Fusion;
using UnityEngine;
using GW_Devpirot.Systems;
using GW_Devpirot.Network;
using VContainer;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [설명]: Fusion 네트워크 기반의 플레이어 이동 컨트롤러입니다.
    /// CharacterController를 사용하여 이동, 점프, 중력 로직을 제어하며 가변 중력 시스템을 지원합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class SimpleNetworkPlayerController : NetworkBehaviour, IGravityObject
    {
        #region 에디터 설정
        [Header("이동 설정")]
        [Tooltip("[설명]: 기본 이동 속도입니다.")]
        [SerializeField] private float m_moveSpeed = 4.0f;

        [Tooltip("[설명]: 전력질주 시 이동 속도입니다.")]
        [SerializeField] private float m_sprintSpeed = 7.0f;

        [Tooltip("[설명]: 점프 높이입니다.")]
        [SerializeField] private float m_jumpHeight = 1.0f;

        [Tooltip("[설명]: 기본 중력 가속도입니다.")]
        [SerializeField] private float m_baseGravity = -15.0f;

        [Header("중력 시스템")]
        [Tooltip("[설명]: 초기 중력 계수 (1.0 = 100%, 0 = 무중력)입니다.")]
        [Range(0f, 5f)]
        [SerializeField] private float m_initialGravityScale = 1.0f;

        [Tooltip("[설명]: 고정 중력 사용 여부입니다.")]
        [SerializeField] private bool m_useFixedGravity = false;

        [Tooltip("[설명]: 고정 중력 값입니다.")]
        [SerializeField] private float m_fixedGravityValue = -9.81f;

        [Tooltip("[설명]: 바닥 체크를 위한 레이어 마스크입니다.")]
        [SerializeField] private LayerMask m_groundLayer;

        [Header("상호작용")]
        [Tooltip("[설명]: 물리 객체를 밀어낼 때의 힘입니다.")]
        [SerializeField] private float m_pushPower = 2.0f;

        [Header("컴포넌트 참조")]
        [Tooltip("[설명]: 네트워크 캐릭터 브릿지 참조입니다.")]
        [SerializeField] private NetworkCharacterBridge m_networkBridge;

        [Header("발차기 설정")]
        [Tooltip("[설명]: 발차기로 밀어낼 수 있는 레이어입니다.")]
        [SerializeField] private LayerMask m_kickLayer;
        #endregion

        #region 내부 필드
        private CharacterController m_controller;
        private Animator m_animator;
        private GlobalPhysicsManager m_physicsManager;
        private PlayerMovementLogic m_movementLogic;
        private PlayerKickLogic m_kickLogic;
        private LayerMask m_finalGroundMask;

        private int m_animIDSpeed;
        private int m_animIDGrounded;
        private int m_animIDJump;
        private int m_animIDFreeFall;
        private int m_animIDMotionSpeed;
        private int m_animIDCrouch;
        private int m_animIDKick;
        private int m_animIDStrongKick;
        private int m_animIDPickUp;

        private NetworkButtons m_prevButtons;
        private const float k_RotationThreshold = 0.01f;
        private const float k_AnimDampingTime = 0.15f;
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 현재 적용 중인 고정 중력 사용 여부를 반환합니다.
        /// </summary>
        public bool UseFixedGravity => m_useFixedGravity;

        /// <summary>
        /// [설명]: 설정된 고정 중력 값을 반환합니다.
        /// </summary>
        public float FixedGravityValue => m_fixedGravityValue;

        /// <summary>
        /// [설명]: 계산된 현재 중력 값입니다.
        /// </summary>
        public float CurrentGravity { get; private set; }
        #endregion

        #region 네트워크 프로퍼티 및 필드
        /// <summary>
        /// [설명]: 현재 캐릭터의 속도 벡터입니다. 네트워크 동기화됩니다.
        /// </summary>
        [Networked] private Vector3 Velocity { get; set; }

        /// <summary>
        /// [설명]: 캐릭터가 지면에 닿아있는지 여부입니다. 네트워크 동기화됩니다.
        /// </summary>
        [Networked] private NetworkBool IsGrounded { get; set; }

        /// <summary>
        /// [설명]: 캐릭터의 중력 배수입니다. 네트워크 동기화됩니다.
        /// </summary>
        [Networked] public float GravityScale { get; set; }

        /// <summary>
        /// [설명]: 현재 캐릭터가 웅크리고 있는지 여부입니다.
        /// </summary>
        [Networked] public NetworkBool IsCrouching { get; set; }
        #endregion

        # region 내부 로직
        /// <summary>
        /// [설명]: 주입된 의존성이 없는 경우 씬에서 직접 검색하여 할당합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void EnsureDependencies()
        {
            if (m_physicsManager == null)
            {
                m_physicsManager = FindFirstObjectByType<GlobalPhysicsManager>(FindObjectsInactive.Include);
                if (m_physicsManager != null)
                {
                    Debug.Log($"[Player] ({gameObject.name}) GlobalPhysicsManager 수동 할당 성공 (DI 폴백)");
                }
            }
        }
        # endregion

        #region 초기화 및 바인딩 로직
        /// <summary>
        /// [설명]: VContainer를 통한 의존성 주입 메서드입니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="physicsManager">전역 물리 매니저 객체</param>
        [Inject]
        public void Construct(GlobalPhysicsManager physicsManager)
        {
            m_physicsManager = physicsManager;
        }

        /// <summary>
        /// [설명]: 애니메이터 파라미터 ID를 해시화하여 캐싱합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void AssignAnimationIDs()
        {
            m_animIDSpeed = Animator.StringToHash("Speed");
            m_animIDGrounded = Animator.StringToHash("Grounded");
            m_animIDJump = Animator.StringToHash("Jump");
            m_animIDFreeFall = Animator.StringToHash("FreeFall");
            m_animIDMotionSpeed = Animator.StringToHash("MotionSpeed");
            m_animIDCrouch = Animator.StringToHash("Crouch");
            m_animIDKick = Animator.StringToHash("Kick");
            m_animIDStrongKick = Animator.StringToHash("StrongKick");
            m_animIDPickUp = Animator.StringToHash("PickUp");
        }
        #endregion

        #region 유니티 생명주기
        /// <summary>
        /// [설명]: 필요한 컴포넌트 참조를 획득하고 초기 로직을 수행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Awake()
        {
            m_controller = GetComponent<CharacterController>();
            m_animator = GetComponentInChildren<Animator>();
            m_movementLogic = new PlayerMovementLogic();
            m_kickLogic = new PlayerKickLogic(m_kickLayer);

            if (m_networkBridge == null)
            {
                m_networkBridge = GetComponent<NetworkCharacterBridge>();
            }

            AssignAnimationIDs();
        }

        /// <summary>
        /// [설명]: 네트워크 객체가 스폰되었을 때 초기화 로직을 수행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public override void Spawned()
        {
            // 의존성 보장
            EnsureDependencies();

            // [수정]: Default 레이어(0)와 기존 설정 레이어를 모두 포함하도록 보정하여 바닥 파묻힘 방지
            m_finalGroundMask = m_groundLayer | (1 << 0);

            if (HasStateAuthority)
            {
                GravityScale = m_initialGravityScale;
            }
        }
        #endregion

        #region 네트워크 시뮬레이션
        /// <summary>
        /// [설명]: 네트워크 입력 데이터를 받아 이동 처리를 수행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public override void FixedUpdateNetwork()
        {
            // 의존성 보장
            EnsureDependencies();

            if (GetInput(out NetworkInputData data))
            {
                ProcessMovement(data);
                ProcessKick(data);
                m_prevButtons = data.Buttons;
            }
        }

        /// <summary>
        /// [설명]: 입력 데이터에 기초하여 물리 이동 로직을 계산합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="data">네트워크 입력 데이터</param>
        private void ProcessMovement(NetworkInputData data)
        {
            Quaternion lookRotation = Quaternion.Euler(0, data.Yaw, 0);
            HandleRotation(data, lookRotation);

            float currentGravity = m_baseGravity;
            float speedMultiplier = 1.0f;

            // 전역 물리 설정 적용
            if (m_physicsManager != null)
            {
                currentGravity = m_physicsManager.CurrentGravity;
                speedMultiplier = m_physicsManager.GlobalSpeedMultiplier;
            }

            // 개별 고정 중력 또는 스케일 중력 계산
            if (m_useFixedGravity)
            {
                currentGravity = m_fixedGravityValue;
            }
            else
            {
                currentGravity *= GravityScale;
            }

            CurrentGravity = currentGravity;

            // 웅크리기 입력 처리
            HandleCrouch(data);

            // 이동 방향 및 속도 결정
            float targetSpeed = m_movementLogic.CalculateMoveSpeed(m_moveSpeed, data.Buttons.IsSet(MyButtons.Sprint), IsCrouching);
            targetSpeed *= speedMultiplier;
            if (data.Move == Vector2.zero) targetSpeed = 0.0f;

            CheckGrounded();

            Vector3 horizontalVelocity = m_movementLogic.CalculateHorizontalVelocity(data.Move, lookRotation, targetSpeed);
            float verticalVelocity = Velocity.y;

            // 점프 및 중력 처리
            // 웅크리기 중에는 점프 불가
            if (m_controller != null && m_controller.isGrounded && data.Buttons.WasPressed(m_prevButtons, MyButtons.Jump) && !IsCrouching)
            {
                verticalVelocity = m_movementLogic.CalculateJumpVelocity(m_jumpHeight, currentGravity);
                IsGrounded = false;
            }
            else
            {
                verticalVelocity = m_movementLogic.ApplyGravity(verticalVelocity, currentGravity, IsGrounded, Runner.DeltaTime);
            }

            Vector3 finalVelocity = horizontalVelocity;
            finalVelocity.y = verticalVelocity;
            Velocity = finalVelocity;

            if (m_controller != null)
            {
                m_controller.Move(finalVelocity * Runner.DeltaTime);
            }
        }

        /// <summary>
        /// [설명]: 캐릭터 바디의 회전을 처리합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="data">입력 데이터</param>
        /// <param name="lookRotation">바라보는 방향의 회전값</param>
        private void HandleRotation(NetworkInputData data, Quaternion lookRotation)
        {
            if (data.Move.sqrMagnitude > k_RotationThreshold)
            {
                transform.rotation = lookRotation;
            }
            else
            {
                float targetYaw = m_movementLogic.CalculateBodyRotation(transform.rotation.eulerAngles.y, data.Yaw);
                transform.rotation = Quaternion.Euler(0, targetYaw, 0);
            }
        }

        /// <summary>
        /// [설명]: 웅크리기 입력을 처리하고 콜라이더 크기를 조절합니다.
        /// </summary>
        private void HandleCrouch(NetworkInputData data)
        {
            bool wantsToCrouch = data.Buttons.IsSet(MyButtons.Crouch);
            
            // 일어서기 시 머리 위 공간 체크
            if (IsCrouching && !wantsToCrouch)
            {
                if (!CanStandUp())
                {
                    // 공간이 없으면 웅크리기 강제 유지
                    wantsToCrouch = true;
                }
            }

            IsCrouching = wantsToCrouch;

            var (height, center) = m_movementLogic.CalculateCrouchDimensions(IsCrouching);
            if (m_controller != null)
            {
                m_controller.height = height;
                m_controller.center = center;
            }
        }

        private bool CanStandUp()
        {
            float radius = m_controller.radius;
            // 머리 위 공간 체크 (Crouch 시 height=0.9, Stand 시 height=1.8)
            Vector3 crouchTop = transform.position + Vector3.up * 0.9f;
            return !Physics.SphereCast(crouchTop, radius, Vector3.up, out _, 0.9f - radius, m_finalGroundMask);
        }

        /// <summary>
        /// [설명]: 발차기 입력을 처리합니다. (일반/강력 발차기 구분)
        /// </summary>
        private void ProcessKick(NetworkInputData data)
        {
            // 지면이고 웅크리기 중이 아닐 때만 가능
            if (!IsGrounded || IsCrouching || !m_kickLogic.CanKick(Runner.SimulationTime)) return;

            // 강력 발차기 버튼(더블 클릭 결과) 체크
            if (data.Buttons.WasPressed(m_prevButtons, MyButtons.StrongKick))
            {
                Debug.Log("[Player] 강력 발차기(더블 클릭) 실행");
                m_kickLogic.ExecuteKick(transform.position + Vector3.up * 0.5f, transform.forward, Runner.SimulationTime, Runner, transform, true);
                RPC_PlayStrongKickAnimation();
            }
            // 일반 발차기 버튼 체크
            else if (data.Buttons.WasPressed(m_prevButtons, MyButtons.Kick))
            {
                Debug.Log("[Player] 일반 발차기 실행");
                m_kickLogic.ExecuteKick(transform.position + Vector3.up * 0.5f, transform.forward, Runner.SimulationTime, Runner, transform, false);
                RPC_PlayKickAnimation();
            }
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.All)]
        private void RPC_PlayStrongKickAnimation()
        {
            if (m_animator != null)
            {
                m_animator.SetTrigger(m_animIDStrongKick);
            }
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.All)]
        public void RPC_PlayPickUpAnimation()
        {
            if (m_animator != null)
            {
                m_animator.SetTrigger(m_animIDPickUp);
            }
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.All)]
        private void RPC_PlayKickAnimation()
        {
            if (m_animator != null)
            {
                m_animator.SetTrigger(m_animIDKick);
            }
        }

        /// <summary>
        /// [설명]: 지면 충돌 여부를 체크하여 IsGrounded 상태를 업데이트합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void CheckGrounded()
        {
            if (m_controller == null) return;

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
        /// [설명]: 로컬 렌더링 시점에 애니메이션 파라미터를 업데이트합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public override void Render()
        {
            if (m_animator == null) return;

            Vector3 flatVel = Velocity;
            flatVel.y = 0;
            float speed = flatVel.magnitude;

            m_animator.SetFloat(m_animIDSpeed, speed, k_AnimDampingTime, Runner.DeltaTime);
            m_animator.SetFloat(m_animIDMotionSpeed, 1.0f);
            m_animator.SetBool(m_animIDGrounded, IsGrounded);
            
            bool isJumping = !IsGrounded && Velocity.y > 0.1f;
            m_animator.SetBool(m_animIDJump, isJumping);
            m_animator.SetBool(m_animIDFreeFall, !IsGrounded && Velocity.y <= 0);
            m_animator.SetBool(m_animIDCrouch, IsCrouching);
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [설명]: 캐릭터의 중력 스케일을 변경합니다. (호스트 권한 필요)
        /// [작성자]: 윤승종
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

        #region 내부 로직
        /// <summary>
        /// [설명]: 캐릭터 컨트롤러가 충돌했을 때 밀어내기 힘을 전달합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="hit">충돌 정보</param>
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.collider == null) return;

            Rigidbody body = hit.collider.attachedRigidbody;
            if (body == null || body.isKinematic) return;
            if (hit.moveDirection.y < -0.3f) return;

            float finalPushPower = m_movementLogic.CalculatePushPower(m_pushPower, GravityScale);
            Vector3 pushDir = new Vector3(hit.moveDirection.x, 0, hit.moveDirection.z);

            body.AddForce(pushDir * finalPushPower, ForceMode.Impulse);
        }

        /// <summary>
        /// [설명]: 에디터 기즈모를 통해 지면 체크 범위를 시각화합니다.
        /// [작성자]: 윤승종
        /// </summary>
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
        #endregion
    }
}

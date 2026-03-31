using Fusion;
using UnityEngine;
using GW_Devpirot.Systems;
using GW_Devpirot.Network;
using VContainer;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: Fusion 네트워크 기반의 플레이어 이동 및 액션 컨트롤러입니다.
    /// CharacterController를 사용하여 이동, 점프, 중력 로직을 제어하며 발차기 동작을 포함합니다.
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
        [Tooltip("[설명]: 초기 중력 계수 (1.0 = 기본, 0 = 무중력, 100 = 초고중력)입니다.")]
        [Range(0f, 100f)]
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
        [SerializeField] private LayerMask m_kickLayer;
        [SerializeField] private float m_kickNormalForce = 5.0f;
        [SerializeField] private float m_kickStrongForce = 12.0f;
        [SerializeField] private float m_kickNormalDamage = 25.0f;
        [SerializeField] private float m_kickStrongDamage = 50.0f;
        #endregion

        #region 내부 필드
        private CharacterController m_controller;
        private Animator m_animator;
        private Transform m_visualChild;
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
        private int m_animIDVelocityX;
        private int m_animIDVelocityZ;
        private int m_animIDAnimSpeed;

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

        #region 초기화
        /// <summary>
        /// [기능]: VContainer를 통한 의존성 주입 메서드입니다.
        /// </summary>
        /// <param name="physicsManager">전역 물리 매니저 객체</param>
        [Inject]
        public void Construct(GlobalPhysicsManager physicsManager)
        {
            m_physicsManager = physicsManager;
        }

        /// <summary>
        /// [기능]: 애니메이터 파라미터 ID를 해시화하여 캐싱합니다.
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
            m_animIDVelocityX = Animator.StringToHash("VelocityX");
            m_animIDVelocityZ = Animator.StringToHash("VelocityZ");
            m_animIDAnimSpeed = Animator.StringToHash("AnimSpeed");
        }

        /// <summary>
        /// [기능]: 주입된 의존성이 없는 경우 씬에서 직접 검색하여 할당합니다 (DI 폴백).
        /// </summary>
        private void EnsureDependencies()
        {
            if (m_physicsManager == null)
            {
                m_physicsManager = FindFirstObjectByType<GlobalPhysicsManager>(FindObjectsInactive.Include);
                if (m_physicsManager != null)
                {
                    Debug.Log($"[Player] ({gameObject.name}) GlobalPhysicsManager 수동 할당 성공");
                }
            }
        }
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            m_controller = GetComponent<CharacterController>();
            m_animator = GetComponentInChildren<Animator>();
            m_movementLogic = new PlayerMovementLogic();
            m_kickLogic = new PlayerKickLogic(m_kickLayer, m_kickNormalForce, m_kickStrongForce, m_kickNormalDamage, m_kickStrongDamage);

            if (m_networkBridge == null)
            {
                m_networkBridge = GetComponent<NetworkCharacterBridge>();
            }

            if (m_animator != null)
            {
                m_animator.applyRootMotion = false;
                // [기능]: 비주얼 메시가 담긴 자식 객체를 자동으로 찾아 할당합니다.
                m_visualChild = m_animator.transform;
            }

            AssignAnimationIDs();
        }

        /// <summary>
        /// [기능]: 네트워크 객체가 스폰되었을 때 초기화 로직을 수행합니다.
        /// </summary>
        public override void Spawned()
        {
            EnsureDependencies();
            m_finalGroundMask = m_groundLayer | (1 << 0);

            if (HasStateAuthority)
            {
                GravityScale = m_initialGravityScale;
            }
        }

        /// <summary>
        /// [기능]: 네트워크 입력 데이터를 받아 이동 및 발차기 처리를 수행합니다.
        /// </summary>
        public override void FixedUpdateNetwork()
        {
            EnsureDependencies();

            if (GetInput(out NetworkInputData data))
            {
                ProcessMovement(data);
                ProcessKick(data);
                m_prevButtons = data.Buttons;
            }
        }

        /// <summary>
        /// [기능]: 로컬 렌더링 시점에 애니메이션 파라미터를 업데이트합니다.
        /// </summary>
        public override void Render()
        {
            if (m_animator == null) return;
            m_animator.applyRootMotion = false;

            if (m_animator.runtimeAnimatorController == null)
            {
                Debug.LogError($"[Animator Error] ({gameObject.name}) Animator on {m_animator.gameObject.name} has no runtimeAnimatorController at {Time.time}");
                return;
            }

            Vector3 flatVel = Velocity;
            flatVel.y = 0;
            float speed = flatVel.magnitude;

            // [Fix]: 아주 미세한 속도(지터)로 인한 걷기 애니메이션 방지 및 0점 고정
            if (speed < 0.1f) speed = 0f;

            m_animator.SetFloat(m_animIDSpeed, speed, k_AnimDampingTime, Runner.DeltaTime);
            m_animator.SetFloat(m_animIDMotionSpeed, 1.0f);
            m_animator.SetBool(m_animIDGrounded, IsGrounded);

            bool isJumping = !IsGrounded && Velocity.y > 0.1f;
            m_animator.SetBool(m_animIDJump, isJumping);
            m_animator.SetBool(m_animIDFreeFall, !IsGrounded && Velocity.y <= 0);
            m_animator.SetBool(m_animIDCrouch, IsCrouching);

            // [Fix]: 로컬 속도를 계산하여 2D 블렌드 트리 구동 (8방향 애니메이션 정합성)
            // 비주얼 회전 방식을 사용하므로 파라미터를 단순Magnitude 위주로 전달합니다.
            
            // [Fix]: 8방향 비주얼 구현 - 자식 오브젝트(Visual Child)를 이동 방향으로 회전시킵니다.
            float animSpeed = 1.0f;
            if (speed > 0.1f)
            {
                Vector3 moveDir = flatVel.normalized;
                
                // [Fix]: 후진 시 몸체 회전 제한 및 역재생 (정면 기준 내적 계산)
                float dot = Vector3.Dot(moveDir, transform.forward);
                
                if (dot < -0.5f)
                {
                    // 방향이 뒤쪽임: 회전하지 않고 역재생 설정
                    animSpeed = -1.0f;
                }
                else
                {
                    // 방향이 앞/옆임: 정상 회전 및 정재생
                    animSpeed = 1.0f;
                    Quaternion targetRot = Quaternion.LookRotation(moveDir);
                    if (m_visualChild != null)
                    {
                        m_visualChild.rotation = Quaternion.Slerp(m_visualChild.rotation, targetRot, Runner.DeltaTime * 10f);
                    }
                }
            }
            else
            {
                // [Fix]: 정지 상태에서는 시각적 모델(Visual Child)을 부드럽게 캐릭터 정면(root)으로 복구시킵니다.
                // 이를 통해 정지 상태에서 방향 전환 시 머리와 몸의 상대 각도가 꼬이는 현상을 방지합니다.
                if (m_visualChild != null)
                {
                    m_visualChild.localRotation = Quaternion.Slerp(m_visualChild.localRotation, Quaternion.identity, Runner.DeltaTime * 10f);
                }
            }

            // [Optimization]: 실제 이동 속도에 맞춰 애니메이션 재생 배속을 조절합니다.
            // 기본 이동 속도와의 비율을 계산하여 속도 파라미터를 결정함으로써 발 미끄러짐 현상을 억제합니다.
            float speedRatio = (m_moveSpeed > 0.01f) ? (speed / m_moveSpeed) : 0f;
            m_animator.SetFloat(m_animIDVelocityZ, speedRatio, k_AnimDampingTime, Runner.DeltaTime);
            
            // [Fix]: m_animIDAnimSpeed는 방향(-1, 1)에 속도 비율을 곱하여 최종 배속을 결정합니다.
            m_animator.SetFloat(m_animIDAnimSpeed, animSpeed * (speedRatio > 0.1f ? speedRatio : 1.0f));
            
            m_animator.SetFloat(m_animIDVelocityX, 0f); // 2D 트리를 1D처럼 사용하거나 제거 예정
            
            // 디버그 로깅 (블렌드 트리 입력 확인용)
            // Debug.Log($"[Animator] Speed: {speed:F2}, NormalizedVZ: {speed / m_moveSpeed:F2}");
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 캐릭터의 중력 스케일을 변경합니다. (호스트 권한 필요)
        /// </summary>
        /// <param name="scale">설정할 중력 배수</param>
        public void SetGravityScale(float scale)
        {
            if (HasStateAuthority)
            {
                GravityScale = scale;
            }
        }

        /// <summary>
        /// [기능]: 아이템 획득 애니메이션을 모든 클라이언트에서 재생합니다.
        /// </summary>
        [Rpc(RpcSources.InputAuthority, RpcTargets.All)]
        public void RPC_PlayPickUpAnimation()
        {
            if (m_animator != null)
            {
                m_animator.SetTrigger(m_animIDPickUp);
            }
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [기능]: 입력 데이터에 기초하여 물리 이동 및 중력 로직을 계산합니다.
        /// </summary>
        /// <param name="data">네트워크 입력 데이터</param>
        private void ProcessMovement(NetworkInputData data)
        {
            Quaternion lookRotation = Quaternion.Euler(0, data.Yaw, 0);
            HandleRotation(data, lookRotation);

            float currentGravity = m_baseGravity;
            float speedMultiplier = 1.0f;

            if (m_physicsManager != null)
            {
                currentGravity = m_physicsManager.CurrentGravity;
                speedMultiplier = m_physicsManager.GlobalSpeedMultiplier;
            }

            if (m_useFixedGravity)
            {
                currentGravity = m_fixedGravityValue;
            }
            else
            {
                currentGravity *= GravityScale;
            }

            CurrentGravity = currentGravity;
            HandleCrouch(data);

            float targetSpeed = m_movementLogic.CalculateMoveSpeed(m_moveSpeed, m_sprintSpeed, data.Buttons.IsSet(MyButtons.Sprint), IsCrouching);
            targetSpeed *= speedMultiplier;
            if (data.Move == Vector2.zero) targetSpeed = 0.0f;

            CheckGrounded();

            Vector3 horizontalVelocity = m_movementLogic.CalculateHorizontalVelocity(data.Move, lookRotation, targetSpeed);
            float verticalVelocity = Velocity.y;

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
        /// [기능]: 캐릭터의 회전 방향을 처리합니다.
        /// </summary>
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
        /// [기능]: 웅크리기 입력을 처리하고 콜라이더 높이를 조절합니다.
        /// [C] 키를 누를 때마다 상태가 반전(Toggle)됩니다.
        /// </summary>
        private void HandleCrouch(NetworkInputData data)
        {
            // 웅크리기 키가 눌렸을 때 토글 처리
            if (data.Buttons.WasPressed(m_prevButtons, MyButtons.Crouch))
            {
                if (IsCrouching)
                {
                    // 일어서려고 할 때 머리 위 공간 확인
                    if (CanStandUp())
                    {
                        IsCrouching = false;
                    }
                    else
                    {
                        Debug.Log("[Player] 머리 위 공간이 부족하여 일어설 수 없습니다.");
                    }
                }
                else
                {
                    IsCrouching = true;
                }
            }

            // 상태에 따른 캐릭터 컨트롤러 높이 및 중심점 갱신
            var (height, center) = m_movementLogic.CalculateCrouchDimensions(IsCrouching);
            if (m_controller != null)
            {
                m_controller.height = height;
                m_controller.center = center;
            }
        }

        /// <summary>
        /// [기능]: 캐릭터 상단에 충돌체가 있는지 확인하여 일어날 수 있는지 판단합니다.
        /// </summary>
        private bool CanStandUp()
        {
            float radius = m_controller.radius;
            Vector3 crouchTop = transform.position + Vector3.up * 0.9f;
            return !Physics.SphereCast(crouchTop, radius, Vector3.up, out _, 0.9f - radius, m_finalGroundMask);
        }

        /// <summary>
        /// [기능]: 발차기 입력을 처리하고 공격 판정 및 애니메이션을 실행합니다.
        /// </summary>
        private void ProcessKick(NetworkInputData data)
        {
            if (!IsGrounded || IsCrouching || !m_kickLogic.CanKick(Runner.SimulationTime)) return;

            if (data.Buttons.WasPressed(m_prevButtons, MyButtons.StrongKick))
            {
                m_kickLogic.ExecuteKick(transform.position + Vector3.up * 0.5f, transform.forward, Runner.SimulationTime, Runner, transform, true);
                RPC_PlayStrongKickAnimation();
            }
            else if (data.Buttons.WasPressed(m_prevButtons, MyButtons.Kick))
            {
                m_kickLogic.ExecuteKick(transform.position + Vector3.up * 0.5f, transform.forward, Runner.SimulationTime, Runner, transform, false);
                RPC_PlayKickAnimation();
            }
        }

        /// <summary>
        /// [기능]: 지면 충돌 여부를 체크하여 상태를 업데이트합니다.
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

        [Rpc(RpcSources.InputAuthority, RpcTargets.All)]
        private void RPC_PlayStrongKickAnimation()
        {
            if (m_animator != null)
            {
                m_animator.SetTrigger(m_animIDStrongKick);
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

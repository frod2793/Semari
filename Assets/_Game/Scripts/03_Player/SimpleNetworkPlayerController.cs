using Fusion;
using UnityEngine;
using GW_Devpirot.Systems;
using GW_Devpirot.Network;
using GW_Devpirot.Data;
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
        #region 에디터 설정 (Inspector)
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

        #region 내부 필드 (Private Fields)
        private CharacterController m_controller;
        private float m_standingRadius;
        private readonly Collider[] m_postureOverlaps = new Collider[16];
        private IPlayerAnimationController m_animationController;
        private GlobalPhysicsManager m_physicsManager;
        private PlayerMovementLogic m_movementLogic;
        private PlayerKickLogic m_kickLogic;
        private PlayerInventory m_inventory;
        private LayerMask m_finalGroundMask;

        private const float k_RotationThreshold = 0.01f;

        [Inject]
        public MissionManager MissionManagerInjected { get; set; }
        #endregion

        #region 프로퍼티 (Properties)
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
        [Networked] private Vector3 AnimationVelocity { get; set; }

        /// <summary>
        /// [설명]: 외부 충격(발차기 등)으로 인한 추가 속도 벡터입니다. 네트워크 동기화됩니다.
        /// </summary>
        [Networked] private Vector3 ExternalVelocity { get; set; }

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
        [Networked] public PlayerPosture Posture { get; set; }

        /// <summary>
        /// [기능]: 재시뮬레이션 시 버튼 눌림 판정을 동일하게 재현하기 위한 직전 틱 버튼 상태입니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Networked] private NetworkButtons PreviousButtons { get; set; }
        #endregion

        #region 초기화 (Initialization)
        /// <summary>
        /// [기능]: VContainer를 통한 의존성 주입 메서드입니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        /// <param name="physicsManager">전역 물리 매니저 객체</param>
        [Inject]
        public void Construct(GlobalPhysicsManager physicsManager)
        {
            m_physicsManager = physicsManager;
        }
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        /// <summary>
        /// [기능]: 컨트롤러 및 하위 뷰, MVVM 로직 객체들을 인스턴스화 및 세팅합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중괄호 생략 복구 및 초기화 로직 보완
        /// </summary>
        private void Awake()
        {
            m_controller = GetComponent<CharacterController>();
            if (m_controller != null) m_standingRadius = m_controller.radius;
            
            // 애니메이션 시스템 초기화 (MVVM + POCO Logic)
            var animationView = GetComponentInChildren<PlayerAnimationView>();
            if (animationView == null)
            {
                var animator = GetComponentInChildren<Animator>();
                var targetGo = animator != null ? animator.gameObject : gameObject;
                animationView = targetGo.AddComponent<PlayerAnimationView>();
            }
            
            var animationViewModel = new PlayerAnimationViewModel();
            m_animationController = new PlayerAnimationController(animationViewModel, animationView);

            m_movementLogic = new PlayerMovementLogic();
            m_kickLogic = new PlayerKickLogic(m_kickLayer, m_kickNormalForce, m_kickStrongForce, m_kickNormalDamage, m_kickStrongDamage);

            if (m_networkBridge == null)
            {
                m_networkBridge = GetComponent<NetworkCharacterBridge>();
            }

            m_inventory = GetComponentInChildren<PlayerInventory>();
        }

        /// <summary>
        /// [기능]: 네트워크 객체가 스폰되었을 때 초기화 로직을 수행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중괄호 생략 복구
        /// </summary>
        public override void Spawned()
        {
            m_finalGroundMask = m_groundLayer | (1 << 0);

            if (HasStateAuthority)
            {
                GravityScale = m_initialGravityScale;
            }

            // [Fix]: 스폰 시점에 애니메이션 컨트롤러가 아직 할당되지 않았다면 재탐색
            if (m_animationController == null)
            {
                m_animationController = GetComponentInChildren<IPlayerAnimationController>();
            }
        }

        /// <summary>
        /// [기능]: 네트워크 입력 데이터를 받아 이동 및 발차기 처리를 수행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        public override void FixedUpdateNetwork()
        {
            if (GetInput(out NetworkInputData data))
            {
                ProcessMovement(data);
                PreviousButtons = data.Buttons;
            }
        }

        /// <summary>
        /// [기능]: 로컬 렌더링 시점에 애니메이션 파라미터를 업데이트합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중괄호 생략 복구
        /// </summary>
        public override void Render()
        {
            if (m_animationController == null)
            {
                return;
            }

            Vector3 flatVel = AnimationVelocity;
            flatVel.y = 0;
            float speed = flatVel.magnitude;

            bool isJumping = !IsGrounded && Velocity.y > 0.1f;
            
            // 애니메이션 시스템으로 모든 파라미터 업데이트 위임
            ApplyPostureCollider();
            float referenceSpeed = Posture == PlayerPosture.Prone ? m_moveSpeed * 0.25f
                : Posture == PlayerPosture.Sitting ? m_moveSpeed * 0.15f
                : Posture == PlayerPosture.Crouching ? m_moveSpeed * 0.5f : m_moveSpeed;
            m_animationController.UpdateMoveState(speed, referenceSpeed, IsGrounded,
                Posture == PlayerPosture.Crouching, isJumping, AnimationVelocity);
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 캐릭터의 중력 스케일을 변경합니다. (호스트 권한 필요)
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        /// <param name="scale">설정할 중력 배수</param>
        public void SetGravityScale(float scale)
        {
            if (HasStateAuthority)
            {
                GravityScale = scale;
            }
        }

        /// <summary>[기능]: 서버에서 확인한 카드 발사의 상체 동작을 로컬 표현 계층에 전달합니다. [작성자]: 윤승종</summary>
        public void PlayThrowCardAnimationLocal()
        {
            if (m_animationController != null)
            {
                m_animationController.PlayThrowCard();
            }
        }

        /// <summary>
        /// [기능]: 로컬 플레이어 애니메이션 컨트롤러에서 아이템 획득 연출을 직접 재생합니다. (RPC 내부 및 로컬 전용)
        /// </summary>
        public void PlayPickUpAnimationLocal()
        {
            if (m_animationController != null)
            {
                m_animationController.PlayPickUp();
            }
        }

        /// <summary>
        /// [기능]: 아이템 획득 애니메이션을 모든 클라이언트에서 재생하는 RPC 진입점입니다.
        /// </summary>
        [Rpc(RpcSources.InputAuthority, RpcTargets.All)]
        public void RPC_PlayPickUpAnimation()
        {
            PlayPickUpAnimationLocal();
        }
        #endregion

        #region 내부 로직 (Private Methods)
        /// <summary>
        /// [기능]: 입력 데이터에 기초하여 물리 이동 및 중력 로직을 계산합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중괄호 생략 부분 모두 복구 및 변수 정렬
        /// </summary>
        /// <param name="data">네트워크 입력 데이터</param>
        private void ProcessMovement(NetworkInputData data)
        {
            Quaternion lookRotation = Quaternion.Euler(0, data.Yaw, 0);
            HandleRotation(data, lookRotation);

            // [Fix]: 클라이언트에서 DI가 누락되었을 경우 씬에 있는 매니저를 직접 찾아옵니다.
            if (m_physicsManager == null)
            {
                m_physicsManager = FindFirstObjectByType<GlobalPhysicsManager>();
            }

            float currentGravity = m_baseGravity;
            float speedMultiplier = 1.0f;

            if (m_physicsManager != null
                && m_physicsManager.Object != null
                && m_physicsManager.Object.IsValid)
            {
                currentGravity = m_physicsManager.CurrentGravity;
                speedMultiplier = m_physicsManager.GlobalSpeedMultiplier;
            }

            if (m_inventory != null)
            {
                speedMultiplier *= m_inventory.BagSpeedMultiplier;
            }

            if (m_useFixedGravity)
            {
                currentGravity = m_fixedGravityValue;
            }
            else
            {
                // [Fix]: 네트워크 동기화가 아직 도착하지 않은 스폰 직후의 클라이언트(GravityScale == 0)를 위한 안전망
                float effectiveScale = (GravityScale <= 0.01f) ? m_initialGravityScale : GravityScale;
                currentGravity *= effectiveScale;
            }

            CurrentGravity = currentGravity;
            HandleCrouch(data);

            var interactionController = GetComponentInChildren<PlayerInteractionController>();
            bool isMovementLocked = interactionController != null && interactionController.IsMovementLocked;

            float targetSpeed = m_movementLogic.CalculateMoveSpeed(m_moveSpeed, m_sprintSpeed, data.Buttons.IsSet(MyButtons.Sprint), IsCrouching);
            if (Posture == PlayerPosture.Sitting) targetSpeed = m_moveSpeed * 0.15f;
            else if (Posture == PlayerPosture.Prone) targetSpeed = m_moveSpeed * 0.25f;
            targetSpeed *= speedMultiplier;
            if (data.Move == Vector2.zero || isMovementLocked)
            {
                targetSpeed = 0.0f;
            }

            CheckGrounded();

            Vector3 horizontalVelocity = m_movementLogic.CalculateHorizontalVelocity(data.Move, lookRotation, targetSpeed);
            float verticalVelocity = Velocity.y;

            if (m_controller != null && m_controller.isGrounded && data.Buttons.WasPressed(PreviousButtons, MyButtons.Jump) && !isMovementLocked
                && Posture == PlayerPosture.Standing)
            {
                verticalVelocity = m_movementLogic.CalculateJumpVelocity(m_jumpHeight, currentGravity);
                IsGrounded = false;
                if (HasStateAuthority && MissionManagerInjected != null)
                {
                    MissionManagerInjected.ReportBehavior(Object.InputAuthority, EMissionBehavior.Jump);
                }
            }
            else
            {
                verticalVelocity = m_movementLogic.ApplyGravity(verticalVelocity, currentGravity, IsGrounded, Runner.DeltaTime);
            }

            Vector3 finalVelocity = horizontalVelocity;
            finalVelocity.y = verticalVelocity;

            if (ExternalVelocity.sqrMagnitude > 0.0001f)
            {
                finalVelocity.x += ExternalVelocity.x;
                finalVelocity.z += ExternalVelocity.z;
                ExternalVelocity = m_movementLogic.DecayExternalVelocity(ExternalVelocity, IsGrounded, Runner.DeltaTime);
            }

            Velocity = finalVelocity;

            if (m_controller != null)
            {
                Vector3 beforeMove = transform.position;
                m_controller.Move(finalVelocity * Runner.DeltaTime);
                AnimationVelocity = (transform.position - beforeMove) / Runner.DeltaTime;
            }
        }

        /// <summary>
        /// [기능]: 캐릭터의 회전 방향을 처리합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        /// <param name="data">네트워크 입력 데이터</param>
        /// <param name="lookRotation">목표 방향 회전값</param>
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
        /// [기능]: 웅크리기 홀드 입력을 처리하고 콜라이더 높이를 조절합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="data">네트워크 입력 데이터</param>
        private void HandleCrouch(NetworkInputData data)
        {
            bool grounded = m_controller != null && m_controller.isGrounded;
            var interaction = GetComponentInChildren<PlayerInteractionController>();
            bool kicking = interaction != null && interaction.IsKickingState;
            var requested = PlayerPostureLogic.Resolve(Posture, !kicking && data.Buttons.IsSet(MyButtons.Crouch),
                data.Buttons.WasPressed(PreviousButtons, MyButtons.Sit),
                data.Buttons.WasPressed(PreviousButtons, MyButtons.Prone), grounded, true);
            if (PlayerPostureLogic.Height(requested) <= PlayerPostureLogic.Height(Posture)
                || CanRaiseTo(PlayerPostureLogic.Height(requested))) Posture = requested;
            IsCrouching = Posture != PlayerPosture.Standing;
            ApplyPostureCollider();
        }

        private void ApplyPostureCollider()
        {
            if (m_controller == null) return;
            float height = PlayerPostureLogic.Height(Posture);
            m_controller.radius = Mathf.Min(m_standingRadius, height * 0.5f - 0.01f);
            m_controller.height = height;
            m_controller.center = Vector3.up * (height * 0.5f);
        }

        private bool CanRaiseTo(float height)
        {
            if (m_controller == null) return false;
            float radius = Mathf.Min(m_standingRadius, height * 0.5f - 0.01f);
            Vector3 bottom = transform.TransformPoint(Vector3.up * radius);
            Vector3 top = transform.TransformPoint(Vector3.up * (height - radius));
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, radius * 0.95f,
                m_postureOverlaps, m_finalGroundMask, QueryTriggerInteraction.Ignore);
            if (count == m_postureOverlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (!m_postureOverlaps[i].transform.IsChildOf(transform)) return false;
            return true;
        }

        /// <summary>
        /// [기능]: 캐릭터 상단에 충돌체가 있는지 확인하여 일어날 수 있는지 판단합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <returns>일어설 수 있으면 true, 아니면 false</returns>
        private bool CanStandUp()
        {
            float radius = m_controller.radius;
            Vector3 crouchTop = transform.position + Vector3.up * 0.9f;
            return !Physics.SphereCast(crouchTop, radius, Vector3.up, out _, 0.9f - radius, m_finalGroundMask);
        }

        /// <summary>
        /// [기능]: PlayerInteractionStateLogic의 ApplyKick 커맨드 발생 시 실행되는 발차기 어댑터 메서드입니다.
        /// </summary>
        public void ExecuteKickFromState(Vector3 origin, Vector3 direction, bool isStrongKick)
        {
            if (Posture == PlayerPosture.Crouching && CanRaiseTo(PlayerPostureLogic.Height(PlayerPosture.Standing)))
            {
                Posture = PlayerPosture.Standing;
                IsCrouching = false;
                ApplyPostureCollider();
            }
            if (!IsGrounded || IsCrouching || !m_kickLogic.CanKick(Runner.SimulationTime))
            {
                return;
            }

            if (HasStateAuthority)
            {
                int hitCount = m_kickLogic.ExecuteKick(origin, direction, Runner.SimulationTime, Runner, transform, isStrongKick);
                if (hitCount > 0 && MissionManagerInjected != null)
                {
                    MissionManagerInjected.ReportBehavior(Object.InputAuthority, EMissionBehavior.Kick);
                }

                if (isStrongKick)
                {
                    RPC_PlayStrongKickAnimation();
                }
                else
                {
                    RPC_PlayKickAnimation();
                }
            }
        }

        /// <summary>
        /// [기능]: 지면 충돌 여부를 체크하여 상태를 업데이트합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중괄호 생략 복구
        /// </summary>
        private void CheckGrounded()
        {
            if (m_controller == null)
            {
                return;
            }

            bool grounded = m_controller.isGrounded;
            if (!grounded)
            {
                float radius = m_controller.radius;
                Vector3 spherePos = transform.position + Vector3.down * (radius * 0.2f);
                grounded = Physics.CheckSphere(spherePos, radius * 0.9f, m_finalGroundMask, QueryTriggerInteraction.Ignore);
            }
            IsGrounded = grounded;
        }

        /// <summary>
        /// [기능]: 컨트롤러가 콜라이더와 부딪혔을 때 물리적 힘을 전달하여 밀어내는 로직을 수행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중괄호 생략 복구
        /// </summary>
        /// <param name="hit">충돌 데이터 객체</param>
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (!HasStateAuthority)
            {
                return;
            }

            if (hit.collider == null)
            {
                return;
            }

            Rigidbody body = hit.collider.attachedRigidbody;
            if (body == null || body.isKinematic)
            {
                return;
            }

            if (hit.moveDirection.y < -0.3f)
            {
                return;
            }

            float targetGravityScale = 1.0f;
            if (hit.collider.TryGetComponent<IGravityObject>(out var gravityObj) ||
                (hit.collider.attachedRigidbody != null && hit.collider.attachedRigidbody.TryGetComponent<IGravityObject>(out gravityObj)))
            {
                float refGravity = (m_physicsManager != null) ? Mathf.Abs(m_physicsManager.CurrentGravity) : 9.81f;
                targetGravityScale = m_movementLogic.CalculateEffectiveGravityScale(gravityObj, refGravity);
            }
            else if (!body.useGravity)
            {
                targetGravityScale = 0.1f;
            }

            float finalPushPower = m_movementLogic.CalculatePushPower(m_pushPower, targetGravityScale);
            Vector3 pushDir = new Vector3(hit.moveDirection.x, 0, hit.moveDirection.z);

            body.AddForce(pushDir * finalPushPower, ForceMode.Impulse);
        }

        /// <summary>
        /// [기능]: 외부 충격량(발차기 등)을 플레이어에게 적용합니다. 수직 충격은 Velocity.y에 1회 가산하고, ExternalVelocity는 수평 전용으로 누적합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-09-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 미스폰/무권한 조기 반환, 접지 시 기존 음수 속도 0 정리 후 수직 충격 적용 (M1 독립 검수 반영)
        /// </summary>
        public void ApplyKickImpulse(Vector3 impulse)
        {
            if (Object == null || !Object.IsValid || !HasStateAuthority)
            {
                return;
            }

            float baseVertical = Velocity.y;
            if (IsGrounded && baseVertical < 0f)
            {
                baseVertical = 0f;
            }

            Velocity = new Vector3(Velocity.x, baseVertical + impulse.y, Velocity.z);
            ExternalVelocity += new Vector3(impulse.x, 0f, impulse.z);
        }

        /// <summary>
        /// [기능]: 강한 발차기 연출 애니메이션을 호출합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        public void RPC_PlayStrongKickAnimation()
        {
            if (m_animationController != null)
            {
                m_animationController.PlayStrongKick();
            }
        }

        /// <summary>
        /// [기능]: 기본 발차기 연출 애니메이션을 호출합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        public void RPC_PlayKickAnimation()
        {
            if (m_animationController != null)
            {
                m_animationController.PlayKick();
            }
        }

        /// <summary>
        /// [기능]: 에디터 기즈모를 통해 지면 판정 반경을 실시간 가시화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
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

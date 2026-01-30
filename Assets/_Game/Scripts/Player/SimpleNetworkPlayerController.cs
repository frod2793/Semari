using Fusion;
using UnityEngine;
using GW_Devpirot.Player; // 네임스페이스 참조
using GW_Devpirot.Systems; // GlobalPhysicsManager 참조
using GW_Devpirot.Network;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: Fusion 네트워크 기반의 간소화된 플레이어 컨트롤러입니다. (StarterAssets 대체)
    /// CharacterController를 사용하여 이동, 점프, 중력 로직을 수행합니다.
    /// [작성자]: 윤승종
    /// </summary>
[RequireComponent(typeof(CharacterController))]
public class SimpleNetworkPlayerController : NetworkBehaviour, GW_Devpirot.Systems.IGravityObject
{
    [Header("이동 설정 (Movement Settings)")]
    [SerializeField] private float m_moveSpeed = 4.0f;
    [SerializeField] private float m_sprintSpeed = 7.0f;
    [SerializeField] private float m_jumpHeight = 1.0f;
    [SerializeField] private float m_gravity = -15.0f; // Fallback gravity
    [SerializeField] private float m_localGravityScale = 1.0f; // 개별 중력 계수 (기본 1.0)
    
    [Header("고급 중력 설정 (Advanced Gravity)")]
    [SerializeField] private bool m_useFixedGravity = false; // 고정 중력 사용 여부
    [SerializeField] private float m_fixedGravityValue = -9.81f; // 고정 중력 값

    [Header("상호작용 (Interaction)")]
    [SerializeField] private float m_pushPower = 2.0f; // 기본 밀어내는 힘

    [SerializeField] private float m_rotationSpeed = 10.0f;

    [Header("네트워크 설정 (Network Settings)")]
    [SerializeField] private NetworkCharacterBridge m_networkBridge;

    // 컴포넌트 캐싱 (Components)
    private CharacterController m_controller;
    private Animator m_animator;

    // 상태 변수 (State Variables)
    [Networked] private Vector3 Velocity { get; set; }
    [Networked] private NetworkBool IsGrounded { get; set; }

    // 애니메이션 ID 상수 (Constants for Animation)
    private int m_animIDSpeed;
    private int m_animIDGrounded;
    private int m_animIDJump;
    private int m_animIDFreeFall;
    private int m_animIDMotionSpeed;

    private void Awake()
    {
        m_controller = GetComponent<CharacterController>();
        m_animator = GetComponentInChildren<Animator>();
        
        if (m_networkBridge == null)
            m_networkBridge = GetComponent<NetworkCharacterBridge>();

        AssignAnimationIDs();
    }

    public override void Spawned()
    {
        // 초기화 로직
    }

    [Networked] private NetworkButtons _prevButtons { get; set; }

    public override void FixedUpdateNetwork()
    {
        if (GetInput(out NetworkInputData data))
        {
            // 1. 시선 방향 계산 (Camera Look Direction)
            // data.yaw는 카메라가 바라보는 절대적인 Yaw 값입니다.
            Quaternion lookRotation = Quaternion.Euler(0, data.yaw, 0);

            // 2. 이동 벡터 계산 (Movement Vector Calculation)
            // 몸통(Body)의 방향이 아닌, 카메라 시선(Look) 기준으로 이동 방향을 결정합니다.
            Vector3 moveDirection = lookRotation * Vector3.forward * data.Move.y + lookRotation * Vector3.right * data.Move.x;
            moveDirection.Normalize();

            // 3. 몸통 회전 (Body Rotation Logic - Minecraft Style)
            // 이동 입력이 있을 때만 몸통을 시선 방향(또는 이동 방향)으로 회전합니다.
            if (data.Move.sqrMagnitude > 0.01f)
            {
                // [Minecraft Style]: 이동 시에는 몸통이 시선 방향(Look)을 바라보게 합니다.
                // (만약 이동 방향을 바라보게 하려면 Quaternion.LookRotation(moveDirection) 사용)
                Quaternion targetBodyRotation = lookRotation; 
                
                // 부드러운 회전 (Smooth Rotation)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetBodyRotation, m_rotationSpeed * Runner.DeltaTime * 50f);
            }
            else
            {
                // [Feature] 대기 상태 회전 제한 (Idle Rotation Constraint)
                // "몸통과 머리의 회전 각도가 90도 이상 차이날 수 없음"
                float currentBodyYaw = transform.rotation.eulerAngles.y;
                float headYaw = data.yaw;
                float deltaAngle = Mathf.DeltaAngle(currentBodyYaw, headYaw);

                if (Mathf.Abs(deltaAngle) > 90f)
                {
                    // 90도를 초과한 만큼 몸통을 회전시킵니다.
                    // 예: 차이가 100도라면, 10도만큼 몸통을 돌려 90도 차이를 유지합니다.
                    float targetBodyYaw = headYaw - (90f * Mathf.Sign(deltaAngle));
                    Quaternion targetRotation = Quaternion.Euler(0, targetBodyYaw, 0);

                    // 즉각적인 반응을 위해 빠른 속도로 회전 (Locking 느낌)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, m_rotationSpeed * Runner.DeltaTime * 100f);
                }
            }

            float currentMoveSpeed = m_moveSpeed;
            float currentSprintSpeed = m_sprintSpeed;
            float currentJumpHeight = m_jumpHeight;
            float currentGravity = m_gravity;

            if (GlobalPhysicsManager.Instance != null && GlobalPhysicsManager.Instance.Object != null && GlobalPhysicsManager.Instance.Object.IsValid)
            {
                currentGravity = GlobalPhysicsManager.Instance.CurrentGravity;
                currentJumpHeight = GlobalPhysicsManager.Instance.JumpHeight;
                float speedMult = GlobalPhysicsManager.Instance.GlobalSpeedMultiplier;
                
                currentMoveSpeed *= speedMult;
                currentSprintSpeed *= speedMult;
            }

            // [Gravity Logic] 고정 중력 or 계수 적용
            if (m_useFixedGravity)
            {
                currentGravity = m_fixedGravityValue;
            }
            else
            {
                // [Local Scale Apply] 개별 중력 계수 적용
                currentGravity *= m_localGravityScale;
            }
            
            // 인터페이스용 프로퍼티 업데이트
            CurrentGravity = currentGravity;

            float targetSpeed = data.buttons.IsSet(MyButtons.Sprint) ? currentSprintSpeed : currentMoveSpeed;
            if (data.Move == Vector2.zero) targetSpeed = 0.0f;

            // [Fix] Robust Ground Check
            // CharacterController.isGrounded는 종종 불안정하므로 물리 판정을 병행합니다.
            bool grounded = m_controller.isGrounded;
            if (!grounded)
            {
                // 실시간 구체 판정 (발밑)
                float radius = m_controller.radius;
                Vector3 spherePos = transform.position + Vector3.up * (radius * 0.5f);
                grounded = Physics.CheckSphere(spherePos, radius * 1.1f, -1, QueryTriggerInteraction.Ignore);
            }
            IsGrounded = grounded;

            // 중력 및 점프 처리
            if (IsGrounded)
            {
                // 바닥에 붙어있을 때 미세한 하방 힘 적용 (Grounded 상태 유지)
                if (Velocity.y < 0)
                {
                    Velocity = new Vector3(Velocity.x, -2f, Velocity.z);
                }

                // 점프 입력 처리 (WasPressed를 활용하여 1회만 트리거)
                if (data.buttons.WasPressed(_prevButtons, MyButtons.Jump))
                {
                    // v = sqrt(h * -2 * g)
                    float jumpVelocity = Mathf.Sqrt(currentJumpHeight * -2f * currentGravity);
                    Velocity = new Vector3(Velocity.x, jumpVelocity, Velocity.z);
                    IsGrounded = false;
                }
            }
            else
            {
                // 중력 적용
                Vector3 currentVelocity = Velocity;
                currentVelocity.y += currentGravity * Runner.DeltaTime;
                Velocity = currentVelocity;
            }

            // 최종 이동 벡터 계산
            Vector3 finalMove = moveDirection * targetSpeed;
            finalMove.y = Velocity.y; // Y축은 물리 연산된 속도 사용
            
            // CharacterController 이동
            m_controller.Move(finalMove * Runner.DeltaTime);

            // 애니메이션 파라미터 업데이트
            UpdateAnimations(targetSpeed, data.buttons.IsSet(MyButtons.Jump), IsGrounded);
            
            // Store current buttons for next frame
            _prevButtons = data.buttons;
        }
    }

    private void UpdateAnimations(float speed, bool jump, bool grounded)
    {
        if (m_animator == null) return;

        // 속도 (블렌드 트리용)
        m_animator.SetFloat(m_animIDSpeed, speed);
        m_animator.SetFloat(m_animIDMotionSpeed, 1.0f); // 기본값

        // 점프/접지 상태
        m_animator.SetBool(m_animIDGrounded, grounded);
        m_animator.SetBool(m_animIDJump, jump);
        m_animator.SetBool(m_animIDFreeFall, !grounded && Velocity.y < 0);
    }

    private void AssignAnimationIDs()
    {
        m_animIDSpeed = Animator.StringToHash("Speed");
        m_animIDGrounded = Animator.StringToHash("Grounded");
        m_animIDJump = Animator.StringToHash("Jump");
        m_animIDFreeFall = Animator.StringToHash("FreeFall");
        m_animIDMotionSpeed = Animator.StringToHash("MotionSpeed");
    }


    #region IGravityObject Implementation & Physics Interaction
    
    public float GravityScale => m_localGravityScale;
    public bool UseFixedGravity => m_useFixedGravity;
    public float FixedGravityValue => m_fixedGravityValue;
    
    // 현재 프레임에 적용된 최종 중력을 저장/반환
    public float CurrentGravity { get; private set; }

    /// <summary>
    /// [기능]: CharacterController가 리지드바디와 충돌했을 때 밀어내는 로직
    /// </summary>
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        // 리지드바디 체크
        Rigidbody body = hit.collider.attachedRigidbody;
        if (body == null || body.isKinematic) return;

        // 아래 방향 충돌은 무시 (밟고 있는 경우)
        if (hit.moveDirection.y < -0.3f) return;

        // [Requirement] "객체가 적용받는 중력이 적을 수록, 밀어내는 힘은 강하게 적용되어야 함"
        // 기본 힘 * (1 / 중력 계수)
        // 중력 계수가 0에 가까우면 힘이 무한대로 커질 수 있으므로 최소값(0.1f) clamp 처리
        float gravityFactor = Mathf.Max(0.1f, m_localGravityScale);
        if (m_useFixedGravity) {
            // 고정 중력을 쓸 경우, Global(9.81) 대비 비율로 역산하거나 단순히 1.0 취급 등 정책 필요.
            // 여기서는 단순히 1.0(표준)으로 가정하거나 FixedValue 절대값에 반비례하게 할 수 있음.
            // 편의상 고정 중력 사용 시에는 정직하게 PushPower만 적용하거나, 
            // FixedValue가 0이면(무중력) 매우 강하게 미는 식으로 구현 가능.
            if (Mathf.Abs(m_fixedGravityValue) < 0.1f) gravityFactor = 0.1f;
            else gravityFactor = Mathf.Abs(m_fixedGravityValue / -9.81f); // 표준 중력 대비 비율
        }

        float finalPushPower = m_pushPower * (1.0f / gravityFactor);

        // 밀어낼 방향 계산
        Vector3 pushDir = new Vector3(hit.moveDirection.x, 0, hit.moveDirection.z);

        // 힘 적용
        body.AddForce(pushDir * finalPushPower, ForceMode.Impulse);
    }
    #endregion
}
}

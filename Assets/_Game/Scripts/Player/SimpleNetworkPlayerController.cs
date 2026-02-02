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
public class SimpleNetworkPlayerController : NetworkBehaviour, IGravityObject
{
    [Header("이동 설정")]
    [SerializeField] private float m_moveSpeed = 4.0f;
    [SerializeField] private float m_sprintSpeed = 7.0f;
    [SerializeField] private float m_jumpHeight = 1.0f;
    [SerializeField] private float m_gravity = -15.0f; // Fallback gravity
    
    [Tooltip("중력 계수 (1.0 = 100%, 2.5 = 250%, 0 = 0%)")]
    [Range(0f, 5f)]
    [SerializeField] private float m_initialGravityScale = 1.0f; // 초기 중력 계수 (기본 1.0)
    [SerializeField] private LayerMask m_groundLayer; // [New] 점프 판정을 위한 지면 레이어
    
    [Header("고급 중력 설정")]
    [SerializeField] private bool m_useFixedGravity = false; // 고정 중력 사용 여부
    [SerializeField] private float m_fixedGravityValue = -9.81f; // 고정 중력 값

    [Header("상호작용")]
    [SerializeField] private float m_pushPower = 2.0f; // 기본 밀어내는 힘

    [Header("네트워크 설정")]
    [SerializeField] private NetworkCharacterBridge m_networkBridge;

    // 컴포넌트 캐싱 (Components)
    private CharacterController m_controller;
    private Animator m_animator;
    
    // [Optimization] 캐싱된 GlobalPhysicsManager 및 LayerMask
    private GlobalPhysicsManager m_physicsManager;
    private LayerMask m_finalGroundMask;
    
    // [Optimization] 상수 정의
    private const float k_RotationSmoothFactor = 50f;
    private const float k_RotationLockFactor = 100f;
    private const float k_RotationThreshold = 0.01f;

    // 상태 변수 (State Variables)
    [Networked] private Vector3 Velocity { get; set; }
    [Networked] private NetworkBool IsGrounded { get; set; }
    
    // [Feature] 중력 계수 동기화
    [Networked] public float GravityScale { get; set; }

    // 애니메이션 ID 상수 (Constants for Animation)
    private int m_animIDSpeed;
    private int m_animIDGrounded;
    private int m_animIDJump;
    private int m_animIDFreeFall;
    private int m_animIDMotionSpeed;

    private void Awake()
    {
        // [Optimization] TryGetComponent 사용 불필요 (RequireComponent가 있으므로 GetComponent 안전)
        m_controller = GetComponent<CharacterController>();
        // 자식에 Animator가 없을 수도 있으니 TryGet 사용 고려 (여기선 기존 유지하되 null 체크 강화)
        m_animator = GetComponentInChildren<Animator>();
        
        if (m_networkBridge == null)
            m_networkBridge = GetComponent<NetworkCharacterBridge>();

        AssignAnimationIDs();
    }

    public override void Spawned()
    {
        // [Optimization] GlobalPhysicsManager 캐싱 시도
        if (GlobalPhysicsManager.Instance != null)
        {
            m_physicsManager = GlobalPhysicsManager.Instance;
        }

        // [Optimization] Ground Layer 마스크 미리 계산
        m_finalGroundMask = m_groundLayer;
        if (m_finalGroundMask == 0) m_finalGroundMask = 1; // Default

        // [Init] 중력 계수 초기화 (서버 권한)
        if (HasStateAuthority)
        {
            GravityScale = m_initialGravityScale;
        }
    }

    [Networked] private NetworkButtons _prevButtons { get; set; }

    public override void FixedUpdateNetwork()
    {
        if (GetInput(out NetworkInputData data))
        {
            // 1. 시선 방향 계산 (Camera Look Direction)
            Quaternion lookRotation = Quaternion.Euler(0, data.yaw, 0);

            // 2. 이동 벡터 계산 (Movement Vector Calculation)
            Vector3 moveDirection = lookRotation * Vector3.forward * data.Move.y + lookRotation * Vector3.right * data.Move.x;
            moveDirection.Normalize();

            // 3. 몸통 회전 (Body Rotation Logic)
            if (data.Move.sqrMagnitude > k_RotationThreshold)
            {
                // [Requirement] 이동 중일 경우, 몸통이 무조건 현재 시점 방향으로 고정
                transform.rotation = lookRotation;
            }
            else
            {
                // [Requirement] 몸통과 머리의 회전 각도가 90도 이상 차이날 수 없음
                // 90도 이상 회전시키려고 할 경우, 머리의 회전과 함께 몸통이 해당 방향으로 같이 회전
                float currentBodyYaw = transform.rotation.eulerAngles.y;
                float headYaw = data.yaw;
                float deltaAngle = Mathf.DeltaAngle(currentBodyYaw, headYaw);

                if (Mathf.Abs(deltaAngle) > 90f)
                {
                     // 90도를 초과하는 만큼 몸통을 회전시켜 정해진 각도 내로 유지
                     float targetBodyYaw = headYaw - (90f * Mathf.Sign(deltaAngle));
                     transform.rotation = Quaternion.Euler(0, targetBodyYaw, 0);
                }
            }

            float currentMoveSpeed = m_moveSpeed;
            float currentSprintSpeed = m_sprintSpeed;
            float currentJumpHeight = m_jumpHeight;
            float currentGravity = m_gravity;

            // [Optimization] 캐싱된 매니저 사용 및 null 체크 간소화
            if (m_physicsManager != null && m_physicsManager.Object.IsValid)
            {
                currentGravity = m_physicsManager.CurrentGravity;
                currentJumpHeight = m_physicsManager.JumpHeight;
                float speedMult = m_physicsManager.GlobalSpeedMultiplier;
                
                currentMoveSpeed *= speedMult;
                currentSprintSpeed *= speedMult;
            }
            else if (GlobalPhysicsManager.Instance != null) // 혹시 null이었다가 나중에 생겼을 경우 재캐싱 시도
            {
                 m_physicsManager = GlobalPhysicsManager.Instance;
            }

            // [Gravity Logic] 고정 중력 or 계수 적용
            if (m_useFixedGravity)
            {
                currentGravity = m_fixedGravityValue;
            }
            else
            {
                currentGravity *= GravityScale;
            }
            
            // 인터페이스용 프로퍼티 업데이트
            CurrentGravity = currentGravity;

            float targetSpeed = data.buttons.IsSet(MyButtons.Sprint) ? currentSprintSpeed : currentMoveSpeed;
            if (data.Move == Vector2.zero) targetSpeed = 0.0f;

            // [Optimization] Robust Ground Check using Pre-calculated Mask
            bool grounded = m_controller.isGrounded;
            if (!grounded)
            {
                float radius = m_controller.radius;
                Vector3 spherePos = transform.position + Vector3.down * (radius * 0.2f);
                // [Optimization] 미리 계산된 m_finalGroundMask 사용
                grounded = Physics.CheckSphere(spherePos, radius * 0.9f, m_finalGroundMask, QueryTriggerInteraction.Ignore);
            }
            IsGrounded = grounded;

            // [Debug] 점프 입력 및 상태 진단 (문제 해결 시 주석 처리)
            if (data.buttons.IsSet(MyButtons.Jump))
            {
               // Debug.Log($"[JumpDebug] Button Held. Grounded: {IsGrounded}");
            }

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
                    // Debug.Log($"[JumpDebug] Jump Triggered! Height: {m_controller.height}, Gravity: {currentGravity}");
                    
                    // [Requirement] 점프 높이는 캐릭터의 키(height)만큼 설정
                    float targetJumpHeight = m_controller.height;

                    // v = sqrt(h * -2 * g)
                    float jumpVelocity = Mathf.Sqrt(targetJumpHeight * -2f * currentGravity);
                    Velocity = new Vector3(Velocity.x, jumpVelocity, Velocity.z);
                    IsGrounded = false;
                }
            }
            else
            {
                /*
                if (data.buttons.WasPressed(_prevButtons, MyButtons.Jump))
                {
                     Debug.Log($"[JumpDebug] Jump Ignored - Not Grounded. (Move: {data.Move})");
                }
                */
                // 중력 적용
                Vector3 currentVelocity = Velocity;
                currentVelocity.y += currentGravity * Runner.DeltaTime;
                Velocity = currentVelocity;
            }

            // 최종 이동 벡터 계산
            Vector3 finalMove = moveDirection * targetSpeed;
            finalMove.y = Velocity.y; // Y축은 물리 연산된 속도 사용
            
            // [Fix] 계산된 이동 속도를 네트워크 프로퍼티에 동기화 (Render 애니메이션용)
            Velocity = finalMove;

            // CharacterController 이동
            m_controller.Move(finalMove * Runner.DeltaTime);

            // [Refactor] 애니메이션 업데이트는 Render()로 이동하여 프록시 동기화 지원
            // UpdateAnimations(targetSpeed, data.buttons.IsSet(MyButtons.Jump), IsGrounded);
            
            // Store current buttons for next frame
            _prevButtons = data.buttons;
        }
    }

    public override void Render()
    {
        if (m_animator == null) return;

        // [기능] 프록시 클라이언트 애니메이션 동기화
        // Networked 프로퍼티인 Velocity와 IsGrounded를 사용하여 애니메이션 상태 업데이트
        
        // 1. 속도 계산 (Y축 제외)
        var flatVel = Velocity;
        flatVel.y = 0;
        float speed = flatVel.magnitude;

        // 2. 파라미터 업데이트 (Damping 적용으로 부드러운 전환)
        // [Refine] 0.1f ~ 0.2f 정도의 dampingTime을 주어 급격한 변화 방지
        m_animator.SetFloat(m_animIDSpeed, speed, 0.15f, Runner.DeltaTime);
        m_animator.SetFloat(m_animIDMotionSpeed, 1.0f);
        m_animator.SetBool(m_animIDGrounded, IsGrounded);
        
        // 점프 트리거 처리
        // 현재는 'Jump' bool 파라미터가 트리거가 아닌 상태값으로 관리된다면 아래 로직으로 충분합니다.
        // 점프 순간을 완벽하게 포착하려면 NetworkButtons를 Render에서도 조회하거나 별도의 RPC가 필요할 수 있으나,
        // 여기서는 수평 속도와 접지 여부로 상태를 추론합니다.
        
        // 간단한 접근: 지면에 없고 위로 상승 중이면 점프 상태로 간주
        bool isJumping = !IsGrounded && Velocity.y > 0.1f;
        m_animator.SetBool(m_animIDJump, isJumping);
        
        // 낙하 상태 (지면에 없고 아래로 떨어지는 중)
        m_animator.SetBool(m_animIDFreeFall, !IsGrounded && Velocity.y <= 0);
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
    
    // GravityScale은 이미 Networked Property로 구현됨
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
        float gravityFactor = Mathf.Max(0.1f, GravityScale);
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
    /// [기능]: 중력 계수를 설정합니다. (StateAuthority 전용)
    /// </summary>
    public void SetGravityScale(float scale)
    {
        if (HasStateAuthority)
        {
            GravityScale = scale;
            Debug.Log($"[SimpleNetworkPlayerController] 중력 계수 변경됨: {GravityScale}");
        }
    }

    #endregion
}
}

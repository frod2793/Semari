using UnityEngine;
using UnityEngine.InputSystem;
using Fusion;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif


/* Note: animations are called via the controller for both the character and capsule using animator null checks
 */

namespace StarterAssets
{
    [RequireComponent(typeof(CharacterController))]
#if ENABLE_INPUT_SYSTEM

    [RequireComponent(typeof(PlayerInput))]
#endif
    public class ThirdPersonController : NetworkBehaviour
    {
        #region 설정 필드 (Configuration Fields)
        [Header("플레이어 (Player)")]
        [Tooltip("캐릭터 이동 속도 (m/s)")]
        public float MoveSpeed = 2.0f;

        [Tooltip("캐릭터 전력질주 속도 (m/s)")]
        public float SprintSpeed = 5.335f;

        [Tooltip("이동 방향을 향해 회전하는 속도")]
        [Range(0.0f, 1f)]
        public float RotationSmoothTime = 0.12f;

        [Tooltip("가속 및 감속 비율")]
        public float SpeedChangeRate = 10.0f;


        public AudioClip LandingAudioClip;
        public AudioClip[] FootstepAudioClips;
        [Range(0, 1)] public float FootstepAudioVolume = 0.5f;

        [Space(10)]
        [Tooltip("플레이어가 점프할 수 있는 높이")]
        public float JumpHeight = 1.2f;

        [Tooltip("캐릭터 자체 중력 값. 엔진 기본값은 -9.81f")]
        public float Gravity = -15.0f;

        [Space(10)]
        [Tooltip("다시 점프할 수 있을 때까지 필요한 시간. 0f로 설정하면 즉시 점프 가능")]
        public float JumpTimeout = 0.50f;

        [Tooltip("낙하 상태로 진입하기 전 대기 시간. 계단을 내려갈 때 유용함")]
        public float FallTimeout = 0.15f;

        [Header("접지 판정 (Player Grounded)")]
        [Tooltip("캐릭터가 땅에 있는지 여부 (CharacterController의 내장 grounded 체크와 별개)")]
        [Networked] public bool Grounded { get; set; }

        [Tooltip("거친 지형을 위한 오프셋")]
        public float GroundedOffset = -0.14f;

        [Tooltip("접지 체크 반경. CharacterController의 반경과 일치해야 함")]
        public float GroundedRadius = 0.28f;

        [Tooltip("캐릭터가 땅으로 인식할 레이어")]
        public LayerMask GroundLayers;




        // player
        // [Fix] 상태 변수 동기화 ([Networked])로 재시뮬레이션 시 상태 복원 보장
        [Networked] public float Speed { get; set; }
        [Networked] public float AnimationBlend { get; set; }
        [Networked] private float _targetRotation { get; set; }
        [Networked] public float VerticalVelocity { get; set; }
        [Networked] public float MotionSpeed { get; set; }
        [Networked] public NetworkBool IsJumping { get; set; }
        [Networked] public NetworkBool IsFreeFalling { get; set; }
        
        // _rotationVelocity는 Mathf.SmoothDampAngle의 ref 파라미터로 사용되므로 일반 필드로 유지
        private float _rotationVelocity; 
        private float _terminalVelocity = 53.0f;

        // timeout deltatime
        private float _jumpTimeoutDelta;
        private float _fallTimeoutDelta;

#if ENABLE_INPUT_SYSTEM
        private PlayerInput _playerInput;
#endif

        private CharacterController _controller;
        private StarterAssetsInputs _input;


        private const float _threshold = 0.01f;
        #endregion

        #region 속성 및 초기화 (Properties & Initialization)
        private bool IsCurrentDeviceMouse
        {
            get
            {
#if ENABLE_INPUT_SYSTEM

                return _playerInput != null && _playerInput.currentControlScheme == "KeyboardMouse";
#else
				return false;
#endif
            }
        }


        private void Awake()
        {


            // [Fix] FixedUpdateNetwork가 Start보다 먼저 실행될 수 있으므로 Awake에서 초기화

            _controller = GetComponent<CharacterController>();
            _input = GetComponent<StarterAssetsInputs>();
#if ENABLE_INPUT_SYSTEM
            _playerInput = GetComponent<PlayerInput>();
#endif
        }


        private void Start()
        {

            _jumpTimeoutDelta = JumpTimeout;
            _fallTimeoutDelta = FallTimeout;
            
            Debug.Log($"[ThirdPersonController] Started on {gameObject.name}. HasInputAuth: {Object.HasInputAuthority}");
        }
        #endregion

        #region 네트워크 생명주기 (Network Lifecycle)
        public override void Spawned()
        {
            // [Feature] "움직임 로직 통일" 요청 반영
            // Proxy(참여자)도 호스트와 동일한 CharacterController 기반의 물리/이동 로직을 수행합니다.
            // NetworkTransform은 위치 오차 보정 역할을 수행합니다.
            if (_controller != null) 
            {
                _controller.enabled = true;
                // Debug.Log($"[ThirdPersonController] CharacterController Enabled for Simulation (IsProxy={!Object.HasInputAuthority && !Object.HasStateAuthority})");
            }
            
            // [Fix] Networked 변수 초기화
            Grounded = true;
        }

        private NetworkCharacterBridge _bridge;

        public override void FixedUpdateNetwork()
        {
            if (_bridge == null) _bridge = GetComponent<NetworkCharacterBridge>();

            // [Fix] 참여자 2배 속도 이슈 해결 (권한 중첩 방지)
            // 1. 내가 입력 권한자(로컬 플레이어)라면 항상 시뮬레이션 수행 (Prediction)
            // 2. 내가 상태 권한자(호스트)라면:
            //    - 'Client Authority' 모드가 아닐 때만 시뮬레이션 수행 (Server-Side Simulation)
            //    - 'Client Authority' 모드라면 시뮬레이션을 건너뜀 (Bridge에서 스냅한 위치 유지)
            
            bool isClientAuth = _bridge != null && _bridge.UseClientAuth;
            bool shouldSimulate = Object.HasInputAuthority || (Object.HasStateAuthority && !isClientAuth);

            if (shouldSimulate)
            {
                JumpAndGravity();
                GroundedCheck();
                Move();
            }
        }
        #endregion

        #region 이동 및 물리 로직 (Movement & Physics Logic)
        private void GroundedCheck()
        {
            // set sphere position, with offset
            Vector3 spherePosition = new Vector3(transform.position.x, transform.position.y - GroundedOffset,
                transform.position.z);
            Grounded = Physics.CheckSphere(spherePosition, GroundedRadius, GroundLayers,
                QueryTriggerInteraction.Ignore);
        }




        // [Feature] "참여자도 호스트의 조작 방식 사용": 외부(네트워크)에서 카메라 회전값 주입
        public float ViewYaw { get; set; }

        private void Move()
        {
            if (_input == null || _controller == null)
            {
                Debug.LogWarning($"[ThirdPersonController] Move blocked: _input={(_input == null)}, _controller={(_controller == null)}");
                return;
            }

            // set target speed based on move speed, sprint speed and if sprint is pressed
            float targetSpeed = _input.sprint ? SprintSpeed : MoveSpeed;

            // a simplistic acceleration and deceleration designed to be easy to remove, replace, or iterate upon

            // note: Vector2's == operator uses approximation so is not floating point error prone, and is cheaper than magnitude
            // if there is no input, set the target speed to 0
            if (_input.move == Vector2.zero) targetSpeed = 0.0f;

            // [Fix] 재시뮬레이션 문제 해결:
            // CharacterController.velocity는 롤백되지 않으므로, 이를 기반으로 가속하면 속도가 무한히 중첩되어 맵을 탈출하는 버그가 발생합니다.
            // 반드시 Fusion이 관리하는 [Networked] 변수인 'Speed'를 기준으로 다음 속도를 계산해야 합니다.
            float currentHorizontalSpeed = Speed;

            float speedOffset = 0.1f;
            float inputMagnitude = _input.analogMovement ? _input.move.magnitude : 1f;

            // FixedUpdateNetwork에서 호출되므로 Runner.DeltaTime을 사용합니다.
            // [Fix] 비결정론적 요소(Time.deltaTime) 제거 -> Runner.DeltaTime 사용
            float dt = Runner.DeltaTime;

            // [Fix] 로컬-서버 싱크 문제 해결:
            // 에셋 원본 로직과 달리, 클라이언트 예측을 위해 입력 권한자도 속도 계산을 수행합니다.
            // FixedUpdateNetwork의 shouldSimulate 조건으로 실행 여부가 결정됩니다.
            if (currentHorizontalSpeed < targetSpeed - speedOffset || currentHorizontalSpeed > targetSpeed + speedOffset)
            {
                Speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude, dt * SpeedChangeRate);
                Speed = Mathf.Round(Speed * 1000f) / 1000f;
            }
            else
            {
                Speed = targetSpeed;
            }
            
            if (_input.move == Vector2.zero) Speed = 0f;
            if (float.IsNaN(Speed) || float.IsInfinity(Speed)) Speed = 0f;

            AnimationBlend = Mathf.Lerp(AnimationBlend, targetSpeed, dt * SpeedChangeRate);
            if (AnimationBlend < 0.01f) AnimationBlend = 0f;

            // normalise input direction
            Vector3 inputDirection = new Vector3(_input.move.x, 0.0f, _input.move.y).normalized;

            // note: Vector2's != operator uses approximation so is not floating point error prone, and is cheaper than magnitude
            // if there is a move input rotate player when the player is moving
            if (_input.move != Vector2.zero)
            {
                // [Refactor] _mainCamera 대신 주입받은 ViewYaw 사용
                // 호스트는 로컬 카메라, 클라이언트(Proxy)는 네트워크로 받은 값을 사용
                _targetRotation = Mathf.Atan2(inputDirection.x, inputDirection.z) * Mathf.Rad2Deg + ViewYaw;
                
                // [Fix] SmoothDampAngle에도 dt(Runner.DeltaTime) 명시적 전달
                float rotation = Mathf.SmoothDampAngle(transform.eulerAngles.y, _targetRotation, ref _rotationVelocity,
                    RotationSmoothTime, float.PositiveInfinity, dt);

                // rotate to face input direction relative to camera position
                transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
            }


            Vector3 targetDirection = Quaternion.Euler(0.0f, _targetRotation, 0.0f) * Vector3.forward;

            // [Modification] 입력 방향이 없을 경우 수평 이동 벡터를 제외합니다.
            Vector3 horizontalMovement = (_input.move != Vector2.zero) ? targetDirection.normalized * (Speed * dt) : Vector3.zero;

            // [Safety Fix] 최종 이동 벡터 유효성 검사
            Vector3 movement = horizontalMovement + new Vector3(0.0f, VerticalVelocity, 0.0f) * dt;

            if (float.IsNaN(movement.x) || float.IsInfinity(movement.x) ||
                float.IsNaN(movement.y) || float.IsInfinity(movement.y) ||
                float.IsNaN(movement.z) || float.IsInfinity(movement.z))
            {
                movement = Vector3.zero;
            }

            // move the player
            if (movement.sqrMagnitude > 0.0001f)
            {
                // Debug.Log($"[ThirdPersonController] Move Called: {movement}. Speed: {_speed}");
            }
            _controller.Move(movement);
            
            // [State Update] Animation을 위한 MotionSpeed 업데이트
            MotionSpeed = inputMagnitude;
        }


        private void JumpAndGravity()
        {
            if (_input == null || Runner == null) return;

            float dt = Runner.DeltaTime;

            if (Grounded)
            {
                // reset the fall timeout timer
                _fallTimeoutDelta = FallTimeout;

                // [State Update]
                IsJumping = false;
                IsFreeFalling = false;

                // stop our velocity dropping infinitely when grounded
                if (VerticalVelocity < 0.0f)
                {
                    VerticalVelocity = -2f;
                }

                // Jump
                if (_input.jump && _jumpTimeoutDelta <= 0.0f)
                {
                    // the square root of H * -2 * G = how much velocity needed to reach desired height
                    VerticalVelocity = Mathf.Sqrt(JumpHeight * -2f * Gravity);

                    // [State Update]
                    IsJumping = true;
                }

                // jump timeout
                if (_jumpTimeoutDelta >= 0.0f)
                {
                    _jumpTimeoutDelta -= dt;
                }
            }
            else
            {
                // reset the jump timeout timer
                _jumpTimeoutDelta = JumpTimeout;

                // fall timeout
                if (_fallTimeoutDelta >= 0.0f)
                {
                    _fallTimeoutDelta -= dt;
                }
                else
                {
                    // [State Update]
                    IsFreeFalling = true;
                }

                // if we are not grounded, do not jump
                _input.jump = false;
            }

            // apply gravity over time if under terminal (multiply by delta time twice to linearly speed up over time)
            if (VerticalVelocity < _terminalVelocity)
            {
                VerticalVelocity += Gravity * dt;
            }

            if (float.IsNaN(VerticalVelocity) || float.IsInfinity(VerticalVelocity)) VerticalVelocity = 0f;
        }
        #endregion

        #region 헬퍼 및 디버그 (Helpers & Debug)
        private void OnDrawGizmosSelected()
        {
            Color transparentGreen = new Color(0.0f, 1.0f, 0.0f, 0.35f);
            Color transparentRed = new Color(1.0f, 0.0f, 0.0f, 0.35f);

            bool isGrounded = true;
            try
            {
                // [Safety] Networked 속성은 Spawned 상태에서만 접근 가능
                if (Object != null && Object.IsValid)
                {
                    isGrounded = Grounded;
                }
            }
            catch
            {
                // 에디터 모드 등에서는 기본값 사용
            }

            if (isGrounded) Gizmos.color = transparentGreen;
            else Gizmos.color = transparentRed;

            // when selected, draw a gizmo in the position of, and matching radius of, the grounded collider
            Gizmos.DrawSphere(
                new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z),
                GroundedRadius);
        }

        private float _logTimer;
        
        private void Update()
        {
            // [Debug] 로컬 플레이어 실시간 속도 로그 (0.2초 간격)
            // 배포 시 제거하거나 조건부 컴파일(#if UNITY_EDITOR) 권장
            if (Object != null && Object.HasInputAuthority)
            {
                _logTimer += Time.deltaTime;
                if (_logTimer > 0.2f)
                {
                    _logTimer = 0f;
                    var currentVel = _controller != null ? _controller.velocity.magnitude : 0f;
                    Debug.Log($"<color=cyan>[Player Speed]</color> MoveSpeed(Set): {Speed:F2} | PureVelocity(Real): {currentVel:F2} | KPH: {currentVel * 3.6f:F1}");
                }
            }
        }

        private void OnFootstep(AnimationEvent animationEvent)
        {
            if (animationEvent.animatorClipInfo.weight > 0.5f)
            {
                if (FootstepAudioClips.Length > 0)
                {
                    var index = Random.Range(0, FootstepAudioClips.Length);
                    AudioSource.PlayClipAtPoint(FootstepAudioClips[index], transform.TransformPoint(_controller.center), FootstepAudioVolume);
                }
            }
        }

        private void OnLand(AnimationEvent animationEvent)
        {
            if (animationEvent.animatorClipInfo.weight > 0.5f)
            {
                AudioSource.PlayClipAtPoint(LandingAudioClip, transform.TransformPoint(_controller.center), FootstepAudioVolume);
            }
        }
        #endregion
    }
}
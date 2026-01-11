using UnityEngine;
using UnityEngine.InputSystem;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: Unity Input System의 이벤트를 받아 Fusion 네트워크 전송용 데이터로 변환/저장하는 핸들러입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerInputHandler : MonoBehaviour
    {
        [Header("이동 설정 (Movement Settings)")]
        [SerializeField] private bool m_analogMovement;

        [Header("마우스 커서 설정 (Mouse Cursor)")]
        [SerializeField] private bool m_cursorLocked = true;
        [SerializeField] private bool m_cursorInputForLook = true;

        // NetworkManager에서 접근 가능한 공개 프로퍼티
        public Vector2 MoveInput { get; set; }
        public Vector2 LookInput { get; set; }
        public bool JumpInput { get; set; }
        public bool SprintInput { get; set; }
        
        public bool CursorInputForLook
        {
            get => m_cursorInputForLook;
            set => m_cursorInputForLook = value;
        }

        private PlayerInput m_playerInput;

        #region 유니티 생명주기 (Unity Lifecycle)
        [Header("입력 시스템 설정 (Input System Settings)")]
        [SerializeField] private InputActionAsset m_inputActionAsset; // 인스펙터 할당용

        private void Awake()
        {
            m_playerInput = GetComponent<PlayerInput>();
            
            // 컴포넌트가 없으면 동적 추가 (안전장치)
            if (m_playerInput == null)
            {
                Debug.LogWarning("[PlayerInputHandler] PlayerInput component missing! Adding dynamically...");
                m_playerInput = gameObject.AddComponent<PlayerInput>();
            }

            // InputActionAsset 할당 및 설정 강제
            if (m_playerInput.actions == null && m_inputActionAsset != null)
            {
                m_playerInput.actions = m_inputActionAsset;
            }

            // 설정 적용 (SendMessages & Player Map)
            m_playerInput.notificationBehavior = PlayerNotifications.SendMessages;

            if (m_playerInput.actions != null)
            {
                m_playerInput.defaultActionMap = "Player";
                m_playerInput.SwitchCurrentActionMap("Player");
                Debug.Log($"[PlayerInputHandler] Initialize Success. ActionAsset: {m_playerInput.actions.name}");
            }
            else
            {
                Debug.LogError("[PlayerInputHandler] CRITICAL: Input Action Asset is NOT assigned! Please assign it in Inspector.");
            }
        }

        private void Start()
        {
            SetCursorState(m_cursorLocked);
            Debug.Log("[PlayerInputHandler] Start() called. Ready to receive inputs.");
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            SetCursorState(m_cursorLocked);
        }
        #endregion

        #region 입력 메시지 (Input Messages - SendMessages from PlayerInput)
        // PlayerInput 컴포넌트가 SendMessages 모드일 때 자동 호출됨

        public void OnMove(InputValue value)
        {
            MoveInput = value.Get<Vector2>();
            // Debug.Log($"[PlayerInputHandler] OnMove: {MoveInput}");
        }

        public void OnLook(InputValue value)
        {
            LookInput = value.Get<Vector2>();
            // Debug.Log($"[PlayerInputHandler] OnLook: {LookInput}");
            
            // Accumulate mouse input immediately
            AccumulateLookInput();
        }

        public void OnJump(InputValue value)
        {
            JumpInput = value.isPressed;
            Debug.Log($"[PlayerInputHandler] OnJump: {JumpInput}");
        }

        public float ViewPitch { get; private set; }
        public float ViewYaw { get; private set; }

        [Header("시점 설정 (Look Settings)")]
        [SerializeField] private float m_lookSensitivity = 1.0f;
        [SerializeField] private float m_topClamp = 90.0f;
        [SerializeField] private float m_bottomClamp = -90.0f;

        private void Update()
        {
            AccumulateLookInput();
        }

        private void AccumulateLookInput()
        {
            if (LookInput.sqrMagnitude >= 1e-5f) // 임계값 낮춤
            {
                // Pitch (수직, X축 회전)
                // 마우스 Y 입력을 위로 올리면(+) 화면이 위를 봐야 하므로, Pitch는 감소(-)해야 Unity 좌표계에서 고개가 들림 (X축 -회전)
                // 하지만 보통 Mouse Y Up -> Pitch Down (Look Up)이 표준. 구현에 따라 부호 확인 필요.
                // 여기서는 -LookInput.y를 사용하여 마우스 위 -> Pitch 감소 -> 고개 들기로 가정
                float pitchDelta = -LookInput.y * m_lookSensitivity;
                float yawDelta = LookInput.x * m_lookSensitivity;

                // [Optional] 프레임 보정 (Mouse Delta는 이미 프레임 단위일 수 있으나, 민감도 조절용)
                
                ViewPitch += pitchDelta;
                ViewPitch = Mathf.Clamp(ViewPitch, m_bottomClamp, m_topClamp);

                // Yaw (수평, Y축 회전)
                ViewYaw += yawDelta;
            }

            // [중요] SendMessages 방식이나 Input System 설정에 따라 입력이 멈췄을 때 (0,0) 이벤트가
            // 제때 들어오지 않아 회전이 멈추지 않는 현상을 방지하기 위해 사용 후 초기화합니다.
            // (Continuous 입력이 아닌 Delta 입력으로 취급)
            LookInput = Vector2.zero;
        }

        public void OnSprint(InputValue value)
        {
            SprintInput = value.isPressed;
        }
        #endregion

        private void SetCursorState(bool newState)
        {
            Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
        }
    }
}

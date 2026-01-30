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
        public bool InteractInput { get; set; }
        public int HotbarInput { get; set; } // [New] 0: None, 1~5: Slot Index
        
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

        public float ViewPitch { get; private set; }
        public float ViewYaw { get; private set; }

        [Header("시점 설정 (Look Settings)")]
        [SerializeField] private float m_lookSensitivity = 1.0f;
        [SerializeField] private float m_topClamp = 90.0f;
        [SerializeField] private float m_bottomClamp = -90.0f;

        private void Update()
        {
            AccumulateLookInput();
            PollButtonInputs();
        }

        private void PollButtonInputs()
        {
            if (m_playerInput != null && m_playerInput.actions != null)
            {
                // [Fix] Event 방식 대신 Polling 방식으로 버튼 상태를 매 프레임 정확히 가져옴
                // SendMessages 방식에서 가끔 Release 이벤트를 놓치는 문제 해결
                JumpInput = m_playerInput.actions["Jump"].IsPressed();
                SprintInput = m_playerInput.actions["Sprint"].IsPressed();
                InteractInput = m_playerInput.actions["Interact"].IsPressed();

                // [Feature] Hotbar Input (1-5)
                // Note: Input System ActionMap에 "Hotbar1"..."Hotbar5"를 추가하는 것이 정석이나,
                // 여기서는 편의상 Keyboard 클래스를 직접 폴링하여 처리합니다.
                HotbarInput = 0;
                if (Keyboard.current.digit1Key.wasPressedThisFrame) HotbarInput = 1;
                else if (Keyboard.current.digit2Key.wasPressedThisFrame) HotbarInput = 2;
                else if (Keyboard.current.digit3Key.wasPressedThisFrame) HotbarInput = 3;
                else if (Keyboard.current.digit4Key.wasPressedThisFrame) HotbarInput = 4;
                else if (Keyboard.current.digit5Key.wasPressedThisFrame) HotbarInput = 5;
            }
        }

        private void AccumulateLookInput()
        {
            if (LookInput.sqrMagnitude >= 1e-5f) // 임계값 낮춤
            {
                // [Feature] GameSettingsManager에서 감도 수치 반영
                float finalSensitivity = m_lookSensitivity;
                if (Systems.GameSettingsManager.Instance != null)
                {
                    finalSensitivity *= Systems.GameSettingsManager.Instance.MouseSensitivity;
                }

                // Pitch (수직, X축 회전)
                float pitchDelta = -LookInput.y * finalSensitivity;
                float yawDelta = LookInput.x * finalSensitivity;

                ViewPitch += pitchDelta;
                ViewPitch = Mathf.Clamp(ViewPitch, m_bottomClamp, m_topClamp);

                // Yaw (수평, Y축 회전)
                ViewYaw += yawDelta;
            }

            // [중요] Delta 입력으로 취급하여 사용 후 초기화
            LookInput = Vector2.zero;
        }

        // Event Handlers for Values (Move/Look) are kept
        // Button Handlers removed in favor of PollButtonInputs
        /*
        public void OnJump(InputValue value) { JumpInput = value.isPressed; }
        public void OnSprint(InputValue value) { SprintInput = value.isPressed; }
        public void OnInteract(InputValue value) { InteractInput = value.isPressed; }
        */
        #endregion

        private void SetCursorState(bool newState)
        {
            Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
        }
    }
}

using UnityEngine;
using UnityEngine.InputSystem;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: Unity Input System의 이벤트를 받아 Fusion 네트워크 전송용 데이터로 변환/저장하는 핸들러입니다.
    /// [작성자]: 윤승종 (수정: Antigravity)
    /// [수정 날짜]: 2026-02-12
    /// [마지막 수정 작성자]: Antigravity
    /// [수정 내용]: 코드 스타일 표준화 및 입력 처리 로직 최적화
    /// </summary>
    public class PlayerInputHandler : MonoBehaviour
    {
        #region 설정 변수 (Inspector)
        [Header("이동 및 시점 설정")]
        [SerializeField] private float m_lookSensitivity = 1.0f;
        [SerializeField] private float m_topClamp = 90.0f;
        [SerializeField] private float m_bottomClamp = -90.0f;
        [SerializeField] private bool m_cursorLocked = true;

        [Header("입력 시스템 참조")]
        [SerializeField] private InputActionAsset m_inputActionAsset;
        #endregion

        #region 공개 프로퍼티 (Public Properties)
        public Vector2 MoveInput { get; internal set; }
        public Vector2 LookInput { get; internal set; }
        public bool JumpInput { get; internal set; }
        public bool SprintInput { get; internal set; }
        public bool InteractInput { get; private set; }
        public bool DropInput { get; private set; }
        public bool ThrowInput { get; private set; }
        public int HotbarInput { get; private set; }
        
        public bool CursorInputForLook { get; internal set; } = true;
        
        public float ViewPitch { get; private set; }
        public float ViewYaw { get; private set; }
        #endregion

        #region 내부 필드 (Internal Fields)
        private PlayerInput m_playerInput;
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        private void Awake()
        {
            m_playerInput = GetComponent<PlayerInput>();
            
            if (m_playerInput == null)
            {
                Debug.LogWarning("[PlayerInputHandler] PlayerInput 컴포넌트가 없습니다. 동적으로 추가합니다.");
                m_playerInput = gameObject.AddComponent<PlayerInput>();
            }

            if (m_playerInput.actions == null && m_inputActionAsset != null)
            {
                m_playerInput.actions = m_inputActionAsset;
            }

            m_playerInput.notificationBehavior = PlayerNotifications.SendMessages;

            if (m_playerInput.actions != null)
            {
                m_playerInput.SwitchCurrentActionMap("Player");
            }
            else
            {
                Debug.LogError("[PlayerInputHandler] Action Asset이 할당되지 않았습니다.");
            }
        }

        private void Start()
        {
            SetCursorState(m_cursorLocked);
        }

        private void Update()
        {
            AccumulateLookInput();
            PollButtonInputs();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            SetCursorState(m_cursorLocked);
        }
        #endregion

        #region 입력 콜백 (Input Callbacks)
        public void OnMove(InputValue value)
        {
            MoveInput = value.Get<Vector2>();
        }

        public void OnLook(InputValue value)
        {
            LookInput = value.Get<Vector2>();
        }
        #endregion

        #region 내부 처리 로직 (Internal Logic)
        /// <summary>
        /// [기능]: 매 프레임 버튼 상태를 확인하여 입력 상태를 갱신합니다.
        /// </summary>
        private void PollButtonInputs()
        {
            if (m_playerInput == null || m_playerInput.actions == null) return;

            // 지속 입력 (IsPressed)
            JumpInput = m_playerInput.actions["Jump"].IsPressed();
            SprintInput = m_playerInput.actions["Sprint"].IsPressed();
            InteractInput = m_playerInput.actions["Interact"].IsPressed();

            // 단발성 입력 (Keyboard direct polling)
            if (Keyboard.current != null)
            {
                if (Keyboard.current.digit1Key.wasPressedThisFrame) HotbarInput = 1;
                else if (Keyboard.current.digit2Key.wasPressedThisFrame) HotbarInput = 2;
                else if (Keyboard.current.digit3Key.wasPressedThisFrame) HotbarInput = 3;
                else if (Keyboard.current.digit4Key.wasPressedThisFrame) HotbarInput = 4;
                else if (Keyboard.current.digit5Key.wasPressedThisFrame) HotbarInput = 5;

                if (Keyboard.current.gKey.wasPressedThisFrame) DropInput = true;
                if (Keyboard.current.tKey.wasPressedThisFrame) ThrowInput = true;
            }
        }

        /// <summary>
        /// [기능]: 마우스 델타 입력을 누적하여 현재 시점 각도를 계산합니다.
        /// </summary>
        private void AccumulateLookInput()
        {
            float finalSensitivity = m_lookSensitivity;
            if (Systems.GameSettingsManager.Instance != null)
            {
                finalSensitivity *= Systems.GameSettingsManager.Instance.MouseSensitivity;
            }

            float pitchDelta = -LookInput.y * finalSensitivity;
            float yawDelta = LookInput.x * finalSensitivity;

            ViewPitch = Mathf.Clamp(ViewPitch + pitchDelta, m_bottomClamp, m_topClamp);
            ViewYaw += yawDelta;

            LookInput = Vector2.zero;
        }

        private void SetCursorState(bool newState)
        {
            Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
        }
        #endregion

        #region 공개 인터페이스 (Public Interface)
        public void SetInitialRotation(float pitch, float yaw)
        {
            ViewPitch = pitch;
            ViewYaw = yaw;
        }

        /// <summary>
        /// [기능]: 네트워크 전송이 완료된 단발성 입력을 초기화합니다.
        /// </summary>
        public void ResetOneShotInputs()
        {
            HotbarInput = 0;
            DropInput = false;
            ThrowInput = false;
        }
        #endregion
    }
}


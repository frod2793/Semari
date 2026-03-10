using UnityEngine;
using System;
using UnityEngine.InputSystem;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [설명]: Unity Input System의 이벤트를 받아 Fusion 네트워크 전송용 데이터로 변환 및 저장하는 핸들러 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerInputHandler : MonoBehaviour
    {
        #region 에디터 설정
        [Header("이동 및 시점 설정")]
        [Tooltip("[설명]: 마우스 시점 회전 감도입니다.")]
        [SerializeField] private float m_lookSensitivity = 1.0f;

        [Tooltip("[설명]: 시점의 상단 수직 각도 제한값입니다.")]
        [SerializeField] private float m_topClamp = 90.0f;

        [Tooltip("[설명]: 시점의 하단 수직 각도 제한값입니다.")]
        [SerializeField] private float m_bottomClamp = -90.0f;

        [Tooltip("[설명]: 초기 커서 잠금 상태 여부입니다.")]
        [SerializeField] private bool m_cursorLocked = true;

        [Header("입력 시스템 참조")]
        [Tooltip("[설명]: 사용할 InputActionAsset 리소스입니다.")]
        [SerializeField] private InputActionAsset m_inputActionAsset;
        #endregion

        #region 내부 필드
        private PlayerInput m_playerInput;
        #endregion

        #region 프로퍼티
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

        #region 유니티 생명주기
        private void Awake()
        {
            InitializeInput();
        }

        private void OnEnable()
        {
            if (m_playerInput != null && m_playerInput.actions == null)
            {
                Debug.LogWarning($"[Input] {gameObject.name}의 PlayerInput.actions가 유효하지 않아 재초기화를 시도합니다.");
                InitializeInput();
            }
        }

        private void Start()
        {
            SetCursorState(m_cursorLocked);
            
            float currentSense = m_lookSensitivity;
            if (Systems.GameSettingsManager.Instance != null)
            {
                currentSense *= Systems.GameSettingsManager.Instance.MouseSensitivity;
            }
            Debug.Log($"[Input] ({gameObject.name}) 초기 감도 설정: {currentSense} (기본값: {m_lookSensitivity})");
        }

        private void Update()
        {
            AccumulateLookInput();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            SetCursorState(m_cursorLocked);
        }
        #endregion

        #region 초기화 및 바인딩 로직
        /// <summary>
        /// [설명]: PlayerInput 컴포넌트를 초기화하고 입력 에셋을 바인딩합니다.
        /// </summary>
        private void InitializeInput()
        {
            if (m_playerInput == null)
            {
                m_playerInput = GetComponent<PlayerInput>();
            }
            
            if (m_playerInput == null)
            {
                Debug.LogWarning("[Input] PlayerInput 컴포넌트를 찾을 수 없어 새로 추가합니다.");
                m_playerInput = gameObject.AddComponent<PlayerInput>();
            }

            if (m_playerInput != null)
            {
                if (m_playerInput.actions == null && m_inputActionAsset != null)
                {
                    m_playerInput.actions = m_inputActionAsset;
                }

                m_playerInput.notificationBehavior = PlayerNotifications.SendMessages;
                m_playerInput.defaultActionMap = "Player";
                
                if (m_playerInput.actions != null)
                {
                    m_playerInput.actions.Enable();
                    m_playerInput.SwitchCurrentActionMap("Player");
                    Debug.Log($"[Input] ({gameObject.name}) 입력 초기화 성공. 현재 맵: {m_playerInput.currentActionMap.name}");
                }
                else
                {
                    Debug.LogError($"[Input] ({gameObject.name}) InputActionAsset이 할당되지 않았습니다.");
                }
            }
        }
        #endregion

        #region 입력 콜백
        public void OnMove(InputValue value)
        {
            MoveInput = value.Get<Vector2>();
        }

        public void OnLook(InputValue value)
        {
            LookInput = value.Get<Vector2>();
        }

        public void OnJump(InputValue value)
        {
            JumpInput = value.isPressed;
            if (JumpInput) Debug.Log("[Input] Jump Pressed");
        }

        public void OnSprint(InputValue value)
        {
            SprintInput = value.isPressed;
            if (SprintInput) Debug.Log("[Input] Sprint Pressed");
        }

        public void OnInteract(InputValue value)
        {
            InteractInput = value.isPressed;
            if (InteractInput) Debug.Log("[Input] Interact Pressed");
        }

        public void OnCollect(InputValue value)
        {
            if (value.isPressed)
            {
                InteractInput = true;
                Debug.Log("[Input] Collect Pressed (Trigger Interface)");
            }
        }

        public void OnDrop(InputValue value)
        {
            if (value.isPressed)
            {
                DropInput = true;
                Debug.Log("[Input] Drop Pressed");
            }
        }

        public void OnThrow(InputValue value)
        {
            if (value.isPressed)
            {
                ThrowInput = true;
                Debug.Log("[Input] Throw Pressed");
            }
        }

        public void OnHotbar1(InputValue value) { if (value.isPressed) { HotbarInput = 1; } }
        public void OnHotbar2(InputValue value) { if (value.isPressed) { HotbarInput = 2; } }
        public void OnHotbar3(InputValue value) { if (value.isPressed) { HotbarInput = 3; } }
        public void OnHotbar4(InputValue value) { if (value.isPressed) { HotbarInput = 4; } }
        public void OnHotbar5(InputValue value) { if (value.isPressed) { HotbarInput = 5; } }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [설명]: 마우스 입력과 설정된 감도를 바탕으로 시점 회전값을 계산합니다.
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

        /// <summary>
        /// [설명]: 커서의 잠금 상태를 제어합니다.
        /// </summary>
        /// <param name="newState">잠금 여부</param>
        private void SetCursorState(bool newState)
        {
            Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [설명]: 초기 시점 회전값을 강제로 설정합니다.
        /// </summary>
        /// <param name="pitch">수직 각도</param>
        /// <param name="yaw">수평 각도</param>
        public void SetInitialRotation(float pitch, float yaw)
        {
            ViewPitch = pitch;
            ViewYaw = yaw;
        }

        /// <summary>
        /// [설명]: 네트워크로 전송된 단발성 입력 플래그들을 초기화합니다.
        /// </summary>
        public void ResetOneShotInputs()
        {
            HotbarInput = 0;
            DropInput = false;
            ThrowInput = false;
            JumpInput = false;
            InteractInput = false;
        }
        #endregion
    }
}

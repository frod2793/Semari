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
        #region 설정 변수 (Inspector)
        [Header("이동 설정")]
        [SerializeField] private bool m_analogMovement;

        [Header("마우스 커서 설정")]
        [SerializeField] private bool m_cursorLocked = true;
        [SerializeField] private bool m_cursorInputForLook = true;

        [Header("입력 시스템 설정")]
        [SerializeField] private InputActionAsset m_inputActionAsset;

        [Header("시점 설정")]
        [SerializeField] private float m_lookSensitivity = 1.0f;
        [SerializeField] private float m_topClamp = 90.0f;
        [SerializeField] private float m_bottomClamp = -90.0f;
        #endregion

        #region 공개 프로퍼티
        public Vector2 MoveInput { get; set; }
        public Vector2 LookInput { get; set; }
        public bool JumpInput { get; set; }
        public bool SprintInput { get; set; }
        public bool InteractInput { get; set; }
        public bool DropInput { get; set; }
        public bool ThrowInput { get; set; }
        public int HotbarInput { get; set; }
        
        public bool CursorInputForLook
        {
            get => m_cursorInputForLook;
            set => m_cursorInputForLook = value;
        }

        public float ViewPitch { get; private set; }
        public float ViewYaw { get; private set; }
        #endregion

        #region 내부 필드
        private PlayerInput m_playerInput;
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            m_playerInput = GetComponent<PlayerInput>();
            
            if (m_playerInput == null)
            {
                Debug.LogWarning("[PlayerInputHandler] PlayerInput 컴포넌트가 없습니다! 동적으로 추가합니다...");
                m_playerInput = gameObject.AddComponent<PlayerInput>();
            }

            if (m_playerInput.actions == null && m_inputActionAsset != null)
            {
                m_playerInput.actions = m_inputActionAsset;
            }

            m_playerInput.notificationBehavior = PlayerNotifications.SendMessages;

            if (m_playerInput.actions != null)
            {
                m_playerInput.defaultActionMap = "Player";
                m_playerInput.SwitchCurrentActionMap("Player");
                Debug.Log($"[PlayerInputHandler] 초기화 성공. ActionAsset: {m_playerInput.actions.name}");
            }
            else
            {
                Debug.LogError("[PlayerInputHandler] ERROR: Action Asset이 할당되지 않았습니다! Inspector에서 할당해주세요.");
            }
        }

        private void Start()
        {
            SetCursorState(m_cursorLocked);
            Debug.Log("[PlayerInputHandler] Start() 호출됨. 입력 수신 대기 중.");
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

        #region 입력 콜백 (PlayerInput Messages)
        /// <summary>
        /// [기능]: 이동(WSAD) 입력을 처리합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 문서화 표준 적용
        /// </summary>
        public void OnMove(InputValue value)
        {
            MoveInput = value.Get<Vector2>();
        }

        /// <summary>
        /// [기능]: 시점(Mouse Delta) 입력을 처리합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 문서화 표준 적용
        /// </summary>
        public void OnLook(InputValue value)
        {
            LookInput = value.Get<Vector2>();
            AccumulateLookInput();
        }
        #endregion

        #region 내부 메서드
        /// <summary>
        /// [기능]: 매 프레임 버튼 상태를 Polling 방식으로 확인하여 입력 유실을 방지합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: SendMessages 방식의 버튼 유실 문제 해결을 위한 Polling 도입
        /// </summary>
        private void PollButtonInputs()
        {
            if (m_playerInput != null && m_playerInput.actions != null)
            {
                JumpInput = m_playerInput.actions["Jump"].IsPressed();
                SprintInput = m_playerInput.actions["Sprint"].IsPressed();
                InteractInput = m_playerInput.actions["Interact"].IsPressed();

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
        /// [기능]: 마우스 델타 입력을 누적하여 현재 시점 각도(Pitch, Yaw)를 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: GameSettingsManager 감도 반영 및 주석 한글화
        /// </summary>
        private void AccumulateLookInput()
        {
            if (LookInput.sqrMagnitude >= 1e-5f)
            {
                float finalSensitivity = m_lookSensitivity;
                if (Systems.GameSettingsManager.Instance != null)
                {
                    finalSensitivity *= Systems.GameSettingsManager.Instance.MouseSensitivity;
                }

                float pitchDelta = -LookInput.y * finalSensitivity;
                float yawDelta = LookInput.x * finalSensitivity;

                ViewPitch += pitchDelta;
                ViewPitch = Mathf.Clamp(ViewPitch, m_bottomClamp, m_topClamp);

                ViewYaw += yawDelta;
            }

            LookInput = Vector2.zero;
        }

        /// <summary>
        /// [기능]: 마우스 커서의 잠금 상태를 제어합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 문서화 표준 적용
        /// </summary>
        private void SetCursorState(bool newState)
        {
            Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 캐릭터 생성 시 초기 시점 회전값을 설정합니다.
        /// [작성자]: DevPirot Team
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: DevPirot Team
        /// [수정 내용]: 시점 초기화 로직 보완
        /// </summary>
        public void SetInitialRotation(float pitch, float yaw)
        {
            ViewPitch = pitch;
            ViewYaw = yaw;
        }

        /// <summary>
        /// [기능]: Fusion 네트워크 전송이 완료된 원샷 성격의 입력을 초기화합니다.
        /// [작성자]: DevPirot Team
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: DevPirot Team
        /// [수정 내용]: 원샷 입력 초기화 로직 분리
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

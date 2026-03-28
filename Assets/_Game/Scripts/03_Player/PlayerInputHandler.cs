using UnityEngine;
using System;
using UnityEngine.InputSystem;

using GW_Devpirot.Systems;
using VContainer;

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
        
        [Inject] private GameSettingsManager m_settingsManager;
        #endregion

        #region 프로퍼티
        public Vector2 MoveInput { get; internal set; }
        public Vector2 LookInput { get; internal set; }
        public bool JumpInput { get; internal set; }
        public bool SprintInput { get; internal set; }
        public bool InteractInput { get; private set; }
        public bool DropInput { get; private set; }
        public bool ThrowInput { get; private set; }
        public bool KickInput { get; private set; }
        public bool StrongKickInput { get; private set; }
        public bool CrouchInput { get; private set; }
        public int HotbarInput { get; private set; }
        
        public bool CursorInputForLook { get; internal set; } = true;
        
        /// <summary>
        /// [설명]: 외부(옵션 매니저 등)에서 주입받는 시점 회전 감도 배율입니다.
        /// </summary>
        public float SensitivityMultiplier { get; set; } = 1.0f;
        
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
            
            // [V34]: GameSettingsManager에서 감도 불러오기
            if (m_settingsManager != null)
            {
                SensitivityMultiplier = m_settingsManager.MouseSensitivity;
                m_settingsManager.OnSettingsChanged += UpdateSensitivity;
            }
            
            float currentSense = m_lookSensitivity * SensitivityMultiplier;
            Debug.Log($"[Input] ({gameObject.name}) 초기 감도 설정: {currentSense} (기본값: {m_lookSensitivity})");
        }

        private void UpdateSensitivity()
        {
            if (m_settingsManager != null)
            {
                SensitivityMultiplier = m_settingsManager.MouseSensitivity;
            }
        }

        private void OnDestroy()
        {
            if (m_settingsManager != null)
            {
                m_settingsManager.OnSettingsChanged -= UpdateSensitivity;
            }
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
                // [Fix]: 에셋이 이미 할당되어 있더라도 명시적으로 설정된 m_inputActionAsset으로 덮어씁니다.
                // 이는 잘못된 InputActionAsset이 프리팹에 박혀있는 경우를 대비함입니다.
                if (m_inputActionAsset != null)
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
        /// <summary>
        /// [설명]: 이동 입력 콜백입니다.
        /// </summary>
        public void OnMove(InputValue value)
        {
            MoveInput = value.Get<Vector2>();
        }

        /// <summary>
        /// [설명]: 시점 회전 입력 콜백입니다.
        /// </summary>
        public void OnLook(InputValue value)
        {
            LookInput = value.Get<Vector2>();
        }

        /// <summary>
        /// [설명]: 점프 입력 콜백입니다.
        /// </summary>
        public void OnJump(InputValue value)
        {
            JumpInput = value.isPressed;
            if (JumpInput) Debug.Log("[Input] 점프 입력됨");
        }

        /// <summary>
        /// [설명]: 질주 입력 콜백입니다.
        /// </summary>
        public void OnSprint(InputValue value)
        {
            SprintInput = value.isPressed;
            if (SprintInput) Debug.Log("[Input] 질주 입력됨");
        }

        /// <summary>
        /// [설명]: 상호작용 입력 콜백입니다.
        /// </summary>
        public void OnInteract(InputValue value)
        {
            InteractInput = value.isPressed;
            if (InteractInput) Debug.Log("[Input] 상호작용 입력됨");
        }

        /// <summary>
        /// [설명]: 수집(상호작용) 입력 콜백입니다.
        /// </summary>
        public void OnCollect(InputValue value)
        {
            if (value.isPressed)
            {
                InteractInput = true;
                Debug.Log("[Input] 수집 입력됨 (인터페이스 트리거)");
            }
        }

        /// <summary>
        /// [설명]: 아이템 버리기 입력 콜백입니다.
        /// </summary>
        public void OnDrop(InputValue value)
        {
            if (value.isPressed)
            {
                DropInput = true;
                Debug.Log("[Input] 버리기 입력됨");
            }
        }

        /// <summary>
        /// [설명]: 아이템 던지기 입력 콜백입니다.
        /// </summary>
        public void OnThrow(InputValue value)
        {
            if (value.isPressed)
            {
                ThrowInput = true;
                Debug.Log("[Input] 던지기 입력됨");
            }
        }

        private float m_lastKickTime;
        private const float k_DoubleClickThreshold = 0.3f;

        /// <summary>
        /// [설명]: 발차기 입력 콜백입니다. (더블 클릭 감지 포함)
        /// </summary>
        public void OnKick(InputValue value)
        {
            if (value.isPressed)
            {
                float currentTime = Time.time;
                if (currentTime - m_lastKickTime < k_DoubleClickThreshold)
                {
                    StrongKickInput = true;
                    KickInput = false; // 강력 발차기 시 일반 발차기는 취소
                    Debug.Log("[Input] 강력 발차기(더블 클릭) 감지됨");
                }
                else
                {
                    KickInput = true;
                    Debug.Log("[Input] 일반 발차기 입력됨");
                }
                m_lastKickTime = currentTime;
            }
        }

        /// <summary>
        /// [설명]: 웅크리기 입력 콜백입니다.
        /// </summary>
        public void OnCrouch(InputValue value)
        {
            CrouchInput = value.isPressed;
            if (CrouchInput) Debug.Log("[Input] 웅크리기 입력됨");
        }

        /// <summary>
        /// [설명]: 1번 핫바 슬롯 선택 입력 콜백입니다.
        /// </summary>
        public void OnHotbar1(InputValue value)
        {
            if (value.isPressed)
            {
                HotbarInput = 1;
                Debug.Log($"[Input] 핫바 1번 선택됨 (Frame: {Time.frameCount})");
            }
        }

        /// <summary>
        /// [설명]: 2번 핫바 슬롯 선택 입력 콜백입니다.
        /// </summary>
        public void OnHotbar2(InputValue value)
        {
            if (value.isPressed)
            {
                HotbarInput = 2;
                Debug.Log($"[Input] 핫바 2번 선택됨 (Frame: {Time.frameCount})");
            }
        }

        /// <summary>
        /// [설명]: 3번 핫바 슬롯 선택 입력 콜백입니다.
        /// </summary>
        public void OnHotbar3(InputValue value)
        {
            if (value.isPressed)
            {
                HotbarInput = 3;
                Debug.Log($"[Input] 핫바 3번 선택됨 (Frame: {Time.frameCount})");
            }
        }

        /// <summary>
        /// [설명]: 4번 핫바 슬롯 선택 입력 콜백입니다.
        /// </summary>
        public void OnHotbar4(InputValue value)
        {
            if (value.isPressed)
            {
                HotbarInput = 4;
                Debug.Log($"[Input] 핫바 4번 선택됨 (Frame: {Time.frameCount})");
            }
        }

        /// <summary>
        /// [설명]: 5번 핫바 슬롯 선택 입력 콜백입니다.
        /// </summary>
        public void OnHotbar5(InputValue value)
        {
            if (value.isPressed)
            {
                HotbarInput = 5;
                Debug.Log($"[Input] 핫바 5번 선택됨 (Frame: {Time.frameCount})");
            }
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [설명]: 마우스 입력과 설정된 감도를 바탕으로 시점 회전값을 계산합니다.
        /// </summary>
        private void AccumulateLookInput()
        {
            float finalSensitivity = m_lookSensitivity * SensitivityMultiplier;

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

        #region 공개 API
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
            KickInput = false;
            StrongKickInput = false;
            CrouchInput = false;
        }
        #endregion
    }
}

using UnityEngine;
using System;
using UnityEngine.InputSystem;

using GW_Devpirot.Systems;
using GW_Devpirot.UI;
using GW_Devpirot.Network;
using VContainer;
using Cysharp.Threading.Tasks;
using VContainer.Unity;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [설명]: Unity Input System의 이벤트를 받아 Fusion 네트워크 전송용 데이터로 변환 및 저장하는 핸들러 클래스입니다.
    /// </summary>
    public class PlayerInputHandler : MonoBehaviour
    {
        #region 에디터 설정
        [Header("이동 및 시점 설정")]
        [SerializeField] private float m_lookSensitivity = 1.0f;
        [SerializeField] private float m_topClamp = 90.0f;
        [SerializeField] private float m_bottomClamp = -90.0f;
        [SerializeField] private bool m_cursorLocked = true;

        [Header("입력 시스템 참조")]
        [SerializeField] private InputActionAsset m_inputActionAsset;
        #endregion

        #region 내부 필드
        private PlayerInput m_playerInput;
        
        private GameSettingsManager m_settingsManager;
        private PauseMenuLogic m_pauseMenuLogic;

        /// <summary>
        /// [기능]: VContainer를 통한 메서드 주입 (Method Injection). 설정 변경 및 일시정지 상태 이벤트를 바인딩합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public void Construct(GameSettingsManager settingsManager, PauseMenuLogic pauseMenuLogic)
        {
            if (m_pauseMenuLogic != null)
            {
                m_pauseMenuLogic.OnInputBlockChanged -= HandleInputBlockChanged;
            }
            if (m_settingsManager != null)
            {
                m_settingsManager.OnSettingsChanged -= UpdateSensitivity;
            }

            m_settingsManager = settingsManager;
            m_pauseMenuLogic = pauseMenuLogic;

            if (m_pauseMenuLogic != null)
            {
                m_pauseMenuLogic.OnInputBlockChanged += HandleInputBlockChanged;
                HandleInputBlockChanged(m_pauseMenuLogic.IsInputBlocked);
            }
            if (m_settingsManager != null)
            {
                m_settingsManager.OnSettingsChanged += UpdateSensitivity;
            }

            UpdateSensitivity();
            
            Debug.Log($"[PlayerInputHandler] ({gameObject.name}) 의존성 주입 완료 (메서드 주입)");
        }
        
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
        public bool SitInput { get; private set; }
        public bool ProneInput { get; private set; }
        public bool StoreInBagInput { get; private set; }
        public int HotbarInput { get; private set; }
        public int ImmediateFireSlotInput { get; private set; }
        public int HotbarDirectionInput { get; private set; }

        public event Action ClueToggleRequested;
        
        public float SensitivityMultiplier { get; set; } = 1.0f;
        public float ViewPitch { get; private set; }
        public float ViewYaw { get; private set; }
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            // [Fix]: 멀티플레이 시 원격 캐릭터가 로컬 디바이스(키보드/마우스)를 점유하려는 에러를 방지하기 위해 
            // Awake에서 무조건 초기화하던 로직을 제거합니다. 
            // 대신 NetworkCharacterBridge가 로컬 캐릭터임을 확인한 후 InitializeInput을 수동 호출합니다.
        }

        private void Start()
        {
            SetCursorState(m_cursorLocked);
        }

        private void Update()
        {
            // [Fix]: 퍼즈 메뉴가 열려 있어도 시점 데이터 누적(AccumulateLookInput)은 항상 수행되어야 합니다.
            // AccumulateLookInput 내부에서 IsInputBlocked()를 체크하여 회전 적용 여부를 결정합니다.
            AccumulateLookInput();
            
            // [Refactor]: 카메라 직접 제어 로직은 이제 LocalCameraController에서 담당합니다.

            if (IsInputBlocked())
            {
                ResetAllInputs();
            }
        }

        /// <summary>
        /// [기능]: 입력 핸들러가 비활성화될 때 유지 입력을 fail-closed로 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDisable()
        {
            ResetAllInputs();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                SetCursorState(m_cursorLocked);
            }
        }

        /// <summary>
        /// [기능]: 입력 차단 및 환경설정 변경 이벤트의 구독을 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            if (m_pauseMenuLogic != null)
            {
                m_pauseMenuLogic.OnInputBlockChanged -= HandleInputBlockChanged;
            }
            if (m_settingsManager != null)
            {
                m_settingsManager.OnSettingsChanged -= UpdateSensitivity;
            }
        }

        #endregion

        #region 초기화 및 바인딩 로직
        /// <summary>
        /// [설명]: PlayerInput 컴포넌트를 활성화하고 입력 장치를 바인딩합니다.
        /// [Note]: 멀티플레이 충돌 방지를 위해 로컬 캐릭터임이 확인된 후 호출됩니다.
        /// </summary>
        public void EnableLocalInput()
        {
            if (m_playerInput == null)
            {
                m_playerInput = GetComponentInChildren<PlayerInput>();
            }
            
            if (m_playerInput == null)
            {
                m_playerInput = gameObject.AddComponent<PlayerInput>();
            }

            if (m_playerInput != null)
            {
                if (m_inputActionAsset != null)
                {
                    m_playerInput.actions = m_inputActionAsset;
                }

                m_playerInput.defaultControlScheme = "Keyboard&Mouse";
                m_playerInput.defaultActionMap = "Player";
                m_playerInput.notificationBehavior = PlayerNotifications.SendMessages;

                m_playerInput.enabled = false;
                m_playerInput.enabled = true;

                if (m_playerInput.isActiveAndEnabled && m_playerInput.actions != null)
                {
                    m_playerInput.SwitchCurrentActionMap("Player");
                }
                
                Debug.Log($"[PlayerInputHandler] ({gameObject.name}) 로컬 입력 시스템 활성화 완료");
            }
        }
        #endregion

        #region 입력 콜백
        public bool IsInputBlocked() => m_pauseMenuLogic != null && m_pauseMenuLogic.IsInputBlocked;

        /// <summary>
        /// [기능]: 활성 로컬 Player 입력에서 Tab을 누른 순간만 HUD 단서 토글을 요청합니다.
        /// 커서와 네트워크 입력 데이터는 변경하지 않습니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnToggleClues(InputValue value)
        {
            if (!value.isPressed || IsInputBlocked() || !isActiveAndEnabled
                || m_playerInput == null || !m_playerInput.isActiveAndEnabled || !m_playerInput.inputIsActive
                || m_playerInput.currentActionMap == null || !m_playerInput.currentActionMap.enabled
                || m_playerInput.currentActionMap.name != "Player")
            {
                return;
            }

            ClueToggleRequested?.Invoke();
        }

        /// <summary>
        /// [기능]: Fusion 입력 틱에서 현재 가방 보관 액션의 눌림 상태를 읽습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-27
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 프레임 Update 동기화 대신 입력 생성 시점의 액션 상태를 샘플링합니다.
        /// </summary>
        public bool TryReadStoreInBagPressed(out bool isPressed)
        {
            isPressed = false;
            if (m_playerInput == null)
            {
                return false;
            }

            if (IsInputBlocked()
                || !isActiveAndEnabled
                || !m_playerInput.isActiveAndEnabled
                || m_playerInput.currentActionMap == null)
            {
                return true;
            }

            InputAction action = m_playerInput.currentActionMap.FindAction("StoreInBag", false);
            if (action == null || !action.enabled)
            {
                return true;
            }

            isPressed = action.IsPressed();
            return true;
        }

        public void OnMove(InputValue value)
        {
            if (IsInputBlocked()) { MoveInput = Vector2.zero; return; }
            MoveInput = value.Get<Vector2>();
        }

        public void OnLook(InputValue value)
        {
            if (IsInputBlocked())
            {
                LookInput = Vector2.zero;
                return;
            }
            Vector2 delta = value.Get<Vector2>();
            
            // [Fix]: 대입(=)이 아닌 누적(+=) 방식을 사용하여 고주사율 마우스 입력 누락 방지
            LookInput += delta;

            // [Fix]: 카메라 회전이 안 먹는 상황에서 커서가 풀려있는지 자동 복구합니다.
            if (m_cursorLocked && Cursor.lockState != CursorLockMode.Locked && !IsInputBlocked())
            {
                SetCursorState(true);
            }
        }

        public void OnJump(InputValue value)
        {
            if (IsInputBlocked()) { JumpInput = false; return; }
            JumpInput = value.isPressed;
        }

        public void OnSprint(InputValue value)
        {
            if (IsInputBlocked()) { SprintInput = false; return; }
            SprintInput = value.isPressed;
        }

        public void OnInteract(InputValue value)
        {
            if (IsInputBlocked()) { InteractInput = false; return; }
            InteractInput = value.isPressed;
        }

        public void OnCollect(InputValue value)
        {
            if (IsInputBlocked()) { InteractInput = false; return; }
            InteractInput = value.isPressed;
        }

        public void OnDrop(InputValue value)
        {
            if (IsInputBlocked()) { DropInput = false; return; }
            if (value.isPressed) DropInput = true;
        }

        public void OnThrow(InputValue value)
        {
            if (IsInputBlocked()) { ThrowInput = false; return; }
            if (value.isPressed) ThrowInput = true;
        }

        private float m_lastKickTime;
        private const float k_DoubleClickThreshold = 0.3f;

        public void OnKick(InputValue value)
        {
            if (IsInputBlocked()) { KickInput = false; StrongKickInput = false; return; }
            if (value.isPressed)
            {
                float currentTime = Time.time;
                if (currentTime - m_lastKickTime < k_DoubleClickThreshold)
                {
                    StrongKickInput = true;
                    KickInput = false;
                }
                else
                {
                    KickInput = true;
                }
                m_lastKickTime = currentTime;
            }
        }

        public void OnCrouch(InputValue value)
        {
            if (IsInputBlocked()) { CrouchInput = false; return; }
            CrouchInput = value.isPressed;
        }

        public void OnSit(InputValue value) => SitInput = !IsInputBlocked() && value.isPressed;
        public void OnProne(InputValue value) => ProneInput = !IsInputBlocked() && value.isPressed;

        /// <summary>
        /// [기능]: 바라보는 아이템을 가방에 보관하도록 요청합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 가방 보관 전용 입력을 추가했습니다.
        /// </summary>
        public void OnStoreInBag(InputValue value)
        {
            if (IsInputBlocked())
            {
                StoreInBagInput = false;
                return;
            }

            StoreInBagInput = value.isPressed;
        }

        /// <summary>
        /// [기능]: 숫자 1 입력을 첫 번째 핫바 슬롯 선택으로 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 공통 핫바 입력 처리기로 위임합니다.
        /// </summary>
        public void OnHotbar1(InputValue value)
        {
            HandleHotbarInput(value, 1);
        }

        /// <summary>
        /// [기능]: 숫자 2 입력을 두 번째 핫바 슬롯 선택으로 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 공통 핫바 입력 처리기로 위임합니다.
        /// </summary>
        public void OnHotbar2(InputValue value)
        {
            HandleHotbarInput(value, 2);
        }

        /// <summary>
        /// [기능]: 숫자 3 입력을 세 번째 핫바 슬롯 선택으로 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 공통 핫바 입력 처리기로 위임합니다.
        /// </summary>
        public void OnHotbar3(InputValue value)
        {
            HandleHotbarInput(value, 3);
        }

        /// <summary>
        /// [기능]: 숫자 4 입력을 네 번째 핫바 슬롯 선택으로 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 공통 핫바 입력 처리기로 위임합니다.
        /// </summary>
        public void OnHotbar4(InputValue value)
        {
            HandleHotbarInput(value, 4);
        }

        /// <summary>
        /// [기능]: 숫자 5 입력을 다섯 번째 핫바 슬롯 선택으로 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 공통 핫바 입력 처리기로 위임합니다.
        /// </summary>
        public void OnHotbar5(InputValue value)
        {
            HandleHotbarInput(value, 5);
        }

        /// <summary>
        /// [기능]: 숫자 6 입력을 여섯 번째 핫바 슬롯 선택으로 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 여섯 번째 슬롯 선택 입력을 추가했습니다.
        /// </summary>
        public void OnHotbar6(InputValue value)
        {
            HandleHotbarInput(value, 6);
        }

        /// <summary>
        /// [기능]: 마우스 휠 입력을 핫바 순환 방향으로 변환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: PDF 요구사항에 맞춰 마우스 휠 슬롯 선택을 추가했습니다.
        /// </summary>
        public void OnHotbarScroll(InputValue value)
        {
            if (IsInputBlocked())
            {
                HotbarDirectionInput = 0;
                return;
            }

            float scrollY = value.Get<Vector2>().y;
            if (scrollY > 0.0f)
            {
                HotbarDirectionInput = -1;
            }
            else if (scrollY < 0.0f)
            {
                HotbarDirectionInput = 1;
            }
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [기능]: 입력 차단과 버튼 눌림 상태를 검사하여 핫바 인덱스를 기록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 여섯 개 숫자 입력의 중복 검사를 통합했습니다.
        /// </summary>
        private void HandleHotbarInput(InputValue value, int slotNumber)
        {
            if (IsInputBlocked())
            {
                return;
            }

            if (value.isPressed)
            {
                HotbarInput = slotNumber;
                ImmediateFireSlotInput = slotNumber;
            }
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void SetInteractForAutomation(bool isPressed)
        {
            InteractInput = !IsInputBlocked() && isPressed;
        }

        public void SetStoreInBagForAutomation(bool isPressed)
        {
            StoreInBagInput = !IsInputBlocked() && isPressed;
        }

        public void QueueDropForAutomation()
        {
            DropInput = !IsInputBlocked();
        }

        public void QueueHotbarSlotForAutomation(int slotNumber)
        {
            if (slotNumber < 1 || slotNumber > 6)
            {
                throw new ArgumentOutOfRangeException(nameof(slotNumber), slotNumber, "Hotbar slot must be between 1 and 6.");
            }

            if (IsInputBlocked())
            {
                return;
            }

            HotbarInput = slotNumber;
            ImmediateFireSlotInput = slotNumber;
        }
#endif

        private void AccumulateLookInput()
        {
            // [Fix]: 입력이 차단된 상태(퍼즈 등)에서는 누적된 델타만 비우고 회전값은 갱신하지 않습니다.
            if (IsInputBlocked())
            {
                LookInput = Vector2.zero;
                return;
            }

            float finalSensitivity = m_lookSensitivity * SensitivityMultiplier;
            ViewPitch = Mathf.Clamp(ViewPitch - LookInput.y * finalSensitivity, m_bottomClamp, m_topClamp);
            ViewYaw += LookInput.x * finalSensitivity;
            
            // 누적 데이터 초기화
            LookInput = Vector2.zero;
        }

        private void SetCursorState(bool newState)
        {
            if (IsInputBlocked())
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }
            Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
        }

        /// <summary>
        /// [기능]: GameSettingsManager로부터 마우스 감도 설정을 읽어 캐시 배율을 갱신합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateSensitivity()
        {
            if (m_settingsManager != null)
            {
                SensitivityMultiplier = m_settingsManager.MouseSensitivity;
            }
        }

        public void SetInitialRotation(float pitch, float yaw)
        {
            ViewPitch = pitch;
            ViewYaw = yaw;
        }

        /// <summary>
        /// [기능]: 결과 진입 시 이미 눌린 입력도 즉시 비워 다음 네트워크 틱에 전달하지 않습니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleInputBlockChanged(bool blocked)
        {
            if (blocked)
            {
                ResetAllInputs();
            }
        }

        /// <summary>
        /// [기능]: 유지 입력과 일회성 입력을 함께 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ResetAllInputs()
        {
            ResetOneShotInputs();
            MoveInput = Vector2.zero;
            LookInput = Vector2.zero;
            SprintInput = false;
            CrouchInput = false;
            InteractInput = false;
            StoreInBagInput = false;
            SitInput = false;
            ProneInput = false;
            m_lastKickTime = float.NegativeInfinity;
        }

        public void ResetOneShotInputs()
        {
            // [Fix]: One-Shot 정책을 다시 적용하여 입력 소모 후 클리어합니다.
            // PlayerInventory에서 엣지 트리거(이전값과 비교)를 통해 처리하므로 틱 타이밍 문제를 방지합니다.
            HotbarInput = 0;
            ImmediateFireSlotInput = 0;
            DropInput = false;
            ThrowInput = false;
            JumpInput = false;
            KickInput = false;
            StrongKickInput = false;
            HotbarDirectionInput = 0;
        }
        #endregion
    }
}

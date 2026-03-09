using UnityEngine;
using System;
using System.Reflection;
using UnityEngine.InputSystem;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: Unity Input System의 이벤트를 받아 Fusion 네트워크 전송용 데이터로 변환/저장하는 핸들러입니다.
    /// [작성자]: 윤승종 (수정: Antigravity)
    /// [수정 날짜]: 2026-03-01
    /// [마지막 수정 작성자]: Antigravity
    /// [수정 내용]: DevPirot 인풋 에셋 대응 및 진단 로그 강화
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
            InitializeInput();
        }

        private void OnEnable()
        {
            // [추가]: 런타임에 에셋이 바인딩되지 않았을 경우를 대비한 2중 체크
            if (m_playerInput != null && m_playerInput.actions == null)
            {
                Debug.LogWarning($"[Input] {gameObject.name}의 PlayerInput.actions가 OnEnable 시점에 NULL입니다. 복구를 시도합니다.");
                InitializeInput();
            }
        }

        /// <summary>
        /// [기능]: 인풋 시스템 초기화 및 에셋 바인딩을 수행합니다.
        /// </summary>
        private void InitializeInput()
        {
            m_playerInput = GetComponent<PlayerInput>();
            
            if (m_playerInput == null)
            {
                Debug.LogWarning("[Input] PlayerInput 컴포넌트가 없습니다. 동적으로 추가합니다.");
                m_playerInput = gameObject.AddComponent<PlayerInput>();
            }

            // [추용]: 런타임 디버깅용 로그
            Debug.Log($"[Input] ({gameObject.name}) Inspector 할당 상태: m_inputActionAsset = {(m_inputActionAsset == null ? "NULL" : "ASSIGNED")}");

            if (m_playerInput != null)
            {
                // 인스펙터에 할당된 에셋이 있다면 우선적으로 연결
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
                Debug.Log($"[Input] ({gameObject.name}) 초기화 성공. Map: {m_playerInput.currentActionMap?.name}");
            }
            else
            {
                Debug.LogError($"[Input] ({gameObject.name}) InputActionAsset이 여전히 NULL입니다! Player 프리팹을 선택하고 Inspector의 'Input Action Asset' 필드에 'DevPirot'를 드래그 앤 드롭해 주세요.");
            }

            // DevPirot 자동 인풋 바인딩 보조: 인풋 Action Asset이 비어있을 때 자동 바인딩 시도
#if ENABLE_INPUT_SYSTEM
            if (m_inputActionAsset == null)
            {
                try
                {
                    var actionsWrapperType = Type.GetType("InputSystem_Actions") ?? Type.GetType("@InputSystem_Actions");
                    if (actionsWrapperType != null)
                    {
                        var wrapper = Activator.CreateInstance(actionsWrapperType);
                        var assetProp = actionsWrapperType.GetProperty("asset");
                        if (assetProp != null)
                        {
                            m_inputActionAsset = assetProp.GetValue(wrapper) as InputActionAsset;
                            Debug.Log("[Input] DevPirot 자동 바인딩 시도: InputActionAsset 할당됨");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Input] DevPirot 자동 바인딩 실패: " + ex.Message);
                }
            }
#endif
        }
        }

        private void Start()
        {
            SetCursorState(m_cursorLocked);
        }

        private void Update()
        {
            AccumulateLookInput();
            // PollButtonInputs(); // [제거]: Action-Based 콜백으로 대체됨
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
         //   Debug.Log($"[Input] OnMove: {MoveInput}");
        }

        public void OnLook(InputValue value)
        {
            LookInput = value.Get<Vector2>();
           // Debug.Log($"[Input] OnLook: {LookInput}");
        }

        public void OnJump(InputValue value)
        {
            // 진단용 로그: 입력 값과 누름 상태를 로그로 남김
            bool isPressed = value.isPressed;
            JumpInput = isPressed;
            Debug.Log($"[Input] OnJump 호출 - isPressed={isPressed}, JumpInput={JumpInput}");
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

        /// <summary>
        /// [기능]: Collect(줍기) 입력에 대한 콜백
        /// [설명]: DevPirot 인풋 에셋에서 Collect 바인딩을 처리합니다. 이 입력은 아이템 줍기를 트리거하는 인터랙트 플래그를 세팅합니다.
        /// </summary>
        public void OnCollect(InputValue value)
        {
            // 단발성Collecet 입력이 눌렸을 때 InteractInput을 트리거
            if (value.isPressed)
            {
                InteractInput = true;
                Debug.Log("[Input] Collect Pressed (Interacted) -> InteractInput set to true");
            }
        }

        public void OnDrop(InputValue value)
        {
            if (value.isPressed)
            {
                DropInput = true;
                Debug.Log("[Input] Drop Pressed (G)");
            }
        }

        public void OnThrow(InputValue value)
        {
            if (value.isPressed)
            {
                ThrowInput = true;
                Debug.Log("[Input] Throw Pressed (T)");
            }
        }

        public void OnHotbar1(InputValue value) { if (value.isPressed) { HotbarInput = 1; Debug.Log("[Input] Hotbar 1 Selected"); } }
        public void OnHotbar2(InputValue value) { if (value.isPressed) { HotbarInput = 2; Debug.Log("[Input] Hotbar 2 Selected"); } }
        public void OnHotbar3(InputValue value) { if (value.isPressed) { HotbarInput = 3; Debug.Log("[Input] Hotbar 3 Selected"); } }
        public void OnHotbar4(InputValue value) { if (value.isPressed) { HotbarInput = 4; Debug.Log("[Input] Hotbar 4 Selected"); } }
        public void OnHotbar5(InputValue value) { if (value.isPressed) { HotbarInput = 5; Debug.Log("[Input] Hotbar 5 Selected"); } }
        #endregion

        #region 내부 처리 로직 (Internal Logic)
        /// <summary>
        /// [제거]: New Input System의 SendMessages 방식을 통해 콜백으로 처리되므로 더 이상 사용하지 않습니다.
        /// </summary>
        [System.Obsolete("Action-Based 콜백으로 대체되었습니다.")]
        private void PollButtonInputs()
        {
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
            // 단발성 입력 초기화: Jump/Interact도 매 프레임 재감지 가능하도록 초기화
            JumpInput = false;
            InteractInput = false;
        }
        #endregion
    }
}

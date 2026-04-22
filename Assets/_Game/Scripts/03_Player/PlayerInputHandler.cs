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
        
        /// <summary>
        /// [설명]: VContainer를 통해 주입된 게임 설정 매니저입니다.
        /// </summary>
        [Inject]
        public GameSettingsManager SettingsManager { get; set; }

        /// <summary>
        /// [설명]: VContainer를 통해 주입된 일시정지 메뉴 로직입니다.
        /// </summary>
        [Inject]
        public PauseMenuLogic PauseMenuLogic { get; set; }
        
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
        
        public float SensitivityMultiplier { get; set; } = 1.0f;
        public float ViewPitch { get; private set; }
        public float ViewYaw { get; private set; }

        private Camera m_mainCamera;
        private Transform m_cameraRoot;
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            InitializeInput();
        }

        private async void Start()
        {
            SetCursorState(m_cursorLocked);
            
            // [Fix]: 씬에 미리 배치된 객체는 VContainer의 BuildCallback 주입 시점이 Start()보다 미세하게 늦을 수 있습니다.
            // 즉시 에러를 띄우는 대신 최대 15프레임 대기하며 주입 완료를 기다립니다. (UI보다 약간 더 긴 유예 기간 부여)
            int retry = 0;
            while ((SettingsManager == null || PauseMenuLogic == null) && retry < 15)
            {
                await UniTask.Yield();
                retry++;
            }

            // [Strict DI]: 유예 기간 이후에도 주입되지 않은 경우에만 실제 에러로 간주합니다.
            if (SettingsManager == null || PauseMenuLogic == null)
            {
                var scope = LifetimeScope.Find<LifetimeScope>(this.gameObject.scene);
                string reason = (scope != null && scope.Container != null) ? "의존성 등록 누락" : "컨테이너 빌드 미완료";
                Debug.LogError($"[PlayerInputHandler] ({gameObject.name}) 의존성 주입 실패 (15프레임 타임아웃)! 원인: {reason}. GameLifetimeScope의 RegisterBuildCallback 설정을 확인하십시오.");
            }
            else
            {
                Debug.Log($"[PlayerInputHandler] ({gameObject.name}) 의존성 주입 완료 (수동 대기 루프 종료)");
            }
        }



        private void Update()
        {
            // [Fix]: 퍼즈 메뉴가 열려 있어도 시점 데이터 누적(AccumulateLookInput)은 항상 수행되어야 합니다.
            // AccumulateLookInput 내부에서 IsInputBlocked()를 체크하여 회전 적용 여부를 결정합니다.
            AccumulateLookInput();
            
            // [New]: 계산된 시점을 즉시 카메라에 적용합니다. (브릿지 콜백 의존성 제거)
            ApplyCameraRotationInternal();

            if (IsInputBlocked())
            {
                MoveInput = Vector2.zero;
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            // [설명]: 퍼즈 상태가 아닐 때만 커서 상태 강제 설정
            if (PauseMenuLogic == null || !PauseMenuLogic.IsPaused)
            {
                SetCursorState(m_cursorLocked);
            }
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
                m_playerInput = gameObject.AddComponent<PlayerInput>();
            }

            if (m_playerInput != null)
            {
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
                }
            }
        }
        #endregion

        #region 입력 콜백
        private bool IsInputBlocked() => PauseMenuLogic != null && PauseMenuLogic.IsPaused;

        public void OnMove(InputValue value)
        {
            if (IsInputBlocked()) { MoveInput = Vector2.zero; return; }
            MoveInput = value.Get<Vector2>();
        }

        public void OnLook(InputValue value)
        {
            // [Fix]: 퍼즈 상태여도 데이터 누적을 위해 조기 리턴을 제거합니다.
            // 입력 유실 없이 다음 프레임에서 소모될 수 있도록 합니다.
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
            if (value.isPressed) InteractInput = true;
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

        public void OnHotbar1(InputValue value) { if (IsInputBlocked()) return; if (value.isPressed) HotbarInput = 1; }
        public void OnHotbar2(InputValue value) { if (IsInputBlocked()) return; if (value.isPressed) HotbarInput = 2; }
        public void OnHotbar3(InputValue value) { if (IsInputBlocked()) return; if (value.isPressed) HotbarInput = 3; }
        public void OnHotbar4(InputValue value) { if (IsInputBlocked()) return; if (value.isPressed) HotbarInput = 4; }
        public void OnHotbar5(InputValue value) { if (IsInputBlocked()) return; if (value.isPressed) HotbarInput = 5; }
        #endregion

        #region 내부 로직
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
            Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
        }

        private void UpdateSensitivity()
        {
            if (SettingsManager != null)
            {
                SensitivityMultiplier = SettingsManager.MouseSensitivity;
            }
        }

        public void SetInitialRotation(float pitch, float yaw)
        {
            ViewPitch = pitch;
            ViewYaw = yaw;
        }

        /// <summary>
        /// [기능]: 사용 중인 메인 카메라를 설정합니다.
        /// </summary>
        public void SetCamera(Camera cam)
        {
            m_mainCamera = cam;
        }

        /// <summary>
        /// [기능]: 제어할 카메라와 기준이 되는 루트 트랜스폼을 설정합니다.
        /// </summary>
        public void SetCamera(Camera cam, Transform root)
        {
            m_mainCamera = cam;
            m_cameraRoot = root;
        }

        /// <summary>
        /// [기능]: 현재의 ViewPitch/ViewYaw를 기반으로 카메라의 위치와 회전을 직접 제어합니다.
        /// [내부 호출]: Update 루프의 마지막 단계에서 실행됩니다.
        /// </summary>
        private void ApplyCameraRotationInternal()
        {
            if (m_mainCamera == null || m_cameraRoot == null) return;

            m_mainCamera.transform.position = m_cameraRoot.position;
            m_mainCamera.transform.rotation = Quaternion.Euler(ViewPitch, ViewYaw, 0);
        }

        public void ResetOneShotInputs()
        {
            // [Fix]: One-Shot 정책을 다시 적용하여 입력 소모 후 클리어합니다.
            // PlayerInventory에서 엣지 트리거(이전값과 비교)를 통해 처리하므로 틱 타이밍 문제를 방지합니다.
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

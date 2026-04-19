using UnityEngine;
using System;
using UnityEngine.InputSystem;

using GW_Devpirot.Systems;
using GW_Devpirot.UI;
using GW_Devpirot.Network;
using VContainer;
using Cysharp.Threading.Tasks;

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
        
        [Inject] private GameSettingsManager m_settingsManager;
        [Inject] private PauseMenuLogic m_pauseMenuLogic;
        
        /// <summary>
        /// [설명]: 입력을 전달할 네트워크 매니저 참조입니다.
        /// </summary>
        private NetworkManager m_networkManager;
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
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            InitializeInput();
        }

        private void Start()
        {
            SetCursorState(m_cursorLocked);
            
            // [Safety]: 의존성 주입 실패 시 (런타임 스폰 객체) 백업 검색 수행
            if (m_settingsManager == null) m_settingsManager = UnityEngine.Object.FindAnyObjectByType<GameSettingsManager>();
            if (m_pauseMenuLogic == null)
            {
                var lifetimeScope = UnityEngine.Object.FindAnyObjectByType<VContainer.Unity.LifetimeScope>();
                if (lifetimeScope != null && lifetimeScope.Container != null)
                {
                    m_pauseMenuLogic = lifetimeScope.Container.Resolve<PauseMenuLogic>();
                }
            }

            // 비동기로 NetworkManager 확보 및 로컬 핸들러 등록 시작
            RegisterToNetworkManagerAsync().Forget();
        }

        private async Cysharp.Threading.Tasks.UniTaskVoid RegisterToNetworkManagerAsync()
        {
            // 1. NetworkManager 확보 대기
            while (m_networkManager == null)
            {
                m_networkManager = UnityEngine.Object.FindAnyObjectByType<NetworkManager>();
                if (m_networkManager != null) break;
                await Cysharp.Threading.Tasks.UniTask.Delay(500, cancellationToken: this.GetCancellationTokenOnDestroy());
            }

            // 2. NetworkObject 권한 확보 대기
            if (TryGetComponent<Fusion.NetworkObject>(out var no))
            {
                while (no != null && no.IsValid && !no.HasInputAuthority)
                {
                    await Cysharp.Threading.Tasks.UniTask.Yield(this.GetCancellationTokenOnDestroy());
                }

                if (no != null && no.HasInputAuthority)
                {
                    m_networkManager.LocalInput = this;
                    Debug.Log($"[PlayerInputHandler] 로컬 입력 핸들러가 NetworkManager에 등록되었습니다. (Obj: {name})");
                }
            }
            else
            {
                // NetworkObject가 없는 경우(테스트용 등)에도 백업으로 등록
                m_networkManager.LocalInput = this;
            }
        }

        private void Update()
        {
            // [설명]: 퍼즈 메뉴가 열려 있으면 모든 플레이어 조작 차단
            if (m_pauseMenuLogic != null && m_pauseMenuLogic.IsPaused)
            {
                MoveInput = Vector2.zero;
                LookInput = Vector2.zero;
                ResetOneShotInputs();
                return;
            }

            AccumulateLookInput();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            // [설명]: 퍼즈 상태가 아닐 때만 커서 상태 강제 설정
            if (m_pauseMenuLogic == null || !m_pauseMenuLogic.IsPaused)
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
        private bool IsInputBlocked() => m_pauseMenuLogic != null && m_pauseMenuLogic.IsPaused;

        public void OnMove(InputValue value)
        {
            if (IsInputBlocked()) { MoveInput = Vector2.zero; return; }
            MoveInput = value.Get<Vector2>();
        }

        public void OnLook(InputValue value)
        {
            if (IsInputBlocked()) { LookInput = Vector2.zero; return; }
            LookInput = value.Get<Vector2>();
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
            float finalSensitivity = m_lookSensitivity * SensitivityMultiplier;
            ViewPitch = Mathf.Clamp(ViewPitch - LookInput.y * finalSensitivity, m_bottomClamp, m_topClamp);
            ViewYaw += LookInput.x * finalSensitivity;
            LookInput = Vector2.zero;
        }

        private void SetCursorState(bool newState)
        {
            Cursor.lockState = newState ? CursorLockMode.Locked : CursorLockMode.None;
        }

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

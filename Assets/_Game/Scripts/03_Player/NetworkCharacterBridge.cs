using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using GW_Devpirot.Network;
using VContainer;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [설명]: 네트워크 상태와 로컬 뷰(카메라, 애니메이션)를 연결하는 브릿지 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class NetworkCharacterBridge : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("권한 설정")]
        [SerializeField] private bool m_enableClientAuthority = true;

        [Header("카메라 설정")]
        [SerializeField] private Transform m_cameraRoot;
        [SerializeField] private float m_cameraYOffset = 1.6f;
        [SerializeField] private Transform m_headBone;
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 네트워크로 동기화되는 이동 벡터입니다.
        /// </summary>
        [Networked] public Vector2 NetworkedMove { get; set; }

        /// <summary>
        /// [설명]: 네트워크로 동기화되는 버튼 입력 상태입니다.
        /// </summary>
        [Networked] public NetworkButtons NetworkedButtons { get; set; }

        /// <summary>
        /// [설명]: 네트워크로 동기화되는 Yaw 회전 값입니다.
        /// </summary>
        [Networked] public float NetworkedYaw { get; set; }

        /// <summary>
        /// [설명]: 클라이언트 권한 사용 여부입니다.
        /// </summary>
        [Networked] public NetworkBool UseClientAuth { get; set; }

        /// <summary>
        /// [설명]: 네트워크로 동기화되는 플레이어 닉네임입니다.
        /// </summary>
        [Networked] public NetworkString<_16> Nickname { get; set; }
        #endregion

        #region 내부 변수
        private PlayerNameDisplay m_nameDisplay;
        private Camera m_mainCamera;
        private Animator m_animator;
        private ChangeDetector m_changeDetector;
        private PlayerCameraLogic m_cameraLogic;
        
        private bool m_isLocalSetupDone = false;
        private SimpleNetworkPlayerController m_targetController;

        [Inject] private NetworkManager m_networkManagerInjected;
        #endregion

        #region 정적 필드 및 이벤트
        public static readonly System.Collections.Generic.List<NetworkCharacterBridge> ActiveInstances = new System.Collections.Generic.List<NetworkCharacterBridge>();
        public static event System.Action<NetworkCharacterBridge> OnNicknameChanged;
        #endregion

        #region 상수 (Constants)
        private const float k_RotationLimit = 90f;
        #endregion

        #region 내부 로직
        /// <summary>
        /// [설명]: 주입된 의존성이 없는 경우 씬에서 직접 검색하여 할당합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void EnsureDependencies()
        {
            if (m_networkManagerInjected == null)
            {
                m_networkManagerInjected = FindFirstObjectByType<NetworkManager>(FindObjectsInactive.Include);
                if (m_networkManagerInjected != null)
                {
                    Debug.Log($"[Bridge] ({gameObject.name}) NetworkManager 수동 할당 성공 (DI 폴백)");
                }
            }
        }
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            m_nameDisplay = GetComponentInChildren<PlayerNameDisplay>();
            m_animator = GetComponentInChildren<Animator>();
            m_cameraLogic = new PlayerCameraLogic();

            if (m_headBone == null)
            {
                m_headBone = FindDeepChild(transform, "Head");
            }

            m_targetController = GetComponent<SimpleNetworkPlayerController>();
        }

        public override void Render()
        {
            // 의존성 보장
            EnsureDependencies();

            // 0. Fusion 실행 상태 확인 (하트비트 로그 - 10초 주기)
            if (Time.frameCount % 600 == 0)
            {
                Debug.Log($"[Bridge] ({gameObject.name}) Render 하트비트: ObjectValid={Object.IsValid}, HasInputAuth={HasInputAuthority}, SetupDone={m_isLocalSetupDone}");
            }

            // 1. 로컬 플레이어 초기 설정
            if (Object.HasInputAuthority && !m_isLocalSetupDone)
            {
                Debug.Log($"[Bridge] ({gameObject.name}) Render: [초기화 시작] HasInputAuthority=True, NetManager={(m_networkManagerInjected != null ? "OK" : "NULL")}");
                SetupLocalPlayer();
                SetupCamera();
                SyncInitialNickname(); // [보강]: 의존성 확보 후 닉네임 동기화 보장
                m_isLocalSetupDone = true;
                Debug.Log($"[Bridge] ({gameObject.name}) Render: [초기화 완료] m_isLocalSetupDone=True, TargetController={(m_targetController != null ? "OK" : "NULL")}");
            }

            // 2. 카메라 회전 및 시각적 피드백 적용
            if (Object != null && Object.IsValid && HasInputAuthority)
            {
                ApplyCameraRotation();
            }
            else if (Object != null && !Object.HasInputAuthority && m_isLocalSetupDone)
            {
                // 권한을 잃었을 때의 로그 (디버그용)
               // Debug.LogWarning($"[Bridge] ({gameObject.name}) No Input Authority but local setup was done.");
            }

            // 3. 상태 변경 감지
            HandleNetworkChanges();
        }

        private void LateUpdate()
        {
            if (m_headBone == null) return;

            // 의존성 보장
            EnsureDependencies();

            // 로컬 클라이언트에서 즉각적인 머리 회전 피드백
            if (HasInputAuthority && m_networkManagerInjected != null && m_networkManagerInjected.LocalInput != null)
            {
                var input = m_networkManagerInjected.LocalInput;
                float yawDiff = m_cameraLogic.CalculateRelativeYaw(transform.eulerAngles.y, input.ViewYaw, k_RotationLimit);
                m_headBone.localRotation = Quaternion.Euler(input.ViewPitch, yawDiff, 0);
            }
        }
        #endregion

        #region 비즈니스 로직
        public override void Spawned()
        {
            ActiveInstances.Add(this);
            m_changeDetector = GetChangeDetector(ChangeDetector.Source.SimulationState);

            // 의존성 보장
            EnsureDependencies();

            Debug.Log($"[Bridge] ({gameObject.name}) Spawned: Auth={HasInputAuthority}, NetManager={(m_networkManagerInjected != null ? "OK" : "NULL")}");

            if (HasStateAuthority) UseClientAuth = m_enableClientAuthority;

            SetupNetworkTransform();
            UpdateNameDisplay();

            if (HasInputAuthority)
            {
                SetupLocalPlayer();
                SetupCamera();
                SyncInitialNickname();
            }
            else
            {
                DisableRemoteComponents();
            }
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            ActiveInstances.Remove(this);
            base.Despawned(runner, hasState);
        }

        public override void FixedUpdateNetwork()
        {
            if (HasStateAuthority) UseClientAuth = m_enableClientAuthority;

            if (GetInput(out NetworkInputData data))
            {
                NetworkedMove = data.Move;
                NetworkedButtons = data.Buttons;
                NetworkedYaw = data.Yaw;

                // 클라이언트 사이드 예측 위치 보정
                if (UseClientAuth && HasStateAuthority && !HasInputAuthority)
                {
                    if (data.ClientPos != Vector3.zero && Vector3.Distance(transform.position, data.ClientPos) > 0.05f)
                    {
                        transform.position = data.ClientPos;
                    }
                }
            }
        }

        private void OnDestroy()
        {
            if (HasInputAuthority && m_mainCamera != null && m_cameraRoot != null)
            {
                if (m_mainCamera.transform.parent == m_cameraRoot)
                {
                    m_mainCamera.transform.SetParent(null);
                }
            }
        }
        #endregion

        #region 카메라 및 뷰 제어 (Camera & View Control)
        private void ApplyCameraRotation()
        {
            if (m_mainCamera == null || m_networkManagerInjected == null || m_networkManagerInjected.LocalInput == null) return;

            var input = m_networkManagerInjected.LocalInput;
            
            if (m_cameraRoot != null)
            {
                m_mainCamera.transform.position = m_cameraRoot.position;
                m_mainCamera.transform.rotation = Quaternion.Euler(input.ViewPitch, input.ViewYaw, 0);
            }
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (m_animator == null) return;

            if (HasInputAuthority && m_networkManagerInjected != null && m_networkManagerInjected.LocalInput != null)
            {
                var input = m_networkManagerInjected.LocalInput;
                float yawDiff = m_cameraLogic.CalculateRelativeYaw(transform.eulerAngles.y, input.ViewYaw, k_RotationLimit);
                
                m_animator.SetBoneLocalRotation(HumanBodyBones.Head, Quaternion.Euler(input.ViewPitch, yawDiff, 0));
            }
        }
        #endregion

        #region 초기화 및 바인딩 로직
        private void SetupNetworkTransform()
        {
            if (!TryGetComponent(out NetworkTransform nt))
            {
                nt = gameObject.AddComponent<NetworkTransform>();
            }
        }

        private void SetupLocalPlayer()
        {
            Debug.Log($"[Bridge] ({gameObject.name}) SetupLocalPlayer 호출됨");
            if (m_networkManagerInjected != null)
            {
                var handler = GetComponent<PlayerInputHandler>();
                if (handler != null)
                {
                    m_networkManagerInjected.LocalInput = handler;
                    handler.SetInitialRotation(0f, transform.eulerAngles.y);
                    Debug.Log("[Bridge] LocalInput assigned to NetworkManager");
                }
                else
                {
                    Debug.LogError("[Bridge] PlayerInputHandler 컴포넌트를 찾을 수 없습니다.");
                }
            }
            else
            {
                Debug.LogError("[Bridge] NetworkManager 필드가 비어있습니다. 의존성 주입 실패.");
            }
            
            var playerInput = GetComponent<PlayerInput>();
            if (playerInput != null)
            {
                playerInput.enabled = true;
                
                // [수정]: Invalid user 예외 방지를 위해 수동 스킴 전환 제거. 
                // PlayerInput의 Default Control Scheme 설정을 따르도록 합니다.
                Debug.Log($"[Bridge] PlayerInput enabled. Current Scheme: {playerInput.currentControlScheme}");
            }

            // [추가]: 조작 환경 초기화 (커서 잠금 강제)
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            Debug.Log("[Bridge] Cursor locked and hidden for LocalPlayer");
        }

        private void SetupCamera()
        {
            Debug.Log($"[Bridge] ({gameObject.name}) SetupCamera 호출됨");
            if (m_mainCamera == null) m_mainCamera = Camera.main;
            if (m_mainCamera != null)
            {
                if (m_cameraRoot == null)
                {
                    m_cameraRoot = transform.Find("StableCameraRoot") ?? CreateCameraRoot();
                }

                m_mainCamera.transform.SetParent(null);
                m_mainCamera.transform.SetPositionAndRotation(m_cameraRoot.position, m_cameraRoot.rotation);
                Debug.Log($"[Bridge] Camera attached to {m_cameraRoot.name} ({m_cameraRoot.position})");
            }
            else
            {
                Debug.LogError("[Bridge] Main Camera를 찾을 수 없습니다! (Camera.main is NULL)");
            }
        }

        private Transform CreateCameraRoot()
        {
            GameObject stableRoot = new GameObject("StableCameraRoot");
            stableRoot.transform.SetParent(transform);
            stableRoot.transform.localPosition = new Vector3(0, m_cameraYOffset, 0);
            stableRoot.transform.localRotation = Quaternion.identity;
            return stableRoot.transform;
        }

        private void DisableRemoteComponents()
        {
            if (TryGetComponent(out PlayerInput playerInput))
            {
                playerInput.enabled = false;
            }
        }

        private void SyncInitialNickname()
        {
            if (m_networkManagerInjected != null)
            {
                string myNick = m_networkManagerInjected.LocalNickname;
                if (HasStateAuthority) Nickname = myNick;
                else RPC_SetNickname(myNick);
                
                Debug.Log($"[Bridge] ({gameObject.name}) Nickname sync requested: {myNick}");
            }
            else
            {
                Debug.LogWarning($"[Bridge] ({gameObject.name}) SyncInitialNickname failed: NetworkManager is NULL");
            }
        }
        #endregion

        #region 내부 로직
        private void HandleNetworkChanges()
        {
            if (m_changeDetector == null) return;

            foreach (var change in m_changeDetector.DetectChanges(this))
            {
                if (change == nameof(Nickname))
                {
                    UpdateNameDisplay();
                    OnNicknameChanged?.Invoke(this);
                }
            }
        }

        private void UpdateNameDisplay()
        {
            if (m_nameDisplay == null) m_nameDisplay = GetComponentInChildren<PlayerNameDisplay>();
            if (m_nameDisplay != null) m_nameDisplay.SetPlayerName(Nickname.ToString());
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        private void RPC_SetNickname(string name) => Nickname = name;
        #endregion

        #region 내부 클래스 및 구조체
        private Transform FindDeepChild(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name.Equals(name, System.StringComparison.OrdinalIgnoreCase)) return child;
                var result = FindDeepChild(child, name);
                if (result != null) return result;
            }
            return null;
        }
        #endregion
    }
}



using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using GW_Devpirot.Network;
using VContainer;
using DG.Tweening;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 네트워크 상태와 로컬 뷰(카메라, 애니메이션)를 연결하는 브릿지 클래스입니다.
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
        private bool m_prevCrouchState = false;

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
                    Debug.Log($"[Bridge] ({gameObject.name}) 네트워크 매니저 수동 할당 성공 (DI 폴백)");
                }
            }
        }
        #endregion

        #region 유니티 생명주기
        /// <summary>
        /// MonoBehaviour의 Awake 메서드.
        /// 필수 컴포넌트 참조를 초기화합니다.
        /// </summary>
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
                Debug.Log($"[Bridge] ({gameObject.name}) Render 하트비트: 객체유효={Object.IsValid}, 입력권한={HasInputAuthority}, 설정완료={m_isLocalSetupDone}");
            }

            // 1. 로컬 플레이어 초기 설정
            if (Object.HasInputAuthority && !m_isLocalSetupDone)
            {
                Debug.Log($"[Bridge] ({gameObject.name}) Render: [초기화 시작] 입력권한보유=참, 네트워크매니저={(m_networkManagerInjected != null ? "연결됨" : "NULL")}");
                SetupLocalPlayer();
                SetupCamera();
                SyncInitialNickname(); // [보강]: 의존성 확보 후 닉네임 동기화 보장
                m_isLocalSetupDone = true;
                Debug.Log($"[Bridge] ({gameObject.name}) Render: [초기화 완료] 로컬설정완료=참, 대상컨트롤러={(m_targetController != null ? "연결됨" : "NULL")}");
            }

            // 2. 카메라 회전 및 시각적 피드백 적용
            if (Object != null && Object.IsValid && HasInputAuthority)
            {
                ApplyCameraRotation();
                CheckCrouchCamera();
            }
            else if (Object != null && !Object.HasInputAuthority && m_isLocalSetupDone)
            {
                // 권한을 잃었을 때의 로그 (디버그용)
               // Debug.LogWarning($"[Bridge] ({gameObject.name}) 입력 권한이 없으나 로컬 설정이 이미 완료되었습니다.");
            }

            // 3. 상태 변경 감지
            HandleNetworkChanges();
        }

        /// <summary>
        /// MonoBehaviour의 LateUpdate 메서드.
        /// 카메라 이동 후 즉각적인 머리 회전 피드백을 적용합니다.
        /// </summary>
        private void LateUpdate()
        {
            // [Fix]: 런타임 본 조작은 OnAnimatorIK에서 통합 처리하여 애니메이션과 충돌을 방지합니다.
        }
        #endregion

        #region 비즈니스 로직
        public override void Spawned()
        {
            ActiveInstances.Add(this);
            m_changeDetector = GetChangeDetector(ChangeDetector.Source.SimulationState);

            // 의존성 보장
            EnsureDependencies();

            Debug.Log($"[Bridge] ({gameObject.name}) 스폰됨: 입력권한={HasInputAuthority}, 네트워크매니저={(m_networkManagerInjected != null ? "연결됨" : "NULL")}");

            if (HasStateAuthority)
            {
                UseClientAuth = m_enableClientAuthority;
            }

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

        /// <summary>
        /// Fusion의 Despawned 메서드.
        /// 네트워크 객체가 디스폰될 때 정리를 수행합니다.
        /// </summary>
        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            ActiveInstances.Remove(this);
            base.Despawned(runner, hasState);
        }

        /// <summary>
        /// Fusion의 FixedUpdateNetwork 메서드.
        /// 물리 시뮬레이션 및 네트워크 입력을 처리합니다.
        /// </summary>
        public override void FixedUpdateNetwork()
        {
            if (HasStateAuthority)
            {
                UseClientAuth = m_enableClientAuthority;
            }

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

        /// <summary>
        /// MonoBehaviour의 OnDestroy 메서드.
        /// 카메라 연결 해제 등 정리를 수행합니다.
        /// </summary>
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
        /// <summary>
        /// 카메라 위치와 회전을 입력 데이터에 맞춰 적용합니다.
        /// </summary>
        private void ApplyCameraRotation()
        {
            if (m_mainCamera == null || m_networkManagerInjected == null || m_networkManagerInjected.LocalInput == null)
            {
                return;
            }

            var input = m_networkManagerInjected.LocalInput;
            
            if (m_cameraRoot != null)
            {
                m_mainCamera.transform.position = m_cameraRoot.position;
                m_mainCamera.transform.rotation = Quaternion.Euler(input.ViewPitch, input.ViewYaw, 0);
            }
        }

        private void CheckCrouchCamera()
        {
            if (m_targetController == null || m_cameraRoot == null) return;

            bool currentCrouch = m_targetController.IsCrouching;
            if (currentCrouch != m_prevCrouchState)
            {
                m_prevCrouchState = currentCrouch;
                float targetY = currentCrouch ? m_cameraYOffset * 0.5f : m_cameraYOffset;
                m_cameraRoot.DOLocalMoveY(targetY, 0.2f).SetEase(Ease.OutQuad);
            }
        }

        /// <summary>
        /// Unity 애니메이터 IK 콜백.
        /// 머리 및 상체 회전을 분산 적용하여 자연스러운 굽힘을 구현합니다.
        /// </summary>
        private void OnAnimatorIK(int layerIndex)
        {
            if (m_animator == null)
            {
                return;
            }

            if (HasInputAuthority && m_networkManagerInjected != null && m_networkManagerInjected.LocalInput != null)
            {
                var input = m_networkManagerInjected.LocalInput;
                float yawDiff = m_cameraLogic.CalculateRelativeYaw(transform.eulerAngles.y, input.ViewYaw, k_RotationLimit);
                
                // [개선]: Pitch(상하) 회전을 허리(Spine), 가슴(Chest), 머리(Head)에 분산하여 자연스러운 굽힘 구현
                float spinePitch = input.ViewPitch * 0.25f;
                float chestPitch = input.ViewPitch * 0.25f;
                float headPitch = input.ViewPitch * 0.5f;

                m_animator.SetBoneLocalRotation(HumanBodyBones.Spine, Quaternion.Euler(spinePitch, 0, 0));
                m_animator.SetBoneLocalRotation(HumanBodyBones.Chest, Quaternion.Euler(chestPitch, 0, 0));
                m_animator.SetBoneLocalRotation(HumanBodyBones.Head, Quaternion.Euler(headPitch, yawDiff, 0));
                
                // [추가]: LookAt 가중치 설정 (애니메이션과의 자연스러운 블렌딩)
                m_animator.SetLookAtWeight(1.0f, 0.5f, 1.0f, 1.0f, 0.5f);
            }
        }
        #endregion

        #region 초기화 및 바인딩 로직
        /// <summary>
        /// NetworkTransform 컴포넌트가 없는 경우 추가합니다.
        /// </summary>
        private void SetupNetworkTransform()
        {
            if (!TryGetComponent(out NetworkTransform nt))
            {
                nt = gameObject.AddComponent<NetworkTransform>();
            }
        }

        /// <summary>
        /// 로컬 플레이어 관련 컴포넌트 및 입력을 초기화합니다.
        /// </summary>
        private void SetupLocalPlayer()
        {
            Debug.Log($"[Bridge] ({gameObject.name}) 로컬 플레이어 설정 호출됨");
            if (m_networkManagerInjected != null)
            {
                var handler = GetComponent<PlayerInputHandler>();
                if (handler != null)
                {
                    m_networkManagerInjected.LocalInput = handler;
                    handler.SetInitialRotation(0f, transform.eulerAngles.y);
                    Debug.Log("[Bridge] 로컬 입력 핸들러가 네트워크 매니저에 할당되었습니다.");
                }
                else
                {
                    Debug.LogError("[Bridge] PlayerInputHandler 컴포넌트를 찾을 수 없습니다.");
                }
            }
            else
            {
                Debug.LogError("[Bridge] 네트워크 매니저 필드가 비어있습니다. 의존성 주입 실패.");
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
            Debug.Log("[Bridge] 로컬 플레이어를 위해 커서가 잠금 및 숨김 처리되었습니다.");
        }

        /// <summary>
        /// 카메라를 플레이어 위치에 고정하고 설정을 초기화합니다.
        /// </summary>
        private void SetupCamera()
        {
            Debug.Log($"[Bridge] ({gameObject.name}) 카메라 설정 호출됨");
            if (m_mainCamera == null)
            {
                m_mainCamera = Camera.main;
            }

            if (m_mainCamera != null)
            {
                if (m_cameraRoot == null)
                {
                    m_cameraRoot = transform.Find("StableCameraRoot") ?? CreateCameraRoot();
                }

                m_mainCamera.transform.SetParent(null);
                m_mainCamera.transform.SetPositionAndRotation(m_cameraRoot.position, m_cameraRoot.rotation);
                Debug.Log($"[Bridge] 카메라가 {m_cameraRoot.name} ({m_cameraRoot.position})에 연결되었습니다.");
            }
            else
            {
                Debug.LogError("[Bridge] 메인 카메라를 찾을 수 없습니다! (Camera.main이 NULL임)");
            }
        }

        /// <summary>
        /// 카메라 루트 트랜스폼을 생성합니다.
        /// </summary>
        /// <returns>생성된 카메라 루트 트랜스폼</returns>
        private Transform CreateCameraRoot()
        {
            GameObject stableRoot = new GameObject("StableCameraRoot");
            stableRoot.transform.SetParent(transform);
            stableRoot.transform.localPosition = new Vector3(0, m_cameraYOffset, 0);
            stableRoot.transform.localRotation = Quaternion.identity;
            return stableRoot.transform;
        }

        /// <summary>
        /// 리모트 플레이어의 입력 컴포넌트를 비활성화합니다.
        /// </summary>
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
                if (HasStateAuthority)
                {
                    Nickname = myNick;
                }
                else
                {
                    RPC_SetNickname(myNick);
                }
                
                Debug.Log($"[Bridge] ({gameObject.name}) 닉네임 동기화 요청됨: {myNick}");
            }
            else
            {
                Debug.LogWarning($"[Bridge] ({gameObject.name}) 초기 닉네임 동기화 실패: 네트워크 매니저가 NULL임");
            }
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// 네트워크 상태 변경 사항을 감지하여 UI 등을 갱신합니다.
        /// </summary>
        private void HandleNetworkChanges()
        {
            if (m_changeDetector == null)
            {
                return;
            }

            foreach (var change in m_changeDetector.DetectChanges(this))
            {
                if (change == nameof(Nickname))
                {
                    UpdateNameDisplay();
                    OnNicknameChanged?.Invoke(this);
                }
            }
        }

        /// <summary>
        /// 플레이어 이름 표시 레이블을 갱신합니다.
        /// </summary>
        private void UpdateNameDisplay()
        {
            if (m_nameDisplay == null)
            {
                m_nameDisplay = GetComponentInChildren<PlayerNameDisplay>();
            }

            if (m_nameDisplay != null)
            {
                m_nameDisplay.SetPlayerName(Nickname.ToString());
            }
        }

        /// <summary>
        /// RPC를 통해 닉네임을 서버로 전송합니다.
        /// </summary>
        /// <param name="name">전송할 닉네임</param>
        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        private void RPC_SetNickname(string name)
        {
            Nickname = name;
        }
        #endregion

        #region 내부 클래스 및 구조체
        /// <summary>
        /// 계층 구조 내에서 이름으로 자식 트랜스폼을 재귀적으로 검색합니다.
        /// </summary>
        /// <param name="parent">검색 시작 트랜스폼</param>
        /// <param name="name">찾을 이름</param>
        /// <returns>찾은 트랜스폼 또는 null</returns>
        private Transform FindDeepChild(Transform parent, string name)
        {
            foreach (Transform child in parent)
            {
                if (child.name.Equals(name, System.StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }

                var result = FindDeepChild(child, name);
                if (result != null)
                {
                    return result;
                }
            }
            return null;
        }
        #endregion
    }
}



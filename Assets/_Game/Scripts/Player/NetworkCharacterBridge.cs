using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using GW_Devpirot.Network;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 네트워크 상태와 로컬 뷰(카메라, 애니메이션)를 연결하는 브릿지 클래스입니다.
    /// 로컬 입력 핸들러의 시점 데이터를 네트워크로 전송하고, IK를 통해 머리 회전을 동기화합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class NetworkCharacterBridge : NetworkBehaviour
    {
        #region 설정 변수 (Inspector)
        [Header("권한 설정")]
        [SerializeField] private bool m_enableClientAuthority = true;

        [Header("카메라 설정")]
        [SerializeField] private Transform m_cameraRoot;
        [SerializeField] private float m_cameraYOffset = 1.6f;
        [SerializeField] private Transform m_headBone;
        #endregion

        #region 네트워크 프로퍼티
        [Networked] public Vector2 NetworkedMove { get; set; }
        [Networked] public NetworkButtons NetworkedButtons { get; set; }
        [Networked] public float NetworkedYaw { get; set; }
        [Networked] public NetworkBool UseClientAuth { get; set; }
        [Networked] public NetworkString<_16> Nickname { get; set; }
        #endregion

        #region 내부 변수
        private PlayerNameDisplay m_nameDisplay;
        private Camera m_mainCamera;
        private Animator m_animator;
        private ChangeDetector m_changeDetector;
        private PlayerCameraLogic m_cameraLogic;
        
        private bool m_isLocalSetupDone = false;
        #endregion

        #region 정적 멤버
        public static readonly System.Collections.Generic.List<NetworkCharacterBridge> ActiveInstances = new System.Collections.Generic.List<NetworkCharacterBridge>();
        public static event System.Action<NetworkCharacterBridge> OnNicknameChanged;
        #endregion

        #region 상수
        private const float k_RotationLimit = 90f;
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
        }

        /// <summary>
        /// [기능]: 매 프레임 실행되는 렌더링 콜백으로, 로컬 카메라 제어 및 닉네임 변경 감지를 수행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: ChangeDetector 연동 및 카메라 업데이트 최적화
        /// </summary>
        public override void Render()
        {
            // 1. 로컬 플레이어 초기 설정 (Late Initialization)
            if (Object.HasInputAuthority && !m_isLocalSetupDone)
            {
                SetupLocalPlayer();
                SetupCamera();
                m_isLocalSetupDone = true;
            }

            // 2. 카메라 회전 적용
            if (Object != null && Object.IsValid && HasInputAuthority)
            {
                ApplyCameraRotation();
            }

            // 3. 상태 변경 감지 (Nickname 등)
            HandleNetworkChanges();
        }

        private void LateUpdate()
        {
            if (m_headBone == null) return;

            // 로컬 클라이언트에서 즉각적인 머리 회전 피드백 (IK가 꺼져있는 경우 대비)
            if (HasInputAuthority && NetworkManager.Instance != null && NetworkManager.Instance.LocalInput != null)
            {
                var input = NetworkManager.Instance.LocalInput;
                float yawDiff = m_cameraLogic.CalculateRelativeYaw(transform.eulerAngles.y, input.ViewYaw, k_RotationLimit);
                m_headBone.localRotation = Quaternion.Euler(input.ViewPitch, yawDiff, 0);
            }
        }
        #endregion

        #region 네트워크 시뮬레이션 및 데이터 전송
        public override void Spawned()
        {
            ActiveInstances.Add(this);
            m_changeDetector = GetChangeDetector(ChangeDetector.Source.SimulationState);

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

        /// <summary>
        /// [기능]: 고정 시간 간격으로 실행되는 네트워크 시뮬레이션 콜백입니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 클라이언트 사이드 예측(CSP) 보정 로직 추가
        /// </summary>
        public override void FixedUpdateNetwork()
        {
            if (HasStateAuthority) UseClientAuth = m_enableClientAuthority;

            if (GetInput(out NetworkInputData data))
            {
                NetworkedMove = data.Move;
                NetworkedButtons = data.buttons;
                NetworkedYaw = data.yaw;

                // 클라이언트 사이드 예측 위치 보정 (필요 시)
                if (UseClientAuth && HasStateAuthority && !HasInputAuthority)
                {
                    if (data.clientPos != Vector3.zero && Vector3.Distance(transform.position, data.clientPos) > 0.05f)
                    {
                        transform.position = data.clientPos;
                    }
                }
            }
        }

        private void OnDestroy()
        {
            // 카메라가 플레이어 하위 계층에서 분리되어 있으므로, 
            // 플레이어 파괴 시 카메라가 고립되지 않도록 부모를 복구하거나 관리 로직을 추가할 수 있습니다.
            if (HasInputAuthority && m_mainCamera != null && m_cameraRoot != null)
            {
                if (m_mainCamera.transform.parent == m_cameraRoot)
                {
                    m_mainCamera.transform.SetParent(null);
                }
            }
        }
        #endregion

        #region 카메라 및 뷰 제어
        /// <summary>
        /// [기능]: 로컬 입력을 바탕으로 카메라 루트 또는 메인 카메라의 회전을 동기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: PlayerCameraLogic 연동
        /// </summary>
        private void ApplyCameraRotation()
        {
            if (m_mainCamera == null || NetworkManager.Instance == null || NetworkManager.Instance.LocalInput == null) return;

            var input = NetworkManager.Instance.LocalInput;
            float yawDiff = m_cameraLogic.CalculateRelativeYaw(transform.eulerAngles.y, input.ViewYaw, k_RotationLimit);

            // [Fix] 카메라를 계층에서 분리하여 월드 좌표 및 회전을 직접 설정합니다.
            // 애니메이션에 의한 미세한 흔들림(멀미 유발)을 방지하기 위함입니다.
            if (m_cameraRoot != null)
            {
                m_mainCamera.transform.position = m_cameraRoot.position;
                m_mainCamera.transform.rotation = Quaternion.Euler(input.ViewPitch, input.ViewYaw, 0);
            }
        }

        /// <summary>
        /// [기능]: 애니메이터의 IK Pass 단계에서 머리 본의 회전을 제어합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 애니메이션 리전 내로 이동 및 최적화
        /// </summary>
        private void OnAnimatorIK(int layerIndex)
        {
            if (m_animator == null) return;

            if (HasInputAuthority && NetworkManager.Instance != null && NetworkManager.Instance.LocalInput != null)
            {
                var input = NetworkManager.Instance.LocalInput;
                float yawDiff = m_cameraLogic.CalculateRelativeYaw(transform.eulerAngles.y, input.ViewYaw, k_RotationLimit);
                
                // IK Pass를 통한 정교한 머리 회전 제어
                m_animator.SetBoneLocalRotation(HumanBodyBones.Head, Quaternion.Euler(input.ViewPitch, yawDiff, 0));
            }
        }
        #endregion

        #region 초기화 헬퍼 메서드
        /// <summary>
        /// [기능]: NetworkTransform 컴포넌트를 초기화하고 Fusion 2 호환 설정을 적용합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Fusion 2 API 변경 사항에 맞춰 legacy 프로퍼티 접근 제거
        /// </summary>
        private void SetupNetworkTransform()
        {
            if (!TryGetComponent(out NetworkTransform nt))
            {
                nt = gameObject.AddComponent<NetworkTransform>();
            }

            // [Note]: Fusion 2.x에서는 InterpolationTarget이 삭제되고 
            // NetworkTransform이 부착된 객체를 직접 보간합니다.
            // 권한에 따른 보간 소스 설정 역시 내부적으로 처리되므로 구 버전 API 호출을 제거합니다.
        }

        /// <summary>
        /// [기능]: 로컬 플레이어 전용 컴포넌트(인핸들러 등)를 초기화하고 네트워크 매니저에 등록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: InputAuthority 권한 확인 및 로컬 초기화 로직 보완
        /// </summary>
        private void SetupLocalPlayer()
        {
            if (NetworkManager.Instance != null)
            {
                var handler = GetComponent<PlayerInputHandler>();
                if (handler != null)
                {
                    NetworkManager.Instance.LocalInput = handler;
                    handler.SetInitialRotation(0f, transform.eulerAngles.y);
                }
            }
            
            var playerInput = GetComponent<PlayerInput>();
            if (playerInput != null)
            {
                playerInput.enabled = true;
                if (Keyboard.current != null && Mouse.current != null)
                    playerInput.SwitchCurrentControlScheme("Keyboard&Mouse", Keyboard.current, Mouse.current);
            }
        }

        /// <summary>
        /// [기능]: 메인 카메라를 찾아 캐릭터 계층의 카메라 루트에 연결합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: StableCameraRoot 생성 및 바인딩 로직 추가
        /// </summary>
        private void SetupCamera()
        {
            if (m_mainCamera == null) m_mainCamera = Camera.main;
            if (m_mainCamera != null)
            {
                if (m_cameraRoot == null)
                {
                    m_cameraRoot = transform.Find("StableCameraRoot") ?? CreateCameraRoot();
                }

                // [Fix] 메인 카메라의 부모를 해제하여 캐릭터 애니메이션의 영향을 받지 않도록 합니다.
                m_mainCamera.transform.SetParent(null);
                m_mainCamera.transform.SetPositionAndRotation(m_cameraRoot.position, m_cameraRoot.rotation);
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

        /// <summary>
        /// [기능]: 원격 플레이어 오브젝트에 불필요한 로컬 전용 컴포넌트(PlayerInput 등)를 비활성화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 초기 구현
        /// </summary>
        private void DisableRemoteComponents()
        {
            if (TryGetComponent(out PlayerInput playerInput))
            {
                playerInput.enabled = false;
            }
        }

        /// <summary>
        /// [기능]: 로컬 설정에 저장된 닉네임을 네트워크 프로퍼티로 동기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 권한 여부에 따른 RPC/직접 대입 처리
        /// </summary>
        private void SyncInitialNickname()
        {
            if (NetworkManager.Instance != null)
            {
                string myNick = NetworkManager.Instance.LocalNickname;
                if (HasStateAuthority) Nickname = myNick;
                else RPC_SetNickname(myNick);
            }
        }
        #endregion

        #region 네트워크 이벤트 핸들링
        /// <summary>
        /// [기능]: 네트워크 상태 변경(닉네임 등)을 감지하고 UI에 반영합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: ChangeDetector 기반 성능 최적화
        /// </summary>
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

        /// <summary>
        /// [기능]: 현재 닉네임 문자열을 UI 표시용 컴포넌트에 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 초기 구현
        /// </summary>
        private void UpdateNameDisplay()
        {
            if (m_nameDisplay == null) m_nameDisplay = GetComponentInChildren<PlayerNameDisplay>();
            if (m_nameDisplay != null) m_nameDisplay.SetPlayerName(Nickname.ToString());
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        private void RPC_SetNickname(string name) => Nickname = name;
        #endregion

        #region 유틸리티
        /// <summary>
        /// [기능]: 재귀적으로 자식 객체를 탐색하여 지정된 이름의 트랜스폼을 찾습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 대소문자 구분 없는 검색 로직 적용
        /// </summary>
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


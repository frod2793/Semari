using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using GW_Devpirot.Network;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 네트워크 상태와 로컬 뷰(카메라, 애니메이션)를 연결하는 브릿지 클래스입니다.
    /// [작성자]: 윤승종 (수정: Antigravity)
    /// [수정 날짜]: 2026-02-12
    /// [마지막 수정 작성자]: Antigravity
    /// [수정 내용]: NetworkInputData 필드 변경 반영 및 코드 스타일 정리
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

        #region 네트워크 프로퍼티 (Network Properties)
        [Networked] public Vector2 NetworkedMove { get; set; }
        [Networked] public NetworkButtons NetworkedButtons { get; set; }
        [Networked] public float NetworkedYaw { get; set; }
        [Networked] public NetworkBool UseClientAuth { get; set; }
        [Networked] public NetworkString<_16> Nickname { get; set; }
        #endregion

        #region 내부 변수 (Internal Variables)
        private PlayerNameDisplay m_nameDisplay;
        private Camera m_mainCamera;
        private Animator m_animator;
        private ChangeDetector m_changeDetector;
        private PlayerCameraLogic m_cameraLogic;
        
        private bool m_isLocalSetupDone = false;
        #endregion

        #region 정적 멤버 (Static Members)
        public static readonly System.Collections.Generic.List<NetworkCharacterBridge> ActiveInstances = new System.Collections.Generic.List<NetworkCharacterBridge>();
        public static event System.Action<NetworkCharacterBridge> OnNicknameChanged;
        #endregion

        #region 상수 (Constants)
        private const float k_RotationLimit = 90f;
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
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

        public override void Render()
        {
            // 1. 로컬 플레이어 초기 설정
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

            // 3. 상태 변경 감지
            HandleNetworkChanges();
        }

        private void LateUpdate()
        {
            if (m_headBone == null) return;

            // 로컬 클라이언트에서 즉각적인 머리 회전 피드백
            if (HasInputAuthority && NetworkManager.Instance != null && NetworkManager.Instance.LocalInput != null)
            {
                var input = NetworkManager.Instance.LocalInput;
                float yawDiff = m_cameraLogic.CalculateRelativeYaw(transform.eulerAngles.y, input.ViewYaw, k_RotationLimit);
                m_headBone.localRotation = Quaternion.Euler(input.ViewPitch, yawDiff, 0);
            }
        }
        #endregion

        #region 네트워크 시뮬레이션 (Network Simulation)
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
            if (m_mainCamera == null || NetworkManager.Instance == null || NetworkManager.Instance.LocalInput == null) return;

            var input = NetworkManager.Instance.LocalInput;
            
            if (m_cameraRoot != null)
            {
                m_mainCamera.transform.position = m_cameraRoot.position;
                m_mainCamera.transform.rotation = Quaternion.Euler(input.ViewPitch, input.ViewYaw, 0);
            }
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (m_animator == null) return;

            if (HasInputAuthority && NetworkManager.Instance != null && NetworkManager.Instance.LocalInput != null)
            {
                var input = NetworkManager.Instance.LocalInput;
                float yawDiff = m_cameraLogic.CalculateRelativeYaw(transform.eulerAngles.y, input.ViewYaw, k_RotationLimit);
                
                m_animator.SetBoneLocalRotation(HumanBodyBones.Head, Quaternion.Euler(input.ViewPitch, yawDiff, 0));
            }
        }
        #endregion

        #region 초기화 헬퍼 (Initialization Helpers)
        private void SetupNetworkTransform()
        {
            if (!TryGetComponent(out NetworkTransform nt))
            {
                nt = gameObject.AddComponent<NetworkTransform>();
            }
        }

        private void SetupLocalPlayer()
        {
            if (NetworkManager.Instance != null)
            {
                var handler = GetComponent<PlayerInputHandler>();
                if (handler != null)
                {
                    NetworkManager.Instance.LocalInput = handler;
                    handler.SetInitialRotation(0f, transform.eulerAngles.y);
                    Debug.Log("[Bridge] LocalInput assigned to NetworkManager");
                }
            }
            
            var playerInput = GetComponent<PlayerInput>();
            if (playerInput != null)
            {
                playerInput.enabled = true;
                
                // [수정]: Invalid user 예외 방지를 위해 수동 스킴 전환 제거. 
                // PlayerInput의 Default Control Scheme 설정을 따르도록 합니다.
                Debug.Log($"[Bridge] PlayerInput enabled. Current Scheme: {playerInput.currentControlScheme}");
            }
        }

        private void SetupCamera()
        {
            if (m_mainCamera == null) m_mainCamera = Camera.main;
            if (m_mainCamera != null)
            {
                if (m_cameraRoot == null)
                {
                    m_cameraRoot = transform.Find("StableCameraRoot") ?? CreateCameraRoot();
                }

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

        private void DisableRemoteComponents()
        {
            if (TryGetComponent(out PlayerInput playerInput))
            {
                playerInput.enabled = false;
            }
        }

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

        #region 네트워크 이벤트 핸들링 (Network Event Handling)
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

        #region 유틸리티 (Utilities)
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



using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using GW_Devpirot.Network;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: Fusion 네트워크 입력과 로컬 StarterAssets 입력 시스템을 연결하는 브릿지 클래스입니다.
    /// 로컬 플레이어의 입력을 서버로 전송하고, 서버의 상태를 로컬 캐릭터에 반영합니다.
    /// 유지보수성과 런타임 최적화(Zero Allocation)를 고려하여 설계되었습니다.
    /// </summary>
    public class NetworkCharacterBridge : NetworkBehaviour
    {
        [Header("권한 설정")]
        public bool EnableClientAuthority = true;

        [Header("카메라 설정")]
        [SerializeField] private Transform m_cameraRoot; // 1인칭 카메라가 부착될 위치 (Stable Pivot)
        [SerializeField] private float m_cameraYOffset = 1.6f; // CameraRoot가 없을 경우 기본 높이
        [SerializeField] private Transform m_headBone; // 절차적 회전을 적용할 실제 캐릭터 머리 뼈대

        [Networked] public Vector2 NetworkedMove { get; set; }
        [Networked] public NetworkButtons NetworkedButtons { get; set; }
        [Networked] public float NetworkedYaw { get; set; }
        
        private bool m_isLocalSetupDone = false;
        [Networked] public NetworkBool UseClientAuth { get; set; }

        [Networked] public NetworkString<_16> Nickname { get; set; }

        private PlayerNameDisplay m_nameDisplay;
        private Camera m_mainCamera;
        private Animator m_animator;
        private ChangeDetector m_changeDetector;

        public static readonly System.Collections.Generic.List<NetworkCharacterBridge> ActiveInstances = new System.Collections.Generic.List<NetworkCharacterBridge>();

        // [Feature] 닉네임 변경 알림 이벤트
        public static event System.Action<NetworkCharacterBridge> OnNicknameChanged;

        private void Awake()
        {
            m_nameDisplay = GetComponentInChildren<PlayerNameDisplay>();
            m_animator = GetComponentInChildren<Animator>();

            if (m_cameraRoot != null && m_cameraRoot.IsChildOf(transform) && m_cameraRoot != transform)
            {
                Debug.Log("[NetworkCharacterBridge] 기설정된 m_cameraRoot가 본 체계에 포함되어 있습니다. 안정화를 위해 분리될 수 있습니다.");
            }

            if (m_headBone == null)
            {
                m_headBone = FindDeepChild(transform, "Head");
            }
        }

        /// <summary>
        /// [Stable Camera] 카메라 회전은 Render에서 즉각 반영 (지연 현상 방지)
        /// </summary>
        public override void Render()
        {
            if (Object.HasInputAuthority && !m_isLocalSetupDone)
            {
                SetupLocalPlayer();
                SetupCamera();
                m_isLocalSetupDone = true;
            }

            if (Object != null && Object.IsValid && HasInputAuthority)
            {
                ApplyCameraRotation();
            }

            if (m_changeDetector != null)
            {
                foreach (var change in m_changeDetector.DetectChanges(this))
                {
                    if (change == nameof(Nickname))
                    {
                        UpdateNameDisplay();
                        OnNicknameChanged?.Invoke(this);
                    }
                }
            }
        }

        /// <summary>
        /// [Head Rotation Fallback] AnimatorIK가 작동하지 않는 상황(예: 특정 애니메이션 상태)에서도
        /// 머리가 회전하도록 LateUpdate에서 직접 트랜스폼을 제어합니다.
        /// </summary>
        private void LateUpdate()
        {
            if (m_headBone == null) return;

            if (HasInputAuthority && NetworkManager.Instance != null && NetworkManager.Instance.LocalInput != null)
            {
                float pitch = NetworkManager.Instance.LocalInput.ViewPitch;
                float targetYaw = NetworkManager.Instance.LocalInput.ViewYaw;
                float bodyYaw = transform.eulerAngles.y;
                float yawDiff = Mathf.Clamp(Mathf.DeltaAngle(bodyYaw, targetYaw), -90f, 90f);

                // 직접 본(Bone)의 로컬 회전을 덮어씁니다.
                m_headBone.localRotation = Quaternion.Euler(pitch, yawDiff, 0);
            }
        }

        private void UpdateNameDisplay()
        {
            if (m_nameDisplay == null) m_nameDisplay = GetComponentInChildren<PlayerNameDisplay>();
            if (m_nameDisplay != null) m_nameDisplay.SetPlayerName(Nickname.ToString());
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        private void RPC_SetNickname(string name) => Nickname = name;

        public override void Spawned()
        {
            ActiveInstances.Add(this);
            m_changeDetector = GetChangeDetector(ChangeDetector.Source.SimulationState);

            if (HasStateAuthority) UseClientAuth = EnableClientAuthority;

            SetupNetworkTransform();
            UpdateNameDisplay();

            if (HasInputAuthority)
            {
                SetupLocalPlayer();
                SetupCamera();

                if (NetworkManager.Instance != null)
                {
                    string myNick = NetworkManager.Instance.LocalNickname;
                    if (HasStateAuthority) Nickname = myNick;
                    else RPC_SetNickname(myNick);
                }
            }
            else
            {
                DisableRemoteInput();
            }
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            ActiveInstances.Remove(this);
            base.Despawned(runner, hasState);
        }

        public override void FixedUpdateNetwork()
        {
            if (HasStateAuthority) UseClientAuth = EnableClientAuthority;

            if (GetInput(out NetworkInputData data))
            {
                NetworkedMove = data.Move;
                NetworkedButtons = data.buttons;
                NetworkedYaw = data.yaw;

                if (UseClientAuth && HasStateAuthority && !HasInputAuthority)
                {
                    if (data.clientPos != Vector3.zero && Vector3.Distance(transform.position, data.clientPos) > 0.05f)
                    {
                        transform.position = data.clientPos;
                    }
                }
            }
        }

        private void ApplyCameraRotation()
        {
            if (m_mainCamera != null && NetworkManager.Instance != null && NetworkManager.Instance.LocalInput != null)
            {
                float pitch = NetworkManager.Instance.LocalInput.ViewPitch;
                float targetYaw = NetworkManager.Instance.LocalInput.ViewYaw;
                float bodyYaw = transform.eulerAngles.y;

                float yawDiff = Mathf.DeltaAngle(bodyYaw, targetYaw);
                yawDiff = Mathf.Clamp(yawDiff, -90f, 90f);

                if (m_cameraRoot != null)
                {
                    m_cameraRoot.localRotation = Quaternion.Euler(pitch, yawDiff, 0);
                }
                else
                {
                    m_mainCamera.transform.localRotation = Quaternion.Euler(pitch, yawDiff, 0);
                }
            }
        }

        /// <summary>
        /// [Animator IK] IK Pass 기반의 머리 회전 제어
        /// </summary>
        private void OnAnimatorIK(int layerIndex)
        {
            if (m_animator == null) return;

            if (HasInputAuthority && NetworkManager.Instance != null && NetworkManager.Instance.LocalInput != null)
            {
                float pitch = NetworkManager.Instance.LocalInput.ViewPitch;
                float targetYaw = NetworkManager.Instance.LocalInput.ViewYaw;
                float bodyYaw = transform.eulerAngles.y;
                float yawDiff = Mathf.Clamp(Mathf.DeltaAngle(bodyYaw, targetYaw), -90f, 90f);

                // IK를 통해 본 회전 강제 적용 (OnAnimatorIK에서 처리하면 더 부드러울 수 있음)
                m_animator.SetBoneLocalRotation(HumanBodyBones.Head, Quaternion.Euler(pitch, yawDiff, 0));
            }
        }


        private void SetupNetworkTransform()
        {
            var nt = GetComponent<NetworkTransform>();
            if (nt == null) nt = gameObject.AddComponent<NetworkTransform>();

            Transform visual = transform.Find("Geometry") ?? transform.Find("Visuals") ?? (transform.childCount > 0 ? transform.GetChild(0) : null);

            if (visual != null)
            {
                var targetProp = nt.GetType().GetProperty("InterpolationTarget") ?? nt.GetType().GetProperty("RenderSource");
                if (targetProp != null) targetProp.SetValue(nt, visual);
            }

            var sourceProp = nt.GetType().GetProperty("InterpolationDataSource");
            if (sourceProp != null)
            {
                var value = System.Enum.Parse(sourceProp.PropertyType, HasInputAuthority ? "Predicted" : "Auto");
                sourceProp.SetValue(nt, value);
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
                }
            }
            
            var playerInput = GetComponent<PlayerInput>();
            if (playerInput != null)
            {
                playerInput.enabled = true;
                playerInput.neverAutoSwitchControlSchemes = true;
                if (Keyboard.current != null && Mouse.current != null)
                    playerInput.SwitchCurrentControlScheme("Keyboard&Mouse", Keyboard.current, Mouse.current);
            }
        }

        private void SetupCamera()
        {
            if (m_mainCamera == null) m_mainCamera = Camera.main;
            if (m_mainCamera != null)
            {
                if (m_cameraRoot == null || m_cameraRoot.parent != transform)
                {
                    Transform existingStable = transform.Find("StableCameraRoot");
                    if (existingStable != null) m_cameraRoot = existingStable;
                    else
                    {
                        GameObject stableRoot = new GameObject("StableCameraRoot");
                        stableRoot.transform.SetParent(transform);
                        stableRoot.transform.localPosition = new Vector3(0, m_cameraYOffset, 0);
                        stableRoot.transform.localRotation = Quaternion.identity;
                        m_cameraRoot = stableRoot.transform;
                    }
                }
                m_mainCamera.transform.SetParent(m_cameraRoot);
                m_mainCamera.transform.localPosition = Vector3.zero;
                m_mainCamera.transform.localRotation = Quaternion.identity;
            }
        }

        private void DisableRemoteInput()
        {
            var playerInput = GetComponent<PlayerInput>();
            if (playerInput != null) playerInput.enabled = false;
        }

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
    }
}

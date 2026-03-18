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
        [Tooltip("[설명]: 클라이언트 권한(Prediction) 활성화 여부입니다.")]
        [SerializeField] private bool m_enableClientAuthority = true;

        [Header("카메라 설정")]
        [Tooltip("[설명]: 카메라가 위치할 부모 트랜스폼입니다.")]
        [SerializeField] private Transform m_cameraRoot;

        [Tooltip("[설명]: 캐릭터 발 기준 카메라 높이 오프셋입니다.")]
        [SerializeField] private float m_cameraYOffset = 1.6f;

        [Tooltip("[설명]: IK 시선 처리를 위한 머리 본 참조입니다.")]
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
        /// [설명]: 네트워크로 동기화되는 Pitch 회전 값입니다.
        /// </summary>
        [Networked] public float NetworkedPitch { get; set; }

        /// <summary>
        /// [설명]: 클라이언트 권한 사용 여부입니다.
        /// </summary>
        [Networked] public NetworkBool UseClientAuth { get; set; }

        /// <summary>
        /// [설명]: 네트워크로 동기화되는 플레이어 닉네임입니다.
        /// </summary>
        [Networked] public NetworkString<_16> Nickname { get; set; }
        #endregion

        #region 내부 필드
        private PlayerNameDisplay m_nameDisplay;
        private Camera m_mainCamera;
        private Animator m_animator;
        private ChangeDetector m_changeDetector;
        private PlayerCameraLogic m_cameraLogic;

        private bool m_isLocalSetupDone = false;
        private SimpleNetworkPlayerController m_targetController;
        private bool m_prevCrouchState = false;

        // 원격 플레이어 IK 보간용 변수
        private float m_interpolatedYaw;
        private float m_interpolatedPitch;

        [Inject] private NetworkManager m_networkManagerInjected;      
        #endregion

        #region 정적 필드 및 이벤트
        public static readonly System.Collections.Generic.List<NetworkCharacterBridge> ActiveInstances = new System.Collections.Generic.List<NetworkCharacterBridge>();
        public static event System.Action<NetworkCharacterBridge> OnNicknameChanged;
        #endregion

        #region 내부 상수
        private const float k_RotationLimit = 90f;
        #endregion

        #region 초기화
        /// <summary>
        /// [기능]: 주입된 의존성이 없는 경우 씬에서 직접 검색하여 할당합니다 (DI 폴백).
        /// </summary>
        private void EnsureDependencies()
        {
            if (m_networkManagerInjected == null)
            {
                m_networkManagerInjected = FindFirstObjectByType<NetworkManager>(FindObjectsInactive.Include);
            }
        }

        /// <summary>
        /// [기능]: 로컬 플레이어로서 필요한 카메라 및 입력 핸들러 설정을 관리합니다.
        /// </summary>
        private void SetupLocalPlayer()
        {
            if (m_networkManagerInjected != null)
            {
                var handler = GetComponent<PlayerInputHandler>();
                if (handler != null)
                {
                    m_networkManagerInjected.LocalInput = handler;
                    handler.SetInitialRotation(0f, transform.eulerAngles.y);
                }
            }
            
            var playerInput = GetComponent<PlayerInput>();
            if (playerInput != null)
            {
                playerInput.enabled = true;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        /// <summary>
        /// [기능]: 메인 카메라를 획득하고 플레이어의 카메라 루트에 연결합니다.
        /// </summary>
        private void SetupCamera()
        {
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
            }
        }

        /// <summary>
        /// [기능]: 카메라 루트 오브젝트가 없는 경우 생성합니다.
        /// </summary>
        private Transform CreateCameraRoot()
        {
            GameObject stableRoot = new GameObject("StableCameraRoot");
            stableRoot.transform.SetParent(transform);
            stableRoot.transform.localPosition = new Vector3(0, m_cameraYOffset, 0);
            stableRoot.transform.localRotation = Quaternion.identity;
            return stableRoot.transform;
        }
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            m_nameDisplay = GetComponentInChildren<PlayerNameDisplay>();
            m_animator = GetComponentInChildren<Animator>();
            
            if (m_animator != null)
            {
                var proxy = m_animator.gameObject.GetComponent<AnimatorIKProxy>();
                if (proxy == null) proxy = m_animator.gameObject.AddComponent<AnimatorIKProxy>();
                proxy.Initialize(this);
            }

            m_cameraLogic = new PlayerCameraLogic();

            if (m_headBone == null)
            {
                m_headBone = FindDeepChild(transform, "Head");
            }

            m_targetController = GetComponent<SimpleNetworkPlayerController>();
        }

        public override void Spawned()
        {
            ActiveInstances.Add(this);
            m_changeDetector = GetChangeDetector(ChangeDetector.Source.SimulationState);

            EnsureDependencies();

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

        public override void Render()
        {
            EnsureDependencies();

            if (Object.HasInputAuthority && !m_isLocalSetupDone)
            {
                SetupLocalPlayer();
                SetupCamera();
                SyncInitialNickname(); 
                m_isLocalSetupDone = true;
            }

            if (Object != null && Object.IsValid && HasInputAuthority)
            {
                ApplyCameraRotation();
                CheckCrouchCamera();
            }

            HandleNetworkChanges();
        }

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
                NetworkedPitch = data.Pitch;

                if (UseClientAuth && HasStateAuthority && !HasInputAuthority)
                {
                    if (data.ClientPos != Vector3.zero && Vector3.Distance(transform.position, data.ClientPos) > 0.05f)
                    {
                        transform.position = data.ClientPos;
                    }
                }
            }
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            ActiveInstances.Remove(this);
            base.Despawned(runner, hasState);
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

        #region 공개 메서드
        /// <summary>
        /// [기능]: 프록시로부터 전달받는 Unity 애니메이터 IK 콜백입니다.
        /// 시선 타겟을 계산하여 머리와 상체가 카메라 방향을 자연스럽게 따라가도록 제어합니다.
        /// </summary>
        /// <param name="layerIndex">애니메이터 레이어 인덱스</param>
        public void OnAnimatorIKCallback(int layerIndex)
        {
            if (Object == null || !Object.IsValid || m_animator == null) return;

            float currentYaw = 0f;
            float currentPitch = 0f;

            if (HasInputAuthority && m_networkManagerInjected != null && m_networkManagerInjected.LocalInput != null)
            {
                var input = m_networkManagerInjected.LocalInput;
                currentYaw = input.ViewYaw;
                currentPitch = input.ViewPitch;
                
                m_interpolatedYaw = currentYaw;
                m_interpolatedPitch = currentPitch;
            }
            else
            {
                m_interpolatedYaw = Mathf.LerpAngle(m_interpolatedYaw, NetworkedYaw, Time.deltaTime * 15f);
                m_interpolatedPitch = Mathf.Lerp(m_interpolatedPitch, NetworkedPitch, Time.deltaTime * 15f);

                currentYaw = m_interpolatedYaw;
                currentPitch = m_interpolatedPitch;
            }

            Quaternion lookRotation = Quaternion.Euler(currentPitch, currentYaw, 0);
            Vector3 lookDirection = lookRotation * Vector3.forward;

            Transform headTransform = m_animator.GetBoneTransform(HumanBodyBones.Head);
            if (headTransform != null)
            {
                Vector3 lookTarget = headTransform.position + lookDirection * 5f;
                m_animator.SetLookAtWeight(1.0f, 0.3f, 1.0f, 1.0f, 0.5f);
                m_animator.SetLookAtPosition(lookTarget);
            }
        }
        #endregion

        #region 내부 로직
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

        private void SetupNetworkTransform()
        {
            if (!TryGetComponent(out NetworkTransform nt))
            {
                nt = gameObject.AddComponent<NetworkTransform>();
            }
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
                if (HasStateAuthority)
                {
                    Nickname = myNick;
                }
                else
                {
                    RPC_SetNickname(myNick);
                }
            }
        }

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
            if (m_nameDisplay == null)
            {
                m_nameDisplay = GetComponentInChildren<PlayerNameDisplay>();
            }

            if (m_nameDisplay != null)
            {
                m_nameDisplay.SetPlayerName(Nickname.ToString());
            }
        }

        [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
        private void RPC_SetNickname(string name)
        {
            Nickname = name;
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
        #endregion
    }
}



using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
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
        /// <summary>
        /// [설명]: 생성된 모든 네트워크 캐릭터 브리지 인스턴스를 추적합니다.
        ///              HashSet 사용으로 O(1) Contain 검색 성능을 보장하며,
        ///              [RuntimeInitializeOnLoadMethod]로 도메인 리로드 시 자동 초기화됩니다.
        /// </summary>
        public static readonly System.Collections.Generic.HashSet<NetworkCharacterBridge> ActiveInstances
            = new System.Collections.Generic.HashSet<NetworkCharacterBridge>();

        /// <summary>
        /// [설명]: 도메인 리로드(Enter Play Mode 등) 시 ActiveInstances를 자동 정리합니다.
        ///              정적 필드는 도메인 리로드에 자동 인스턴스화되지 않아 누적 위험이 있어
        ///              명시적 오버라이드로 안전성을 보장합니다.
        /// </summary>
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearActiveInstancesOnDomainReload()
        {
            ActiveInstances.Clear();
        }

        public static event System.Action<NetworkCharacterBridge> OnNicknameChanged;
        #endregion

        #region 내부 상수
        private const float k_RotationLimit = 90f;
        #endregion

        #region 초기화
        /// <summary>
        /// [기능]: 로컬 플레이어로서 필요한 카메라 및 입력 핸들러 설정을 관리합니다.
        /// </summary>
        private void SetupLocalPlayer()
        {
            var handler = GetComponent<PlayerInputHandler>();
            if (handler != null)
            {
                // 1. NetworkManager에 로컬 입력 핸들러 등록
                if (m_networkManagerInjected != null)
                {
                    m_networkManagerInjected.LocalInput = handler;
                }

                // 2. 카메라 설정 및 입력 핸들러에 전달
                SetupCamera();
                handler.SetCamera(m_mainCamera, m_cameraRoot);
                handler.SetInitialRotation(0f, transform.eulerAngles.y);
            }
            
            var playerInput = GetComponent<PlayerInput>();
            if (playerInput != null)
            {
                playerInput.enabled = true;
            }

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            // [Optimization]: 로컬 플레이어의 머리 메시를 ShadowsOnly로 설정하여 
            // 시야는 확보하면서도 그림자는 남깁니다. (Scale 0 방식 대체)
            SetHeadVisibilityForLocal(false);
        }

        /// <summary>
        /// [기능]: 머리 본 하위의 모든 렌더러의 렌더링 모드를 조정합니다.
        /// [설명]: false 전달 시 ShadowsOnly 모드로 변경하여 카메라 시야를 최적화합니다.
        /// '통 메쉬' 구조인 경우 본의 스케일을 0으로 조정하는 폴백을 사용합니다.
        /// </summary>
        private void SetHeadVisibilityForLocal(bool visible)
        {
            if (m_headBone == null) return;

            // 1. 액세서리/분리된 메시 처리 (ShadowsOnly)
            var renderers = m_headBone.GetComponentsInChildren<Renderer>(true);
            foreach (var renderer in renderers)
            {
                renderer.shadowCastingMode = visible ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
            }

            // 2. 통 메쉬용 폴백: 머리 본 자체의 스케일을 0으로 조정 (로컬 한정)
            // [주의]: 통 메쉬는 렌더링 모드만으로 부분 삭제가 불가능하므로 이 방식이 필요합니다.
            if (!visible)
            {
                m_headBone.localScale = Vector3.zero;
            }
            else
            {
                m_headBone.localScale = Vector3.one;
            }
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
                // [Fix]: m_cameraRoot가 인스펙터에서 자기 자신(루트)이나 애니메이션 본(Head, Spine 등)으로 설정되어 있는지 확인
                // 애니메이션 본은 매 프레임 위치가 초기화되므로 전용 StableCameraRoot가 필수입니다.
                // 부모가 transform(캐릭터 루트)이 아니거나 이름이 StableCameraRoot가 아니면 부적절한 루트로 간주합니다.
                bool isInvalidRoot = m_cameraRoot == null || 
                                     m_cameraRoot == transform || 
                                     m_cameraRoot.parent != transform ||
                                     !m_cameraRoot.name.Equals("StableCameraRoot", System.StringComparison.OrdinalIgnoreCase);

                // [Extra Safety]: 만사 불여튼튼 - 카메라 루트가 혹시라도 본의 하위라면 무효화
                if (!isInvalidRoot && m_cameraRoot != null)
                {
                    // 루트에서 2단계 이상 떨어진 경우(본 구조 속으로 들어간 경우) 체크
                    if (m_cameraRoot.parent != transform) isInvalidRoot = true;
                }
                
                if (isInvalidRoot)
                {
                    m_cameraRoot = transform.Find("StableCameraRoot") ?? CreateCameraRoot();
                }

                // [Fix]: m_cameraRoot가 이미 존재하더라도 m_cameraYOffset을 강제로 적용합니다. 
                if (m_cameraRoot != null)
                {
                    m_cameraRoot.localPosition = new Vector3(0, m_cameraYOffset, 0);
                    Debug.Log($"[Camera Diagnostics] SetupCamera Complete: Name={m_cameraRoot.name}, Parent={m_cameraRoot.parent.name}, LocalPos={m_cameraRoot.localPosition}, TargetY={m_cameraYOffset}");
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
            // [Safety]: 에디터 직접 실행(Scene Player) 또는 런타임 스폰 시 의존성 주입 확인 및 보강
            if (m_networkManagerInjected == null || m_networkManagerInjected.IsDuplicate)
            {
                var lifetimeScope = UnityEngine.Object.FindAnyObjectByType<VContainer.Unity.LifetimeScope>();
                if (lifetimeScope != null && lifetimeScope.Container != null)
                {
                    m_networkManagerInjected = lifetimeScope.Container.Resolve<NetworkManager>();
                }
                
                if (m_networkManagerInjected == null || m_networkManagerInjected.IsDuplicate)
                {
                    var managers = UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None);
                    foreach (var manager in managers)
                    {
                        if (manager != null && !manager.IsDuplicate)
                        {
                            m_networkManagerInjected = manager;
                            break;
                        }
                    }
                }
            }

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

            if (HasStateAuthority)
            {
                UseClientAuth = m_enableClientAuthority;
            }

            SetupNetworkTransform();
            UpdateNameDisplay();

            if (HasInputAuthority)
            {
                SetupLocalPlayer();
                SyncInitialNickname();
                m_isLocalSetupDone = true;
            }
            else
            {
                DisableRemoteComponents();
            }
        }

        public override void Render()
        {
            if (Object.HasInputAuthority && !m_isLocalSetupDone)
            {
                SetupLocalPlayer();
                SyncInitialNickname(); 
                m_isLocalSetupDone = true;
            }

            if (Object != null && Object.IsValid && HasInputAuthority)
            {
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
            
            // [Fix]: 헤드 회전 제한 (몸체 정면 기준 ±90도)
            // m_animator.transform은 Visual Child이며, 이동 방향에 따라 부드럽게 회전합니다.
            // 캐릭터 루트(transform)가 아닌 실제 모델의 정면을 기준으로 제한을 걸어야 자연스럽습니다.
            float bodyYaw = m_animator.transform.eulerAngles.y;
            float clampedYaw = bodyYaw;
            
            if (m_cameraLogic != null)
            {
                clampedYaw = bodyYaw + m_cameraLogic.CalculateRelativeYaw(bodyYaw, currentYaw, 90f);
            }
            else
            {
                float relativeYaw = Mathf.DeltaAngle(bodyYaw, currentYaw);
                clampedYaw = bodyYaw + Mathf.Clamp(relativeYaw, -90f, 90f);
            }
            
            lookRotation = Quaternion.Euler(currentPitch, clampedYaw, 0);
            Vector3 lookDirection = lookRotation * Vector3.forward;

            Transform headTransform = m_animator.GetBoneTransform(HumanBodyBones.Head);
            if (headTransform != null)
            {
                Vector3 lookTarget = headTransform.position + lookDirection * 5f;
                // [Optimization]: 몸체(bodyWeight)의 회전을 최소화하여 어깨가 과하게 돌아가는 것을 방지하고, 
                // 클램핑 가중치(clampWeight)를 1.0으로 설정하여 180도 규칙을 더 엄격하게 강제합니다.
                m_animator.SetLookAtWeight(1.0f, 0.05f, 1.0f, 1.0f, 1.0f);
                m_animator.SetLookAtPosition(lookTarget);
            }
        }
        #endregion

        #region 내부 로직


        private void CheckCrouchCamera()
        {
            if (m_targetController == null || m_cameraRoot == null) return;

            bool currentCrouch = m_targetController.IsCrouching;
            if (currentCrouch != m_prevCrouchState)
            {
                m_prevCrouchState = currentCrouch;
                float targetY = currentCrouch ? m_cameraYOffset * 0.5f : m_cameraYOffset;
                Debug.Log($"[Camera Diagnostics] Crouch State Changed: {currentCrouch}, Targeting Height: {targetY}");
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

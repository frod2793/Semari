using Cysharp.Threading.Tasks;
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
        [SerializeField] private int m_characterId = -1;
        public int CharacterId => m_characterId;

        [Header("카메라 설정")]
        [Tooltip("[설명]: 카메라가 위치할 부모 트랜스폼입니다.")]
        [SerializeField] private Transform m_cameraRoot;

        [Tooltip("[설명]: 캐릭터 발 기준 카메라 높이 오프셋입니다.")]
        [SerializeField] private float m_cameraYOffset = 1.6f;

        [Tooltip("[설명]: IK 시선 처리를 위한 머리 본 참조입니다.")]
        [SerializeField] private Transform m_headBone;

        [Tooltip("[설명]: 로컬 플레이어일 때 1인칭 시야 확보를 위해 머리 뼈 크기를 0으로 축소할지 여부입니다.")]
        [SerializeField] private bool m_shrinkHeadLocal = true;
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
        #endregion

        #region 내부 필드
        private PlayerNameDisplay m_nameDisplay;
        private Camera m_mainCamera;
        private Animator m_animator;
        private PlayerCameraLogic m_cameraLogic;

        private bool m_isLocalSetupDone = false;
        private SimpleNetworkPlayerController m_targetController;
        private bool m_prevCrouchState = false;
        private PlayerPosture m_prevPosture = PlayerPosture.Standing;

        private const float k_BaseCameraZOffset = 0.07f;
        private const float k_CrouchCameraForwardOffset = 0.15f;

        // 원격 플레이어 IK 보간용 변수 (Render에서 계산됨)
        private float m_renderYaw;
        private float m_renderPitch;

        /// <summary>
        /// [설명]: VContainer를 통해 주입된 전역 네트워크 매니저입니다.
        /// </summary>
        [Inject]
        public NetworkManager NetworkManagerInjected { get; set; }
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
            var handler = GetComponentInChildren<PlayerInputHandler>();
            if (handler != null)
            {
                // 1. NetworkManager에 로컬 입력 핸들러 등록
                if (NetworkManagerInjected != null)
                {
                    NetworkManagerInjected.LocalInput = handler;
                }

                // 2. 카메라 설정 및 전용 컨트롤러 초기화
                SetupCamera();
                
                // [Refactor]: 카메라 제어 책임을 LocalCameraController로 이관합니다.
                var cameraController = gameObject.GetComponent<LocalCameraController>();
                if (cameraController == null) cameraController = gameObject.AddComponent<LocalCameraController>();
                
                cameraController.Initialize(handler, m_cameraRoot);
                handler.SetInitialRotation(0f, transform.eulerAngles.y);
            }
            
            var playerInput = GetComponentInChildren<PlayerInput>();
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
        /// [기능]: 머리 본 하위의 모든 렌더러의 렌더링 모드를 조정하고 토글 옵션에 따라 본의 크기를 제어합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: m_shrinkHeadLocal 토글 연동 및 for 루프 GC 최적화 적용
        /// </summary>
        private void SetHeadVisibilityForLocal(bool visible)
        {
            if (m_headBone == null)
            {
                return;
            }

            // 1. 액세서리/분리된 메시 처리 (ShadowsOnly) - GC 최적화 루프
            var renderers = m_headBone.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                if (renderer != null)
                {
                    renderer.shadowCastingMode = visible ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
                }
            }

            // 2. 통 메쉬용 폴백: 인스펙터 옵션이 활성화된 경우에만 머리 본 자체의 스케일을 0으로 조정 (로컬 한정)
            if (!visible && m_shrinkHeadLocal)
            {
                m_headBone.localScale = Vector3.zero;
                Debug.Log("[NetworkCharacterBridge] 로컬 1인칭 시야 확보를 위해 머리 본 스케일을 0으로 축소했습니다.");
            }
            else
            {
                m_headBone.localScale = Vector3.one;
                Debug.Log($"[NetworkCharacterBridge] 머리 본 스케일을 정상 크기(1.0)로 복원했습니다. (m_shrinkHeadLocal={m_shrinkHeadLocal})");
            }
        }

        /// <summary>
        /// [기능]: 메인 카메라를 획득하고 플레이어의 카메라 루트에 연결하며 Near Clip 조절 및 Z 전방 오프셋을 가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 목 구멍 클리핑 방지를 위해 Near Clip 0.03f 설정 및 StableCameraRoot Z축 0.07f 전방 보정 추가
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
                    m_cameraRoot = transform.Find("StableCameraRoot");
                    if (m_cameraRoot == null)
                    {
                        m_cameraRoot = CreateCameraRoot();
                    }
                }

                // [Fix]: m_cameraRoot가 이미 존재하더라도 m_cameraYOffset을 강제로 적용하며 Z 오프셋 0.07f를 반영합니다. 
                if (m_cameraRoot != null)
                {
                    m_cameraRoot.localPosition = new Vector3(0, m_cameraYOffset, 0.07f);
                    Debug.Log($"[Camera Diagnostics] SetupCamera Complete: Name={m_cameraRoot.name}, Parent={m_cameraRoot.parent.name}, LocalPos={m_cameraRoot.localPosition}, TargetY={m_cameraYOffset}");
                }

                m_mainCamera.transform.SetParent(null);
                m_mainCamera.transform.SetPositionAndRotation(m_cameraRoot.position, m_cameraRoot.rotation);

                // [Fix]: 1인칭 조준 시 목 구멍 내부 및 어깨 깃 관통 클리핑 방지를 위해 Near Clip 평면 축소
                m_mainCamera.nearClipPlane = 0.03f;
            }
        }

        /// <summary>
        /// [기능]: 카메라 루트 오브젝트가 없는 경우 생성하며 Z 오프셋 0.07f를 가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 목 구멍 클리핑 방지를 위해 localPosition의 Z축 오프셋을 0.07f로 수정
        /// </summary>
        private Transform CreateCameraRoot()
        {
            GameObject stableRoot = new GameObject("StableCameraRoot");
            stableRoot.transform.SetParent(transform);
            stableRoot.transform.localPosition = new Vector3(0, m_cameraYOffset, 0.07f);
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

        private void OnEnable()
        {
            NetworkPlayerInfo.OnNicknameChanged += OnNetworkNicknameChanged;
        }

        private void OnDisable()
        {
            NetworkPlayerInfo.OnNicknameChanged -= OnNetworkNicknameChanged;
        }

        public override void Spawned()
        {
            // [Fix]: DI 및 로컬 셋업을 비동기로 실행하여 레이스 컨디션을 방지합니다.
            InitializeBridgeAsync().Forget();
        }

        /// <summary>
        /// [기능]: 비동기로 의존성 주입 완료를 대기하고 로컬 캐릭터 셋업을 제어합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-29
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 불필요한 ChangeDetector 초기화 로직 제거로 GC 할당 최적화
        /// </summary>
        private async UniTaskVoid InitializeBridgeAsync()
        {
            // [Fix]: VContainer 주입이 완료될 때까지 최대 5초 대기 (씬 오브젝트 주입 타이밍 대응)
            float timeout = 5.0f;
            float elapsed = 0;
            while (NetworkManagerInjected == null && elapsed < timeout)
            {
                // [Strict Null Check]: 대기 도중 오브젝트가 이미 소멸된 경우 즉각 탈출
                if (this == null || gameObject == null)
                {
                    return;
                }

                await UniTask.Yield();
                
                if (this == null || gameObject == null)
                {
                    return;
                }

                elapsed += Time.deltaTime;
            }

            if (this == null || gameObject == null)
            {
                return;
            }

            // [Auto-Recovery]: 주입 대기 한계를 초과하여 누락된 경우, 씬 하이어라키에서 컨테이너를 직접 조회하여 수동 주입 시도
            if (NetworkManagerInjected == null)
            {
                var scope = VContainer.Unity.LifetimeScope.Find<VContainer.Unity.LifetimeScope>(gameObject.scene);
                if (scope != null && scope.Container != null)
                {
                    scope.Container.Inject(this);
                    Debug.Log($"[NetworkCharacterBridge] VContainer 수동 복구를 통해 의존성을 성공적으로 주입받았습니다: {gameObject.name}");
                }
            }

            if (NetworkManagerInjected == null)
            {
                Debug.LogError($"[NetworkCharacterBridge] {gameObject.name}에 NetworkManager가 주입되지 않았습니다! VContainer 설정을 확인하십시오.");
            }
            else
            {
                Debug.Log($"[NetworkCharacterBridge] ({gameObject.name}) 의존성 주입 완료 확인");
            }

            ActiveInstances.Add(this);

            if (HasStateAuthority)
            {
                UseClientAuth = m_enableClientAuthority;
            }

            UpdateNameDisplay();

            if (HasInputAuthority)
            {
                // [Fix]: 로컬 캐릭터임이 확정된 시점에만 입력 시스템을 활성화하여 멀티플레이 충돌을 방지합니다.
                var handler = GetComponentInChildren<PlayerInputHandler>();
                if (handler != null)
                {
                    handler.EnableLocalInput();
                }

                SetupLocalPlayer();
                m_isLocalSetupDone = true;
            }
            else
            {
                DisableRemoteComponents();
            }
        }

        /// <summary>
        /// [기능]: 매 프레임 로컬 뷰 셋업, 크라우치 카메라 검사 및 원격 시점 보간을 처리합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-29
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 틱당 가비지를 유발하는 HandleNetworkChanges 빈 감지 루프 호출 제거
        /// </summary>
        public override void Render()
        {
            if (Object.HasInputAuthority && !m_isLocalSetupDone)
            {
                SetupLocalPlayer();
                m_isLocalSetupDone = true;
            }

            if (Object != null && Object.IsValid)
            {
                if (HasInputAuthority)
                {
                    CheckCrouchCamera();

                    // [Fix]: 에디터 인스펙터 상의 m_shrinkHeadLocal 변경 사항을 실시간 반영
                    if (m_headBone != null)
                    {
                        Vector3 targetScale = m_shrinkHeadLocal ? Vector3.zero : Vector3.one;
                        if (m_headBone.localScale != targetScale)
                        {
                            m_headBone.localScale = targetScale;
                            Debug.Log($"[NetworkCharacterBridge] 인스펙터 변수 실시간 변경 감지 - m_shrinkHeadLocal: {m_shrinkHeadLocal}, 머리 크기 설정 적용 ({targetScale})");
                        }
                    }
                }
                else
                {
                    // [Sync]: 원격 클라이언트의 머리 회전을 Fusion Interpolator를 통해 부드럽게 보간합니다.
                    var interpolator = new NetworkBehaviourBufferInterpolator(this);
                    
                    if (interpolator)
                    {
                        m_renderYaw = interpolator.Float(nameof(NetworkedYaw));
                        m_renderPitch = interpolator.Float(nameof(NetworkedPitch));
                    }
                    else
                    {
                        m_renderYaw = NetworkedYaw;
                        m_renderPitch = NetworkedPitch;
                    }
                }
            }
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
            if (Object == null || !Object.IsValid || m_animator == null)
            {
                return;
            }

            float currentYaw = 0f;
            float currentPitch = 0f;

            if (HasInputAuthority && NetworkManagerInjected != null && NetworkManagerInjected.LocalInput != null)
            {
                var input = NetworkManagerInjected.LocalInput;
                currentYaw = input.ViewYaw;
                currentPitch = input.ViewPitch;
                
                // 로컬 데이터를 렌더링용 변수에 동기화 (프레임 내 일관성)
                m_renderYaw = currentYaw;
                m_renderPitch = currentPitch;
            }
            else
            {
                // [Sync]: Render()에서 Fusion Interpolator로 보간된 값을 그대로 사용합니다.
                currentYaw = m_renderYaw;
                currentPitch = m_renderPitch;
            }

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
            
            // [Optimization]: 네이티브 LookAt의 Neck/Shoulder 간섭 및 상체 변형을 방지하기 위해 머리 본만 additive 회전합니다.
            ApplyHeadLookPose(m_animator, currentPitch, clampedYaw);
        }

        /// <summary>
        /// [기능]: 네이티브 LookAt solver에 의한 목/상체/어깨 변형을 방지하고, 머리 본만 가산적(Additive)으로 회전시켜 원래 클립의 목/어깨 포즈를 보존합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="animator">대상이 되는 휴머노이드 Animator</param>
        /// <param name="pitch">시선 상하 회전각</param>
        /// <param name="clampedYaw">본체 기준 클램프된 시선 좌우 회전각</param>
        private static void ApplyHeadLookPose(Animator animator, float pitch, float clampedYaw)
        {
            if (animator == null || !animator.isHuman)
            {
                return;
            }

            Transform headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            if (headBone == null || headBone.parent == null)
            {
                return;
            }

            // 기존 네이티브 LookAt solver 가중치를 0으로 복원하여 목/어깨 solver 왜곡 방지
            animator.SetLookAtWeight(0f, 0f, 0f, 0f, 0f);

            float bodyYaw = animator.transform.eulerAngles.y;
            Quaternion aimOffset = Quaternion.Euler(pitch, clampedYaw, 0f) * Quaternion.Inverse(Quaternion.Euler(0f, bodyYaw, 0f));
            Quaternion newHeadWorld = aimOffset * headBone.rotation;
            Quaternion newLocalRot = Quaternion.Inverse(headBone.parent.rotation) * newHeadWorld;

            animator.SetBoneLocalRotation(HumanBodyBones.Head, newLocalRot);
        }
        #endregion

        #region 내부 로직


        private void CheckCrouchCamera()
        {
            if (m_targetController == null || m_cameraRoot == null)
            {
                return;
            }

            var posture = m_targetController.Posture;
            bool currentCrouch = posture != PlayerPosture.Standing;
            if (posture != m_prevPosture)
            {
                m_prevPosture = posture;
                m_prevCrouchState = currentCrouch;
                float targetY = posture == PlayerPosture.Standing ? m_cameraYOffset : PlayerPostureLogic.EyeHeight(posture);
                float targetZ = currentCrouch ? (k_BaseCameraZOffset + k_CrouchCameraForwardOffset) : k_BaseCameraZOffset;
                Debug.Log($"[Camera Diagnostics] Crouch State Changed: {currentCrouch}, Targeting Height: {targetY}, Forward: {targetZ}");
                m_cameraRoot.DOKill();
                m_cameraRoot.DOLocalMove(new Vector3(0, targetY, targetZ), 0.2f).SetEase(Ease.OutQuad);
            }
        }

        /// <summary>
        /// [기능]: 원격 캐릭터 컴포넌트 비활성화
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 프리팹 분할로 이관된 PlayerInput 컴포넌트 탐색 및 파괴 지원
        /// </summary>
        private void DisableRemoteComponents()
        {
            var playerInput = GetComponentInChildren<PlayerInput>();
            if (playerInput != null)
            {
                // [Fix]: 원격 플레이어에게서 PlayerInput 컴포넌트를 완전히 파괴하여 Control Scheme 에러를 원천 차단합니다.
                Destroy(playerInput);
            }
        }

        private void UpdateNameDisplay()
        {
            if (m_nameDisplay == null)
            {
                m_nameDisplay = GetComponentInChildren<PlayerNameDisplay>();
            }

            if (m_nameDisplay != null && Object != null && Object.IsValid)
            {
                // [Refactor]: NetworkPlayerInfo에서 닉네임을 조회합니다.
                string nick = $"Player {Object.InputAuthority.PlayerId}";
                foreach (var info in NetworkPlayerInfo.SpawnedInstances)
                {
                    if (info.Object != null && info.Object.InputAuthority == Object.InputAuthority)
                    {
                        nick = info.Nickname.ToString();
                        break;
                    }
                }
                m_nameDisplay.SetPlayerName(nick);
            }
        }

        private void OnNetworkNicknameChanged(NetworkPlayerInfo info)
        {
            if (Object != null && info.Object != null && info.Object.InputAuthority == Object.InputAuthority)
            {
                UpdateNameDisplay();
            }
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

using UnityEngine;
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Items;
using GW_Devpirot.Projectiles;
using GW_Devpirot.Systems;
using GW_Devpirot.Data;
using GW_Devpirot.UI;
using System.Threading;
using Cysharp.Threading.Tasks;
using VContainer;
using VContainer.Unity;
using GW_Devpirot.Player.Logic;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 가방 보관 차징 홀드 상태를 나타내는 열거형입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum BagStoreHoldState
    {
        Idle,
        Holding,
        Committed,
        Cancelled
    }

    /// <summary>
    /// [기능]: 플레이어의 상호작용(탐지, 집기, 투척, 사용)을 총괄하는 컨트롤러 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public class PlayerInteractionController : NetworkBehaviour
    {
        #region 에디터 설정 (Inspector)
        [Header("탐지 설정")]
        [Tooltip("상호작용 가능한 거리입니다.")]
        [SerializeField] private float m_interactionRange = 3.0f;

        [Tooltip("상호작용 탐지 대상 레이어입니다. (기본값: 6번 Interaction)")]
        [SerializeField] private LayerMask m_interactionLayer;

        [Tooltip("서버가 주변 이모지 카드를 자동 획득하는 거리입니다.")]
        [SerializeField, Min(0.1f)] private float m_emojiAutoPickupRadius = 1.5f;

        [Tooltip("아이템을 들었을 때 고정될 위치(Transform)입니다.")]
        [SerializeField] private Transform m_holdPoint;

        [Header("투척 및 보조 설정")]
        [Tooltip("물건 투척 시 가해지는 전방 힘입니다.")]
        [SerializeField] private float m_throwForce = 25.0f;

        [Tooltip("물건 투척 시 가해지는 상향 힘입니다.")]
        [SerializeField] private float m_throwUpwardForce = 2.0f;

        [Tooltip("상호작용 및 투척 사이의 쿨다운 시간입니다.")]
        [SerializeField] private float m_cooldown = 0.5f;

        [Tooltip("이모지 카드 투척 시의 스폰 오프셋입니다.")]
        [SerializeField] private Vector3 m_emojiSpawnOffset = new Vector3(0, 1.5f, 0.5f);

        [Header("가방 보관 차징 설정")]
        [Tooltip("가방 보관을 위한 입력 홀드 시간(초)입니다.")]
        [SerializeField, Min(0.1f)] private float m_bagStoreHoldDurationSeconds = 1.5f;

        [Header("참조 데이터")]
        [SerializeField] private EmojiCardData m_defaultCard;
        #endregion

        #region 내부 필드 (Private)
        private PlayerInventory m_inventory;
        private Camera m_mainCamera;
        private Transform m_cameraTransform;
        private CancellationTokenSource m_loopCts;
        private GameObject m_lastHitObject;
        private IInteractable m_currentInteractable;
        private IPickable m_heldObject;
        private SimpleNetworkPlayerController m_playerController;

        [Networked] private TickTimer m_interactionCooldown { get; set; }
        [Networked] private TickTimer m_emojiFireCooldown { get; set; }
        [Networked] private int m_emojiFireCooldownSlot { get; set; } = -1;
        [Networked] private NetworkButtons m_prevButtons { get; set; }
        [Networked] private NetworkId m_heldObjectId { get; set; }
        [Networked] private TickTimer m_emojiAutoPickupTimer { get; set; }
        [Networked] private NetworkId m_pendingBagTargetId { get; set; }
        [Networked] private TickTimer m_pendingBagStoreTimer { get; set; }
        [Networked] private NetworkBool m_pendingBagTargetWasHeld { get; set; }
        [Networked] private NetworkBool m_storeInBagReleaseRequired { get; set; }

        private static readonly RaycastHit[] s_hitBuffer = new RaycastHit[8];
        private static readonly Collider[] s_autoPickupBuffer = new Collider[16];

        // 가방 보관 차징 홀드 내부 필드
        private BagStoreHoldState m_bagStoreState = BagStoreHoldState.Idle;
        private float m_bagStoreHoldTimer = 0f;
        private ItemPickup m_bagStoreTargetPickup;
        private bool m_isTargetHeldItem;
        private string m_bagStoreTargetItemName = string.Empty;
        private PlayerInputHandler m_inputHandler;

        // 상수 정의
        private const float k_EyeHeightStanding = 1.6f;
        private const float k_EyeHeightCrouching = 0.9f;
        private const float k_SphereRadius = 0.2f;
        private const float k_UpdateInterval = 0.05f; // 50ms (반응성 향상)
        private const float k_AutoPickupInterval = 0.1f;
        #endregion

        #region 공개 프로퍼티 및 이벤트 (Public Properties & Events)
        /// <summary>
        /// [설명]: 가방 보관 차징 지정 시간(초)입니다.
        /// </summary>
        public float BagStoreHoldDurationSeconds => m_bagStoreHoldDurationSeconds;

        /// <summary>
        /// [설명]: 현재 가방 보관 차징 상태입니다.
        /// </summary>
        public BagStoreHoldState BagStoreState => m_bagStoreState;

        /// <summary>
        /// 협동 운반 중 이 플레이어가 물체를 지지하는 월드 좌표입니다.
        /// </summary>
        public Vector3 CarryAnchorPosition => m_holdPoint != null ? m_holdPoint.position : transform.position;
        public Quaternion CarryAnchorRotation => m_holdPoint != null ? m_holdPoint.rotation : transform.rotation;

        private bool m_carryGripOffsetActive;
        private Vector3 m_carryGripOriginalLocal;
        private Quaternion m_carryGripOriginalRotation;

        // 동일 HoldPoint를 사용하는 서버 배치/프록시 운반 기준에 시각 손의 표면 지지 오프셋만 적용합니다.
        /// <summary>[기능]: 원래 HoldPoint 로컬 포즈를 보관하고 월드 위치 오프셋과 선택적 로컬 회전을 적용합니다. [작성자]: 윤승종</summary>
        public void SetCarryGripOffset(Vector3 worldOffset, Quaternion? localRotation = null)
        {
            if (m_holdPoint == null || m_holdPoint.parent == null) { return; }
            if (!m_carryGripOffsetActive) { m_carryGripOriginalLocal = m_holdPoint.localPosition; m_carryGripOriginalRotation = m_holdPoint.localRotation; }
            m_carryGripOffsetActive = true;
            m_holdPoint.localPosition = m_carryGripOriginalLocal + m_holdPoint.parent.InverseTransformVector(worldOffset);
            m_holdPoint.localRotation = localRotation ?? m_carryGripOriginalRotation;
        }

        /// <summary>[기능]: 이 컴포넌트가 적용한 HoldPoint 위치·회전을 원래 로컬 포즈로 복원하고 소유 상태를 해제합니다. [작성자]: 윤승종</summary>
        public void ResetCarryGripOffset()
        {
            if (m_carryGripOffsetActive && m_holdPoint != null)
            { m_holdPoint.localPosition = m_carryGripOriginalLocal; m_holdPoint.localRotation = m_carryGripOriginalRotation; }
            m_carryGripOffsetActive = false;
        }

        // 시각 계층은 서버 전용 IPickable 캐시 대신 현재 복제 ID를 매번 해석합니다.
        /// <summary>[기능]: 현재 복제된 소지 NetworkId를 실행 중인 Runner에서 해석하여 활성·유효 네트워크 물체만 반환합니다. [작성자]: 윤승종</summary>
        public bool TryGetHeldVisualObject(out NetworkObject held)
        {
            held = null;
            return isActiveAndEnabled && Object != null && Object.IsValid && Runner != null && Runner.IsRunning
                && m_heldObjectId.IsValid && Runner.TryFindObject(m_heldObjectId, out held)
                && held != null && held.IsValid && held.gameObject.activeInHierarchy;
        }


        /// <summary>
        /// [설명]: 현재 가방 보관 차징 진행도(0.0f ~ 1.0f)입니다.
        /// </summary>
        public float BagStoreHoldProgress => m_bagStoreHoldDurationSeconds > 0f ? Mathf.Clamp01(m_bagStoreHoldTimer / m_bagStoreHoldDurationSeconds) : 0f;

        /// <summary>
        /// [설명]: 현재 가방 보관 차징 진행 중 여부입니다.
        /// </summary>
        public bool IsBagStoreHolding => m_bagStoreState == BagStoreHoldState.Holding;

        /// <summary>
        /// [설명]: 현재 차징 타겟 아이템 이름입니다.
        /// </summary>
        public string BagStoreTargetItemName => m_bagStoreTargetItemName;

        /// <summary>
        /// [설명]: 가방 보관 차징 진행도가 변경되었을 때 발생하는 이벤트입니다.
        /// </summary>
        public event System.Action<float> OnBagStoreHoldProgressChanged;

        /// <summary>
        /// [설명]: 가방 보관 차징 상태가 변경되었을 때 발생하는 이벤트입니다.
        /// </summary>
        public event System.Action<bool> OnBagStoreHoldStateChanged;

        /// <summary>
        /// [설명]: 가방 보관 타겟 아이템 이름이 변경되었을 때 발생하는 이벤트입니다.
        /// </summary>
        public event System.Action<string> OnBagStoreTargetItemNameChanged;
        #endregion

        #region 의존성 주입 (DI)
        [Inject] public NetworkManager NetworkManagerInjected { get; set; }
        [Inject] public InteractionViewModel InteractionViewModel { get; set; }
        [Inject] public IObjectResolver Resolver { get; set; }
        [Inject] public MissionManager MissionManagerInjected { get; set; }
        [Inject] public GW_Devpirot.Managers.GameManager GameManagerInjected { get; set; }
        [Inject] public GW_Devpirot.Systems.Audio.IGameAudioService AudioServiceInjected { get; set; }

        private GW_Devpirot.Managers.GameManager GetGameManager()
        {
            if (GameManagerInjected != null) return GameManagerInjected;
            if (Runner != null)
            {
                var gm = Runner.GetComponent<GW_Devpirot.Managers.GameManager>();
                if (gm != null) return gm;
            }
            return UnityEngine.Object.FindFirstObjectByType<GW_Devpirot.Managers.GameManager>();
        }
        #endregion

        #region 유니티 생명주기 및 초기화
        private void Reset()
        {
            // 컴포넌트 추가 시 기본 레이어를 6번(Interaction)으로 설정
            m_interactionLayer = 1 << 6;
        }

        /// <summary>[기능]: 캐시를 우선 사용하고 동일 NetworkCharacterBridge 소유 범위의 형제 컨트롤러까지 해석합니다. [작성자]: 윤승종</summary>
        private SimpleNetworkPlayerController ResolvePlayerController()
        {
            if (m_playerController != null) { return m_playerController; }
            // Interaction과 Controller는 형제일 수 있습니다. 가장 가까운 플레이어 소유 범위만 검색합니다.
            var owner = GetComponentInParent<NetworkCharacterBridge>();
            var controller = owner != null ? owner.GetComponentInChildren<SimpleNetworkPlayerController>(true)
                : GetComponentInParent<SimpleNetworkPlayerController>();
            if (controller != null && (owner == null || controller.GetComponentInParent<NetworkCharacterBridge>() == owner))
            { m_playerController = controller; }
            return m_playerController;
        }

        public override void Spawned()
        {
            // [Fix]: 스폰 시점 의존성 수동 복구 폴백 실행
            TryRecoverDependency();

            var bridge = GetComponentInParent<NetworkCharacterBridge>();
            if (bridge != null)
            {
                m_inventory = bridge.GetComponentInChildren<PlayerInventory>();
            }
            else
            {
                m_inventory = GetComponentInChildren<PlayerInventory>();
            }

            m_playerController = null;
            ResolvePlayerController();

            // 초기 카메라 참조 구성
            RefreshCameraReference();

            // [Diagnostic]: 뷰모델 인스턴스 확인 로그
            if (InteractionViewModel != null)
            {
                Debug.Log($"[InteractionController] Injected VM Hash: {InteractionViewModel.GetHashCode()}");
            }

            // [Safety Check]: 레이어 마스크가 설정되지 않았을 경우 기본값(6번) 할당
            if (m_interactionLayer.value == 0)
            {
                m_interactionLayer = 1 << 6;
            }

            // 서버 권한으로 들고 있는 물건 상태 복구 시도 (있을 경우)
            if (Runner.IsServer && m_heldObjectId.IsValid)
            {
                if (Runner.TryFindObject(m_heldObjectId, out var no))
                {
                    m_heldObject = no.GetComponentInChildren<IPickable>(true);
                }
            }
        }

        public override void Render()
        {
            // [Fix]: 로컬 권한 및 뷰모델 확인
            if (!Object.HasInputAuthority || InteractionViewModel == null)
            {
                return;
            }

            ProcessDetection();
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            ResetCarryGripOffset();
            // [Safety]: 비활성화 시 UI 강제 종료
            if (Object.HasInputAuthority && InteractionViewModel != null)
            {
                InteractionViewModel.Hide();
            }
        }

        private void OnDestroy()
        {
            // 비동기 루프가 없으므로 클린업 불필요
        }

        private void RefreshCameraReference()
        {
            if (m_mainCamera == null)
            {
                m_mainCamera = Camera.main;
            }

            if (m_mainCamera != null)
            {
                m_cameraTransform = m_mainCamera.transform;
            }
        }

        /// <summary>
        /// [기능]: 현재 플레이어의 상태(로컬 카메라 유무, 웅크리기 등)에 따른 상호작용 원점을 계산합니다.
        /// </summary>
        private Vector3 GetInteractionOrigin()
        {
            // 1. 로컬 플레이어이고 카메라가 있는 경우 최우선 사용 (런타임 전용)
            if (Application.isPlaying && Object != null && Object.IsValid && Object.HasInputAuthority && m_cameraTransform != null)
            {
                return m_cameraTransform.position;
            }

            // 2. 서버 판정, 프록시, 또는 에디터 모드인 경우 캐릭터 상태 기반 계산
            ResolvePlayerController();

            float eyeHeight = k_EyeHeightStanding;

            // [중요]: Networked 프로퍼티는 객체가 유효(Spawned)할 때만 접근 가능
            if (m_playerController != null && Application.isPlaying && m_playerController.Object != null && m_playerController.Object.IsValid)
            {
                eyeHeight = PlayerPostureLogic.EyeHeight(m_playerController.Posture);
            }

            Transform playerTransform = m_playerController != null
                ? m_playerController.transform
                : transform.root;
            return ResolveFallbackInteractionOrigin(transform, playerTransform, eyeHeight);
        }

        private static Vector3 ResolveFallbackInteractionOrigin(
            Transform interactionTransform,
            Transform playerTransform,
            float eyeHeight)
        {
            Transform originTransform = playerTransform != null ? playerTransform : interactionTransform;
            return originTransform.position + Vector3.up * eyeHeight;
        }
        #endregion

        #region 물리 시뮬레이션 및 갱신 (Fusion)
        private static readonly GrabCandidate[] s_candidateArrayBuffer = new GrabCandidate[16];
        private InteractionActionState m_actionState = new InteractionActionState(PlayerInteractionMode.Idle);
        private bool m_isMovementLocked = false;

        public bool IsMovementLocked => m_isMovementLocked;
        public bool IsCrouchingState => m_actionState.Mode == PlayerInteractionMode.Crouching;
        [Networked] public NetworkBool IsKickingState { get; private set; }

        public override void FixedUpdateNetwork()
        {
            if (HasStateAuthority && IsServerAuthorityRunner() && m_emojiAutoPickupTimer.ExpiredOrNotRunning(Runner))
            {
                TryCollectNearbyEmojiCards();
                m_emojiAutoPickupTimer = TickTimer.CreateFromSeconds(Runner, k_AutoPickupInterval);
            }

            if (GetInput(out NetworkInputData input))
            {
                var pressed = input.Buttons.GetPressed(m_prevButtons);
                var released = input.Buttons.GetReleased(m_prevButtons);
                m_prevButtons = input.Buttons;

                bool grabHeld = input.Buttons.IsSet(MyButtons.Interact);
                bool grabPressed = pressed.IsSet(MyButtons.Interact);
                bool grabReleased = released.IsSet(MyButtons.Interact);

                bool kickHeld = input.Buttons.IsSet(MyButtons.Kick) || input.Buttons.IsSet(MyButtons.StrongKick);
                bool kickPressed = pressed.IsSet(MyButtons.Kick) || pressed.IsSet(MyButtons.StrongKick);
                bool kickReleased = released.IsSet(MyButtons.Kick) || released.IsSet(MyButtons.StrongKick);
                if (m_playerController != null && (m_playerController.Posture == PlayerPosture.Sitting
                    || m_playerController.Posture == PlayerPosture.Prone))
                {
                    kickHeld = false;
                    kickPressed = false;
                }

                bool crouchHeld = input.Buttons.IsSet(MyButtons.Crouch);
                bool crouchPressed = pressed.IsSet(MyButtons.Crouch);
                bool crouchReleased = released.IsSet(MyButtons.Crouch);

                var inputFrame = new InteractionInputFrame(
                    grabHeld, grabPressed, grabReleased,
                    kickHeld, kickPressed, kickReleased,
                    crouchHeld, crouchPressed, crouchReleased);

                if (HasStateAuthority)
                {
                    var transition = PlayerInteractionStateLogic.Evaluate(m_actionState, inputFrame, Runner.DeltaTime);
                    m_actionState = transition.NextState;
                    IsKickingState = m_actionState.Mode == PlayerInteractionMode.KickWindup;
                    m_isMovementLocked = transition.MovementLocked;

                    Vector3 lookDir = input.GetNormalizedCameraForward();
                    Vector3 origin = GetInteractionOrigin();

                    switch (transition.Command)
                    {
                        case InteractionStateCommand.AcquireNearest:
                            AcquireNearestTarget(origin, lookDir);
                            break;

                        case InteractionStateCommand.ReleaseHeld:
                            ReleaseHeldObject(lookDir);
                            break;

                        case InteractionStateCommand.ApplyKick:
                            ExecuteKickFromState(origin, lookDir, input);
                            break;
                    }

                    // [M1 ID 02]: 잡기 버튼 해제 시(짧은 누름 조기 해제 포함) 들고 있는 물체 해제 보장
                    if ((grabReleased || !grabHeld) && (m_heldObjectId.IsValid || m_heldObject != null))
                    {
                        ReleaseHeldObject(lookDir);
                        m_actionState = new InteractionActionState(PlayerInteractionMode.Idle, 0f);
                    }
                }

                ProcessPressedInput(input, pressed);
            }
            else
            {
                ResetPendingBagStore();
            }

            // 들고 있는 물건 위치 동기화 (서버 권한)
            if (Runner.IsServer && m_heldObjectId.IsValid)
            {
                UpdateHeldObjectPosition();
            }
        }

        /// <summary>
        /// [기능]: 입력 edge를 현재 소지 상태에 따라 상호작용, 투척, 가방 저장 경로로 분기합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-27
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 소지 중 E 투척과 B 즉시 저장, 미소지 B 홀드 저장 계약을 분리했습니다.
        /// </summary>
        private void ProcessPressedInput(NetworkInputData input, NetworkButtons pressed)
        {
            bool wasHeldAtFrameStart = m_heldObjectId.IsValid || m_heldObject != null;

            bool isStoreInBagPressed = input.Buttons.IsSet(MyButtons.StoreInBag);
            bool storeInBagPressedThisTick = pressed.IsSet(MyButtons.StoreInBag);
            BagStoreInputDecision bagStoreInput = BagStoreInputGate.Evaluate(
                m_storeInBagReleaseRequired,
                isStoreInBagPressed,
                storeInBagPressedThisTick);
            m_storeInBagReleaseRequired = bagStoreInput.ReleaseRequired;

            if (bagStoreInput.BlockInput)
            {
                ResetPendingBagStore();
                return;
            }

            // [M1 ID 01]: 손에 든 물체와 조준 대상 모두 동일한 1.5초 홀드 저장 경로(ProcessBagStoreHoldServer) 적용
            if (isStoreInBagPressed)
            {
                ProcessBagStoreHoldServer(input);
            }
            else
            {
                ResetPendingBagStore();
            }

            int currentSlot = m_inventory != null ? m_inventory.SelectedSlotIndex : 0;
            int slotCount = m_inventory != null ? m_inventory.HandSlotCount : 6;
            bool throwPressed = pressed.IsSet(MyButtons.Throw);
            if (m_inputHandler == null)
            {
                m_inputHandler = GetComponent<PlayerInputHandler>();
                if (m_inputHandler == null)
                {
                    m_inputHandler = GetComponentInParent<PlayerInputHandler>();
                }
            }
            bool inputBlocked = m_inputHandler != null && m_inputHandler.IsInputBlocked();

            EmojiFireInputDecision fireDecision = EmojiFireInputPolicy.Evaluate(
                input.ImmediateFireSlot, throwPressed, inputBlocked, currentSlot, slotCount);

            if (pressed.IsSet(MyButtons.Interact))
            {
                if (wasHeldAtFrameStart)
                {
                    HandleThrow(input);
                }
                else
                {
                    // [M1 ID 02]: 물체 픽업은 PlayerInteractionStateLogic의 250ms 홀드(AcquireNearest)를 통해서만 수행되므로,
                    // 버튼 단발 누름 시점에는 IInteractable(문, 스위치 등) 상호작용만 수행하고 가치 아이템 픽업은 홀드로 위임합니다.
                    Vector3 rayOrigin = GetInteractionOrigin();
                    Quaternion lookRotation = Quaternion.Euler(input.Pitch, input.Yaw, 0);
                    Vector3 rayDir = lookRotation * Vector3.forward;
                    if (TryGetInteractionTarget(rayOrigin, rayDir, out _, out var interactable, out var pickable) && pickable == null && interactable != null && interactable.CanInteract())
                    {
                        HandleInteract(input);
                    }
                }
            }
            else if (fireDecision.ShouldFire)
            {
                if (!wasHeldAtFrameStart)
                {
                    if (m_inventory != null)
                    {
                        m_inventory.SelectedSlotIndex = fireDecision.SlotIndex;
                    }
                    HandleThrow(input);
                }
            }
        }

        /// <summary>
        /// [기능]: 서버 권한으로 1.5m 이내의 이모지 카드를 전용 자동 수집 경로를 통해 핫바에 원자적으로 보관합니다.
        /// 보관 성공 시에만 월드 오브젝트를 Despawn하며, 용량 부족 등 실패 시 월드 오브젝트를 보존하고 경고를 출력합니다.
        /// </summary>
        private void TryCollectNearbyEmojiCards()
        {
            if (!IsServerAuthorityRunner())
            {
                return;
            }

            PlayerRef player = Object.InputAuthority;
            if (player == PlayerRef.None && Runner.GameMode == GameMode.Single)
            {
                player = Runner.LocalPlayer;
            }

            if (player == PlayerRef.None)
            {
                return;
            }

            if (m_inventory == null)
            {
                var bridge = GetComponentInParent<NetworkCharacterBridge>();
                if (bridge != null)
                {
                    m_inventory = bridge.GetComponentInChildren<PlayerInventory>();
                }
                else
                {
                    m_inventory = GetComponentInChildren<PlayerInventory>();
                }
            }

            if (m_inventory == null)
            {
                return;
            }

            Vector3 pickupCenter = GetPlayerBodyPosition();
            int hitCount = Runner.GetPhysicsScene().OverlapSphere(
                pickupCenter,
                m_emojiAutoPickupRadius,
                s_autoPickupBuffer,
                m_interactionLayer,
                QueryTriggerInteraction.Collide);

            for (int index = 0; index < hitCount; index++)
            {
                Collider hitCollider = s_autoPickupBuffer[index];
                s_autoPickupBuffer[index] = null;
                if (hitCollider == null)
                {
                    continue;
                }

                ItemPickup pickup = hitCollider.GetComponentInParent<ItemPickup>();
                if (pickup == null)
                {
                    continue;
                }

                if (pickup.Object == null || !pickup.Object.IsValid || pickup.IsPicked)
                {
                    continue;
                }

                EmojiProjectile projectile = pickup.GetComponentInParent<EmojiProjectile>();
                if (projectile != null && (projectile.Object == null || !projectile.Object.IsValid))
                {
                    continue;
                }

                ItemData itemData = pickup.ItemData;
                if (!(itemData is EmojiCardData emojiCard))
                {
                    continue;
                }

                int finalID = itemData.ID;
                if (finalID == 0)
                {
                    continue;
                }

                int attachmentCount = pickup.RecoveryCount;
                if (projectile != null)
                {
                    if (!projectile.IsRecoverableByAutoPickup)
                    {
                        continue;
                    }

                    attachmentCount = projectile.RecoveryCount;
                }

                bool success = m_inventory.Internal_TryAddItem(finalID, pickup.Amount, attachmentCount);
                if (success)
                {
                    if (pickup.Object != null && pickup.Object.IsValid)
                    {
                        Runner.Despawn(pickup.Object);
                    }
                }
                else
                {
                    Debug.LogWarning($"[PlayerInteractionController] 이모지 카드 자동 수집 불변성 위반 (인벤토리 보관 실패): Item={emojiCard.ItemName}, ID={finalID}, Amount={pickup.Amount}, WorldObject={pickup.gameObject.name}");
                }
            }
        }

        /// <summary>
        /// [기능]: Host/Server 및 개발·테스트용 Single 실행을 서버 권한 경로로 판정합니다.
        /// </summary>
        private bool IsServerAuthorityRunner()
        {
            return Runner.IsServer || Runner.GameMode == GameMode.Single;
        }

        /// <summary>
        /// [기능]: Interaction 자식이 아닌 CharacterController를 소유한 플레이어 몸체의 네트워크 위치를 반환합니다.
        /// </summary>
        private Vector3 GetPlayerBodyPosition()
        {
            ResolvePlayerController();

            return m_playerController != null
                ? m_playerController.transform.position
                : transform.position;
        }

        private void UpdateHeldObjectPosition()
        {
            if (m_heldObject == null)
            {
                if (Runner.TryFindObject(m_heldObjectId, out var no))
                {
                    m_heldObject = no.GetComponentInChildren<IPickable>(true);
                }
            }

            if (m_heldObject != null && m_holdPoint != null)
            {
                var heldMono = m_heldObject as MonoBehaviour;
                if (heldMono != null)
                {
                    var carryState = heldMono.GetComponent<GW_Devpirot.Items.CooperativeCarryState>();
                    if (carryState == null) carryState = heldMono.GetComponentInParent<GW_Devpirot.Items.CooperativeCarryState>();

                    if (carryState != null)
                    {
                        if (!carryState.IsCarryActive)
                        {
                            return;
                        }

                        Vector3 avgPos = carryState.CalculateAverageCarrierPosition(m_holdPoint.position);
                        var rbAvg = heldMono.GetComponent<Rigidbody>();
                        if (rbAvg != null)
                        {
                            rbAvg.position = avgPos;
                        }
                        else
                        {
                            heldMono.transform.position = avgPos;
                        }
                        return;
                    }

                    var rb = heldMono.GetComponent<Rigidbody>();
                    if (rb != null)
                    {
                        rb.position = m_holdPoint.position;
                        rb.rotation = m_holdPoint.rotation;
                    }
                    else
                    {
                        heldMono.transform.position = m_holdPoint.position;
                        heldMono.transform.rotation = m_holdPoint.rotation;
                    }
                }
            }
        }
        #endregion

        #region 상호작용 메인 로직
        private void ProcessDetection()
        {
            // 1. 가시성 가드: 물리 객체를 들고 있다면 즉시 숨기고 중단
            if (m_heldObjectId.IsValid)
            {
                if (InteractionViewModel.IsVisible)
                {
                    InteractionViewModel.Hide();
                }
                m_lastHitObject = null;
                ProcessBagStoreHoldLocal();
                return;
            }

            // 2. 카메라 참조 복구
            if (m_cameraTransform == null)
            {
                RefreshCameraReference();
            }
            if (m_cameraTransform == null)
            {
                ProcessBagStoreHoldLocal();
                return;
            }

            Vector3 origin = GetInteractionOrigin();
            Vector3 direction = m_cameraTransform.forward;

            // 3. 타겟 탐색 및 UI 즉시 반영
            if (TryGetInteractionTarget(origin, direction, out var hit, out var interactable, out var pickable))
            {
                GameObject hitObj = hit.collider.gameObject;
                string promptText = string.Empty;

                // [Safety Guard]: 네트워크 오브젝트인 경우 스폰 정보가 완전히 올라왔는지 확인
                bool isNetworkValid = true;
                if (interactable is NetworkBehaviour interactableNb)
                {
                    if (interactableNb.Object == null || !interactableNb.Object.IsValid) isNetworkValid = false;
                }
                else if (pickable is NetworkBehaviour pickableNb)
                {
                    if (pickableNb.Object == null || !pickableNb.Object.IsValid) isNetworkValid = false;
                }

                bool canInteract = interactable != null && interactable.CanInteract();
                bool canGrab = pickable != null && pickable.CanPick;
                bool canBagStore = pickable is ItemPickup aimedItem && aimedItem.ItemData != null && aimedItem.ItemData.CanStoreInBag;
                bool blocked = !isNetworkValid;
                CrosshairState crosshair = GW_Devpirot.Player.Logic.CrosshairStatePolicy.Resolve(true, canInteract, canGrab, canBagStore, blocked);
                InteractionViewModel.CrosshairState = crosshair;

                if (isNetworkValid)
                {
                    if (canInteract)
                    {
                        promptText = interactable.GetInteractText();
                    }
                    else if (canGrab)
                    {
                        promptText = $"[E] {hitObj.name} 집기";
                    }
                }

                // 안내 텍스트가 유효하면 표시
                if (!string.IsNullOrEmpty(promptText))
                {
                    if (pickable is ItemPickup itemPickup
                        && itemPickup.ItemData is ItemData itemData)
                    {
                        InteractionViewModel.ShowItem(
                            promptText,
                            itemData.ItemName,
                            itemData.SellPrice);
                    }
                    else
                    {
                        InteractionViewModel.Show(promptText);
                    }
                    m_lastHitObject = hitObj;
                    ProcessBagStoreHoldLocal();
                    return;
                }
            }

            // 4. 아무것도 없으면 숨기기
            InteractionViewModel.CrosshairState = GW_Devpirot.Player.Logic.CrosshairState.Default;
            if (InteractionViewModel.IsVisible)
            {
                InteractionViewModel.Hide();
                m_lastHitObject = null;
            }

            ProcessBagStoreHoldLocal();
        }

        #region 가방 보관 1.5초 차징 상태 머신 로직
        /// <summary>
        /// [기능]: 가방 보관 타겟(1순위 손에 든 아이템, 2순위 에임 타겟 아이템)을 탐색합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-23
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 1.5s 홀드 입력을 위한 타겟 우선순위 탐색 로직
        /// </summary>
        private bool TryGetBagStoreTarget(out ItemPickup pickup, out ItemData itemData, out bool isHeldItem)
        {
            pickup = null;
            itemData = null;
            isHeldItem = false;

            // 1순위: 손에 든 아이템 (m_heldObjectId 유효 시)
            if (m_heldObjectId.IsValid && Runner != null)
            {
                if (Runner.TryFindObject(m_heldObjectId, out var heldNo) && heldNo != null && heldNo.IsValid)
                {
                    var heldPickup = heldNo.GetComponentInChildren<ItemPickup>(true);
                    if (heldPickup != null && heldPickup.ItemData != null)
                    {
                        pickup = heldPickup;
                        itemData = heldPickup.ItemData;
                        isHeldItem = true;
                        return true;
                    }
                }
            }

            // 2순위: 에임 타겟 (라인 오브 사이트 내 ItemPickup)
            if (m_cameraTransform != null)
            {
                Vector3 origin = GetInteractionOrigin();
                Vector3 direction = m_cameraTransform.forward;
                if (TryGetInteractionTarget(origin, direction, out var hit, out var interactable, out var pickable))
                {
                    if (hit.collider != null)
                    {
                        var aimedPickup = hit.collider.gameObject.GetComponentInParent<ItemPickup>();
                        if (aimedPickup != null && aimedPickup.ItemData != null)
                        {
                            pickup = aimedPickup;
                            itemData = aimedPickup.ItemData;
                            isHeldItem = false;
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private bool TryGetBagStoreTargetServer(NetworkInputData data, out ItemPickup pickup, out ItemData itemData, out bool isHeldItem)
        {
            pickup = null;
            itemData = null;
            isHeldItem = false;

            if (m_heldObjectId.IsValid && Runner != null)
            {
                if (Runner.TryFindObject(m_heldObjectId, out var heldNo) && heldNo != null && heldNo.IsValid)
                {
                    var heldPickup = heldNo.GetComponentInChildren<ItemPickup>(true);
                    if (heldPickup != null && heldPickup.ItemData != null)
                    {
                        pickup = heldPickup;
                        itemData = heldPickup.ItemData;
                        isHeldItem = true;
                        return true;
                    }
                }
            }

            Vector3 rayOrigin = GetInteractionOrigin();
            Quaternion lookRotation = Quaternion.Euler(data.Pitch, data.Yaw, 0);
            Vector3 rayDir = lookRotation * Vector3.forward;

            if (TryGetInteractionTarget(rayOrigin, rayDir, out var hit, out var interactable, out var pickable))
            {
                if (hit.collider != null)
                {
                    var aimedPickup = hit.collider.gameObject.GetComponentInParent<ItemPickup>();
                    if (aimedPickup != null && aimedPickup.ItemData != null)
                    {
                        pickup = aimedPickup;
                        itemData = aimedPickup.ItemData;
                        isHeldItem = false;
                        return true;
                    }
                }
            }

            return false;
        }

        private void SetBagStoreStateLocal(BagStoreHoldState newState)
        {
            if (m_bagStoreState != newState)
            {
                m_bagStoreState = newState;
                OnBagStoreHoldStateChanged?.Invoke(IsBagStoreHolding);
            }
        }

        private void SetBagStoreTargetItemNameLocal(string itemName)
        {
            if (m_bagStoreTargetItemName != itemName)
            {
                m_bagStoreTargetItemName = itemName ?? string.Empty;
                OnBagStoreTargetItemNameChanged?.Invoke(m_bagStoreTargetItemName);
            }
        }

        /// <summary>
        /// [기능]: 로컬 클라이언트 프레임 단위 가방 보관 홀드 입력 상태 머신을 업데이트합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-23
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 로컬 홀드 상태머신 연산 및 VM 동기화
        /// </summary>
        private void ResetPendingBagStore()
        {
            m_pendingBagTargetId = default;
            m_pendingBagStoreTimer = TickTimer.None;
            m_pendingBagTargetWasHeld = false;
        }

        private void ProcessBagStoreHoldLocal()
        {
            bool isHeldInputPressed = false;
            if (NetworkManagerInjected != null && NetworkManagerInjected.LocalInput != null)
            {
                isHeldInputPressed = NetworkManagerInjected.LocalInput.StoreInBagInput;
            }

            if (isHeldInputPressed)
            {
                if (TryGetBagStoreTarget(out var pickup, out var itemData, out var isHeldItem))
                {
                    if (pickup == null || pickup.Object == null || !pickup.Object.IsValid || itemData is EmojiCardData || !itemData.CanStoreInBag)
                    {
                        CancelBagStoreHoldLocal();
                    }
                    else
                    {
                        NetworkId currentTargetId = pickup.Object.Id;

                        if (m_bagStoreState == BagStoreHoldState.Idle || m_bagStoreState == BagStoreHoldState.Cancelled)
                        {
                            SetBagStoreStateLocal(BagStoreHoldState.Holding);
                            m_bagStoreHoldTimer = 0f;
                            m_bagStoreTargetPickup = pickup;
                            m_isTargetHeldItem = isHeldItem;
                            SetBagStoreTargetItemNameLocal(itemData.ItemName);
                        }
                        else if (m_bagStoreState == BagStoreHoldState.Holding)
                        {
                            NetworkId prevTargetId = (m_bagStoreTargetPickup != null && m_bagStoreTargetPickup.Object != null && m_bagStoreTargetPickup.Object.IsValid)
                                ? m_bagStoreTargetPickup.Object.Id
                                : default;

                            if (prevTargetId != currentTargetId || m_isTargetHeldItem != isHeldItem)
                            {
                                m_bagStoreHoldTimer = 0f;
                                m_bagStoreTargetPickup = pickup;
                                m_isTargetHeldItem = isHeldItem;
                                SetBagStoreTargetItemNameLocal(itemData.ItemName);
                            }

                            m_bagStoreHoldTimer += Time.deltaTime;
                            m_bagStoreHoldTimer = Mathf.Min(m_bagStoreHoldTimer, m_bagStoreHoldDurationSeconds);
                            OnBagStoreHoldProgressChanged?.Invoke(BagStoreHoldProgress);
                        }
                    }
                }
                else
                {
                    CancelBagStoreHoldLocal();
                }
            }
            else
            {
                if (m_bagStoreState == BagStoreHoldState.Holding)
                {
                    CancelBagStoreHoldLocal();
                }
            }

            if (InteractionViewModel != null)
            {
                InteractionViewModel.UpdateBagStoreHold(
                    IsBagStoreHolding,
                    BagStoreHoldProgress,
                    BagStoreTargetItemName);
            }
        }

        private void CancelBagStoreHoldLocal()
        {
            if (m_bagStoreState != BagStoreHoldState.Idle)
            {
                SetBagStoreStateLocal(BagStoreHoldState.Cancelled);
                SetBagStoreStateLocal(BagStoreHoldState.Idle);
            }
            m_bagStoreHoldTimer = 0f;
            m_bagStoreTargetPickup = null;
            m_isTargetHeldItem = false;
            SetBagStoreTargetItemNameLocal(string.Empty);
            OnBagStoreHoldProgressChanged?.Invoke(0f);
        }

        /// <summary>
        /// [기능]: 서버 권한 틱 단위 가방 보관 홀드 타이머 및 커밋 트랜잭션을 처리합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-23
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 서버 권한 1.5s 홀드 트랜잭션 수립
        /// </summary>
        private void ProcessBagStoreHoldServer(NetworkInputData input)
        {
            if (!HasStateAuthority)
            {
                return;
            }

            if (TryGetBagStoreTargetServer(input, out var pickup, out var itemData, out var isHeldItem))
            {
                if (pickup == null || pickup.Object == null || !pickup.Object.IsValid || itemData is EmojiCardData || !itemData.CanStoreInBag)
                {
                    ResetPendingBagStore();
                    return;
                }

                NetworkId targetId = pickup.Object.Id;

                if (m_pendingBagTargetId.IsValid)
                {
                    if (m_pendingBagTargetId != targetId || m_pendingBagTargetWasHeld != isHeldItem)
                    {
                        ResetPendingBagStore();
                        m_pendingBagTargetId = targetId;
                        m_pendingBagTargetWasHeld = isHeldItem;
                        m_pendingBagStoreTimer = TickTimer.CreateFromSeconds(Runner, m_bagStoreHoldDurationSeconds);
                    }
                    else
                    {
                        if (m_pendingBagStoreTimer.Expired(Runner))
                        {
                            var gm = GetGameManager();
                            bool success = gm != null && gm.TryStoreLoot(
                                m_inventory,
                                pickup,
                                m_pendingBagTargetWasHeld ? m_pendingBagTargetId : default);

                            if (success)
                            {
                                CompleteSuccessfulBagStore(
                                    m_pendingBagTargetId,
                                    m_pendingBagTargetWasHeld);
                            }
                            ResetPendingBagStore();
                        }
                    }
                }
                else
                {
                    m_pendingBagTargetId = targetId;
                    m_pendingBagTargetWasHeld = isHeldItem;
                    m_pendingBagStoreTimer = TickTimer.CreateFromSeconds(Runner, m_bagStoreHoldDurationSeconds);
                }
            }
            else
            {
                ResetPendingBagStore();
            }
        }

        /// <summary>
        /// [기능]: 성공한 가방 저장의 소지 상태를 정리하고 B release 전 재수집을 차단합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-27
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 미소지 B 홀드 저장 성공도 release latch를 활성화하도록 공통 후처리를 분리했습니다.
        /// </summary>
        private void CompleteSuccessfulBagStore(NetworkId storedTargetId, bool targetWasHeld)
        {
            m_storeInBagReleaseRequired = true;
            if (targetWasHeld && m_heldObjectId == storedTargetId)
            {
                m_heldObjectId = default;
                m_heldObject = null;
            }

            RPC_PlayInteractAnimation();
            RPC_PlayBagStoreSFX(transform.position);
            m_interactionCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
        }

        /// <summary>
        /// [기능]: 에임 중인 월드 아이템의 가방 저장을 GameManager 트랜잭션에 위임합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private bool TryStoreAimedItemInBag(ItemPickup itemPickup)
        {
            if (!HasStateAuthority || !Runner.IsServer || itemPickup == null || m_inventory == null)
            {
                return false;
            }

            var gm = GetGameManager();
            if (gm == null)
            {
                return false;
            }

            return gm.TryStoreLoot(m_inventory, itemPickup, default);
        }
        #endregion

        private bool TryGetInteractionTarget(Vector3 origin, Vector3 direction, out RaycastHit hit, out IInteractable interactable, out IPickable pickable)
        {
            hit = default;
            interactable = null;
            pickable = null;

            // [Refinement]: 자기 자신(Player 레이어)을 탐지 대상에서 완전히 제외
            LayerMask interactionMask = m_interactionLayer;
            LayerMask obstacleMask = LayerMask.GetMask("Default", "Environment", "Map");
            LayerMask combinedMask = interactionMask | obstacleMask;

            float castDistance = Mathf.Max(0, m_interactionRange - k_SphereRadius);

            // SphereCast 수행
            int hitCount = Runner.GetPhysicsScene().SphereCast(origin, k_SphereRadius, direction, s_hitBuffer, castDistance, combinedMask, QueryTriggerInteraction.Ignore);

            if (hitCount <= 0) return false;

            RaycastHit closestValidHit = default;
            IInteractable bestInteractable = null;
            IPickable bestPickable = null;
            float minTargetDistance = float.MaxValue;
            float minObstacleDistance = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                var currentHit = s_hitBuffer[i];
                var currentObj = currentHit.collider.gameObject;

                // 자기 자신 무시 (NetworkObject 비교)
                if (currentObj.transform.root == transform.root) continue;

                var foundInteractable = currentObj.GetComponentInParent<IInteractable>();
                var foundPickable = currentObj.GetComponentInParent<IPickable>();

                if (foundInteractable != null || foundPickable != null)
                {
                    var pickup = currentObj.GetComponentInParent<ItemPickup>();
                    if (pickup != null && pickup.ItemData is EmojiCardData)
                    {
                        continue;
                    }

                    if (currentHit.distance < minTargetDistance)
                    {
                        minTargetDistance = currentHit.distance;
                        closestValidHit = currentHit;
                        bestInteractable = foundInteractable;
                        bestPickable = foundPickable;
                    }
                }
                else
                {
                    if (currentHit.distance < minObstacleDistance && currentHit.distance > 0.05f)
                    {
                        minObstacleDistance = currentHit.distance;
                    }
                }
            }

            if (minTargetDistance != float.MaxValue)
            {
                // 장애물이 타겟보다 현저히 앞에 있는 경우 무시
                if (minObstacleDistance < minTargetDistance - 0.1f)
                {
                    return false;
                }

                hit = closestValidHit;
                interactable = bestInteractable;
                pickable = bestPickable;
                return true;
            }

            return false;
        }
        #endregion

        #region 실행 핸들러 (Server Side)
        private void HandleInteract(NetworkInputData data)
        {
            if (!HasStateAuthority)
            {
                return;
            }

            if (!m_interactionCooldown.ExpiredOrNotRunning(Runner))
            {
                return;
            }
            if (m_heldObjectId.IsValid)
            {
                return;
            }

            // 서버 기준으로 Origin과 Direction 재계산
            Vector3 rayOrigin = GetInteractionOrigin();
            Quaternion lookRotation = Quaternion.Euler(data.Pitch, data.Yaw, 0);
            Vector3 rayDir = lookRotation * Vector3.forward;
            PlayerRef interactionPlayer = Object.InputAuthority;
            if (interactionPlayer == PlayerRef.None && Runner.GameMode == GameMode.Single)
            {
                interactionPlayer = Runner.LocalPlayer;
            }

            if (TryGetInteractionTarget(rayOrigin, rayDir, out var hit, out var interactable, out var pickable))
            {
                // ItemPickup implements both IInteractable (legacy instant collection)
                // and IPickable. The renewed rules require field valuables to be held,
                // so the physical pickup contract must take precedence.
                if (pickable != null && pickable.CanPick)
                {
                    if (Runner.IsServer)
                    {
                        var pickableMono = pickable as MonoBehaviour;
                        if (pickableMono != null)
                        {
                            var no = pickableMono.GetComponentInParent<NetworkObject>();
                            if (no != null)
                            {
                                m_heldObjectId = no.Id;
                                m_heldObject = pickable;
                                var carryState = no.GetComponentInChildren<CooperativeCarryState>(true);
                                if (carryState != null)
                                {
                                    if (pickable is ItemPickup itemPickup && itemPickup.ItemData != null)
                                    {
                                        carryState.RequiredCarrierCount = itemPickup.ItemData.RequiredCarrierCount;
                                    }
                                    carryState.TryAddCarrier(interactionPlayer);
                                }
                                pickable.OnPickedUp(m_holdPoint != null ? m_holdPoint : transform);
                                RPC_PlayInteractAnimation();
                                RPC_PlayPickupSFX(transform.position);
                            }
                        }
                    }
                    m_interactionCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
                }
                else if (interactable != null && interactable.CanInteract())
                {
                    if (Runner.IsServer)
                    {
                        interactable.Interact(Runner, interactionPlayer);
                        RPC_PlayInteractAnimation();
                    }
                    m_interactionCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
                }
            }
        }

        /// <summary>
        /// [기능]: 바라보는 아이템을 서버 권한으로 가방에 보관합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 손 슬롯과 분리된 가방 상호작용을 추가했습니다.
        /// </summary>
        private void HandleStoreInBag(NetworkInputData data)
        {
            if (!HasStateAuthority)
            {
                return;
            }

            if (!m_heldObjectId.IsValid)
            {
                return;
            }

            if (TryStoreHeldItemInBag())
            {
                RPC_PlayInteractAnimation();
                m_interactionCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
            }
        }

        /// <summary>
        /// [기능]: 들고 있는 월드 아이템의 가방 저장을 GameManager 트랜잭션에 위임하고 성공 시에만 held 상태를 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private bool TryStoreHeldItemInBag()
        {
            if (!HasStateAuthority || !Runner.IsServer || !m_heldObjectId.IsValid || m_inventory == null)
            {
                return false;
            }

            NetworkId heldObjectId = m_heldObjectId;
            if (!Runner.TryFindObject(heldObjectId, out NetworkObject heldNetworkObject)
                || heldNetworkObject == null
                || !heldNetworkObject.IsValid)
            {
                return false;
            }

            if (m_heldObject != null)
            {
                MonoBehaviour heldBehaviour = m_heldObject as MonoBehaviour;
                NetworkObject cachedHeldNetworkObject = heldBehaviour != null
                    ? heldBehaviour.GetComponentInParent<NetworkObject>()
                    : null;
                if (cachedHeldNetworkObject == null || cachedHeldNetworkObject.Id != heldObjectId)
                {
                    return false;
                }
            }

            ItemPickup itemPickup = heldNetworkObject.GetComponentInChildren<ItemPickup>(true);
            if (itemPickup == null)
            {
                return false;
            }

            var gm = GetGameManager();
            if (gm == null)
            {
                return false;
            }

            if (!gm.TryStoreLoot(m_inventory, itemPickup, heldObjectId))
            {
                return false;
            }

            m_heldObjectId = default;
            m_heldObject = null;
            return true;
        }

        public float GetEmojiCooldownRatio(int slotIndex)
        {
            if (Runner == null || !Runner.IsRunning)
            {
                return 0f;
            }

            float remainingSeconds = m_emojiFireCooldown.RemainingTime(Runner) ?? 0f;
            return HotbarCooldownPolicy.ResolveRatio(
                slotIndex,
                m_emojiFireCooldownSlot,
                remainingSeconds,
                m_cooldown);
        }

        private void HandleThrow(NetworkInputData data)
        {
            if (!HasStateAuthority)
            {
                return;
            }

            if (m_heldObjectId.IsValid || m_heldObject != null)
            {
                if (!m_interactionCooldown.ExpiredOrNotRunning(Runner))
                {
                    return;
                }

                if (Runner.IsServer)
                {
                    IPickable pickable = m_heldObject;
                    if (pickable == null && Runner.TryFindObject(m_heldObjectId, out var no))
                    {
                        pickable = no.GetComponentInChildren<IPickable>(true);
                    }

                    if (pickable != null)
                    {
                        Quaternion lookRotation = Quaternion.Euler(data.Pitch, data.Yaw, 0);
                        Vector3 throwDir = lookRotation * Vector3.forward;
                        Vector3 force = throwDir * m_throwForce;
                        pickable.OnDropped(force, Object != null ? Object.InputAuthority : Fusion.PlayerRef.None);
                    }

                    m_heldObjectId = default;
                    m_heldObject = null;
                }

                m_interactionCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
                return;
            }

            if (!m_interactionCooldown.ExpiredOrNotRunning(Runner))
            {
                Debug.LogWarning($"[PlayerInteractionController] 투척 쿨다운이 경과하지 않아 투사체 입력을 스킵합니다.");
                return;
            }

            TryThrowEmojiCard(data);
        }

        /// <summary>
        /// [기능]: 의존성 자가 복구 헬퍼 메서드
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 의존성 누락 시 VContainer LifetimeScope를 검색하여 수동 주입
        /// </summary>
        private void TryRecoverDependency()
        {
            if (NetworkManagerInjected == null)
            {
                var scope = VContainer.Unity.LifetimeScope.Find<VContainer.Unity.LifetimeScope>(gameObject.scene);
                if (scope != null && scope.Container != null)
                {
                    scope.Container.Inject(this);
                    Debug.Log($"[PlayerInteractionController] 수동 복구(Auto-Recovery)를 통해 NetworkManager 의존성을 확보했습니다.");
                }
            }
        }

        private void TryThrowEmojiCard(NetworkInputData input)
        {
            if (m_inventory == null)
            {
                var bridge = GetComponentInParent<NetworkCharacterBridge>();
                if (bridge != null)
                {
                    m_inventory = bridge.GetComponentInChildren<PlayerInventory>();
                }
                else
                {
                    m_inventory = GetComponentInChildren<PlayerInventory>();
                }
            }

            if (m_inventory == null)
            {
                Debug.LogWarning("[PlayerInteractionController] 인벤토리 컴포넌트(PlayerInventory)를 탐색하지 못해 투척을 중단합니다.");
                return;
            }

            // 의존성 누락 시 수동 복구 시도
            if (NetworkManagerInjected == null)
            {
                TryRecoverDependency();
            }

            if (NetworkManagerInjected == null)
            {
                Debug.LogWarning("[PlayerInteractionController] NetworkManagerInjected가 NULL이라 투척을 진행할 수 없습니다.");
                return;
            }

            int selectedIndex = m_inventory.SelectedSlotIndex;
            if (selectedIndex < 0 || selectedIndex >= m_inventory.Items.Length)
            {
                Debug.LogWarning($"[PlayerInteractionController] 선택된 인벤토리 슬롯 인덱스가 범위를 벗어났습니다: Index={selectedIndex}");
                return;
            }

            InventoryItem item = m_inventory.Items[selectedIndex];

            if (item.IsEmpty)
            {
                Debug.LogWarning($"[PlayerInteractionController] 선택된 슬롯 {selectedIndex}이 비어있어 카드를 투척할 수 없습니다.");
                return;
            }

            ItemData itemData = NetworkManagerInjected.ItemDatabase.GetItem(item.ItemID);
            if (itemData == null)
            {
                Debug.LogWarning($"[PlayerInteractionController] 데이터베이스에서 아이템 ID {item.ItemID} 정보를 찾지 못했습니다.");
                return;
            }

            if (itemData is EmojiCardData emojiCard)
            {
                if (emojiCard.ProjectilePrefab == null)
                {
                    Debug.LogWarning($"[PlayerInteractionController] {emojiCard.ItemName}의 발사용 ProjectilePrefab이 누락되었습니다.");
                    return;
                }

                if (Runner.IsServer)
                {
                    Debug.Log($"[PlayerInteractionController] 서버 권한으로 투사체 스폰을 기동합니다. Item={emojiCard.ItemName}");
                    bool spawned = SpawnEmojiProjectile(input, emojiCard, item.RecoveryCount);
                    if (!spawned)
                    {
                        Debug.LogWarning($"[PlayerInteractionController] 투사체 스폰 실패로 핫바를 소비하지 않습니다: Item={emojiCard.ItemName}");
                        return;
                    }

                    RPC_PlayThrowCardAnimation();

                    if (!m_inventory.Internal_ConsumeItem(selectedIndex, 1))
                    {
                        Debug.LogError($"[PlayerInteractionController] 투사체 스폰 후 핫바 소비에 실패했습니다: Slot={selectedIndex}, Item={emojiCard.ItemName}");
                    }

                    m_emojiFireCooldownSlot = selectedIndex;
                    m_emojiFireCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
                }
                else
                {
                    Debug.Log($"[PlayerInteractionController] 로컬 클라이언트의 투척 요청을 인지하여 서버에 위임합니다. Item={emojiCard.ItemName}");
                }
                m_interactionCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
            }
            else
            {
                Debug.LogWarning($"[PlayerInteractionController] 선택된 아이템 {itemData.ItemName}이 이모지 카드 타입(EmojiCardData)이 아닙니다.");
            }
        }

        /// <summary>
        /// [기능]: 입력받은 카메라 각도 및 눈높이 위치를 기준으로 이모지 카드 투사체를 월드에 스폰하고 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 플레이어 수평 회전이 아닌 카메라 각도(Pitch/Yaw) 및 눈높이(GetInteractionOrigin)를 기준으로 스폰 위치 연산을 수정하여 조준선 편차 버그 해결
        /// </summary>
        /// <param name="input">투척 방향을 포함한 네트워크 입력</param>
        /// <param name="card">투척할 이모지 카드 데이터</param>
        /// <param name="recoveryCount">현재까지 누적된 표면 부착 횟수</param>
        /// <returns>투사체 스폰 및 초기화 성공 여부</returns>
        private bool SpawnEmojiProjectile(NetworkInputData input, EmojiCardData card, int recoveryCount)
        {
            // 카메라 회전값 복원 (Pitch, Yaw)
            Quaternion lookRotation = Quaternion.Euler(input.Pitch, input.Yaw, 0);
            Vector3 throwDir = lookRotation * Vector3.forward;

            // [Fix]: 눈높이 원점(GetInteractionOrigin)에서 카메라 조준선 방향으로 전방 오프셋을 가해 스폰 위치 결정 (수직 높이 미세 보정 -0.1f)
            Vector3 spawnPos = GetInteractionOrigin() + (lookRotation * new Vector3(m_emojiSpawnOffset.x, -0.1f, m_emojiSpawnOffset.z));

            Debug.Log($"[PlayerInteractionController] Runner.Spawn 스폰 호출 기동 - Pos: {spawnPos}, Dir: {throwDir}, Owner: {Object.InputAuthority}");

            bool initialized = false;
            NetworkObject spawnedObject = Runner.Spawn(card.ProjectilePrefab, spawnPos, lookRotation, Object.InputAuthority, (runner, obj) =>
            {
                if (Resolver != null)
                {
                    var comps = obj.GetComponentsInChildren<MonoBehaviour>(true);
                    foreach (var comp in comps)
                    {
                        if (comp == null)
                        {
                            continue;
                        }
                        try
                        {
                            Resolver.Inject(comp);
                        }
                        catch (System.Exception exception)
                        {
                            Debug.LogWarning($"[PlayerInteractionController] 투사체 의존성 주입 실패: Component={comp.GetType().Name}, Error={exception.Message}");
                        }
                    }
                }

                if (obj.TryGetComponent(out EmojiProjectile projectile))
                {
                    projectile.Initialize(card.ID, throwDir, recoveryCount, m_throwForce, m_throwUpwardForce);
                    projectile.IgnoreOwnerCollisions(transform.root);
                    initialized = true;
                    Debug.Log($"[PlayerInteractionController] 스폰된 투사체({obj.Id}) 초기화 처리 완료.");
                }
                else
                {
                    Debug.LogWarning($"[PlayerInteractionController] 스폰된 프리팹에서 EmojiProjectile 컴포넌트를 찾지 못해 초기화에 실패했습니다.");
                }
            });

            if (spawnedObject == null || !spawnedObject.IsValid || !initialized)
            {
                if (spawnedObject != null && spawnedObject.IsValid)
                {
                    Runner.Despawn(spawnedObject);
                }
                return false;
            }

            return true;
        }

        /// <summary>[기능]: 성공한 서버 카드 발사에 대해 각 클라이언트의 상체 모션을 한 번 전달합니다. [작성자]: 윤승종</summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PlayThrowCardAnimation()
        {
            ResolvePlayerController()?.PlayThrowCardAnimationLocal();
        }

        /// <summary>[기능]: 서버 상호작용 알림을 동일 플레이어 소유 컨트롤러의 줍기 애니메이션으로 전달합니다. [작성자]: 윤승종</summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PlayInteractAnimation()
        {
            ResolvePlayerController()?.PlayPickUpAnimationLocal();
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PlayPickupSFX(Vector3 position)
        {
            if (AudioServiceInjected == null)
            {
                TryRecoverAudioService();
            }
            if (AudioServiceInjected != null)
            {
                AudioServiceInjected.PlayPickup(position);
            }
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PlayBagStoreSFX(Vector3 position)
        {
            if (AudioServiceInjected == null)
            {
                TryRecoverAudioService();
            }
            if (AudioServiceInjected != null)
            {
                AudioServiceInjected.PlayBagStore(position);
            }
        }

        private void TryRecoverAudioService()
        {
            if (AudioServiceInjected == null)
            {
                var scope = VContainer.Unity.LifetimeScope.Find<VContainer.Unity.LifetimeScope>(gameObject.scene);
                if (scope != null && scope.Container != null)
                {
                    if (scope.Container.TryResolve(out GW_Devpirot.Systems.Audio.IGameAudioService audioService))
                    {
                        AudioServiceInjected = audioService;
                    }
                }
            }
        }
        #endregion

        #region 에디터 보조 (Gizmos)
        private void OnDrawGizmosSelected()
        {
            // 상호작용 볼륨 시각화
            Vector3 origin = GetInteractionOrigin();
            Vector3 direction = (Application.isPlaying && m_cameraTransform != null) ? m_cameraTransform.forward : transform.forward;

            // SphereCast의 실제 도달 거리는 maxDistance + radius 임을 고려하여 시각화
            float castDistance = Mathf.Max(0, m_interactionRange - k_SphereRadius);
            Vector3 endPoint = origin + direction * castDistance;

            // 1. 원점 및 눈높이 표시
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(origin, 0.05f);

            // 2. 캐스팅 경로 (시작점과 끝점 구체)
            Gizmos.color = new Color(0, 1, 1, 0.4f);
            Gizmos.DrawWireSphere(origin, k_SphereRadius);

            Gizmos.color = new Color(0, 1, 1, 0.2f);
            Gizmos.DrawSphere(endPoint, k_SphereRadius);
            Gizmos.DrawWireSphere(endPoint, k_SphereRadius);

            // 3. 부피를 나타내는 연결선 (Sweep Volume)
            Gizmos.color = new Color(0, 1, 1, 0.5f);
            Gizmos.DrawLine(origin, endPoint);

            // 캡슐 측면 라인 계산 (부피 시각화 가이드)
            Vector3 upDir = Vector3.up;
            if (Mathf.Abs(Vector3.Dot(direction, upDir)) > 0.9f) upDir = Vector3.right;

            Vector3 sideRight = Vector3.Cross(direction, upDir).normalized * k_SphereRadius;
            Vector3 sideUp = Vector3.Cross(sideRight, direction).normalized * k_SphereRadius;

            Gizmos.DrawLine(origin + sideRight, endPoint + sideRight);
            Gizmos.DrawLine(origin - sideRight, endPoint - sideRight);
            Gizmos.DrawLine(origin + sideUp, endPoint + sideUp);
            Gizmos.DrawLine(origin - sideUp, endPoint - sideUp);

            // 4. 정보 텍스트 표시
            #if UNITY_EDITOR
            string state = "Standing";

            // [중요]: Networked 프로퍼티 안전 접근 체크
            if (m_playerController != null && Application.isPlaying && m_playerController.Object != null && m_playerController.Object.IsValid)
            {
                if (m_playerController.IsCrouching) state = "Crouching";
            }

            GUIStyle style = new GUIStyle();
            style.normal.textColor = Color.cyan;
            style.fontSize = 12;
            style.alignment = TextAnchor.UpperCenter;

            UnityEditor.Handles.Label(origin + Vector3.up * 0.2f, $"Eye ({state})", style);
            UnityEditor.Handles.Label(endPoint + Vector3.up * 0.3f, $"Interaction Range: {m_interactionRange}m (Surface)", style);
            #endif

            // Hold Point 시각화
            if (m_holdPoint != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawWireCube(m_holdPoint.position, Vector3.one * 0.1f);
                Gizmos.DrawRay(m_holdPoint.position, m_holdPoint.forward * 0.2f);
            }
        }
        #endregion

        #region 홀드 잡기 및 물리 잠금/해제 연동
        /// <summary>
        /// [기능]: 가장 가까운 상호작용 대상을 선별하여 홀드 잠금을 수행합니다.
        /// </summary>
        public bool AcquireNearestTarget(Vector3 origin, Vector3 direction)
        {
            if (m_heldObjectId.IsValid || m_heldObject != null) return false;

            float castDistance = Mathf.Max(0, m_interactionRange - k_SphereRadius);
            LayerMask interactionMask = m_interactionLayer | LayerMask.GetMask("Default");
            int hitCount = Runner != null && Runner.IsRunning
                ? Runner.GetPhysicsScene().SphereCast(origin, k_SphereRadius, direction, s_hitBuffer, castDistance, interactionMask, QueryTriggerInteraction.Ignore)
                : Physics.SphereCastNonAlloc(origin, k_SphereRadius, direction, s_hitBuffer, castDistance, interactionMask, QueryTriggerInteraction.Ignore);

            int candidateCount = 0;
            for (int i = 0; i < hitCount && candidateCount < s_candidateArrayBuffer.Length; i++)
            {
                var currentHit = s_hitBuffer[i];
                var currentObj = currentHit.collider.gameObject;
                var pickable = currentObj.GetComponentInParent<IPickable>();
                if (currentObj.transform.root == transform.root) continue;

                if (pickable != null)
                {
                    var pickup = currentObj.GetComponentInParent<ItemPickup>();
                    if (pickup != null && pickup.ItemData is EmojiCardData) continue;

                    bool isDuplicate = false;
                    for (int c = 0; c < candidateCount; c++)
                    {
                        if (s_candidateArrayBuffer[c].Target == pickable)
                        {
                            isDuplicate = true;
                            break;
                        }
                    }
                    if (isDuplicate) continue;

                    bool isValid = pickable.CanPick;
                    bool isBusy = pickable.IsPicked;
                    s_candidateArrayBuffer[candidateCount++] = new GrabCandidate(pickable, currentHit.point != Vector3.zero ? currentHit.point : currentObj.transform.position, isValid, isBusy);
                }
            }

            bool found = PlayerGrabTargetRules.TrySelectNearest(origin, s_candidateArrayBuffer, candidateCount, out var selected);

            for (int i = 0; i < candidateCount; i++)
            {
                s_candidateArrayBuffer[i] = default;
            }

            if (found)
            {
                m_heldObject = selected.Target;
                var mono = selected.Target as MonoBehaviour;
                if (mono != null && Runner != null && Runner.IsRunning)
                {
                    var no = mono.GetComponentInParent<NetworkObject>();
                    if (no != null)
                    {
                        m_heldObjectId = no.Id;
                        var carryState = no.GetComponentInChildren<CooperativeCarryState>(true);
                        if (carryState != null)
                        {
                            if (selected.Target is ItemPickup itemPickup && itemPickup.ItemData != null)
                            {
                                carryState.RequiredCarrierCount = itemPickup.ItemData.RequiredCarrierCount;
                            }
                            carryState.TryAddCarrier(Object.InputAuthority);
                        }
                    }
                }
                selected.Target.LockForGrab(m_holdPoint != null ? m_holdPoint : transform);
                RPC_PlayInteractAnimation();
                RPC_PlayPickupSFX(transform.position);
                return true;
            }

            return false;
        }

        /// <summary>
        /// [기능]: 홀드 잡기 오브젝트를 힘 없이 전방의 안전 지대에 놓습니다.
        /// </summary>
        public void ReleaseHeldObject(Vector3 forwardDirection)
        {
            if (m_heldObject == null && m_heldObjectId.IsValid && Runner != null && Runner.IsRunning)
            {
                if (Runner.TryFindObject(m_heldObjectId, out var no))
                {
                    m_heldObject = no.GetComponentInChildren<IPickable>(true);
                }
            }

            if (m_heldObject != null)
            {
                var mono = m_heldObject as MonoBehaviour;
                if (mono != null && Runner != null && Runner.IsRunning)
                {
                    var carryState = mono.GetComponentInParent<CooperativeCarryState>();
                    if (carryState != null)
                    {
                        carryState.RemoveCarrier(Object.InputAuthority);
                    }
                }

                Vector3 dropPos = GetInteractionOrigin() + forwardDirection.normalized * 1.0f;
                m_heldObject.ReleaseFromGrab(dropPos);
                m_heldObject = null;
            }

            m_heldObjectId = default;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public bool TryAcquireNetworkObjectForAutomation(NetworkObject targetObject)
        {
            if (!HasStateAuthority || targetObject == null || !targetObject.IsValid || m_heldObjectId.IsValid)
            {
                return false;
            }

            IPickable pickable = targetObject.GetComponentInChildren<IPickable>(true);
            if (pickable == null || !pickable.CanPick || pickable.IsPicked)
            {
                return false;
            }

            m_heldObject = pickable;
            m_heldObjectId = targetObject.Id;
            CooperativeCarryState carryState = targetObject.GetComponentInChildren<CooperativeCarryState>(true);
            if (carryState != null)
            {
                if (pickable is ItemPickup itemPickup && itemPickup.ItemData != null)
                {
                    carryState.RequiredCarrierCount = itemPickup.ItemData.RequiredCarrierCount;
                }
                carryState.TryAddCarrier(Object.InputAuthority);
            }

            pickable.LockForGrab(m_holdPoint != null ? m_holdPoint : transform);
            return true;
        }

        public bool TryStoreHeldItemInBagForAutomation()
        {
            return TryStoreHeldItemInBag();
        }
#endif

        private void ExecuteKickFromState(Vector3 origin, Vector3 lookDir, NetworkInputData input)
        {
            if (!HasStateAuthority) return;

            ResolvePlayerController();

            if (m_playerController != null)
            {
                bool isStrong = input.Buttons.IsSet(MyButtons.StrongKick);
                m_playerController.ExecuteKickFromState(origin, lookDir, isStrong);
            }
        }
        #endregion
    }

    /// <summary>
    /// [기능]: 잡기 대상 후보 정보를 보유하는 구조체
    /// [작성자]: GW_Devpirot Subagent
    /// </summary>
    public readonly struct GrabCandidate
    {
        public IPickable Target { get; }
        public Vector3 Position { get; }
        public bool IsValid { get; }
        public bool IsBusy { get; }

        public GrabCandidate(IPickable target, Vector3 position, bool isValid, bool isBusy)
        {
            Target = target;
            Position = position;
            IsValid = isValid;
            IsBusy = isBusy;
        }
    }

    /// <summary>
    /// [기능]: 가장 가까운 잡기 대상 선택 규칙
    /// [작성자]: GW_Devpirot Subagent
    /// </summary>
    public static class PlayerGrabTargetRules
    {
        public static bool TrySelectNearest(
            Vector3 origin,
            System.Collections.Generic.IReadOnlyList<GrabCandidate> candidates,
            out GrabCandidate selected)
        {
            selected = default;
            if (candidates == null || candidates.Count == 0) return false;

            float minSqDistance = float.MaxValue;
            bool found = false;

            for (int i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                if (!candidate.IsValid || candidate.IsBusy || candidate.Target == null)
                {
                    continue;
                }

                float sqDist = (candidate.Position - origin).sqrMagnitude;
                if (sqDist < minSqDistance)
                {
                    minSqDistance = sqDist;
                    selected = candidate;
                    found = true;
                }
            }

            return found;
        }

        public static bool TrySelectNearest(
            Vector3 origin,
            GrabCandidate[] candidates,
            int candidateCount,
            out GrabCandidate selected)
        {
            selected = default;
            if (candidates == null || candidateCount <= 0) return false;

            float minSqDistance = float.MaxValue;
            bool found = false;

            int limit = Mathf.Min(candidateCount, candidates.Length);
            for (int i = 0; i < limit; i++)
            {
                var candidate = candidates[i];
                if (!candidate.IsValid || candidate.IsBusy || candidate.Target == null)
                {
                    continue;
                }

                float sqDist = (candidate.Position - origin).sqrMagnitude;
                if (sqDist < minSqDistance)
                {
                    minSqDistance = sqDist;
                    selected = candidate;
                    found = true;
                }
            }

            return found;
        }
    }
}

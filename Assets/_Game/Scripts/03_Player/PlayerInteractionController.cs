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

namespace GW_Devpirot.Player
{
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
        [Networked] private NetworkButtons m_prevButtons { get; set; }
        [Networked] private NetworkId m_heldObjectId { get; set; }
        [Networked] private TickTimer m_emojiAutoPickupTimer { get; set; }

        private static readonly RaycastHit[] s_hitBuffer = new RaycastHit[8];
        private static readonly Collider[] s_autoPickupBuffer = new Collider[16];

        // 상수 정의
        private const float k_EyeHeightStanding = 1.6f;
        private const float k_EyeHeightCrouching = 0.9f;
        private const float k_SphereRadius = 0.2f;
        private const float k_UpdateInterval = 0.05f; // 50ms (반응성 향상)
        private const float k_AutoPickupInterval = 0.1f;
        #endregion

        #region 의존성 주입 (DI)
        [Inject] public NetworkManager NetworkManagerInjected { get; set; }
        [Inject] public InteractionViewModel InteractionViewModel { get; set; }
        [Inject] public IObjectResolver Resolver { get; set; }
        [Inject] public MissionManager MissionManagerInjected { get; set; }
        #endregion

        #region 유니티 생명주기 및 초기화
        private void Reset()
        {
            // 컴포넌트 추가 시 기본 레이어를 6번(Interaction)으로 설정
            m_interactionLayer = 1 << 6;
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
            
            m_playerController = GetComponentInParent<SimpleNetworkPlayerController>();
            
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
            if (m_playerController == null)
            {
                m_playerController = GetComponentInParent<SimpleNetworkPlayerController>();
            }

            float eyeHeight = k_EyeHeightStanding;
            
            // [중요]: Networked 프로퍼티는 객체가 유효(Spawned)할 때만 접근 가능
            if (m_playerController != null && Application.isPlaying && m_playerController.Object != null && m_playerController.Object.IsValid)
            {
                if (m_playerController.IsCrouching)
                {
                    eyeHeight = k_EyeHeightCrouching;
                }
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
        public override void FixedUpdateNetwork()
        {
            if (HasStateAuthority && Runner.IsServer && m_emojiAutoPickupTimer.ExpiredOrNotRunning(Runner))
            {
                TryCollectNearbyEmojiCards();
                m_emojiAutoPickupTimer = TickTimer.CreateFromSeconds(Runner, k_AutoPickupInterval);
            }

            if (GetInput(out NetworkInputData input))
            {
                // 입력 상태 변화 감지
                var pressed = input.Buttons.GetPressed(m_prevButtons);
                m_prevButtons = input.Buttons;

                // 1. 상호작용 (E키 등)
                if (pressed.IsSet(MyButtons.Interact))
                {
                    HandleInteract(input);
                }

                // 2. 투척/사용 (마우스 우클릭 등)
                if (pressed.IsSet(MyButtons.Throw))
                {
                    HandleThrow(input);
                }

                if (pressed.IsSet(MyButtons.StoreInBag))
                {
                    HandleStoreInBag(input);
                }
            }

            // 들고 있는 물건 위치 동기화 (서버 권한)
            if (Runner.IsServer && m_heldObjectId.IsValid)
            {
                UpdateHeldObjectPosition();
            }
        }

        /// <summary>
        /// [기능]: 서버 권한으로 1.5m 이내의 이모지 카드만 자동 획득합니다.
        /// </summary>
        private void TryCollectNearbyEmojiCards()
        {
            PlayerRef player = Object.InputAuthority;
            if (player == PlayerRef.None && Runner.GameMode == GameMode.Single)
            {
                player = Runner.LocalPlayer;
            }

            if (player == PlayerRef.None)
            {
                return;
            }

            int hitCount = Runner.GetPhysicsScene().OverlapSphere(
                transform.position,
                m_emojiAutoPickupRadius,
                s_autoPickupBuffer,
                m_interactionLayer,
                QueryTriggerInteraction.Ignore);

            for (int index = 0; index < hitCount; index++)
            {
                Collider hitCollider = s_autoPickupBuffer[index];
                s_autoPickupBuffer[index] = null;
                if (hitCollider == null)
                {
                    continue;
                }

                ItemPickup pickup = hitCollider.GetComponentInParent<ItemPickup>();
                if (pickup == null
                    || !(pickup.ItemData is EmojiCardData)
                    || !pickup.CanInteract())
                {
                    continue;
                }

                pickup.Interact(Runner, player);
            }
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
                return;
            }

            // 2. 카메라 참조 복구
            if (m_cameraTransform == null)
            {
                RefreshCameraReference();
            }
            if (m_cameraTransform == null)
            {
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

                if (isNetworkValid)
                {
                    if (interactable != null && interactable.CanInteract())
                    {
                        promptText = interactable.GetInteractText();
                    }
                    else if (pickable != null && pickable.CanPick)
                    {
                        promptText = $"[E] {hitObj.name} 집기";
                    }
                }

                // 안내 텍스트가 유효하면 표시
                if (!string.IsNullOrEmpty(promptText))
                {
                    InteractionViewModel.Show(promptText);
                    m_lastHitObject = hitObj;
                    return;
                }
            }

            // 4. 아무것도 없으면 숨기기
            if (InteractionViewModel.IsVisible)
            {
                InteractionViewModel.Hide();
                m_lastHitObject = null;
            }
        }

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
                bool shouldCollectEmojiCard = interactable is ItemPickup itemPickup
                    && itemPickup.ItemData is EmojiCardData;

                if (shouldCollectEmojiCard && interactable.CanInteract())
                {
                    if (Runner.IsServer)
                    {
                        interactable.Interact(Runner, interactionPlayer);
                        RPC_PlayInteractAnimation();
                    }
                    m_interactionCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
                }
                else if (pickable != null && pickable.CanPick)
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
                                pickable.OnPickedUp(m_holdPoint != null ? m_holdPoint : transform);
                                RPC_PlayInteractAnimation();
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

            if (!m_interactionCooldown.ExpiredOrNotRunning(Runner) || !m_heldObjectId.IsValid)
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
        /// [기능]: 들고 있는 월드 아이템의 가방 저장이 성공한 경우에만 held 상태를 해제하고 오브젝트를 제거합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 저장 실패 시 held ID와 월드 오브젝트를 보존하는 원자성 계약을 명시했습니다.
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

            ItemData itemData = itemPickup.ItemData;
            int itemId = itemData != null ? itemData.ID : itemPickup.ItemID;
            if (!m_inventory.Internal_TryStoreInBag(itemId, itemPickup.Amount))
            {
                return false;
            }

            m_heldObjectId = default;
            m_heldObject = null;
            if (heldNetworkObject.IsValid)
            {
                Runner.Despawn(heldNetworkObject);
            }

            return true;
        }

        private void HandleThrow(NetworkInputData data)
        {
            if (!HasStateAuthority)
            {
                return;
            }

            if (!m_interactionCooldown.ExpiredOrNotRunning(Runner))
            {
                Debug.LogWarning($"[PlayerInteractionController] 투척 쿨다운이 경과하지 않아 투사체 입력을 스킵합니다.");
                return;
            }

            if (m_heldObjectId.IsValid)
            {
                if (Runner.TryFindObject(m_heldObjectId, out var no))
                {
                    var pickable = no.GetComponentInChildren<IPickable>(true);
                    if (pickable != null)
                    {
                        Quaternion lookRotation = Quaternion.Euler(data.Pitch, data.Yaw, 0);
                        Vector3 throwDir = lookRotation * Vector3.forward;
                        Vector3 force = (throwDir * m_throwForce) + (Vector3.up * m_throwUpwardForce);

                        pickable.OnDropped(force);
                        if (MissionManagerInjected != null)
                        {
                            MissionManagerInjected.ReportBehavior(Object.InputAuthority, EMissionBehavior.Put);
                        }
                    }
                }

                m_heldObjectId = default;
                m_heldObject = null;
                m_interactionCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
            }
            else
            {
                TryThrowEmojiCard(data);
            }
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
                    SpawnEmojiProjectile(input, emojiCard, item.RecoveryCount);
                    m_inventory.Internal_ConsumeItem(selectedIndex, 1);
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
        private void SpawnEmojiProjectile(NetworkInputData input, EmojiCardData card, int recoveryCount)
        {
            // 카메라 회전값 복원 (Pitch, Yaw)
            Quaternion lookRotation = Quaternion.Euler(input.Pitch, input.Yaw, 0);
            Vector3 throwDir = lookRotation * Vector3.forward;

            // [Fix]: 눈높이 원점(GetInteractionOrigin)에서 카메라 조준선 방향으로 전방 오프셋을 가해 스폰 위치 결정 (수직 높이 미세 보정 -0.1f)
            Vector3 spawnPos = GetInteractionOrigin() + (lookRotation * new Vector3(m_emojiSpawnOffset.x, -0.1f, m_emojiSpawnOffset.z));

            Debug.Log($"[PlayerInteractionController] Runner.Spawn 스폰 호출 기동 - Pos: {spawnPos}, Dir: {throwDir}, Owner: {Object.InputAuthority}");

            Runner.Spawn(card.ProjectilePrefab, spawnPos, lookRotation, Object.InputAuthority, (runner, obj) =>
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
                    Debug.Log($"[PlayerInteractionController] 스폰된 투사체({obj.Id}) 초기화 처리 완료.");
                }
                else
                {
                    Debug.LogWarning($"[PlayerInteractionController] 스폰된 프리팹에서 EmojiProjectile 컴포넌트를 찾지 못해 초기화에 실패했습니다.");
                }
            });
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PlayInteractAnimation()
        {
            if (TryGetComponent<SimpleNetworkPlayerController>(out var pc))
            {
                pc.RPC_PlayPickUpAnimation();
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
    }
}

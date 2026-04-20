using UnityEngine;
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Items;
using GW_Devpirot.Projectiles;
using VContainer;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [설명]: 플레이어의 상호작용(집기, 던지기, 사용)을 제어하는 컨트롤러입니다.
    /// 기존 PlayerEmojiController의 기능을 포함하며, 범용적인 IPickable 오브젝트를 처리합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerInteractionController : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("상호작용 설정")]
        [SerializeField] private float m_interactionRange = 3.0f;
        [SerializeField] private LayerMask m_interactionLayer;
        [SerializeField] private Transform m_holdPoint;

        [Header("투척 설정")]
        [SerializeField] private float m_throwForce = 25.0f;
        [SerializeField] private float m_throwUpwardForce = 2.0f;
        [SerializeField] private float m_cooldown = 0.5f;
        [SerializeField] private Vector3 m_emojiSpawnOffset = new Vector3(0, 1.5f, 0.5f);

        [Header("테스트 데이터")]
        [SerializeField] private EmojiCardData m_defaultCard;
        #endregion

        #region 내부 필드
        private PlayerInventory m_inventory;

        [Networked] private TickTimer m_interactionCooldown { get; set; }
        [Networked] private NetworkButtons m_prevButtons { get; set; }
        
        /// <summary>
        /// [설명]: 현재 들고 있는 오브젝트의 네트워크 ID입니다.
        /// </summary>
        [Networked] private NetworkId m_heldObjectId { get; set; }

        private IPickable m_heldObject;
        private IInteractable m_lastDetectedInteractable;
        private Camera m_mainCamera;

        [Inject] private NetworkManager m_networkManagerInjected;

        /// <summary>
        /// [설명]: 상호작용 UI의 상태를 관리하는 뷰모델입니다.
        /// </summary>
        [Inject] private GW_Devpirot.UI.InteractionViewModel m_interactionViewModel;

        // 상수 정의 (매직 넘버 방지)
        private const float k_DefaultRaycastHeight = 1.5f;
        private const float k_SphereRadius = 0.25f;
        #endregion

        #region 유니티 생명주기
        public override void Spawned()
        {
            m_inventory = GetComponent<PlayerInventory>();
        }

        // [변경 이력 2026-04-20]: Internal_EnsureDependencies() 및 FindFirstObjectByType 폴백 제거.
        // NetworkObjectInjector가 Spawned() 이전에 [Inject] 필드를 해소하므로 폴백 불필요.

        public override void FixedUpdateNetwork()
        {
            if (GetInput(out NetworkInputData data))
            {
                // 상호작용 (집기/사용)
                if (data.Buttons.WasPressed(m_prevButtons, MyButtons.Interact))
                {
                    HandleInteract(data);
                }
                
                // 던지기
                if (data.Buttons.WasPressed(m_prevButtons, MyButtons.Throw))
                {
                    HandleThrow(data);
                }

                m_prevButtons = data.Buttons;
            }

            // 들고 있는 물체 동기화 (서버 권한자가 위치 업데이트)
            Internal_UpdateHeldObjectPosition();
        }

        public override void Render()
        {
            // 클라이언트 사이드에서 들고 있는 물체 로컬 위치 갱신 (부드러운 연출)
            if (m_heldObjectId.IsValid)
            {
                if (m_heldObject == null)
                {
                    if (Runner.TryFindObject(m_heldObjectId, out var no))
                    {
                        m_heldObject = no.GetComponent<IPickable>();
                    }
                }
            }
            else
            {
                m_heldObject = null;
            }
        }

        private void Update()
        {
            // 로컬 클라이언트에서만 UI 피드백을 위해 대상을 상시 감지합니다.
            if (Object != null && Object.HasInputAuthority)
            {
                UpdateInteractionUI();
            }
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [설명]: 현재 바라보고 있는 방향의 상호작용 대상을 탐색하여 UI를 갱신합니다.
        /// </summary>
        private void UpdateInteractionUI()
        {
            if (m_interactionViewModel == null) return;

            IInteractable currentInteractable = GetLookInteractable();

            if (currentInteractable != null)
            {
                if (m_lastDetectedInteractable != currentInteractable)
                {
                    m_lastDetectedInteractable = currentInteractable;
                    m_interactionViewModel.Show(currentInteractable.GetInteractText());
                }
            }
            else if (m_lastDetectedInteractable != null)
            {
                m_lastDetectedInteractable = null;
                m_interactionViewModel.Hide();
            }
        }

        /// <summary>
        /// [설명]: 카메라 시선을 기준으로 상호작용 가능한 객체를 찾습니다.
        /// </summary>
        private IInteractable GetLookInteractable()
        {
            if (m_mainCamera == null) m_mainCamera = Camera.main;
            if (m_mainCamera == null) return null;

            Ray ray = new Ray(m_mainCamera.transform.position, m_mainCamera.transform.forward);

            if (Physics.SphereCast(ray, k_SphereRadius, out RaycastHit hit, m_interactionRange, m_interactionLayer, QueryTriggerInteraction.Collide))
            {
                // [Fix]: 부모 또는 자식에서 IInteractable을 찾습니다. (이모지 카드 회수 대응)
                var target = hit.collider.GetComponentInParent<IInteractable>();
                if (target == null) target = hit.collider.GetComponentInChildren<IInteractable>();
                
                return target;
            }

            return null;
        }

        /// <summary>
        /// [설명]: 입력 데이터를 기반으로 상호작용(집기/사용)을 처리합니다.
        /// </summary>
        private void HandleInteract(NetworkInputData data)
        {
            if (!m_interactionCooldown.ExpiredOrNotRunning(Runner)) return;

            if (m_heldObjectId.IsValid) return;

            // 전방 상호작용 대상 탐색 (레이캐스트)
            Vector3 rayOrigin = transform.position + Vector3.up * k_DefaultRaycastHeight;
            Quaternion lookRotation = Quaternion.Euler(data.Pitch, data.Yaw, 0);
            Vector3 rayDir = lookRotation * Vector3.forward;

            if (Runner.GetPhysicsScene().Raycast(rayOrigin, rayDir, out var hit, m_interactionRange, m_interactionLayer))
            {
                // 1. IPickable 확인 (집기) - 부모 또는 자식에서 탐색
                var pickable = hit.collider.GetComponentInParent<IPickable>();
                if (pickable == null) pickable = hit.collider.GetComponentInChildren<IPickable>();

                if (pickable != null && pickable.CanPick)
                {
                    if (Runner.IsServer)
                    {
                        var no = (pickable as MonoBehaviour)?.GetComponent<NetworkObject>();
                        if (no != null)
                        {
                            m_heldObjectId = no.Id;
                            pickable.OnPickedUp(m_holdPoint != null ? m_holdPoint : transform);
                            RPC_PlayInteractAnimation();
                        }
                    }
                    m_interactionCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
                    return;
                }

                // 2. IInteractable 확인 (일반 상호작용) - 부모 또는 자식에서 탐색
                var interactable = hit.collider.GetComponentInParent<IInteractable>();
                if (interactable == null) interactable = hit.collider.GetComponentInChildren<IInteractable>();

                if (interactable != null && interactable.CanInteract())
                {
                    if (Runner.IsServer)
                    {
                        interactable.Interact(Runner, Object.InputAuthority);
                        RPC_PlayInteractAnimation();
                    }
                    m_interactionCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
                    return;
                }
            }
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_PlayInteractAnimation()
        {
            if (TryGetComponent<SimpleNetworkPlayerController>(out var playerController))
            {
                playerController.RPC_PlayPickUpAnimation();
            }
        }

        private void HandleThrow(NetworkInputData data)
        {
            if (!m_interactionCooldown.ExpiredOrNotRunning(Runner)) return;

            if (m_heldObjectId.IsValid)
            {
                if (Runner.IsServer)
                {
                    if (Runner.TryFindObject(m_heldObjectId, out var no))
                    {
                        var pickable = no.GetComponent<IPickable>();
                        if (pickable != null)
                        {
                            Quaternion lookRotation = Quaternion.Euler(data.Pitch, data.Yaw, 0);
                            Vector3 throwDir = lookRotation * Vector3.forward;
                            Vector3 force = (throwDir * m_throwForce) + (Vector3.up * m_throwUpwardForce);
                            
                            pickable.OnDropped(force);
                        }
                    }
                    m_heldObjectId = default;
                }
                m_interactionCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
            }
            else
            {
                TryThrowEmojiCard(data);
            }
        }

        private void TryThrowEmojiCard(NetworkInputData input)
        {
            if (m_inventory == null) m_inventory = GetComponent<PlayerInventory>();
            
            int selectedIndex = m_inventory.SelectedSlotIndex;
            InventoryItem item = m_inventory.Items[selectedIndex];

            if (item.IsEmpty) return;

            // [DI]: NetworkObjectInjector가 [Inject] 해소를 보장하므로 폴백 불필요.
            if (m_networkManagerInjected == null || m_networkManagerInjected.ItemDatabase == null) return;

            ItemData itemData = m_networkManagerInjected.ItemDatabase.GetItem(item.ItemID);
            var emojiCard = itemData as EmojiCardData;

            if (emojiCard == null || emojiCard.ProjectilePrefab == null) return;

            if (Runner.IsServer)
            {
                SpawnEmojiProjectile(input, emojiCard, item.RecoveryCount);
                m_inventory.RPC_ConsumeItem(selectedIndex, 1);
            }

            m_interactionCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
        }

        private void SpawnEmojiProjectile(NetworkInputData input, EmojiCardData card, int recoveryCount)
        {
            Vector3 spawnPos = transform.position + (transform.rotation * m_emojiSpawnOffset);
            Quaternion lookRotation = Quaternion.Euler(input.Pitch, input.Yaw, 0);
            Vector3 throwDir = lookRotation * Vector3.forward;

            Runner.Spawn(card.ProjectilePrefab, spawnPos, Quaternion.identity, Object.InputAuthority, (runner, obj) => 
            {
                if (obj.TryGetComponent(out EmojiProjectile projectile))
                {
                    projectile.Initialize(card.ID, throwDir, recoveryCount, m_throwForce, m_throwUpwardForce);
                }

                var pickup = obj.GetComponentInChildren<ItemPickup>(true);
                if (pickup != null)
                {
                    pickup.SetItemID(card.ID);
                    pickup.RecoveryCount = recoveryCount;
                }
            });
        }

        private void Internal_UpdateHeldObjectPosition()
        {
            if (!m_heldObjectId.IsValid || !Runner.IsServer) return;

            if (Runner.TryFindObject(m_heldObjectId, out var no))
            {
                if (m_holdPoint != null)
                {
                    no.transform.position = m_holdPoint.position;
                    no.transform.rotation = m_holdPoint.rotation;
                }
            }
        }
        #endregion
    }
}

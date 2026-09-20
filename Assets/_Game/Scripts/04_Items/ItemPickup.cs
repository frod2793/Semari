using Fusion;
using UnityEngine;
using GW_Devpirot.Items;
using GW_Devpirot.Network;
using GW_Devpirot.Projectiles;
using VContainer;

namespace GW_Devpirot.Items
{
    /// <summary>
    /// [설명]: 월드에 배치된 습득 가능한 아이템 오브젝트입니다.
    /// IInteractable 인터페이스를 구현하여 전략 패턴의 구체적인 전략 역할을 수행합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ItemPickup : NetworkBehaviour, IInteractable, IPickable
    {
        #region 에디터 설정
        [Header("아이템 정보 (Item Info)")]
        [SerializeField, Tooltip("[설명]: 기본 아이템 데이터입니다.")]
        private ItemData m_itemData;

        [SerializeField, Tooltip("[설명]: 아이템 수량입니다.")]
        private int m_amount = 1;
        #endregion

        #region 내부 필드
        private int m_pendingItemID = 0;

        /// <summary>
        /// [설명]: VContainer를 통해 주입된 전역 네트워크 매니저입니다.
        /// </summary>
        [Inject]
        public NetworkManager NetworkManagerInjected { get; set; }

        private bool m_isSpawned = false;
        private Rigidbody m_rigidbody;
        private Collider[] m_colliders;
        #endregion

        #region 유니티 생명주기
        public override void Spawned()
        {
            m_isSpawned = true;
            m_rigidbody = GetComponentInParent<Rigidbody>();
            m_colliders = GetComponentsInChildren<Collider>(true);

            if (HasStateAuthority)
            {
                IsPicked = false;
            }

            if (IsPicked)
            {
                CacheAndDisableColliders();
            }
            else
            {
                RestoreColliders();
            }

            // 대기 중인 ID가 있다면 적용
            if (m_pendingItemID != 0)
            {
                ItemID = m_pendingItemID;
                m_pendingItemID = 0;
            }
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            m_isSpawned = false;
        }
        #endregion

        #region 네트워크 프로퍼티
        /// <summary>
        /// [설명]: 네트워크를 통해 동기화되는 아이템의 고유 ID입니다.
        /// </summary>
        [Networked] public int ItemID { get; set; }

        /// <summary>
        /// [설명]: 네트워크를 통해 동기화되는 현재 아이템의 회수 횟수입니다.
        /// </summary>
        [Networked] public int RecoveryCount { get; set; }

        [Networked, OnChangedRender(nameof(OnIsPickedChanged))]
        public bool IsPicked { get; set; }
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 현재 아이템의 데이터를 반환합니다.
        /// ID가 설정된 경우 데이터베이스에서 실시간으로 조회하여 반환합니다.
        /// </summary>
        public ItemData ItemData
        {
            get
            {
                // [Safety]: Spawned() 호출 이후에만 네트워크 변수에 접근 가능합니다.
                if (m_isSpawned && Object != null && Object.IsValid && ItemID != 0 && NetworkManagerInjected != null && NetworkManagerInjected.ItemDatabase != null)
                {
                    return NetworkManagerInjected.ItemDatabase.GetItem(ItemID);
                }

                // [Fix]: 자신의 ID가 유실되었을 경우 상위 투사체로부터 데이터를 가져옵니다.
                var projectile = GetComponentInParent<EmojiProjectile>();
                if (projectile != null && projectile.CardItemID != 0 && NetworkManagerInjected != null && NetworkManagerInjected.ItemDatabase != null)
                {
                    var fallbackData = NetworkManagerInjected.ItemDatabase.GetItem(projectile.CardItemID);
                    return fallbackData;
                }

                // ItemID가 0일 경우 조용히 기본값 반환
                return m_itemData;
            }
        }

        /// <summary>
        /// [설명]: 아이템의 수량을 반환합니다.
        /// </summary>
        public int Amount => m_amount;
        #endregion

        #region IPickable 구현
        private bool m_isGrabLocked = false;
        private bool m_wasKinematicBeforeGrab = false;
        private bool m_wasUseGravityBeforeGrab = false;

        public bool CanPick
        {
            get
            {
                if (Object != null && Object.IsValid && !HasStateAuthority) return false;
                var carryState = GetComponent<CooperativeCarryState>();
                if (carryState == null) carryState = GetComponentInParent<CooperativeCarryState>();
                if (carryState != null)
                {
                    return !carryState.IsFull;
                }
                return !IsPicked && !m_isGrabLocked;
            }
        }

        public void LockForGrab(Transform parent)
        {
            if (Object != null && Object.IsValid && !HasStateAuthority) return;

            var carryState = GetComponent<CooperativeCarryState>();
            if (carryState == null) carryState = GetComponentInParent<CooperativeCarryState>();
            if (carryState != null)
            {
                if (parent != null)
                {
                    var pic = parent.GetComponentInParent<GW_Devpirot.Player.PlayerInteractionController>();
                    if (pic != null && pic.Object != null)
                    {
                        carryState.TryAddCarrier(pic.Object.InputAuthority);
                    }
                }

                if (!carryState.IsCarryActive)
                {
                    return;
                }
            }

            if (m_isGrabLocked || IsPicked) return;

            m_isGrabLocked = true;

            if (m_rigidbody != null)
            {
                m_wasKinematicBeforeGrab = m_rigidbody.isKinematic;
                m_wasUseGravityBeforeGrab = m_rigidbody.useGravity;
            }

            CacheAndDisableColliders();
            OnPickedUp(parent);
        }

        public void ReleaseFromGrab(Vector3 dropPosition)
        {
            if (Object != null && Object.IsValid && !HasStateAuthority) return;
            if (!m_isGrabLocked && !IsPicked) return;

            m_isGrabLocked = false;
            if (transform != null && dropPosition != Vector3.zero)
            {
                transform.position = dropPosition;
            }

            OnDropped(Vector3.zero);

            if (m_rigidbody != null)
            {
                m_rigidbody.isKinematic = m_wasKinematicBeforeGrab;
                m_rigidbody.useGravity = m_wasUseGravityBeforeGrab;
                m_rigidbody.linearVelocity = Vector3.zero;
                m_rigidbody.angularVelocity = Vector3.zero;
            }

            RestoreColliders();
        }

        public void OnPickedUp(Transform parent)
        {
            if (Object != null && Object.IsValid && !HasStateAuthority)
            {
                return;
            }

            var carryState = GetComponent<CooperativeCarryState>();
            if (carryState == null) carryState = GetComponentInParent<CooperativeCarryState>();
            if (carryState != null)
            {
                if (parent != null)
                {
                    var pic = parent.GetComponentInParent<GW_Devpirot.Player.PlayerInteractionController>();
                    if (pic != null && pic.Object != null)
                    {
                        carryState.TryAddCarrier(pic.Object.InputAuthority);
                    }
                }

                if (!carryState.IsCarryActive)
                {
                    return;
                }
            }

            IsPicked = true;
            if (m_rigidbody != null)
            {
                if (!m_rigidbody.isKinematic)
                {
                    m_rigidbody.linearVelocity = Vector3.zero;
                    m_rigidbody.angularVelocity = Vector3.zero;
                }

                m_rigidbody.isKinematic = true;
                m_rigidbody.useGravity = false;
            }

            CacheAndDisableColliders();
        }

        public void OnDropped(Vector3 force, PlayerRef droppingPlayer = default)
        {
            if (Object != null && Object.IsValid && !HasStateAuthority)
            {
                return;
            }

            // 투척과 일반 놓기 모두 동일한 드롭 진입점을 사용하므로 잡기 잠금도 여기서 해제합니다.
            // 그렇지 않으면 투척된 아이템이 계속 CanPick=false로 남아 다시 집을 수 없습니다.
            m_isGrabLocked = false;

            var carryState = GetComponent<CooperativeCarryState>();
            if (carryState == null) carryState = GetComponentInParent<CooperativeCarryState>();
            if (carryState != null)
            {
                if (droppingPlayer != PlayerRef.None)
                {
                    carryState.RemoveCarrier(droppingPlayer);
                }
                else
                {
                    carryState.PruneCarriers(p => Runner != null && Runner.IsRunning && p != PlayerRef.None);
                }
            }

            // Networked properties are unavailable on editor/test objects that have not
            // completed Fusion spawning. Runtime pickups still clear the replicated flag.
            if (Object != null && Object.IsValid)
            {
                IsPicked = false;
            }
            if (m_rigidbody != null)
            {
                m_rigidbody.isKinematic = false;
                m_rigidbody.useGravity = GetComponentInParent<GW_Devpirot.Systems.NetworkObjectGravity>() == null;
                m_rigidbody.linearVelocity = Vector3.zero;
                m_rigidbody.angularVelocity = Vector3.zero;
                m_rigidbody.WakeUp();
                m_rigidbody.AddForce(force, ForceMode.Impulse);
            }

            RestoreColliders();
        }

        private void OnIsPickedChanged()
        {
            if (IsPicked)
            {
                CacheAndDisableColliders();
            }
            else
            {
                RestoreColliders();
            }
        }

        private bool m_isSnapshotActive = false;
        private bool[] m_cachedColliderStates;

        private void CacheAndDisableColliders()
        {
            if (m_isSnapshotActive) return;
            m_isSnapshotActive = true;

            if (m_colliders == null || m_colliders.Length == 0)
            {
                m_colliders = GetComponentsInChildren<Collider>(true);
            }

            if (m_cachedColliderStates == null || m_cachedColliderStates.Length != m_colliders.Length)
            {
                m_cachedColliderStates = new bool[m_colliders.Length];
            }

            for (int index = 0; index < m_colliders.Length; index++)
            {
                if (m_colliders[index] != null)
                {
                    m_cachedColliderStates[index] = m_colliders[index].enabled;
                    m_colliders[index].enabled = false;
                }
            }
        }

        private void RestoreColliders()
        {
            if (!m_isSnapshotActive) return;
            m_isSnapshotActive = false;

            if (m_colliders == null)
            {
                m_colliders = GetComponentsInChildren<Collider>(true);
            }

            if (m_cachedColliderStates != null)
            {
                for (int index = 0; index < m_colliders.Length; index++)
                {
                    if (m_colliders[index] != null && index < m_cachedColliderStates.Length)
                    {
                        m_colliders[index].enabled = m_cachedColliderStates[index];
                    }
                }
            }
        }
        #endregion

        #region IInteractable 구현
        /// <summary>
        /// [설명]: 인터페이스 규격에 따른 상호작용 실행 메서드입니다.
        /// 내부적으로 서버 권위적 RPC를 호출합니다.
        /// </summary>
        public void Interact(NetworkRunner runner, PlayerRef player)
        {
            if (!CanInteract())
            {
                Debug.LogWarning($"[ItemPickup] CanInteract 실패: Object={gameObject.name}");
                return;
            }

            // RPC를 통한 서버 권위적 수집 처리
            RPC_Collect(player);
        }

        /// <summary>
        /// [설명]: UI 표시용 안내 텍스트를 반환합니다.
        /// 이모지 카드는 전용 자동 근접 수집 경로를 사용하므로 수동 상호작용 프롬프트를 표시하지 않습니다.
        /// </summary>
        public string GetInteractText()
        {
            if (ItemData is EmojiCardData || m_itemData is EmojiCardData)
            {
                return string.Empty;
            }

            string itemName = (ItemData != null) ? ItemData.ItemName : "알 수 없는 아이템";
            return $"[E] {itemName} 손에 들기";
        }

        /// <summary>
        /// [설명]: 객체 및 아이템 유효성을 확인합니다.
        /// 이모지 카드는 수동 E 키 상호작용을 차단하고 전용 근접 자동 수집 경로만 적용합니다.
        /// </summary>
        public bool CanInteract()
        {
            if (ItemData is EmojiCardData || m_itemData is EmojiCardData)
            {
                return false;
            }

            bool isValid = Object != null && Object.IsValid;
            if (!isValid)
            {
                Debug.LogWarning($"[ItemPickup] {gameObject.name} 상호작용 불가: NetworkObject 유효하지 않음 (Object={Object}, IsValid={(Object != null ? Object.IsValid : "N/A")})");
            }
            return isValid && !IsPicked;
        }
        #endregion

        #region 공개 메서드
        public void SetItemID(int id)
        {
            if (m_isSpawned)
            {
                ItemID = id;
            }
            else
            {
                // [Safety]: 아직 Spawned 이전이라면 임시 보관 후 Spawned에서 적용
                m_pendingItemID = id;
            }
        }

        /// <summary>
        /// [기능]: 로컬 장착 모델을 포함한 아이템 인스턴스에 실제 아이템 데이터와 ID를 함께 설정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 네트워크 Spawn 전 손 장착 모델도 선택된 이모지 데이터를 표시하도록 추가했습니다.
        /// </summary>
        /// <param name="itemData">인스턴스에 적용할 아이템 데이터입니다.</param>
        public void SetItemData(ItemData itemData)
        {
            m_itemData = itemData;
            SetItemID(itemData != null ? itemData.ID : 0);
        }
        #endregion

        #region 네트워크 로직 (RPC)
        /// <summary>
        /// [설명]: 아이템을 수집하고 월드에서 제거하기 위한 서버 권위적 RPC입니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 프리팹 분할에 따른 GetComponentInChildren 기반의 인벤토리 탐색 방식 적용
        /// </summary>
        public void RPC_Collect(PlayerRef sourcePlayer)
        {
            if (!HasStateAuthority)
            {
                return;
            }

            var targetData = ItemData;
            if (!(targetData is EmojiCardData))
            {
                return;
            }

            bool shouldDespawn = false;
            bool wasAddedToHotbar = false;
            // 1. 발신자(플레이어) 식별
            var playerObj = Runner.GetPlayerObject(sourcePlayer);
            if (playerObj != null)
            {
                var inventory = playerObj.GetComponentInChildren<GW_Devpirot.Player.PlayerInventory>();
                if (inventory != null)
                {
                    // 2. 최종 아이템 ID 및 데이터 확정
                    int finalID = (targetData != null) ? targetData.ID : ItemID;

                    if (finalID != 0)
                    {
                        // 3. 이모지 카드는 표면 부착 시 누적된 횟수를 그대로 보존합니다.
                        int attachmentCount = RecoveryCount;
                        var projectile = GetComponentInParent<EmojiProjectile>();
                        if (projectile != null)
                        {
                            attachmentCount = projectile.RecoveryCount;
                        }

                        wasAddedToHotbar = inventory.Internal_TryAddItem(finalID, m_amount, attachmentCount);
                        shouldDespawn = wasAddedToHotbar;
                    }
                    else
                    {
                        Debug.LogError($"[ItemPickup] ItemID가 0입니다. 지급 불가: Object={gameObject.name}, ItemDataID={(targetData != null ? targetData.ID : 0)}, NetworkItemID={ItemID}");
                    }
                }
                else
                {
                    Debug.LogWarning($"[ItemPickup] 플레이어 오브젝트에서 PlayerInventory를 찾지 못함: PlayerRef={sourcePlayer}");
                }
            }
            else
            {
                Debug.LogWarning($"[ItemPickup] 수집 주체를 찾지 못함: PlayerRef={sourcePlayer}. PlayerSpawner 확인 필요.");
            }

            // 4. 실제 지급 성공 또는 회수 한도 초과 시에만 월드에서 제거
            if (shouldDespawn && Object != null && Object.IsValid)
            {
                Runner.Despawn(Object);
            }
        }

        #endregion
    }
}

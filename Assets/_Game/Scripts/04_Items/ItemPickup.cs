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
    public class ItemPickup : NetworkBehaviour, IInteractable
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
        [Inject] private NetworkManager m_networkManagerInjected;

        private bool m_isSpawned = false;

        /// <summary>
        /// [설명]: 필요한 의존성을 확보합니다. 주입이 실패했을 경우 폴백으로 직접 찾아냅니다.
        /// </summary>
        private void EnsureDependencies()
        {
            if (m_networkManagerInjected == null)
            {
                m_networkManagerInjected = FindFirstObjectByType<NetworkManager>();
                if (m_networkManagerInjected != null)
                {
                    Debug.Log($"[ItemPickup] NetworkManager 수동 할당 성공 (DI 폴백) - Object: {gameObject.name}");
                }
            }
        }
        #endregion

        #region 유니티 생명주기
        public override void Spawned()
        {
            m_isSpawned = true;
            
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
                EnsureDependencies();

                // [Safety]: Spawned() 호출 이후에만 네트워크 변수에 접근 가능합니다.
                if (m_isSpawned && Object != null && Object.IsValid && ItemID != 0 && m_networkManagerInjected != null && m_networkManagerInjected.ItemDatabase != null)
                {
                    return m_networkManagerInjected.ItemDatabase.GetItem(ItemID);
                }

                // [Fix]: 자신의 ID가 유실되었을 경우 상위 투사체로부터 데이터를 가져옵니다.
                var projectile = GetComponentInParent<EmojiProjectile>();
                if (projectile != null && projectile.CardItemID != 0 && m_networkManagerInjected != null && m_networkManagerInjected.ItemDatabase != null)
                {
                    var fallbackData = m_networkManagerInjected.ItemDatabase.GetItem(projectile.CardItemID);
                    if (fallbackData != null)
                    {
                        Debug.Log($"[ItemPickup] 아이템 데이터 폴백 성공: 상위 투사체로부터 ID={projectile.CardItemID} 획득");
                    }
                    return fallbackData;
                }

                if (m_isSpawned && ItemID == 0 && Time.frameCount % 300 == 0) // 로그 빈도 줄임
                    Debug.LogWarning($"[ItemPickup] ItemData 요청됨 - ItemID는 0입니다. (Object: {gameObject.name})");

                return m_itemData;
            }
        }

        /// <summary>
        /// [설명]: 아이템의 수량을 반환합니다.
        /// </summary>
        public int Amount => m_amount;
        #endregion

        #region IInteractable 구현
        /// <summary>
        /// [설명]: 인터페이스 규격에 따른 상호작용 실행 메서드입니다.
        /// 내부적으로 서버 권위적 RPC를 호출합니다.
        /// </summary>
        public void Interact(NetworkRunner runner, PlayerRef player)
        {
            Debug.Log($"[ItemPickup] 상호작용 호출됨: 플레이어={player}, 오브젝트={gameObject.name}");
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
        /// </summary>
        public string GetInteractText()
        {
            string itemName = (ItemData != null) ? ItemData.ItemName : "알 수 없는 아이템";
            return $"[E] {itemName} 획득";
        }

        /// <summary>
        /// [설명]: 객체 및 아이템 유효성을 확인합니다.
        /// </summary>
        public bool CanInteract()
        {
            return Object != null && Object.IsValid;
        }
        #endregion

        #region 공개 메서드
        public void SetItemID(int id)
        {
            if (m_isSpawned)
            {
                Debug.Log($"[ItemPickup] SetItemID 호출됨: Old={ItemID}, New={id}");
                ItemID = id;
            }
            else
            {
                // [Safety]: 아직 Spawned 이전이라면 임시 보관 후 Spawned에서 적용
                m_pendingItemID = id;
            }
        }

        #endregion

        #region 네트워크 로직 (RPC)
        /// <summary>
        /// [설명]: 아이템을 수집하고 월드에서 제거하기 위한 서버 권위적 RPC입니다.
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_Collect(PlayerRef sourcePlayer)
        {
            Debug.Log($"[ItemPickup] RPC_Collect 서버 수신: 플레이어={sourcePlayer}, 현재ID={ItemID}, 현재회수={RecoveryCount}");

            // 1. 발신자(플레이어) 식별
            var playerObj = Runner.GetPlayerObject(sourcePlayer);
            if (playerObj != null && playerObj.TryGetComponent(out GW_Devpirot.Player.PlayerInventory inventory))
            {
                // 2. 최종 아이템 ID 및 데이터 확정
                var targetData = ItemData;
                int finalID = (targetData != null) ? targetData.ID : ItemID;

                if (finalID != 0)
                {
                    // 3. 회수 가능 횟수 체크 (이모지 카드인 경우)
                    if (targetData is EmojiCardData emojiCard && emojiCard.MaxRecoveryCount > 0)
                    {
                        // [Fix]: RecoveryCount 폴백 적용 (자신의 값이 0이고 투사체 부모가 있다면 참조)
                        int currentRecovery = RecoveryCount;
                        if (currentRecovery == 0)
                        {
                            var projectile = GetComponentInParent<EmojiProjectile>();
                            if (projectile != null) currentRecovery = projectile.RecoveryCount;
                        }

                        int nextRecoveryCount = currentRecovery + 1;
                        if (nextRecoveryCount > emojiCard.MaxRecoveryCount)
                        {
                            Debug.Log($"[ItemPickup] 회수 횟수 초과로 아이템 파괴: Item={emojiCard.ItemName}, Count={nextRecoveryCount}/{emojiCard.MaxRecoveryCount}");
                            // 인벤토리에 지급하지 않고 통과 (나중에 Despawn됨)
                        }
                        else
                        {
                            Debug.Log($"[ItemPickup] 인벤토리에 아이템 지급 요청 (RPC): ItemID={finalID}, Recovery={nextRecoveryCount}/{emojiCard.MaxRecoveryCount}");
                            inventory.RPC_TryAddItem(finalID, m_amount, nextRecoveryCount);
                        }
                    }
                    else
                    {
                        Debug.Log($"[ItemPickup] 인벤토리에 일반 아이템 지급 요청 (RPC): ItemID={finalID}, Amount={m_amount}");
                        inventory.RPC_TryAddItem(finalID, m_amount, RecoveryCount);
                    }
                }
                else
                {
                    Debug.LogError($"[ItemPickup] ItemID가 0입니다. 지급 불가: Object={gameObject.name}, ItemDataID={(targetData != null ? targetData.ID : 0)}, NetworkItemID={ItemID}");
                }
            }
            else
            {
                Debug.LogWarning($"[ItemPickup] 수집 주체를 찾지 못함: PlayerRef={sourcePlayer}. PlayerSpawner 확인 필요.");
            }

            // 4. 월드에서 제거
            if (Object != null && Object.IsValid)
            {
                Runner.Despawn(Object);
            }
        }
        #endregion
    }
}

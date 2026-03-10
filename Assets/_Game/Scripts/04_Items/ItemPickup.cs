using Fusion;
using UnityEngine;
using GW_Devpirot.Items;
using GW_Devpirot.Network;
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
        [Inject] private NetworkManager m_networkManagerInjected;
        #endregion

        #region 네트워크 프로퍼티
        /// <summary>
        /// [설명]: 네트워크를 통해 동기화되는 아이템의 고유 ID입니다.
        /// </summary>
        [Networked] public int ItemID { get; set; }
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
                if (Object != null && Object.IsValid && ItemID != 0 && m_networkManagerInjected != null && m_networkManagerInjected.ItemDatabase != null)
                {
                    return m_networkManagerInjected.ItemDatabase.GetItem(ItemID);
                }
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
            Debug.Log($"[ItemPickup] Interact 호출됨: Player={player}, Object={gameObject.name}");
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
        /// <summary>
        /// [설명]: 런타임에 동적으로 아이템 ID를 할당합니다.
        /// </summary>
        /// <param name="id">할당할 아이템 ID</param>
        public void SetItemID(int id)
        {
            ItemID = id;
        }

        #endregion

        #region 네트워크 로직 (RPC)
        /// <summary>
        /// [설명]: 아이템을 수집하고 월드에서 제거하기 위한 서버 권위적 RPC입니다.
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_Collect(PlayerRef sourcePlayer)
        {
            Debug.Log($"[ItemPickup] RPC_Collect 서버 수신: Player={sourcePlayer}");

            // 1. 발신자(플레이어) 식별
            var playerObj = Runner.GetPlayerObject(sourcePlayer);
            if (playerObj != null && playerObj.TryGetComponent(out GW_Devpirot.Player.PlayerInventory inventory))
            {
                // 2. 최종 아이템 ID 확정
                int finalID = (ItemData != null) ? ItemData.ID : ItemID;

                if (finalID != 0)
                {
                    Debug.Log($"[ItemPickup] 인벤토리에 아이템 지급 시도: ItemID={finalID}, Amount={m_amount}, PlayerObj={playerObj.name}");
                    // 3. 인벤토리에 지급
                    inventory.Internal_AddItem(finalID, m_amount);
                }
                else
                {
                    Debug.LogError($"[ItemPickup] ItemID가 0입니다. 지급 불가: Object={gameObject.name}, ItemDataID={(ItemData != null ? ItemData.ID : 0)}, NetworkItemID={ItemID}");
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

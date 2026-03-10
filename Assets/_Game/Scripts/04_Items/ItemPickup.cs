using Fusion;
using UnityEngine;
using GW_Devpirot.Items;
using GW_Devpirot.Network;

namespace GW_Devpirot.Items
{
    /// <summary>
    /// [기능]: 월드에 배치된 습득 가능한 아이템 오브젝트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class ItemPickup : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("아이템 정보 (Item Info)")]
        [SerializeField, Tooltip("기본 아이템 데이터")]
        private ItemData m_itemData;

        [SerializeField, Tooltip("아이템 수량")]
        private int m_amount = 1;
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 네트워크를 통해 동기화되는 아이템의 고유 ID입니다.
        /// </summary>
        [Networked] public int ItemID { get; set; }

        /// <summary>
        /// [설명]: 현재 아이템의 데이터를 반환합니다. 
        /// ID가 설정된 경우 데이터베이스에서 실시간으로 조회하여 반환합니다.
        /// </summary>
        public ItemData ItemData
        {
            get
            {
                // [Sync]: 네트워크 ID가 있는 경우 우선적으로 데이터베이스에서 조회
                // Fusion 생명주기 확인: Spawned 이후에만 Networked 프로퍼티 접근 가능
                if (Object != null && Object.IsValid && ItemID != 0 && NetworkManager.Instance != null && NetworkManager.Instance.ItemDatabase != null)
                {
                    return NetworkManager.Instance.ItemDatabase.GetItem(ItemID);
                }
                return m_itemData;
            }
        }

        /// <summary>
        /// [설명]: 아이템의 수량을 반환합니다.
        /// </summary>
        public int Amount => m_amount;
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

        /// <summary>
        /// [설명]: 아이템을 수집하고 월드에서 제거하기 위한 RPC 호출입니다.
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_Collect()
        {
            // 서버에서 객체 제거
            string itemName = "Unknown";
            ItemData data = ItemData;
            if (data != null)
            {
                itemName = data.ItemName;
            }

            Debug.Log($"[ItemPickup] 아이템 수집 트리거: {itemName}, ID={ItemID}, Amount={m_amount}");
            
            if (Object != null && Object.IsValid)
            {
                Runner.Despawn(Object);
            }
        }
        #endregion
    }
}

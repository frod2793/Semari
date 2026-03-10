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
    using VContainer;

    public class ItemPickup : NetworkBehaviour
    {
        [Inject] private NetworkManager m_networkManagerInjected;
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
        /// [V27]: 클라이언트 동기화 지연을 100% 차단하기 위해 서버가 직접 호출자를 식별하고 아이템을 지급합니다.
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_Collect(RpcInfo info = default)
        {
            // 1. 발신자(플레이어) 식별
            var playerObj = Runner.GetPlayerObject(info.Source);
            if (playerObj != null && playerObj.TryGetComponent(out GW_Devpirot.Player.PlayerInventory inventory))
            {
                // 2. 서버가 들고 있는 확실한 ItemID를 직접 주입 (클라이언트 0번 전달 이슈 차단)
                // [V30]: ItemID 멤버 대신 ItemData 프로퍼티를 통해 폴백 데이터(m_itemData)까지 포함하여 ID를 가져옵니다.
                int finalID = (ItemData != null) ? ItemData.ID : ItemID;

                if (finalID != 0)
                {
                    inventory.Internal_AddItem(finalID, m_amount);
                    Debug.Log($"[ItemPickup] 서버 권위적 수집 및 지급 완료: Player={info.Source}, ItemID={finalID} (Data: {(ItemData != null ? ItemData.ItemName : "None")})");
                }
                else
                {
                    Debug.LogError($"[ItemPickup] ItemID가 0이어서 지급에 실패했습니다! (Object: {gameObject.name})");
                }
            }

            // 3. 월드에서 제거
            if (Object != null && Object.IsValid)
            {
                Runner.Despawn(Object);
            }
        }
        #endregion
    }
}

using Fusion;
using UnityEngine;
using GW_Devpirot.Items;

namespace GW_Devpirot.Items
{
    /// <summary>
    /// [기능]: 월드에 배치된 습득 가능한 아이템 오브젝트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class ItemPickup : NetworkBehaviour
    {
        [Header("아이템 정보 (Item Info)")]
        [SerializeField] private ItemData m_itemData;
        [SerializeField] private int m_amount = 1;

        public ItemData ItemData => m_itemData;
        public int Amount => m_amount;

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        public void RPC_Collect()
        {
            // 서버에서 객체 제거
            Debug.Log($"[ItemPickup] 아이템 수집 트리거: {m_itemData?.ItemName ?? "Unknown"}, Amount={m_amount}");
            Runner.Despawn(Object);
        }
    }
}

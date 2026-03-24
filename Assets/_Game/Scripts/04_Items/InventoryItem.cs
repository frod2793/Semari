using Fusion;

namespace GW_Devpirot.Items
{
    /// <summary>
    /// [기능]: 네트워크 상에서 동기화될 아이템 인스턴스 정보입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public struct InventoryItem : INetworkStruct
    {
        public int ItemID;
        public int Amount;
        public int RecoveryCount;

        public static InventoryItem Empty => new InventoryItem { ItemID = 0, Amount = 0, RecoveryCount = 0 };
        public bool IsEmpty => ItemID == 0;
    }
}

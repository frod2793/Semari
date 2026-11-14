namespace Semari.Core.Domain
{
    /// <summary>[기능]: E로 실행할 단일 상호작용 종류. [작성자]: 윤승종</summary>
    public enum LevelInteraction { None, Dismount, PickUpKey, OpenDoor, DropKey, SetSign }

    /// <summary>[기능]: 호스트와 HUD가 공유하는 상호작용 선택 규칙. [작성자]: 윤승종</summary>
    public static class InteractionRules
    {
        public const double DebounceSeconds = 0.20;
        public const double RemountDelaySeconds = 0.35;
        /// <summary>[기능]: 가능한 동작 중 하나만 선택한다. [작성자]: 윤승종</summary>
        public static LevelInteraction Choose(bool canDismount, bool canPickUp, bool canOpen, bool canDrop, bool canSetSign = false)
        {
            if (canOpen) { return LevelInteraction.OpenDoor; }
            if (canDismount) { return LevelInteraction.Dismount; }
            if (canPickUp) { return LevelInteraction.PickUpKey; }
            if (canDrop) { return LevelInteraction.DropKey; }
            return canSetSign ? LevelInteraction.SetSign : LevelInteraction.None;
        }
    }

    /// <summary>[기능]: 한 플레이어의 E 연타와 동일 틱 중복을 억제한다. [작성자]: 윤승종</summary>
    public struct InteractionCooldown
    {
        private double m_nextAt;
        /// <summary>[기능]: 유한한 단조 시각에서만 다음 입력을 소비한다. [작성자]: 윤승종</summary>
        public bool TryConsume(double now)
        {
            if (double.IsNaN(now) || double.IsInfinity(now) || now < m_nextAt) { return false; }
            m_nextAt = now + InteractionRules.DebounceSeconds;
            return true;
        }
    }
}

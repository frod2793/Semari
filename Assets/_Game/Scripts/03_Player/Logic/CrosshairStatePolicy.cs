namespace GW_Devpirot.Player.Logic
{
    public enum CrosshairState
    {
        Default,
        Interactable,
        Grabbable,
        BagStorable,
        Blocked
    }

    public static class CrosshairStatePolicy
    {
        public static CrosshairState Resolve(
            bool hasTarget, bool canInteract, bool canGrab, bool canBagStore, bool blocked)
        {
            if (!hasTarget)
            {
                return CrosshairState.Default;
            }

            if (blocked)
            {
                return CrosshairState.Blocked;
            }

            if (canInteract)
            {
                return CrosshairState.Interactable;
            }

            if (canGrab)
            {
                return CrosshairState.Grabbable;
            }

            if (canBagStore)
            {
                return CrosshairState.BagStorable;
            }

            return CrosshairState.Default;
        }
    }
}

namespace GW_Devpirot.Player.Logic
{
    public readonly struct EmojiFireInputDecision
    {
        public int SlotIndex { get; }
        public bool ShouldFire { get; }

        public EmojiFireInputDecision(int slotIndex, bool shouldFire)
        {
            SlotIndex = slotIndex;
            ShouldFire = shouldFire;
        }
    }

    public static class EmojiFireInputPolicy
    {
        public static EmojiFireInputDecision Evaluate(
            int requested, bool throwPressed, bool blocked, int current, int count)
        {
            if (blocked)
            {
                return new EmojiFireInputDecision(current, false);
            }

            bool direct = requested >= 1 && requested <= count;
            int targetIndex = direct ? requested - 1 : current;
            bool shouldFire = direct || throwPressed;

            return new EmojiFireInputDecision(targetIndex, shouldFire);
        }
    }
}

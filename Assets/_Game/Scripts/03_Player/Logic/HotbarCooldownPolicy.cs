using UnityEngine;

namespace GW_Devpirot.Player.Logic
{
    public static class HotbarCooldownPolicy
    {
        public static float ResolveRatio(
            int slotIndex,
            int activeSlotIndex,
            float remainingSeconds,
            float durationSeconds)
        {
            if (slotIndex < 0
                || slotIndex != activeSlotIndex
                || remainingSeconds <= 0f
                || durationSeconds <= 0f)
            {
                return 0f;
            }

            return Mathf.Clamp01(remainingSeconds / durationSeconds);
        }
    }
}

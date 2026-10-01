using UnityEngine;

namespace GW_Devpirot.Player
{
    public static class PlayerGaitLogic
    {
        public static float CalculatePlayback(float speed, float cycleDistance, float cycleDuration)
        {
            if (Mathf.Abs(speed) < 0.01f || cycleDistance <= 0.001f || cycleDuration <= 0.001f) return 1f;
            return Mathf.Abs(speed) * cycleDuration / cycleDistance;
        }
    }
}

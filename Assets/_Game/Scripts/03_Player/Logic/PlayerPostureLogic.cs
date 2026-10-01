using UnityEngine;

namespace GW_Devpirot.Player
{
    public enum PlayerPosture { Standing, Crouching, Sitting, Prone }

    public static class PlayerPostureLogic
    {
        public static PlayerPosture Resolve(PlayerPosture current, bool crouchHeld,
            bool sitPressed, bool pronePressed, bool grounded, bool canRaise)
        {
            if (!grounded) return current;
            PlayerPosture next = current;
            if (pronePressed) next = current == PlayerPosture.Prone ? PlayerPosture.Standing : PlayerPosture.Prone;
            else if (sitPressed) next = current == PlayerPosture.Sitting ? PlayerPosture.Standing : PlayerPosture.Sitting;
            else if (crouchHeld) next = PlayerPosture.Crouching;
            else if (current == PlayerPosture.Crouching) next = PlayerPosture.Standing;
            return Height(next) > Height(current) && !canRaise ? current : next;
        }

        public static float Height(PlayerPosture posture)
        {
            switch (posture)
            {
                case PlayerPosture.Prone: return 0.55f;
                case PlayerPosture.Sitting: return 0.85f;
                case PlayerPosture.Crouching: return 0.9f;
                default: return 1.8f;
            }
        }

        public static float EyeHeight(PlayerPosture posture)
        {
            switch (posture)
            {
                case PlayerPosture.Prone: return 0.38f;
                case PlayerPosture.Sitting: return 0.72f;
                case PlayerPosture.Crouching: return 0.9f;
                default: return 1.6f;
            }
        }
    }
}

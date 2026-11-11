using System;

namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 마우스 시점(yaw·pitch) 누적, 커서 잠금 조건, 1인칭 시선 기준 몸 방향을 계산하는 순수 함수 모음(사양서 v0.1 3·7쪽).
    /// [작성자]: 윤승종
    /// </summary>
    public static class LookRules
    {
        #region 상수 (Constants)
        /// <summary>마우스 감도(픽셀당 도).</summary>
        public const float DefaultSensitivity = 0.1f;
        /// <summary>시점 pitch 하한(도).</summary>
        public const float MinPitch = -80f;
        /// <summary>시점 pitch 상한(도).</summary>
        public const float MaxPitch = 80f;
        /// <summary>입력 held 비트 중 "몸이 시선 yaw를 따른다"(1인칭) 비트. Wire InputHeldFlags.FaceLook과 같은 값이어야 한다.</summary>
        public const byte FaceLookBit = 1 << 4;
        #endregion

        #region 시점 (Look)
        /// <summary>
        /// [기능]: 가로 이동량을 yaw에 더하고 0 이상 360 미만으로 감는다.
        /// [작성자]: 윤승종
        /// </summary>
        public static float ApplyYaw(float yaw, float deltaX, float sensitivity)
        {
            float value = (yaw + deltaX * sensitivity) % 360f;
            return value < 0 ? value + 360f : value;
        }

        /// <summary>
        /// [기능]: 세로 이동량을 pitch에서 빼고(마우스 위 = 위쪽 보기) ±80°로 클램프한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static float ApplyPitch(float pitch, float deltaY, float sensitivity)
        {
            return Math.Max(MinPitch, Math.Min(MaxPitch, pitch - deltaY * sensitivity));
        }

        /// <summary>
        /// [기능]: 잠금 요청·플레이 중·링크 정상·창 포커스가 모두 맞을 때만 커서를 잠근다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool ShouldCapture(bool isRequested, bool isPlaying, bool isSuspended, bool isFocused)
        {
            return isRequested && isPlaying && !isSuspended && isFocused;
        }
        #endregion

        #region 몸 방향 (Body Facing)
        /// <summary>
        /// [기능]: 1인칭(FaceLook 비트)이면 항상 시선 yaw, 아니면 이동 중일 때만 이동 yaw를 몸 방향으로 돌려준다. 돌릴 필요가 없으면 false.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool TryBodyYaw(byte held, bool hasMove, float lookYaw, float moveYaw, out float bodyYaw)
        {
            if ((held & FaceLookBit) != 0) { bodyYaw = lookYaw; return true; }
            bodyYaw = moveYaw;
            return hasMove;
        }
        #endregion
    }
}

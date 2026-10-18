using System;

namespace GW_Devpirot.Network.Voice
{
    /// <summary>[기능]: 카메라 오프셋과 무관한 캐릭터 간 거리 음량 정책입니다. [작성자]: 윤승종</summary>
    public static class VoiceProximityPolicy
    {
        /// <summary>[기능]: near 안에서 최대 음량, far 밖에서 무음, 중간에서 선형 감소를 반환합니다. [작성자]: 윤승종</summary>
        public static float Gain(float distance, float near, float far)
        {
            if (float.IsNaN(distance) || float.IsInfinity(distance) || near < 0f || far <= near) return 0f;
            if (distance <= near) return 1f;
            if (distance >= far) return 0f;
            return Math.Max(0f, Math.Min(1f, (far - distance) / (far - near)));
        }
    }
}

using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 호스트의 낙하 볼륨 안 동물을 탑승 해제 후 스폰으로 복귀시킨다. [작성자]: 윤승종</summary>
    public sealed class RespawnVolume : MonoBehaviour
    {
        [SerializeField] private BoxCollider m_volume;
        public bool IsConfigured => m_volume != null;

        /// <summary>[기능]: 빌더에서 낙하 판정 박스를 지정한다. [작성자]: 윤승종</summary>
        public void Configure(BoxCollider volume) { m_volume = volume; }

        /// <summary>[기능]: 텔레포트·비활성 콜라이더에 영향받지 않도록 현재 Rigidbody 위치를 검사한다. [작성자]: 윤승종</summary>
        public void Process(AnimalMotor[] motors, RiderMount[] mounts)
        {
            if (!IsConfigured) { return; }
            for (int i = 0; i < motors.Length; i++)
            {
                AnimalMotor motor = motors[i];
                if (motor == null || !motor.CanAct) { continue; }
                Vector3 local = m_volume.transform.InverseTransformPoint(motor.Entity.Body.position) - m_volume.center;
                Vector3 half = m_volume.size * 0.5f;
                if (Mathf.Abs(local.x) > half.x || Mathf.Abs(local.y) > half.y || Mathf.Abs(local.z) > half.z) { continue; }
                for (int j = 0; j < mounts.Length; j++) { if (mounts[j] != null) { mounts[j].ReleaseForRespawn(motor); } }
                motor.Respawn();
            }
        }
    }
}

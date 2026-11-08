using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 호스트가 매 물리 틱 출구의 슬롯 마스크를 NonAlloc으로 다시 집계한다. [작성자]: 윤승종</summary>
    public sealed class ExitZone : MonoBehaviour
    {
        [SerializeField] private BoxCollider m_volume;
        private readonly Collider[] m_hits = new Collider[64];
        public bool IsConfigured => m_volume != null;

        /// <summary>[기능]: 빌더에서 출구 박스 볼륨을 지정한다. [작성자]: 윤승종</summary>
        public void Configure(BoxCollider volume) { m_volume = volume; }

        /// <summary>[기능]: 중복 콜라이더를 슬롯 비트로 합치고 탑승자의 실제 위치도 집계한다. [작성자]: 윤승종</summary>
        public byte Collect(AnimalMotor[] motors)
        {
            if (!IsConfigured || motors == null || motors.Length != 3 || motors[0] == null || !motors[0].CanAct) { return 0; }
            Vector3 scale = m_volume.transform.lossyScale;
            Vector3 size = Vector3.Scale(m_volume.size * 0.5f, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            int count = Physics.OverlapBoxNonAlloc(m_volume.transform.TransformPoint(m_volume.center), size, m_hits, m_volume.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            if (count == m_hits.Length) { return 0; }
            byte mask = 0;
            for (int i = 0; i < count; i++)
            {
                if (m_hits[i] == null) { continue; }
                AnimalMotor motor = m_hits[i].GetComponentInParent<AnimalMotor>();
                if (motor != null && motor.Slot >= 0 && motor.Slot < 3 && motors[motor.Slot] == motor) { mask |= (byte)(1 << motor.Slot); }
            }
            for (int i = 0; i < 3; i++)
            {
                AnimalMotor motor = motors[i];
                if (motor == null || !motor.IsRiding) { continue; }
                Vector3 point = m_volume.transform.InverseTransformPoint(motor.Entity.Body.position) - m_volume.center;
                Vector3 half = m_volume.size * 0.5f;
                if (Mathf.Abs(point.x) <= half.x && Mathf.Abs(point.y) <= half.y && Mathf.Abs(point.z) <= half.z) { mask |= (byte)(1 << i); }
            }
            return (byte)(mask & LevelRules.FullSlotMask);
        }
    }
}

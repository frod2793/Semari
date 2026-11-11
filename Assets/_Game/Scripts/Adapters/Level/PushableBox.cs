using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 기본 잠금 상자를 권한 있는 접촉 동물의 미는 입력에만 한 틱 해제한다. [작성자]: 윤승종</summary>
    public sealed class PushableBox : MonoBehaviour
    {
        [SerializeField] private BoxSize m_size = BoxSize.Large;
        [SerializeField] private NetEntity m_entity;
        /// <summary>[기능]: 하중 센서가 MU 질량을 구할 상자 크기. [작성자]: 윤승종</summary>
        public BoxSize Size => m_size;
        public bool IsConfigured => m_entity != null && m_entity.Body != null && LevelRules.IsValidBoxSize(m_size);

        /// <summary>[기능]: 빌더가 상자 크기와 네트워크 엔티티를 연결한다. [작성자]: 윤승종</summary>
        public void Configure(BoxSize size, NetEntity entity) { m_size = size; m_entity = entity; }

        /// <summary>[기능]: 각 호스트 틱의 기본 잠금을 복원한다. [작성자]: 윤승종</summary>
        public void BeginStep() { if (m_entity != null) { m_entity.SetPhysicsLock(true); } }

        /// <summary>[기능]: 접촉·능력·방향·호스트 권위를 모두 만족할 때만 이번 물리 스텝 이동을 허용한다. [작성자]: 윤승종</summary>
        public bool TryPush(AnimalMotor motor, Vector3 direction, float speed, Vector3 contactPoint)
        {
            if (!IsConfigured || !m_entity.IsHost || !motor.CanAct || motor.IsRiding || !LevelRules.CanPush(motor.Traits, m_size)) { return false; }
            Vector3 delta = contactPoint - (motor.Entity.Body.position + Vector3.up * (motor.Height * 0.5f)); delta.y = 0;
            if (delta.sqrMagnitude > (motor.Radius + 0.12f) * (motor.Radius + 0.12f) || Vector3.Dot(direction, delta) <= 0) { return false; }
            m_entity.SetPhysicsLock(false);
            Vector3 velocity = m_entity.Body.linearVelocity;
            velocity.x = direction.x * speed; velocity.z = direction.z * speed;
            m_entity.Body.linearVelocity = velocity;
            return true;
        }
    }
}

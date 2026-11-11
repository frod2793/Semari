using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>
    /// [기능]: 선풍기 구역 안 햄스터를 로컬 +Z 방향으로 민다(사양서 v0.1 6쪽). 선풍기→햄스터 사이에 다른 물체가 있으면 차폐로 보고
    ///         WindRules 속도(노출 6.20 / 차폐 0.80 m/s)를 외부 속도로 준다. UnityEngine.WindZone과 이름 충돌을 피한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class WindTunnel : MonoBehaviour
    {
        #region 직렬화 필드 (Inspector)
        [SerializeField] private Vector3 m_center = new Vector3(0, 0.5f, 3f);
        [SerializeField] private Vector3 m_halfExtents = new Vector3(1f, 0.5f, 3f);
        #endregion

        #region 내부 필드 (Private Fields)
        private readonly RaycastHit[] m_hits = new RaycastHit[16];
        private bool m_isHost;
        #endregion

        public bool IsConfigured => m_halfExtents.x > 0 && m_halfExtents.y > 0 && m_halfExtents.z > 0;

        /// <summary>[기능]: 빌더가 로컬 기준 바람 구역(선풍기 위치가 원점, +Z가 바람 방향)을 지정한다. [작성자]: 윤승종</summary>
        public void Configure(Vector3 center, Vector3 halfExtents) { m_center = center; m_halfExtents = halfExtents; }

        /// <summary>[기능]: 호스트 권위를 설정한다. [작성자]: 윤승종</summary>
        internal void SetAuthority(bool isHost) { m_isHost = isHost; }

        /// <summary>[기능]: 호스트가 구역 안 동물마다 차폐를 판정해 이번 틱 바람 외부 속도를 지정한다. [작성자]: 윤승종</summary>
        internal void HostTick(AnimalMotor[] motors)
        {
            if (!m_isHost || motors == null) { return; }
            for (int i = 0; i < motors.Length; i++)
            {
                AnimalMotor motor = motors[i];
                if (motor == null || !motor.CanAct || motor.IsRiding || !Contains(motor.Entity.Body.position)) { continue; }
                if (WindRules.PushSpeed(motor.Animal, false) <= 0) { continue; }
                float speed = WindRules.PushSpeed(motor.Animal, IsShielded(motor));
                motor.SetExternalVelocity(transform.forward * speed);
            }
        }

        /// <summary>[기능]: 선풍기에서 동물 중심까지 사이에 동물 자신이 아닌 충돌체(강아지·고양이·상자·벽)가 있으면 차폐로 본다. [작성자]: 윤승종</summary>
        private bool IsShielded(AnimalMotor motor)
        {
            Vector3 origin = transform.position;
            Vector3 target = motor.Entity.Body.position + Vector3.up * (motor.Height * 0.5f);
            Vector3 toTarget = target - origin;
            float distance = toTarget.magnitude;
            if (distance < 0.01f) { return false; }
            int count = Physics.RaycastNonAlloc(origin, toTarget / distance, m_hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider hit = m_hits[i].collider;
                if (hit != null && hit.attachedRigidbody != motor.Entity.Body) { return true; }
            }
            return false;
        }

        /// <summary>[기능]: 월드 위치가 로컬 바람 구역 안인지 판정한다. [작성자]: 윤승종</summary>
        private bool Contains(Vector3 world)
        {
            Vector3 local = transform.InverseTransformPoint(world) - m_center;
            return Mathf.Abs(local.x) <= m_halfExtents.x && Mathf.Abs(local.y) <= m_halfExtents.y && Mathf.Abs(local.z) <= m_halfExtents.z;
        }

        /// <summary>[기능]: 바람 구역을 Scene 뷰에 표시한다. [작성자]: 윤승종</summary>
        private void OnDrawGizmosSelected() { Gizmos.matrix = transform.localToWorldMatrix; Gizmos.DrawWireCube(m_center, m_halfExtents * 2); }
    }
}

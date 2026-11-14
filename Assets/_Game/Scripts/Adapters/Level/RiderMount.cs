using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 운반자(강아지·고양이) 위 햄스터 한 마리 탑승·추종·안전 하차를 호스트에서 검증한다. [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 사양서 v0.1 7쪽 — 강아지 운반 허용, E 근접 탑승을 점프 착지 자동 탑승으로 교체</summary>
    public sealed class RiderMount : MonoBehaviour
    {
        [SerializeField] private AnimalMotor m_carrier;
        private readonly Collider[] m_landingHits = new Collider[16];
        private readonly RaycastHit[] m_groundHits = new RaycastHit[16];
        private AnimalMotor m_rider;
        public AnimalMotor Carrier => m_carrier;
        public AnimalMotor Rider => m_rider;
        public bool HasRider => m_rider != null;
        public bool IsConfigured => m_carrier != null && m_carrier.Traits.CanCarryRider;
        /// <summary>자동 탑승 수평 판정의 여유 거리(m). 적용 기본값 Q1·Q13.</summary>
        public const float MountReachMargin = 0.05f;

        /// <summary>[기능]: 빌더가 운반자 소유자를 연결한다. [작성자]: 윤승종</summary>
        public void Configure(AnimalMotor carrier) { m_carrier = carrier; }

        /// <summary>[기능]: 거리 검사 없이 미탑승 햄스터만 태우며 연쇄 탑승을 거절한다. 자동 탑승과 스모크 검증이 사용한다. [작성자]: 윤승종
        /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 근접 거리 검사를 TryAutoBoard로 이동, 운반자에 운반 상태 통지</summary>
        public bool TryBoard(AnimalMotor rider)
        {
            if (!IsConfigured || rider == null || !m_carrier.CanAct || !rider.CanAct || rider.IsRiding || HasRider || !rider.CanRemount ||
                !LevelRules.CanBoard(m_carrier.Traits, rider.Traits, false, HasRider)) { return false; }
            m_rider = rider;
            m_rider.SetRiding(true);
            m_carrier.SetCarrying(true);
            Follow();
            return true;
        }

        /// <summary>[기능]: 하강 중 운반자 캡슐 범위에 들어온 탑승자를 Core 자동 탑승 규칙으로 검증해 태운다. [작성자]: 윤승종</summary>
        public bool TryAutoBoard(AnimalMotor rider)
        {
            if (!IsConfigured || rider == null || rider == m_carrier || !m_carrier.CanAct || !rider.CanAct || rider.IsRiding) { return false; }
            Vector3 carrierFoot = m_carrier.Entity.Body.position, riderFoot = rider.Entity.Body.position;
            float dx = riderFoot.x - carrierFoot.x, dz = riderFoot.z - carrierFoot.z;
            float reach = m_carrier.Radius + rider.Radius + MountReachMargin;
            if (!LevelRules.CanAutoMount(m_carrier.Traits, rider.Traits, HasRider, m_carrier.IsGrounded, rider.Entity.Body.linearVelocity.y,
                riderFoot.y - carrierFoot.y, Mathf.Sqrt(dx * dx + dz * dz), reach)) { return false; }
            return TryBoard(rider);
        }

        /// <summary>[기능]: 호스트 물리 스텝 전후에 탑승 지점을 추종한다. [작성자]: 윤승종</summary>
        public void Follow()
        {
            if (!HasRider || !m_carrier.CanAct) { return; }
            Rigidbody body = m_carrier.Entity.Body;
            m_rider.Entity.Body.position = body.position + body.rotation * m_carrier.MountOffset;
            m_rider.Entity.Body.rotation = body.rotation;
        }

        /// <summary>[기능]: 호스트 렌더 프레임에서 탑승자 Transform을 보간된 운반자 Transform 위 탑승 지점에 맞춘다. 운반자만 Rigidbody 보간을 받아 탑승자가 뒤처져 보이는 것을 막는다. [작성자]: 윤승종</summary>
        internal void SnapVisual()
        {
            if (!HasRider || m_carrier == null || !m_carrier.Entity.IsHost) { return; }
            Transform carrier = m_carrier.transform;
            m_rider.transform.SetPositionAndRotation(carrier.position + carrier.rotation * m_carrier.MountOffset, carrier.rotation);
        }

        /// <summary>[기능]: 고양이 또는 탑승자 요청만 안전 착지 위치가 있을 때 하차시킨다. [작성자]: 윤승종</summary>
        public bool TryDismount(AnimalMotor requester)
        {
            if (!HasRider || !m_carrier.CanAct || requester == null || !requester.CanAct || (requester != m_carrier && requester != m_rider)) { return false; }
            for (int i = 0; i < 4; i++)
            {
                Vector3 direction = i == 0 ? Vector3.right : i == 1 ? Vector3.left : i == 2 ? Vector3.forward : Vector3.back;
                Vector3 candidate = m_carrier.Entity.Body.position + m_carrier.Entity.Body.rotation * direction * (m_carrier.Radius + m_rider.Radius + 0.2f);
                if (!TryLanding(candidate, out Vector3 landing)) { continue; }
                AnimalMotor rider = m_rider;
                m_rider = null;
                rider.DelayRemount();
                m_carrier.SetCarrying(false);
                rider.SetRiding(false);
                rider.Entity.Teleport(landing, m_carrier.Entity.Body.rotation);
                return true;
            }
            return false;
        }

        /// <summary>[기능]: 지면과 빈 캡슐을 모두 확인해 벽 속 하차를 막는다. [작성자]: 윤승종</summary>
        private bool TryLanding(Vector3 candidate, out Vector3 landing)
        {
            landing = candidate;
            int groundCount = Physics.RaycastNonAlloc(candidate + Vector3.up * 1.5f, Vector3.down, m_groundHits, 3, ~0, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            bool hasGround = false;
            for (int i = 0; i < groundCount; i++)
            {
                RaycastHit hit = m_groundHits[i];
                if (hit.collider == null || hit.collider.attachedRigidbody == m_carrier.Entity.Body || hit.collider.attachedRigidbody == m_rider.Entity.Body || hit.normal.y < 0.5f || hit.distance >= nearest) { continue; }
                nearest = hit.distance; landing = hit.point + Vector3.up * 0.03f; hasGround = true;
            }
            if (!hasGround || groundCount == m_groundHits.Length) { return false; }
            float radius = m_rider.Radius;
            int count = Physics.OverlapCapsuleNonAlloc(landing + Vector3.up * radius, landing + Vector3.up * (m_rider.Height - radius), radius * 0.95f, m_landingHits, ~0, QueryTriggerInteraction.Ignore);
            if (count == m_landingHits.Length) { return false; }
            for (int i = 0; i < count; i++)
            {
                if (m_landingHits[i] != null && m_landingHits[i].attachedRigidbody != m_rider.Entity.Body) { return false; }
            }
            return true;
        }

        /// <summary>[기능]: 낙하 시 탑승을 해제하고 햄스터도 자기 스폰 지점으로 복귀시킨다. [작성자]: 윤승종</summary>
        public void ReleaseForRespawn(AnimalMotor falling)
        {
            if (!HasRider || !m_carrier.CanAct || (falling != m_carrier && falling != m_rider)) { return; }
            AnimalMotor rider = m_rider; m_rider = null;
            m_carrier.SetCarrying(false);
            rider.SetRiding(false); rider.Respawn();
        }

        /// <summary>[기능]: 클라이언트는 복제된 탑승 표시만 적용하고 권위 판정을 수행하지 않는다. [작성자]: 윤승종</summary>
        internal void ApplyReplicatedRider(AnimalMotor rider)
        {
            if (m_carrier == null || m_carrier.Entity.IsHost || m_rider == rider) { return; }
            if (m_rider != null) { m_rider.SetRiding(false); }
            m_rider = rider;
            m_carrier.SetCarrying(m_rider != null);
            if (m_rider != null) { m_rider.SetRiding(true); }
        }
    }
}

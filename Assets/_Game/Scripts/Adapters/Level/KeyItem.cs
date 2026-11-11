using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 호스트 검증으로 동물 한 마리에게 열쇠를 배정·회수하고 월드·볼주머니 표시를 반영한다. [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 사양서 v0.1 7쪽 — E로 놓기(TryDrop), 폭 0.22 m 이하일 때만 볼 표시</summary>
    public sealed class KeyItem : MonoBehaviour
    {
        [SerializeField] private GameObject m_worldVisual;
        [SerializeField] private Transform m_interactionPoint;
        [SerializeField, Min(0.01f)] private float m_width = 0.10f;
        /// <summary>놓을 때 동물 반지름에 더하는 전방 거리(m).</summary>
        private const float DropForward = 0.2f;
        /// <summary>놓은 열쇠 기준점의 발 높이 위 높이(m). Level01 배치(바닥 + 0.15)와 같다.</summary>
        private const float DropHeight = 0.15f;
        private NetEntity m_entity;
        private readonly RaycastHit[] m_dropHits = new RaycastHit[16];
        private readonly Collider[] m_dropOverlaps = new Collider[16];
        private bool m_isHost;
        private AnimalMotor m_holder;
        public int HolderActor { get; private set; }
        public Vector3 Position => m_interactionPoint != null ? m_interactionPoint.position : transform.position;
        public bool IsConfigured => m_worldVisual != null;

        /// <summary>[기능]: 빌더가 열쇠 표시와 상호작용 지점을 지정한다. [작성자]: 윤승종</summary>
        public void Configure(GameObject worldVisual, Transform interactionPoint) { m_worldVisual = worldVisual; m_interactionPoint = interactionPoint; }

        /// <summary>[기능]: 레벨 권위 모드를 지정한다. [작성자]: 윤승종</summary>
        internal void SetAuthority(bool isHost) { m_isHost = isHost; }

        /// <summary>[기능]: 열쇠가 바닥에 있고 요청자가 근처에서 플레이 중일 때만 획득한다. [작성자]: 윤승종</summary>
        public bool TryPickUp(AnimalMotor motor)
        {
            if (!m_isHost || motor == null || !motor.CanAct || HolderActor != 0 || (motor.Entity.Body.position - Position).sqrMagnitude > InteractionResolver.RangeSquared || !LevelRules.CanPickUpKey(motor.Traits, false)) { return false; }
            SetHolder(motor.OwnerActor, motor);
            return true;
        }

        /// <summary>[기능]: 보유자만 전방(반지름 + 0.2 m) 바닥에 열쇠를 놓고, 막히면 발밑으로, 그것도 막히면 실패한다. 위치는 열쇠 엔티티 스냅숏으로 복제된다. [작성자]: 윤승종</summary>
        public bool TryDrop(AnimalMotor motor)
        {
            if (!m_isHost || motor == null || !motor.CanAct || HolderActor <= 0 || HolderActor != motor.OwnerActor) { return false; }
            Rigidbody body = motor.Entity.Body;
            Vector3 forward = body.rotation * Vector3.forward; forward.y = 0;
            if (forward.sqrMagnitude < 0.0001f) { forward = Vector3.forward; }
            Vector3 origin = body.position + Vector3.up * DropHeight;
            Vector3 front = body.position + forward.normalized * (motor.Radius + DropForward);
            if (!TryFindDropPoint(origin, front, out Vector3 point) && !TryFindDropPoint(origin, body.position, out point)) { return false; }
            if (m_entity == null) { m_entity = GetComponent<NetEntity>(); }
            if (m_entity != null) { m_entity.Teleport(point, transform.rotation); }
            transform.position = point;
            SetHolder(0, null);
            return true;
        }

        /// <summary>[기능]: 보유자에서 후보까지 벽이 없고, 후보 아래 걸을 수 있는 바닥이 있으며, 열쇠 크기 공간이 비어 있으면 놓을 위치를 구한다. 동물 콜라이더는 무시한다. [작성자]: 윤승종</summary>
        private bool TryFindDropPoint(Vector3 origin, Vector3 candidate, out Vector3 point)
        {
            point = candidate;
            Vector3 toCandidate = candidate + Vector3.up * DropHeight - origin;
            float distance = toCandidate.magnitude;
            if (distance > 0.001f)
            {
                int wallCount = Physics.RaycastNonAlloc(origin, toCandidate / distance, m_dropHits, distance, ~0, QueryTriggerInteraction.Ignore);
                if (wallCount == m_dropHits.Length) { return false; }
                for (int i = 0; i < wallCount; i++) { if (!IsAnimal(m_dropHits[i].collider)) { return false; } }
            }
            int groundCount = Physics.RaycastNonAlloc(candidate + Vector3.up * 1f, Vector3.down, m_dropHits, 2f, ~0, QueryTriggerInteraction.Ignore);
            if (groundCount == m_dropHits.Length) { return false; }
            float nearest = float.MaxValue; bool hasGround = false;
            for (int i = 0; i < groundCount; i++)
            {
                RaycastHit hit = m_dropHits[i];
                if (IsAnimal(hit.collider) || hit.distance >= nearest) { continue; }
                nearest = hit.distance; hasGround = AnimalMotion.IsWalkable(hit.normal.y, AnimalMotion.MaxSlopeDegrees); point = hit.point + Vector3.up * DropHeight;
            }
            if (!hasGround) { return false; }
            int overlapCount = Physics.OverlapSphereNonAlloc(point, m_width * 0.5f, m_dropOverlaps, ~0, QueryTriggerInteraction.Ignore);
            if (overlapCount == m_dropOverlaps.Length) { return false; }
            for (int i = 0; i < overlapCount; i++) { if (!IsAnimal(m_dropOverlaps[i])) { return false; } }
            return true;
        }

        /// <summary>[기능]: 동물(보유자·운반자 포함) 콜라이더인지 판정한다. E 입력 때만 호출되어 매 틱 비용은 없다. [작성자]: 윤승종</summary>
        private static bool IsAnimal(Collider collider) { return collider == null || collider.GetComponentInParent<AnimalMotor>() != null; }

        /// <summary>[기능]: 문을 연 보유자의 열쇠를 한 번 소모한다. [작성자]: 윤승종</summary>
        internal bool Consume(int actor)
        {
            if (!m_isHost || actor <= 0 || HolderActor != actor) { return false; }
            SetHolder(-1, null);
            return true;
        }

        /// <summary>[기능]: 복제된 보유자·소모 상태를 클라이언트 표시로 적용한다. [작성자]: 윤승종</summary>
        internal void ApplyReplicated(int actor, AnimalMotor holder)
        {
            if (!m_isHost) { SetHolder(actor, holder); }
        }

        /// <summary>[기능]: 월드 표시와 이전·현재 햄스터 볼주머니를 함께 갱신한다. [작성자]: 윤승종</summary>
        private void SetHolder(int actor, AnimalMotor holder)
        {
            if (m_holder != null) { m_holder.SetPouchVisible(false); }
            HolderActor = actor; m_holder = holder;
            if (m_worldVisual != null) { m_worldVisual.SetActive(actor == 0); }
            if (m_holder != null) { m_holder.SetPouchVisible(LoadRules.FitsPouch(m_width)); }
        }
    }
}

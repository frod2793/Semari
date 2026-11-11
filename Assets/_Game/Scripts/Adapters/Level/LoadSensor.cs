using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>
    /// [기능]: 상판 위 상자 영역 안의 안정 접촉 하중(MU)을 호스트에서 합산한다(사양서 v0.1 5쪽).
    ///         접지 중인 동물은 자기 MU + 탑승 햄스터 MU, 상자는 크기별 MU. 공중을 지나는 동물은 제외한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LoadSensor : MonoBehaviour
    {
        #region 직렬화 필드 (Inspector)
        [SerializeField] private Vector3 m_center = new Vector3(0, 0.6f, 0);
        [SerializeField] private Vector3 m_halfExtents = new Vector3(0.75f, 0.6f, 0.75f);
        #endregion

        #region 내부 필드 (Private Fields)
        private readonly Collider[] m_hits = new Collider[32];
        private readonly AnimalMotor[] m_countedAnimals = new AnimalMotor[3];
        private readonly PushableBox[] m_countedBoxes = new PushableBox[8];
        #endregion

        /// <summary>[기능]: 빌더가 로컬 기준 측정 영역을 지정한다. [작성자]: 윤승종</summary>
        public void Configure(Vector3 center, Vector3 halfExtents) { m_center = center; m_halfExtents = halfExtents; }

        /// <summary>[기능]: 현재 물리 상태에서 영역 안 안정 하중(MU)을 합산한다. 고정 버퍼만 써 할당이 없다. [작성자]: 윤승종</summary>
        public float Measure()
        {
            // ponytail: 콜라이더마다 GetComponentInParent를 호출한다. 센서·접촉 수가 늘어 비용이 보이면 콜라이더→엔티티 캐시로 바꾼다.
            int count = Physics.OverlapBoxNonAlloc(transform.TransformPoint(m_center), m_halfExtents, m_hits, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            int animals = 0, boxes = 0;
            float load = 0;
            for (int i = 0; i < count; i++)
            {
                Collider hit = m_hits[i];
                if (hit == null) { continue; }
                AnimalMotor motor = hit.GetComponentInParent<AnimalMotor>();
                if (motor != null)
                {
                    if (motor.IsRiding || !motor.IsGrounded || Contains(m_countedAnimals, animals, motor) || animals >= m_countedAnimals.Length) { continue; }
                    m_countedAnimals[animals++] = motor;
                    RiderMount mount = motor.IsCarrying ? motor.GetComponent<RiderMount>() : null;
                    bool hasRider = mount != null && mount.Rider != null;
                    load += LoadRules.CarriedLoad(motor.Traits, hasRider, hasRider ? mount.Rider.Traits : default);
                    continue;
                }
                PushableBox box = hit.GetComponentInParent<PushableBox>();
                if (box == null || !box.IsConfigured || Contains(m_countedBoxes, boxes, box) || boxes >= m_countedBoxes.Length) { continue; }
                m_countedBoxes[boxes++] = box;
                load += LoadRules.BoxMass(box.Size);
            }
            for (int i = 0; i < animals; i++) { m_countedAnimals[i] = null; }
            for (int i = 0; i < boxes; i++) { m_countedBoxes[i] = null; }
            return load;
        }

        /// <summary>[기능]: 고정 배열 앞부분에 이미 합산한 대상인지 확인한다. [작성자]: 윤승종</summary>
        private static bool Contains<T>(T[] items, int count, T item) where T : class
        {
            for (int i = 0; i < count; i++) { if (ReferenceEquals(items[i], item)) { return true; } }
            return false;
        }

        /// <summary>[기능]: 측정 영역을 Scene 뷰에 표시한다. [작성자]: 윤승종</summary>
        private void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(m_center, m_halfExtents * 2);
        }
    }
}

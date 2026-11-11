using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 고양이 야간 시야가 작동하는 관찰대 영역(로컬 상자, 스케일 없는 오브젝트 기준)을 정의한다(사양서 v0.1 7쪽). [작성자]: 윤승종</summary>
    public sealed class NightLookout : MonoBehaviour
    {
        [SerializeField] private Vector3 m_center = new Vector3(0, 1.2f, 0);
        [SerializeField] private Vector3 m_halfExtents = new Vector3(1f, 0.4f, 1f);

        /// <summary>[기능]: 빌더가 관찰대 영역을 지정한다. [작성자]: 윤승종</summary>
        public void Configure(Vector3 center, Vector3 halfExtents) { m_center = center; m_halfExtents = halfExtents; }

        /// <summary>[기능]: 월드 위치(동물 발)가 관찰대 영역 안인지 판정한다. [작성자]: 윤승종</summary>
        public bool Contains(Vector3 world)
        {
            Vector3 local = transform.InverseTransformPoint(world) - m_center;
            return Mathf.Abs(local.x) <= m_halfExtents.x && Mathf.Abs(local.y) <= m_halfExtents.y && Mathf.Abs(local.z) <= m_halfExtents.z;
        }

        /// <summary>[기능]: 관찰대 영역을 Scene 뷰에 표시한다. [작성자]: 윤승종</summary>
        private void OnDrawGizmosSelected() { Gizmos.matrix = transform.localToWorldMatrix; Gizmos.DrawWireCube(m_center, m_halfExtents * 2); }
    }
}

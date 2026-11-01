using Semari.Adapters.Input;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 로컬 슬롯 동물을 추가 패키지 없이 단순 3인칭으로 추종한다. [작성자]: 윤승종</summary>
    public sealed class LocalFollowCamera : MonoBehaviour
    {
        [SerializeField] private Vector3 m_offset = new Vector3(0, 3, -5);
        private Transform m_target;
        private SemariInputCollector m_input;

        /// <summary>[기능]: 로컬 동물과 시점 입력을 명시적으로 바인딩한다. [작성자]: 윤승종</summary>
        public void Bind(Transform target, SemariInputCollector input) { m_target = target; m_input = input; }

        /// <summary>[기능]: 마우스 yaw 기준 오프셋으로 보간 표시된 동물을 추종한다. [작성자]: 윤승종</summary>
        private void LateUpdate()
        {
            if (m_target == null) { return; }
            float yaw = m_input != null ? m_input.CameraYaw : 0;
            transform.position = m_target.position + Quaternion.Euler(0, yaw, 0) * m_offset;
            transform.LookAt(m_target.position + Vector3.up * 0.5f);
        }
    }
}

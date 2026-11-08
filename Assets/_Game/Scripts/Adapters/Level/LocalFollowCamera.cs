using Semari.Adapters.Input;
using Semari.Core.Ports;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 로컬 동물을 1인칭 또는 3인칭으로 추종한다. [작성자]: 윤승종</summary>
    public sealed class LocalFollowCamera : MonoBehaviour
    {
        [SerializeField]
        private Vector3 m_offset = new Vector3(0, 3, -5);
        [SerializeField]
        private float m_eyeHeight = 0.8f;
        private Transform m_target;
        private SemariInputCollector m_input;
        private Renderer[] m_renderers;
        private bool[] m_originalEnabled;
        public CameraMode Mode { get; private set; }

        /// <summary>[기능]: 로컬 동물과 시점 입력을 바인딩한다. [작성자]: 윤승종</summary>
        public void Bind(Transform target, SemariInputCollector input)
        {
            RestoreRenderers();
            m_target = target;
            m_input = input;
            m_renderers = target != null ? target.GetComponentsInChildren<Renderer>(true) : null;
            m_originalEnabled = m_renderers != null ? new bool[m_renderers.Length] : null;
            if (m_renderers != null)
            {
                for (int i = 0; i < m_renderers.Length; i++)
                {
                    m_originalEnabled[i] = m_renderers[i] != null && m_renderers[i].enabled;
                }
            }

            ApplyVisibility();
        }

        /// <summary>[기능]: 로컬 렌더러와 카메라 시점을 전환한다. [작성자]: 윤승종</summary>
        public void SetMode(CameraMode mode)
        {
            Mode = mode == CameraMode.FirstPerson ? CameraMode.FirstPerson : CameraMode.ThirdPerson;
            ApplyVisibility();
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void ApplyVisibility()
        {
            if (m_renderers == null)
            {
                return;
            }

            for (int i = 0; i < m_renderers.Length; i++)
            {
                if (m_renderers[i] != null)
                {
                    m_renderers[i].enabled = Mode == CameraMode.FirstPerson ? false : m_originalEnabled[i];
                }
            }
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void RestoreRenderers()
        {
            if (m_renderers == null)
            {
                return;
            }

            for (int i = 0; i < m_renderers.Length; i++)
            {
                if (m_renderers[i] != null)
                {
                    m_renderers[i].enabled = m_originalEnabled[i];
                }
            }
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void LateUpdate()
        {
            if (m_target == null)
            {
                return;
            }

            float yaw = m_input != null ? m_input.CameraYaw : 0;
            if (Mode == CameraMode.FirstPerson)
            {
                float pitch = m_input != null ? m_input.CameraPitch : 0;
                transform.position = m_target.position + Vector3.up * m_eyeHeight;
                transform.rotation = Quaternion.Euler(pitch, yaw, 0);
            }
            else
            {
                transform.position = m_target.position + Quaternion.Euler(0, yaw, 0) * m_offset;
                transform.LookAt(m_target.position + Vector3.up * 0.5f);
            }
        }

        /// <summary>[기능]: 스테이지 로딩 상태를 처리한다. [작성자]: 윤승종</summary>
        private void OnDestroy() => RestoreRenderers();
    }
}

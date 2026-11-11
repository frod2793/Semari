using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>
    /// [기능]: 하중이 임계값(일반 2.5 / 무거운 5.5 MU) 이상인 동안만 작동해 연결된 차단 충돌체·표시를 끈다(사양서 v0.1 5쪽).
    ///         호스트가 판정하고 클라이언트는 복제된 장치 비트만 적용한다(KeyDoor 패턴).
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class PressurePlate : MonoBehaviour
    {
        #region 직렬화 필드 (Inspector)
        [SerializeField] private LoadSensor m_sensor;
        [SerializeField, Min(0.01f)] private float m_threshold = PressureRules.NormalPlateThreshold;
        [SerializeField] private Collider[] m_outputBlockers;
        [SerializeField] private GameObject m_outputVisual;
        #endregion

        #region 내부 필드 (Private Fields)
        private bool m_isHost;
        #endregion

        public bool IsActive { get; private set; }
        public bool IsConfigured => m_sensor != null && m_threshold > 0;

        /// <summary>[기능]: 빌더가 센서·임계값·출력 대상을 지정한다. [작성자]: 윤승종</summary>
        public void Configure(LoadSensor sensor, float threshold, Collider[] outputBlockers, GameObject outputVisual)
        {
            m_sensor = sensor; m_threshold = threshold; m_outputBlockers = outputBlockers; m_outputVisual = outputVisual;
        }

        /// <summary>[기능]: 호스트 권위와 초기 비작동 상태를 설정한다. [작성자]: 윤승종</summary>
        internal void SetAuthority(bool isHost) { m_isHost = isHost; SetActive(false); }

        /// <summary>[기능]: 호스트가 현재 하중으로 작동 여부를 갱신한다. [작성자]: 윤승종</summary>
        internal void HostTick()
        {
            if (m_isHost && IsConfigured) { SetActive(PressureRules.IsPlateActive(m_sensor.Measure(), m_threshold)); }
        }

        /// <summary>[기능]: 클라이언트가 권위 장치 비트를 표시한다. [작성자]: 윤승종</summary>
        internal void ApplyReplicated(bool isActive) { if (!m_isHost) { SetActive(isActive); } }

        /// <summary>[기능]: 작동 상태와 출력 차단 충돌체·표시를 함께 갱신한다. [작성자]: 윤승종</summary>
        private void SetActive(bool isActive)
        {
            IsActive = isActive;
            if (m_outputBlockers != null) { for (int i = 0; i < m_outputBlockers.Length; i++) { if (m_outputBlockers[i] != null) { m_outputBlockers[i].enabled = !isActive; } } }
            if (m_outputVisual != null) { m_outputVisual.SetActive(!isActive); }
        }
    }
}

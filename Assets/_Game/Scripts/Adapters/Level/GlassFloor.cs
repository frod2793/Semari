using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>
    /// [기능]: 5.5 MU 이상 하중이 0.15초 유지되면 깨져 바닥 충돌체·표시를 끈다(사양서 v0.1 5쪽).
    ///         복원은 팀 리트라이의 씬 재로드가 맡는다. 호스트가 판정하고 클라이언트는 복제된 장치 비트만 적용한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class GlassFloor : MonoBehaviour
    {
        #region 직렬화 필드 (Inspector)
        [SerializeField] private LoadSensor m_sensor;
        [SerializeField] private Collider[] m_floorColliders;
        [SerializeField] private GameObject m_visual;
        #endregion

        #region 내부 필드 (Private Fields)
        private bool m_isHost;
        private PressureRules.GlassTimer m_timer;
        #endregion

        public bool IsBroken { get; private set; }
        public bool IsConfigured => m_sensor != null && m_floorColliders != null && m_floorColliders.Length > 0;

        /// <summary>[기능]: 빌더가 센서·바닥 충돌체·표시를 지정한다. [작성자]: 윤승종</summary>
        public void Configure(LoadSensor sensor, Collider[] floorColliders, GameObject visual)
        {
            m_sensor = sensor; m_floorColliders = floorColliders; m_visual = visual;
        }

        /// <summary>[기능]: 호스트 권위와 초기 온전한 상태를 설정한다. [작성자]: 윤승종</summary>
        internal void SetAuthority(bool isHost) { m_isHost = isHost; m_timer = default; SetBroken(false); }

        /// <summary>[기능]: 호스트가 현재 하중으로 파손 타이머를 한 스텝 진행한다. [작성자]: 윤승종</summary>
        internal void HostTick(float deltaTime)
        {
            if (!m_isHost || !IsConfigured || IsBroken) { return; }
            if (m_timer.Tick(m_sensor.Measure(), deltaTime)) { SetBroken(true); }
        }

        /// <summary>[기능]: 클라이언트가 권위 장치 비트를 표시한다. [작성자]: 윤승종</summary>
        internal void ApplyReplicated(bool isBroken) { if (!m_isHost) { SetBroken(isBroken); } }

        /// <summary>[기능]: 파손 상태와 바닥 충돌체·표시를 함께 갱신한다. [작성자]: 윤승종</summary>
        private void SetBroken(bool isBroken)
        {
            IsBroken = isBroken;
            if (m_floorColliders != null) { for (int i = 0; i < m_floorColliders.Length; i++) { if (m_floorColliders[i] != null) { m_floorColliders[i].enabled = !isBroken; } } }
            if (m_visual != null) { m_visual.SetActive(!isBroken); }
        }
    }
}

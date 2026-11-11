using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>
    /// [기능]: 패드 위 착지를 슬롯 비트로 모아 TrampolineRules 보류 창으로 팀/일반 반동을 판정하고 호스트에서 발사한다(사양서 v0.1 6쪽).
    ///         결과는 동물 엔티티 속도로 복제되므로 별도 장치 비트가 없다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class Trampoline : MonoBehaviour
    {
        #region 직렬화 필드 (Inspector)
        [SerializeField] private Vector3 m_center = new Vector3(0, 0.3f, 0);
        [SerializeField] private Vector3 m_halfExtents = new Vector3(1f, 0.3f, 1f);
        #endregion

        #region 내부 필드 (Private Fields)
        private bool m_isHost;
        private int m_onPadMask;
        private TrampolineRules.TrampolineState m_state;
        #endregion

        public bool IsConfigured => m_halfExtents.x > 0 && m_halfExtents.y > 0 && m_halfExtents.z > 0;

        /// <summary>[기능]: 빌더가 로컬 기준 패드 감지 영역을 지정한다. 스케일 없는 오브젝트에 둔다. [작성자]: 윤승종</summary>
        public void Configure(Vector3 center, Vector3 halfExtents) { m_center = center; m_halfExtents = halfExtents; }

        /// <summary>[기능]: 호스트 권위와 초기 창 상태를 설정한다. [작성자]: 윤승종</summary>
        internal void SetAuthority(bool isHost) { m_isHost = isHost; m_onPadMask = 0; m_state = default; }

        /// <summary>[기능]: 호스트가 이번 틱 착지 슬롯을 모아 반동 시점이면 패드 위 동물을 발사한다. [작성자]: 윤승종</summary>
        internal void HostTick(AnimalMotor[] motors, float deltaTime)
        {
            if (!m_isHost || motors == null) { return; }
            int onPad = 0;
            for (int i = 0; i < motors.Length && i < 3; i++)
            {
                AnimalMotor motor = motors[i];
                if (motor != null && motor.CanAct && !motor.IsRiding && motor.IsGrounded && Contains(motor.Entity.Body.position)) { onPad |= 1 << i; }
            }
            int landed = onPad & ~m_onPadMask;
            m_onPadMask = onPad;
            if (!m_state.Tick(landed, deltaTime, out bool isTeam, out int firedMask)) { return; }
            for (int i = 0; i < motors.Length && i < 3; i++)
            {
                if ((firedMask & onPad & (1 << i)) == 0 || motors[i] == null) { continue; }
                Animal animal = motors[i].Animal;
                motors[i].Launch(isTeam ? TrampolineRules.TeamBounce(animal) : TrampolineRules.NormalBounce(animal));
            }
        }

        /// <summary>[기능]: 월드 위치가 로컬 패드 감지 영역 안인지 판정한다. [작성자]: 윤승종</summary>
        private bool Contains(Vector3 world)
        {
            Vector3 local = transform.InverseTransformPoint(world) - m_center;
            return Mathf.Abs(local.x) <= m_halfExtents.x && Mathf.Abs(local.y) <= m_halfExtents.y && Mathf.Abs(local.z) <= m_halfExtents.z;
        }

        /// <summary>[기능]: 감지 영역을 Scene 뷰에 표시한다. [작성자]: 윤승종</summary>
        private void OnDrawGizmosSelected() { Gizmos.matrix = transform.localToWorldMatrix; Gizmos.DrawWireCube(m_center, m_halfExtents * 2); }
    }
}

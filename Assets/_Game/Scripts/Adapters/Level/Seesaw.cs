using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>
    /// [기능]: 고정핀(무게 발판 출력) 해제·좌석 햄스터·반대쪽 하중을 SeesawRules로 판정해 햄스터를 +2.30 m 발사한다(사양서 v0.1 6쪽).
    ///         한 번 발사하면 반대쪽 하중이 빠질 때까지 다시 발사하지 않는다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class Seesaw : MonoBehaviour
    {
        #region 직렬화 필드 (Inspector)
        [SerializeField] private PressurePlate m_pin;
        [SerializeField] private LoadSensor m_oppositeSensor;
        [SerializeField] private Vector3 m_seatCenter = new Vector3(0, 0.3f, 0);
        [SerializeField] private Vector3 m_seatHalfExtents = new Vector3(0.3f, 0.3f, 0.3f);
        #endregion

        #region 내부 필드 (Private Fields)
        private bool m_isHost;
        private bool m_hasFired;
        #endregion

        public bool IsConfigured => m_pin != null && m_oppositeSensor != null;

        /// <summary>[기능]: 빌더가 핀 발판·반대쪽 센서·좌석 영역(로컬, 스케일 없는 오브젝트 기준)을 지정한다. [작성자]: 윤승종</summary>
        public void Configure(PressurePlate pin, LoadSensor oppositeSensor, Vector3 seatCenter, Vector3 seatHalfExtents)
        {
            m_pin = pin; m_oppositeSensor = oppositeSensor; m_seatCenter = seatCenter; m_seatHalfExtents = seatHalfExtents;
        }

        /// <summary>[기능]: 호스트 권위와 초기 미발사 상태를 설정한다. [작성자]: 윤승종</summary>
        internal void SetAuthority(bool isHost) { m_isHost = isHost; m_hasFired = false; }

        /// <summary>[기능]: 호스트가 발사 조건을 판정해 좌석 햄스터를 발사하고, 하중이 빠지면 재장전한다. [작성자]: 윤승종</summary>
        internal void HostTick(AnimalMotor[] motors)
        {
            if (!m_isHost || !IsConfigured || motors == null) { return; }
            float load = m_oppositeSensor.Measure();
            if (m_hasFired)
            {
                if (!SeesawRules.CanLaunch(true, true, load)) { m_hasFired = false; }
                return;
            }
            AnimalMotor seated = null;
            for (int i = 0; i < motors.Length; i++)
            {
                AnimalMotor motor = motors[i];
                if (motor != null && motor.Animal == Animal.Hamster && motor.CanAct && !motor.IsRiding && motor.IsGrounded && InSeat(motor.Entity.Body.position)) { seated = motor; }
            }
            if (!SeesawRules.CanLaunch(m_pin.IsActive, seated != null, load)) { return; }
            seated.Launch(SeesawRules.LaunchApex);
            m_hasFired = true;
        }

        /// <summary>[기능]: 월드 위치가 로컬 좌석 영역 안인지 판정한다. [작성자]: 윤승종</summary>
        private bool InSeat(Vector3 world)
        {
            Vector3 local = transform.InverseTransformPoint(world) - m_seatCenter;
            return Mathf.Abs(local.x) <= m_seatHalfExtents.x && Mathf.Abs(local.y) <= m_seatHalfExtents.y && Mathf.Abs(local.z) <= m_seatHalfExtents.z;
        }

        /// <summary>[기능]: 좌석 영역을 Scene 뷰에 표시한다. [작성자]: 윤승종</summary>
        private void OnDrawGizmosSelected() { Gizmos.matrix = transform.localToWorldMatrix; Gizmos.DrawWireCube(m_seatCenter, m_seatHalfExtents * 2); }
    }
}

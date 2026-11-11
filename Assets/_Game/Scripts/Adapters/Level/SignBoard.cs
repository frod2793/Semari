using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>
    /// [기능]: 고양이가 E로 도형을 바꿔 세우는 안내판(사양서 v0.1 7쪽). 호스트가 판정하고 도형 번호(0..3)는 DeviceMask 2비트로만 복제된다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SignBoard : MonoBehaviour
    {
        #region 직렬화 필드 (Inspector)
        [SerializeField] private GameObject[] m_shapeVisuals;
        [SerializeField] private Transform m_interactionPoint;
        #endregion

        #region 내부 필드 (Private Fields)
        private bool m_isHost;
        #endregion

        /// <summary>현재 도형 번호. 0 = 빈 판, 1..SignShapeCount = 도형.</summary>
        public int Shape { get; private set; }
        public Vector3 Position => m_interactionPoint != null ? m_interactionPoint.position : transform.position;
        public bool IsConfigured => m_shapeVisuals != null && m_shapeVisuals.Length == NightVisionRules.SignShapeCount;

        /// <summary>[기능]: 빌더가 도형 표시(1..3 순서)와 상호작용 지점을 지정한다. [작성자]: 윤승종</summary>
        public void Configure(GameObject[] shapeVisuals, Transform interactionPoint) { m_shapeVisuals = shapeVisuals; m_interactionPoint = interactionPoint; }

        /// <summary>[기능]: 호스트 권위와 초기 빈 판 상태를 설정한다. [작성자]: 윤승종</summary>
        internal void SetAuthority(bool isHost) { m_isHost = isHost; SetShape(0); }

        /// <summary>[기능]: 근처 고양이만 다음 도형으로 바꾼다. [작성자]: 윤승종</summary>
        public bool TrySetNext(AnimalMotor motor)
        {
            if (!m_isHost || motor == null || !motor.CanAct || (motor.Entity.Body.position - Position).sqrMagnitude > InteractionResolver.RangeSquared || !NightVisionRules.CanSetSign(motor.Animal)) { return false; }
            SetShape(NightVisionRules.NextSignShape(Shape));
            return true;
        }

        /// <summary>[기능]: 클라이언트가 복제된 도형 번호를 표시한다. [작성자]: 윤승종</summary>
        internal void ApplyReplicated(int shape) { if (!m_isHost) { SetShape(shape); } }

        /// <summary>[기능]: 도형 번호와 해당 도형 표시만 켠다. [작성자]: 윤승종</summary>
        private void SetShape(int shape)
        {
            Shape = shape < 0 || shape > NightVisionRules.SignShapeCount ? 0 : shape;
            if (m_shapeVisuals == null) { return; }
            for (int i = 0; i < m_shapeVisuals.Length; i++) { if (m_shapeVisuals[i] != null) { m_shapeVisuals[i].SetActive(i == Shape - 1); } }
        }
    }
}

using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 열쇠 보유자의 호스트 Interact로만 출구 문을 열고 열쇠를 소모한다. [작성자]: 윤승종</summary>
    public sealed class KeyDoor : MonoBehaviour
    {
        [SerializeField] private Collider[] m_blockers;
        [SerializeField] private GameObject m_closedVisual;
        [SerializeField] private Transform m_interactionPoint;
        private bool m_isHost;
        public bool IsOpen { get; private set; }
        public Vector3 Position => m_interactionPoint != null ? m_interactionPoint.position : transform.position;
        public bool IsConfigured => m_blockers != null && m_blockers.Length > 0 && HasBlockers();

        /// <summary>[기능]: 문 충돌·표시·상호작용 지점을 빌더에서 지정한다. [작성자]: 윤승종</summary>
        public void Configure(Collider[] blockers, GameObject closedVisual, Transform interactionPoint)
        {
            m_blockers = blockers; m_closedVisual = closedVisual; m_interactionPoint = interactionPoint;
        }

        /// <summary>[기능]: 문을 차단하는 필수 collider 누락을 검출한다. [작성자]: 윤승종</summary>
        private bool HasBlockers()
        {
            for (int i = 0; i < m_blockers.Length; i++) { if (m_blockers[i] == null) { return false; } }
            return true;
        }

        /// <summary>[기능]: 호스트 권위와 초기 닫힘 상태를 설정한다. [작성자]: 윤승종</summary>
        internal void SetAuthority(bool isHost) { m_isHost = isHost; SetOpen(false); }

        /// <summary>[기능]: 거리·레벨 단계·보유자 검증 후 문을 연다. [작성자]: 윤승종</summary>
        public bool TryOpen(AnimalMotor motor, KeyItem key, in LevelSnapshot state)
        {
            if (!m_isHost || IsOpen || motor == null || key == null || !motor.CanAct || (motor.Entity.Body.position - Position).sqrMagnitude > InteractionResolver.RangeSquared || !LevelRules.CanOpenDoor(state, motor.OwnerActor) || !key.Consume(motor.OwnerActor)) { return false; }
            SetOpen(true);
            return true;
        }

        /// <summary>[기능]: 클라이언트가 권위 레코드의 문 상태를 표시한다. [작성자]: 윤승종</summary>
        internal void ApplyReplicated(bool isOpen) { if (!m_isHost) { SetOpen(isOpen); } }

        /// <summary>[기능]: 문 충돌과 닫힌 표시를 함께 갱신한다. [작성자]: 윤승종</summary>
        private void SetOpen(bool isOpen)
        {
            IsOpen = isOpen;
            if (m_blockers != null) { for (int i = 0; i < m_blockers.Length; i++) { if (m_blockers[i] != null) { m_blockers[i].enabled = !isOpen; } } }
            if (m_closedVisual != null) { m_closedVisual.SetActive(!isOpen); }
        }
    }
}

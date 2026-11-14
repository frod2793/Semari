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
        [SerializeField] private Renderer[] m_stateRenderers;
        [SerializeField] private Transform m_leafPivot;
        [SerializeField] private Transform m_lockBar;
        private MaterialPropertyBlock m_colorBlock;
        private bool m_isHost;
        public bool IsOpen { get; private set; }
        public Vector3 Position => m_interactionPoint != null ? m_interactionPoint.position : transform.position;
        public bool IsConfigured => m_blockers != null && m_blockers.Length > 0 && HasBlockers();

        /// <summary>[기능]: 문 충돌·표시·상호작용 지점을 빌더에서 지정한다. [작성자]: 윤승종</summary>
        public void Configure(Collider[] blockers, GameObject closedVisual, Transform interactionPoint)
        {
            m_blockers = blockers; m_closedVisual = closedVisual; m_interactionPoint = interactionPoint;
        }

        /// <summary>[기능]: 문짝·잠금부·출구 표시를 같은 복제 상태로 표현하도록 빌더가 지정한다. [작성자]: 윤승종</summary>
        public void ConfigureAppearance(Renderer[] renderers, Transform leafPivot, Transform lockBar)
        {
            m_stateRenderers = renderers; m_leafPivot = leafPivot; m_lockBar = lockBar;
            SetOpen(IsOpen);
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
            if (m_leafPivot == null)
            {
                if (m_closedVisual != null) { m_closedVisual.SetActive(!isOpen); }
                return;
            }
            // 주황/파랑과 함께 문짝 위치·걸쇠 방향도 바꿔 색만으로 상태를 구별하지 않는다.
            m_leafPivot.localRotation = Quaternion.Euler(0, isOpen ? -90 : 0, 0);
            if (m_lockBar != null) { m_lockBar.localRotation = Quaternion.Euler(isOpen ? 90 : 0, 0, 0); }
            if (m_colorBlock == null) { m_colorBlock = new MaterialPropertyBlock(); }
            Color color = isOpen ? new Color(0.08f, 0.52f, 0.95f) : new Color(0.95f, 0.43f, 0.06f);
            if (m_stateRenderers == null) { return; }
            for (int i = 0; i < m_stateRenderers.Length; i++)
            {
                Renderer target = m_stateRenderers[i];
                if (target == null) { continue; }
                target.GetPropertyBlock(m_colorBlock);
                m_colorBlock.SetColor("_BaseColor", color); m_colorBlock.SetColor("_Color", color);
                target.SetPropertyBlock(m_colorBlock);
            }
        }
    }
}

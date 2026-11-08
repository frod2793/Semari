using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 호스트 검증으로 동물 한 마리에게 열쇠를 배정하고 월드·볼주머니 표시를 반영한다. [작성자]: 윤승종</summary>
    public sealed class KeyItem : MonoBehaviour
    {
        [SerializeField] private GameObject m_worldVisual;
        [SerializeField] private Transform m_interactionPoint;
        private bool m_isHost;
        private AnimalMotor m_holder;
        public int HolderActor { get; private set; }
        public Vector3 Position => m_interactionPoint != null ? m_interactionPoint.position : transform.position;
        public bool IsConfigured => m_worldVisual != null;

        /// <summary>[기능]: 빌더가 열쇠 표시와 상호작용 지점을 지정한다. [작성자]: 윤승종</summary>
        public void Configure(GameObject worldVisual, Transform interactionPoint) { m_worldVisual = worldVisual; m_interactionPoint = interactionPoint; }

        /// <summary>[기능]: 레벨 권위 모드를 지정한다. [작성자]: 윤승종</summary>
        internal void SetAuthority(bool isHost) { m_isHost = isHost; }

        /// <summary>[기능]: 열쇠가 바닥에 있고 요청자가 근처에서 플레이 중일 때만 획득한다. [작성자]: 윤승종</summary>
        public bool TryPickUp(AnimalMotor motor)
        {
            if (!m_isHost || motor == null || !motor.CanAct || HolderActor != 0 || (motor.Entity.Body.position - Position).sqrMagnitude > InteractionResolver.RangeSquared || !LevelRules.CanPickUpKey(motor.Traits, false)) { return false; }
            SetHolder(motor.OwnerActor, motor);
            return true;
        }

        /// <summary>[기능]: 문을 연 보유자의 열쇠를 한 번 소모한다. [작성자]: 윤승종</summary>
        internal bool Consume(int actor)
        {
            if (!m_isHost || actor <= 0 || HolderActor != actor) { return false; }
            SetHolder(-1, null);
            return true;
        }

        /// <summary>[기능]: 복제된 보유자·소모 상태를 클라이언트 표시로 적용한다. [작성자]: 윤승종</summary>
        internal void ApplyReplicated(int actor, AnimalMotor holder)
        {
            if (!m_isHost) { SetHolder(actor, holder); }
        }

        /// <summary>[기능]: 월드 표시와 이전·현재 햄스터 볼주머니를 함께 갱신한다. [작성자]: 윤승종</summary>
        private void SetHolder(int actor, AnimalMotor holder)
        {
            if (m_holder != null) { m_holder.SetPouchVisible(false); }
            HolderActor = actor; m_holder = holder;
            if (m_worldVisual != null) { m_worldVisual.SetActive(actor == 0); }
            if (m_holder != null) { m_holder.SetPouchVisible(true); }
        }
    }
}

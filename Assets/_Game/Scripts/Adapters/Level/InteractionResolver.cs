using Semari.Adapters.P2P.Protocol;
using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 고정된 상호작용 우선순위를 나타낸다. [작성자]: 윤승종</summary>
    public enum LevelInteraction { None, Dismount, Board, PickUpKey, OpenDoor }

    /// <summary>[기능]: 호스트의 입력 에지를 하차·탑승·열쇠·문 순으로 한 번 해결한다. [작성자]: 윤승종</summary>
    public sealed class InteractionResolver
    {
        public const float RangeSquared = 2.25f;
        private readonly RiderMount[] m_mounts;
        private readonly KeyItem m_key;
        private readonly KeyDoor m_door;

        /// <summary>[기능]: 씬의 명시적 상호작용 대상만 보관한다. [작성자]: 윤승종</summary>
        public InteractionResolver(RiderMount[] mounts, KeyItem key, KeyDoor door)
        {
            m_mounts = mounts; m_key = key; m_door = door;
        }

        /// <summary>[기능]: 가능한 동작을 고정 우선순위로 하나 선택한다. [작성자]: 윤승종</summary>
        public static LevelInteraction Choose(bool canDismount, bool canBoard, bool canPickUp, bool canOpen)
        {
            if (canDismount) { return LevelInteraction.Dismount; }
            if (canBoard) { return LevelInteraction.Board; }
            if (canPickUp) { return LevelInteraction.PickUpKey; }
            return canOpen ? LevelInteraction.OpenDoor : LevelInteraction.None;
        }

        /// <summary>[기능]: 요청자의 권위·거리와 Core 규칙을 재검증한 동작 하나만 실행한다. [작성자]: 윤승종</summary>
        public void Resolve(AnimalMotor motor, in ProcessedInputStep input, in LevelSnapshot state)
        {
            if (motor == null || !motor.CanAct || state.Phase != LevelPhase.Playing) { return; }
            RiderMount dismount = null, board = null;
            float nearest = RangeSquared;
            for (int i = 0; i < m_mounts.Length; i++)
            {
                RiderMount mount = m_mounts[i];
                if (mount == null || !mount.IsConfigured) { continue; }
                if (mount.HasRider && ((mount.Rider == motor && (input.DismountPressed || input.InteractPressed)) || (mount.Carrier == motor && input.InteractPressed))) { dismount = mount; }
                float distance = (mount.Carrier.Entity.Body.position - motor.Entity.Body.position).sqrMagnitude;
                if (input.InteractPressed && !motor.IsRiding && !mount.HasRider && distance < nearest && LevelRules.CanBoard(mount.Carrier.Traits, motor.Traits, false, false))
                {
                    nearest = distance; board = mount;
                }
            }
            bool canPick = input.InteractPressed && m_key != null && m_key.HolderActor == 0 && (m_key.Position - motor.Entity.Body.position).sqrMagnitude <= RangeSquared && LevelRules.CanPickUpKey(motor.Traits, false);
            bool canOpen = input.InteractPressed && m_door != null && (m_door.Position - motor.Entity.Body.position).sqrMagnitude <= RangeSquared && LevelRules.CanOpenDoor(state, motor.OwnerActor);
            switch (Choose(dismount != null, board != null, canPick, canOpen))
            {
                case LevelInteraction.Dismount: dismount.TryDismount(motor); break;
                case LevelInteraction.Board: board.TryBoard(motor); break;
                case LevelInteraction.PickUpKey: m_key.TryPickUp(motor); break;
                case LevelInteraction.OpenDoor: m_door.TryOpen(motor, m_key, state); break;
            }
        }
    }
}

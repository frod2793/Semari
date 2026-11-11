using Semari.Adapters.P2P.Protocol;
using Semari.Core.Domain;
using UnityEngine;

namespace Semari.Adapters.Level
{
    /// <summary>[기능]: 고정된 상호작용 우선순위를 나타낸다. [작성자]: 윤승종</summary>
    public enum LevelInteraction { None, Dismount, PickUpKey, OpenDoor, DropKey, SetSign }

    /// <summary>[기능]: 호스트의 E 입력 에지를 문 열기·하차·집기·놓기 순으로 한 번 해결한다. 탑승은 점프 착지 자동 탑승(RiderMount)이 맡는다. [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 사양서 v0.1 7쪽 — E 근접 탑승과 Q 하차 제거, 하차는 E만. 열쇠 놓기 추가, 우선순위 문 → 하차 → 집기 → 놓기(적용 기본값 Q6), 고양이 안내판은 맨 뒤</summary>
    public sealed class InteractionResolver
    {
        public const float RangeSquared = 2.25f;
        private readonly RiderMount[] m_mounts;
        private readonly KeyItem m_key;
        private readonly KeyDoor m_door;
        private readonly SignBoard[] m_signs;

        /// <summary>[기능]: 씬의 명시적 상호작용 대상만 보관한다. [작성자]: 윤승종</summary>
        public InteractionResolver(RiderMount[] mounts, KeyItem key, KeyDoor door, SignBoard[] signs = null)
        {
            m_mounts = mounts; m_key = key; m_door = door; m_signs = signs;
        }

        /// <summary>[기능]: 가능한 동작을 고정 우선순위로 하나 선택한다. [작성자]: 윤승종</summary>
        public static LevelInteraction Choose(bool canDismount, bool canPickUp, bool canOpen, bool canDrop, bool canSetSign = false)
        {
            if (canOpen) { return LevelInteraction.OpenDoor; }
            if (canDismount) { return LevelInteraction.Dismount; }
            if (canPickUp) { return LevelInteraction.PickUpKey; }
            if (canDrop) { return LevelInteraction.DropKey; }
            return canSetSign ? LevelInteraction.SetSign : LevelInteraction.None;
        }

        /// <summary>[기능]: 요청자의 권위·거리와 Core 규칙을 재검증한 동작 하나만 실행한다. [작성자]: 윤승종</summary>
        public void Resolve(AnimalMotor motor, in ProcessedInputStep input, in LevelSnapshot state)
        {
            if (motor == null || !motor.CanAct || state.Phase != LevelPhase.Playing) { return; }
            RiderMount dismount = null;
            for (int i = 0; i < m_mounts.Length; i++)
            {
                RiderMount mount = m_mounts[i];
                if (mount == null || !mount.IsConfigured) { continue; }
                if (input.InteractPressed && mount.HasRider && (mount.Rider == motor || mount.Carrier == motor)) { dismount = mount; }
            }
            bool canPick = input.InteractPressed && m_key != null && m_key.HolderActor == 0 && (m_key.Position - motor.Entity.Body.position).sqrMagnitude <= RangeSquared && LevelRules.CanPickUpKey(motor.Traits, false);
            bool canOpen = input.InteractPressed && m_door != null && (m_door.Position - motor.Entity.Body.position).sqrMagnitude <= RangeSquared && LevelRules.CanOpenDoor(state, motor.OwnerActor);
            bool canDrop = input.InteractPressed && m_key != null && LevelRules.CanDropKey(state, motor.OwnerActor);
            SignBoard sign = null;
            if (input.InteractPressed && m_signs != null && NightVisionRules.CanSetSign(motor.Animal))
            {
                float nearest = InteractionResolver.RangeSquared;
                for (int i = 0; i < m_signs.Length; i++)
                {
                    float distance = (m_signs[i].Position - motor.Entity.Body.position).sqrMagnitude;
                    if (distance <= nearest) { nearest = distance; sign = m_signs[i]; }
                }
            }
            switch (Choose(dismount != null, canPick, canOpen, canDrop, sign != null))
            {
                case LevelInteraction.SetSign: sign.TrySetNext(motor); break;
                case LevelInteraction.DropKey: m_key.TryDrop(motor); break;
                case LevelInteraction.Dismount: dismount.TryDismount(motor); break;
                case LevelInteraction.PickUpKey: m_key.TryPickUp(motor); break;
                case LevelInteraction.OpenDoor: m_door.TryOpen(motor, m_key, state); break;
            }
        }
    }
}

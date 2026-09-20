using UnityEngine;

namespace GW_Devpirot
{
    /// <summary>
    /// [설명]: 집기(Pickup)가 가능한 오브젝트를 위한 인터페이스입니다.
    /// </summary>
    public interface IPickable
    {
        /// <summary>
        /// [설명]: 현재 오브젝트가 들려있는 상태인지 여부입니다.
        /// </summary>
        bool IsPicked { get; }

        /// <summary>
        /// [설명]: 현재 오브젝트를 잡을 수 있는 상태인지 여부입니다. (Grabable 설정 반영)
        /// </summary>
        bool CanPick { get; }

        /// <summary>
        /// [설명]: 오브젝트를 집었을 때 호출됩니다.
        /// </summary>
        /// <param name="parent">부착될 부모 트랜스폼 (보통 플레이어의 손)</param>
        void OnPickedUp(Transform parent);

        /// <summary>
        /// [설명]: 홀드 잡기 잠금을 수행합니다 (Idempotent).
        /// </summary>
        void LockForGrab(Transform parent)
        {
            OnPickedUp(parent);
        }

        /// <summary>
        /// [설명]: 오브젝트를 놓거나 던졌을 때 호출됩니다.
        /// </summary>
        /// <param name="force">적용할 물리적 힘 (Impulse)</param>
        /// <param name="droppingPlayer">놓은 플레이어 레퍼런스</param>
        void OnDropped(Vector3 force, Fusion.PlayerRef droppingPlayer = default);

        /// <summary>
        /// [설명]: 홀드 잡기를 해제하고 원래 물리/콜라이더 상태를 복구합니다 (Idempotent).
        /// </summary>
        void ReleaseFromGrab(Vector3 dropPosition)
        {
            if (dropPosition != Vector3.zero && this is MonoBehaviour mono)
            {
                mono.transform.position = dropPosition;
            }
            OnDropped(Vector3.zero);
        }
    }
}

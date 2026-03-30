using UnityEngine;

namespace GW_Devpirot
{
    /// <summary>
    /// [설명]: 파괴 가능한 오브젝트를 위한 인터페이스입니다.
    /// </summary>
    public interface IDestructible
    {
        /// <summary>
        /// [설명]: 오브젝트에 피해를 입힐 때 호출됩니다.
        /// </summary>
        /// <param name="amount">피해량</param>
        /// <param name="point">피격 지점</param>
        /// <param name="direction">충격 방향</param>
        void OnDamage(float amount, Vector3 point, Vector3 direction);
    }
}

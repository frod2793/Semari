using UnityEngine;

namespace GW_Devpirot
{
    /// <summary>
    /// [설명]: 지정된 시간이 지나면 게임 오브젝트를 파괴하는 단순 유틸리티 스크립트입니다.
    /// 파편(Debris)이나 이펙트 자동 정리에 사용됩니다.
    /// </summary>
    public class TimedDestroy : MonoBehaviour
    {
        #region 에디터 설정
        [SerializeField] private float m_destructTime = 5.0f;
        #endregion

        #region 유니티 생명주기
        private void Start()
        {
            Destroy(gameObject, m_destructTime);
        }
        #endregion
    }
}

using UnityEngine;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: Animator 컴포넌트와 동일한 오브젝트에 위치하여 OnAnimatorIK 이벤트를 
    /// 부모의 NetworkCharacterBridge로 전달하는 프록시 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class AnimatorIKProxy : MonoBehaviour
    {
        #region 내부 필드
        private NetworkCharacterBridge m_bridge;
        #endregion

        #region 초기화
        /// <summary>
        /// [기능]: 이 프록시가 결과를 전달할 브릿지 객체를 초기화합니다.
        /// </summary>
        /// <param name="bridge">연결할 NetworkCharacterBridge 인스턴스</param>
        public void Initialize(NetworkCharacterBridge bridge)
        {
            m_bridge = bridge;
        }
        #endregion

        #region 유니티 생명주기
        /// <summary>
        /// [기능]: 애니메이터 IK 갱신 시점에 브릿지의 콜백 메서드를 호출합니다.
        /// </summary>
        /// <param name="layerIndex">갱신 중인 애니메이터 레이어 인덱스</param>
        private void OnAnimatorIK(int layerIndex)
        {
            if (m_bridge != null)
            {
                m_bridge.OnAnimatorIKCallback(layerIndex);
            }
        }
        #endregion
    }
}

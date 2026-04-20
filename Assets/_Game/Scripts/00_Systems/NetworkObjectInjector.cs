using UnityEngine;
using VContainer;
using VContainer.Unity;
using Fusion;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: Photon Fusion의 NetworkBehaviour처럼 VContainer 관할 밖에서 스폰되는 네트워크 객체에
    ///         컨테이너 의존성을 수동으로 주입하는 유틸리티 컴포넌트입니다.
    ///         PlayerSpawner 또는 스폰 로직에서 onBeforeSpawned 콜백을 통해 호출합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class NetworkObjectInjector : MonoBehaviour
    {
        #region 내부 필드
        /// <summary>
        /// [설명]: 주입에 사용할 VContainer 컨테이너 인스턴스입니다.
        /// </summary>
        private IObjectResolver m_container;
        #endregion

        #region 의존성 주입
        /// <summary>
        /// [기능]: VContainer가 이 컴포넌트에 컨테이너를 주입하는 진입점입니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public void Construct(IObjectResolver container)
        {
            m_container = container;
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 지정된 GameObject 및 그 자식 컴포넌트 전체에 컨테이너 의존성을 주입합니다.
        ///         NetworkBehaviour 파생 컴포넌트의 [Inject] 필드를 모두 해소합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="target">의존성을 주입할 대상 GameObject</param>
        public void InjectGameObject(GameObject target)
        {
            if (target == null)
            {
                Debug.LogWarning("[NetworkObjectInjector] 주입 대상 GameObject가 null입니다.");
                return;
            }

            if (m_container == null)
            {
                Debug.LogError("[NetworkObjectInjector] 컨테이너가 주입되지 않았습니다. LifetimeScope 설정을 확인해 주세요.");
                return;
            }

            m_container.InjectGameObject(target);
            Debug.Log($"[NetworkObjectInjector] 의존성 주입 완료: {target.name}");
        }

        /// <summary>
        /// [기능]: Fusion 스폰 콜백(onBeforeSpawned)에서 바로 사용하기 위한 오버로드입니다.
        ///         NetworkRunner와 NetworkObject를 인자로 받아 NetworkObject의 GameObject에 주입합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="runner">현재 NetworkRunner (미사용, 콜백 서명 호환용)</param>
        /// <param name="networkObject">스폰된 NetworkObject</param>
        public void InjectNetworkObject(NetworkRunner runner, NetworkObject networkObject)
        {
            if (networkObject == null)
            {
                return;
            }

            InjectGameObject(networkObject.gameObject);
        }
        #endregion
    }
}

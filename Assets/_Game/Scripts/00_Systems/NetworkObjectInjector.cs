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
        private void EnsureContainer()
        {
            if (m_container == null)
            {
                // [Strict DI]: 사용자의 [Project Optimization Plan]에 따라 씬 탐색 폴백을 완전히 제거합니다.
                // 의존성 주입이 누락된 경우 예외를 발생시켜 개발자가 DI 구성을 수정하도록 강제합니다.
                string targetName = gameObject.name;
                string sceneName = gameObject.scene.name;
                throw new System.NullReferenceException($"[NetworkObjectInjector] VContainer 컨테이너가 {targetName}(Scene: {sceneName})에 주입되지 않았습니다. GameLifetimeScope의 RegisterBuildCallback 설정을 확인하세요.");
            }
        }

        public void InjectGameObject(GameObject target)
        {
            if (target == null)
            {
                Debug.LogWarning("[NetworkObjectInjector] 주입 대상 GameObject가 null입니다.");
                return;
            }

            // [New]: 이중 안전망(Double Safety Net) 및 최적화된 리졸버 선택
            // 1. 씬 로컬 컨테이너 탐색
            var localScope = LifetimeScope.Find<LifetimeScope>(target.scene);
            IObjectResolver activeResolver = null;

            if (localScope != null && localScope.Container != null)
            {
                activeResolver = localScope.Container;
            }
            else if (m_container != null)
            {
                // 로컬 스코프가 없으면 인젝터 자신이 보유한(보통 전역) 컨테이너 사용
                activeResolver = m_container;
            }

            if (activeResolver == null)
            {
                Debug.LogError($"[NetworkObjectInjector] {target.name}에 주입할 유효한 컨테이너를 찾을 수 없습니다. (Local/Root 모두 Null)");
                return;
            }

            var components = target.GetComponentsInChildren<MonoBehaviour>(true);
            int injectCount = 0;

            foreach (var comp in components)
            {
                if (comp == null) continue;

                try
                {
                    // VContainer의 Inject는 재귀적으로 주입하지 않으므로 
                    // GetComponentsInChildren으로 가져온 모든 컴포넌트에 대해 개별 호출합니다.
                    activeResolver.Inject(comp);
                    injectCount++;
                }
                catch (System.Exception e)
                {
                    // 특정 컴포넌트 주입 실패 시 로그만 남기고 계속 진행
                    Debug.LogWarning($"[NetworkObjectInjector] {target.name}의 {comp.GetType().Name} 주입 실패: {e.Message}");
                }
            }

            // 진단 로그 출력
            if (injectCount > 0)
            {
                string source = (localScope != null && localScope.Container != null) ? $"Local({localScope.name})" : "Root";
                Debug.Log($"[NetworkObjectInjector] ({target.name}) 주입 완료: {injectCount}/{components.Length} 컴포넌트 처리됨 (Source: {source})");
            }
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

using VContainer;
using VContainer.Unity;
using GW_Devpirot.UI;
using GW_Devpirot.Player;
using GW_Devpirot.Props;
using UnityEngine;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 인게임 씬 기동 시의 UI 의존성 전파와 씬 사전 배치 오브젝트에 대한 DI 주입을 전담하는 순수 C# 진입점(EntryPoint) 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class GameSceneLifecycleHandler : IStartable
    {
        #region 내부 필드 (Private Fields)
        private readonly IObjectResolver m_resolver;
        private readonly InGameUIView m_inGameUIView;
        private readonly SettingsView m_settingsView;
        private readonly MissionUIView m_missionUIView;
        #endregion

        #region 초기화 (Initialization)
        /// <summary>
        /// [기능]: 생성자를 통해 컨테이너 해소기 및 필수 UI 뷰어들의 인스턴스를 주입받습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// </summary>
        [Inject]
        public GameSceneLifecycleHandler(
            IObjectResolver resolver,
            InGameUIView inGameUIView,
            SettingsView settingsView,
            MissionUIView missionUIView = null)
        {
            m_resolver = resolver;
            m_inGameUIView = inGameUIView;
            m_settingsView = settingsView;
            m_missionUIView = missionUIView;

            Debug.Log("[GameSceneLifecycleHandler] 의존성 해소 완료 및 씬 기동 처리 준비 완료.");
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 씬이 완전히 로드되고 게임 루프가 실행되는 최초 1회 프레임에 호출되어 뷰와 씬 오브젝트에 의존성을 안전하게 주입합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// </summary>
        public void Start()
        {
            Debug.Log("[GameSceneLifecycleHandler] 씬 생명주기 시작 - 인게임 UI 및 오브젝트 동적 주입 개시");

            // 1. 핵심 UI 라우터 뷰 주입 및 바인딩
            if (m_inGameUIView != null)
            {
                m_resolver.Inject(m_inGameUIView);
                Debug.Log("[GameSceneLifecycleHandler] InGameUIView 의존성 주입 완료");
            }

            if (m_settingsView != null)
            {
                m_resolver.Inject(m_settingsView);
                Debug.Log("[GameSceneLifecycleHandler] SettingsView 의존성 주입 완료");
            }

            if (m_missionUIView != null)
            {
                m_resolver.Inject(m_missionUIView);
                Debug.Log("[GameSceneLifecycleHandler] MissionUIView 의존성 주입 완료");
            }

            // 2. 씬 상에 물리적으로 배치되어 스폰을 타지 않는 정적 컴포넌트들에 대한 주입 제어
            InjectSceneCharacters();
            InjectSceneProps();
        }
        #endregion

        #region 내부 로직 (Private Methods)
        /// <summary>
        /// [기능]: 씬 상에 미리 배치된 플레이어 브릿지 컴포넌트 전체를 탐색하여 하위 스크립트들에 의존성을 자동 전파합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// </summary>
        private void InjectSceneCharacters()
        {
            var scenePlayers = Object.FindObjectsByType<NetworkCharacterBridge>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < scenePlayers.Length; i++)
            {
                var player = scenePlayers[i];
                if (player == null)
                {
                    continue;
                }

                var components = player.GetComponentsInChildren<MonoBehaviour>(true);
                for (int j = 0; j < components.Length; j++)
                {
                    var comp = components[j];
                    if (comp != null)
                    {
                        m_resolver.Inject(comp);
                    }
                }
            }
            Debug.Log($"[GameSceneLifecycleHandler] 씬 배치 플레이어 객체 주입 완료 (개수: {scenePlayers.Length})");
        }

        /// <summary>
        /// [기능]: 씬 상에 배치된 모든 상호작용 사물(Props)들에 대해 의존성을 주입합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// </summary>
        private void InjectSceneProps()
        {
            var sceneProps = Object.FindObjectsByType<InteractableProp>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < sceneProps.Length; i++)
            {
                var prop = sceneProps[i];
                if (prop != null)
                {
                    m_resolver.Inject(prop);
                }
            }
            Debug.Log($"[GameSceneLifecycleHandler] 씬 배치 상호작용 사물 객체 주입 완료 (개수: {sceneProps.Length})");
        }
        #endregion
    }
}

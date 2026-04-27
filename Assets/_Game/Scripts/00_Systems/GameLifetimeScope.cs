using VContainer;
using VContainer.Unity;
using GW_Devpirot.Systems;
using GW_Devpirot.Network;
using GW_Devpirot.UI;
using GW_Devpirot.Player;
using GW_Devpirot.Props;
using UnityEngine;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 게임(인게임) 씬에서 유효한 전역 의존성을 관리하는 LifetimeScope입니다.
    ///         NetworkManager는 상위 RootLifetimeScope로부터 자동 주입됩니다.
    /// [작성자]: 윤승종
    /// [최적화 날짜]: 2026-04-27
    /// </summary>
    public class GameLifetimeScope : LifetimeScope
    {
        #region 에디터 설정
        [Header("핵심 서비스 (Managers)")]
        [SerializeField] private NetworkManager m_networkManager;
        [SerializeField] private PlayerSpawner m_playerSpawner;

        [Header("최상위 UI (Router)")]
        [SerializeField] private InGameUIView m_inGameUIView;

        [Header("공통 데이터 및 설정")]
        [SerializeField] private GameSettingsManager m_settingsManager;
        [SerializeField] private SettingsView m_settingsView;
        #endregion

        #region 의존성 구성
        /// <summary>
        /// [기능]: 게임 씬 전용 의존성을 컨테이너에 등록합니다.
        /// </summary>
        protected override void Configure(IContainerBuilder builder)
        {
            Debug.Log("[GameLifetimeScope] 최적화된 컨테이너 구성 시작");

            // ----- 1. 필수 서비스 레이어 등록 -----
            
            // [GlobalPhysicsManager]: 씬에서 물리 동기화를 담당
            var physicsManager = FindAnyObjectByType<GlobalPhysicsManager>(FindObjectsInactive.Include);
            if (physicsManager != null)
            {
                builder.RegisterComponent(physicsManager).AsSelf().AsImplementedInterfaces();
            }

            // [NetworkManager]: 상위 스코프가 없을 때만 폴백 등록
            if (Parent == null)
            {
                RegisterNetworkManagerFallback(builder);
            }

            // [PlayerSpawner]: 플레이어 생성 관리
            if (m_playerSpawner == null) m_playerSpawner = FindAnyObjectByType<PlayerSpawner>(FindObjectsInactive.Include);
            if (m_playerSpawner != null)
            {
                builder.RegisterComponent(m_playerSpawner);
            }

            // ----- 2. UI 레이어 등록 (Central Router 기반) -----
            
            // InGameUIView (모든 서브 뷰의 초기화와 의존성 분배를 전담)
            if (m_inGameUIView == null) m_inGameUIView = FindAnyObjectByType<InGameUIView>(FindObjectsInactive.Include);
            if (m_inGameUIView != null) 
            {
                builder.RegisterComponent(m_inGameUIView);
            }
            else
            {
                Debug.LogWarning("[GameLifetimeScope] InGameUIView가 인스펙터에 할당되지 않았습니다. 수동 탐색을 시도합니다.");
            }

            // UI 비즈니스 로직 (ViewModels & Logics)
            builder.Register<InventoryViewModel>(Lifetime.Scoped);
            builder.Register<InteractionViewModel>(Lifetime.Scoped);
            builder.Register<PauseMenuLogic>(Lifetime.Scoped);
            builder.Register<PauseMenuViewModel>(Lifetime.Scoped);

            // [Common UI]: 설정 매니저 및 뷰
            if (m_settingsManager == null) m_settingsManager = FindAnyObjectByType<GameSettingsManager>(FindObjectsInactive.Include);
            if (m_settingsManager != null) builder.RegisterComponent(m_settingsManager);

            if (m_settingsView == null) m_settingsView = FindAnyObjectByType<SettingsView>(FindObjectsInactive.Include);
            if (m_settingsView != null) builder.RegisterComponent(m_settingsView);

            // ----- 3. 명시적 주입 제어 (Build Callback) -----
            builder.RegisterBuildCallback(resolver =>
            {
                Debug.Log("[GameLifetimeScope] 명시적 주입 시작 (최적화 모드)");
                
                // 매니저 주입
                if (m_playerSpawner != null) resolver.Inject(m_playerSpawner);
                
                // [Crucial]: InGameUIView를 먼저 주입하여 하위 서브 뷰(Inventory, Interaction 등)를 동기적으로 초기화
                if (m_inGameUIView != null) resolver.Inject(m_inGameUIView);
                
                if (m_settingsManager != null) resolver.Inject(m_settingsManager);
                if (m_settingsView != null) resolver.Inject(m_settingsView);

                // [Fix]: 씬에 미리 배치된 오브젝트(Scene Objects)들은 
                // VContainerNetworkObjectProvider를 타지 못하므로 명시적으로 주입해야 합니다.
                var scenePlayers = FindObjectsByType<NetworkCharacterBridge>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var player in scenePlayers)
                {
                    // 플레이어 오브젝트에 붙은 모든 컴포넌트(인벤토리, 컨트롤러 등)에 주입
                    var components = player.GetComponentsInChildren<MonoBehaviour>(true);
                    foreach (var comp in components)
                    {
                        if (comp != null) resolver.Inject(comp);
                    }
                }

                var sceneProps = FindObjectsByType<InteractableProp>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var prop in sceneProps)
                {
                    resolver.Inject(prop);
                }

                Debug.Log($"[GameLifetimeScope] 씬 객체 주입 완료 (플레이어: {scenePlayers.Length}, 사물: {sceneProps.Length})");
            });
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [기능]: RootLifetimeScope 없이 단독으로 씬에 진입할 때 유효한 NetworkManager를 탐색합니다.
        /// </summary>
        private void RegisterNetworkManagerFallback(IContainerBuilder builder)
        {
            NetworkManager target = m_networkManager;

            if (target != null && target.gameObject == null) target = null;

            if (target == null)
            {
                var candidates = FindObjectsByType<NetworkManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var candidate in candidates)
                {
                    if (candidate == null || candidate.gameObject == null) continue;
                    if (candidate.gameObject.scene.name == "DontDestroyOnLoad")
                    {
                        target = candidate;
                        break;
                    }
                    target = candidate;
                }
            }

            if (target != null)
            {
                builder.RegisterComponent(target).AsSelf().AsImplementedInterfaces();
                Debug.Log($"[GameLifetimeScope] NetworkManager 폴백 등록 완료: {target.name}");
            }
        }
        #endregion
    }
}

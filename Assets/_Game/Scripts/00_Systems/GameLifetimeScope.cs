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
    ///         Parent 스코프가 설정되지 않은 경우, 씬 내에서 유효한 인스턴스를 직접 탐색합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class GameLifetimeScope : LifetimeScope
    {
        protected override void Awake()
        {
            base.Awake();
            Debug.Log("[GameLifetimeScope] Awake 완료 (base.Awake 호출됨)");
        }
        #region 에디터 설정
        [Header("물리/네트워크 서비스")]
        [SerializeField] private NetworkManager m_networkManager;
        [SerializeField] private PlayerSpawner m_playerSpawner;
        [SerializeField] private NetworkObjectInjector m_networkObjectInjector;

        [Header("인게임 UI")]
        [SerializeField] private InGameUIView m_inGameUIView;
        [SerializeField] private InventoryUI m_inventoryUI;
        [SerializeField] private InteractionUI m_interactionUI;

        [Header("설정/일시정지 UI")]
        [SerializeField] private GameSettingsManager m_settingsManager;
        [SerializeField] private SettingsView m_settingsView;
        [SerializeField] private PauseMenuView m_pauseMenuView;

        [Header("플레이어 입력")]
        [SerializeField] private PlayerInputHandler m_playerInputHandler;
        #endregion

        #region 의존성 구성
        /// <summary>
        /// [기능]: 게임 씬 전용 의존성을 컨테이너에 등록합니다.
        ///         NetworkManager는 RootLifetimeScope(Parent)에서 해소됩니다.
        ///         Parent 미설정 시 씬 내 탐색으로 폴백합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-04-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 네임스페이스 적용, #region 포맷 수정, RootLifetimeScope 기반 구조 전환,
        ///              NetworkManager 검색 로직 간소화, InteractionUI DI 등록 확정
        /// </summary>
        protected override void Configure(IContainerBuilder builder)
        {
            Debug.Log("[GameLifetimeScope] Configure 시작");

            // [Note]: Parent 스코프 자동 탐색 실패 시 로그만 출력합니다. (Parent 속성은 Read-only)
            if (Parent == null)
            {
                var roots = FindObjectsByType<RootLifetimeScope>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var root in roots)
                {
                    if (root.gameObject.scene.name == "DontDestroyOnLoad")
                    {
                        Debug.Log($"[GameLifetimeScope] 유효한 RootLifetimeScope 발견: {root.name}. (수동 연결은 Inspector를 권장합니다)");
                        break;
                    }
                }
            }

            // ----- 필수 서비스 레이어 등록 -----
            // [GlobalPhysicsManager]: 인게임 씬에서 필수적인 물리 동기화 매니저를 등록합니다.
            var physicsManager = FindAnyObjectByType<GlobalPhysicsManager>(FindObjectsInactive.Include);
            if (physicsManager != null)
            {
                builder.RegisterComponent(physicsManager).AsSelf().AsImplementedInterfaces();
                Debug.Log("[GameLifetimeScope] GlobalPhysicsManager 등록 완료");
            }
            else
            {
                Debug.LogWarning("[GameLifetimeScope] GlobalPhysicsManager를 씬에서 찾을 수 없습니다.");
            }

            // [NetworkManager]: 상위 RootLifetimeScope(Root)가 존재할 경우 해당 인스턴스를 계승합니다.
            // 씬 전환 시의 섀도잉(Shadowing) 방지를 위해 부모 스코프가 없을 때만 직접 등록을 시도합니다.
            if (Parent == null)
            {
                RegisterNetworkManagerFallback(builder);
            }
            else
            {
                Debug.Log("[GameLifetimeScope] 상위 스코프를 감지했습니다. NetworkManager 등록을 부모에게 위임합니다.");
            }

            // [NetworkObjectInjector]: RootLifetimeScope에서 전역 등록되어 주입되므로 로컬 탐색을 제거합니다.

            // PlayerSpawner
            if (m_playerSpawner == null) m_playerSpawner = FindAnyObjectByType<PlayerSpawner>(FindObjectsInactive.Include);
            if (m_playerSpawner != null)
            {
                builder.RegisterComponent(m_playerSpawner);
                Debug.Log("[GameLifetimeScope] PlayerSpawner 등록 완료");
            }
            else
            {
                Debug.LogError("[GameLifetimeScope] PlayerSpawner를 씬에서 찾을 수 없습니다!");
            }

            // ----- UI 레이어 등록 (Safe Search) -----
            
            // InGameUIView
            if (m_inGameUIView == null) m_inGameUIView = FindAnyObjectByType<InGameUIView>(FindObjectsInactive.Include);
            if (m_inGameUIView != null) 
            {
                builder.RegisterComponent(m_inGameUIView);
                Debug.Log("[GameLifetimeScope] InGameUIView 등록 완료");
            }
            else Debug.LogWarning("[GameLifetimeScope] InGameUIView를 씬에서 찾을 수 없습니다.");

            // Inventory System (MVVM)
            builder.Register<InventoryViewModel>(Lifetime.Scoped);
            if (m_inventoryUI == null) m_inventoryUI = FindAnyObjectByType<InventoryUI>(FindObjectsInactive.Include);
            if (m_inventoryUI != null) 
            {
                builder.RegisterComponent(m_inventoryUI);
                Debug.Log("[GameLifetimeScope] InventoryUI 등록 완료");
            }
            else Debug.LogError("[GameLifetimeScope] InventoryUI를 씬에서 찾을 수 없습니다!");

            // Interaction System (MVVM)
            builder.Register<InteractionViewModel>(Lifetime.Scoped);
            if (m_interactionUI == null) m_interactionUI = FindAnyObjectByType<InteractionUI>(FindObjectsInactive.Include);
            if (m_interactionUI != null) 
            {
                builder.RegisterComponent(m_interactionUI);
                Debug.Log("[GameLifetimeScope] InteractionUI 등록 완료");
            }
            else Debug.LogWarning("[GameLifetimeScope] InteractionUI를 씬에서 찾을 수 없습니다.");

            // GameSettingsManager
            if (m_settingsManager == null) m_settingsManager = FindAnyObjectByType<GameSettingsManager>(FindObjectsInactive.Include);
            if (m_settingsManager != null) 
            {
                builder.RegisterComponent(m_settingsManager);
            }

            // SettingsView
            if (m_settingsView == null) m_settingsView = FindAnyObjectByType<SettingsView>(FindObjectsInactive.Include);
            if (m_settingsView != null) 
            {
                builder.RegisterComponent(m_settingsView);
            }

            // PauseMenu
            builder.Register<PauseMenuLogic>(Lifetime.Scoped);
            builder.Register<PauseMenuViewModel>(Lifetime.Scoped);
            if (m_pauseMenuView == null) m_pauseMenuView = FindAnyObjectByType<PauseMenuView>(FindObjectsInactive.Include);
            if (m_pauseMenuView != null) 
            {
                builder.RegisterComponent(m_pauseMenuView);
            }

            // [New]: PlayerInputHandler 등록 (씬 배치 플레이어 대응)
            var sceneInputHandlers = FindObjectsByType<PlayerInputHandler>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var handler in sceneInputHandlers)
            {
                builder.RegisterComponent(handler);
            }
            if (sceneInputHandlers.Length > 0)
                Debug.Log($"[GameLifetimeScope] PlayerInputHandler {sceneInputHandlers.Length}개 등록 완료");

            // [Fix]: 씬에 이미 존재하는 인스턴스들에 대해 명시적으로 의존성 주입을 실행합니다.
            builder.RegisterBuildCallback(resolver =>
            {
                Debug.Log("[GameLifetimeScope] Build 완료 - 명시적 Inject 시작");
                // [Optimization]: GlobalPhysicsManager는 RootLifetimeScope에서 관리되므로 여기서 별도 주입 관리를 최소화합니다.
                
                if (m_playerSpawner != null) resolver.Inject(m_playerSpawner);
                if (m_networkObjectInjector != null) resolver.Inject(m_networkObjectInjector);
                
                if (m_inGameUIView != null) resolver.Inject(m_inGameUIView);
                if (m_inventoryUI != null) resolver.Inject(m_inventoryUI);
                if (m_interactionUI != null) resolver.Inject(m_interactionUI);
                if (m_settingsManager != null) resolver.Inject(m_settingsManager);
                if (m_settingsView != null) resolver.Inject(m_settingsView);
                if (m_pauseMenuView != null) resolver.Inject(m_pauseMenuView);
                if (m_playerInputHandler != null) resolver.Inject(m_playerInputHandler);

                // [New]: 씬에 미리 배치된 플레이어 관련 컴포넌트들을 명시적으로 주입합니다.
                var scenePlayers = FindObjectsByType<NetworkCharacterBridge>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var player in scenePlayers)
                {
                    // [Fix]: InjectGameObject는 자식까지 재귀적으로 주입하지 않을 수 있으므로,
                    // 모든 MonoBehaviour를 찾아 수동으로 주입하여 주입 누락을 방지합니다.
                    var components = player.GetComponentsInChildren<MonoBehaviour>(true);
                    foreach (var comp in components)
                    {
                        if (comp != null) resolver.Inject(comp);
                    }
                    Debug.Log($"[GameLifetimeScope] 씬 배치 플레이어({player.name}) 하위 컴포넌트 전체 주입 완료");
                }

                // [New]: 씬에 배치된 일반 사물(InteractableProp)들에 대한 의존성 주입을 수행합니다.
                // 이들은 폭발 시 아이템 드롭 등을 위해 NetworkManager/ItemDatabase 참조가 필수적입니다.
                var sceneProps = FindObjectsByType<InteractableProp>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var prop in sceneProps)
                {
                    if (prop != null) resolver.Inject(prop);
                }
                if (sceneProps.Length > 0)
                    Debug.Log($"[GameLifetimeScope] 씬 배치 사물(InteractableProp) {sceneProps.Length}개 주입 완료");

                // [New]: 씬 전체에서 PlayerInputHandler를 다시 한번 스캔하여 주입 누락을 방지합니다.
                foreach (var handler in sceneInputHandlers)
                {
                    if (handler != null)
                    {
                        resolver.Inject(handler);
                        Debug.Log($"[GameLifetimeScope] 씬 배치 입력 핸들러 수동 주입 완료: {handler.name}");
                    }
                }

                Debug.Log("[GameLifetimeScope] 명시적 Inject 완료");
            });
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [기능]: RootLifetimeScope 없이 단독으로 씬에 진입할 때(에디터 직접 재생 등)
        ///         유효한 NetworkManager를 씬에서 탐색하여 등록합니다.
        ///         중복 인스턴스(IsDuplicate) 필터링을 포함합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void RegisterNetworkManagerFallback(IContainerBuilder builder)
        {
            NetworkManager target = m_networkManager;

            // [Fix]: 인스펙터에 할당된 매니저가 중복(IsDuplicate)이거나 파괴 중(Fake Null)이면 무시합니다.
            if (target != null && (target.IsDuplicate || target.gameObject == null))
            {
                Debug.LogWarning($"[GameLifetimeScope] 인스펙터에 할당된 NetworkManager({target.gameObject.name})는 중복 또는 유효하지 않은 인스턴스이므로 폴백 탐색을 시작합니다.");
                target = null;
            }

            if (target == null)
            {
                var candidates = FindObjectsByType<NetworkManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < candidates.Length; i++)
                {
                    var candidate = candidates[i];
                    // [Fix]: 중복이거나 유효하지 않은 인스턴스는 후보에서 제외합니다.
                    if (candidate == null || candidate.IsDuplicate || candidate.gameObject == null)
                    {
                        continue;
                    }

                    // DontDestroyOnLoad 씬 우선 (정품 인스턴스일 확률이 매우 높음)
                    if (candidate.gameObject.scene.name == "DontDestroyOnLoad")
                    {
                        target = candidate;
                        break;
                    }

                    if (target == null)
                    {
                        target = candidate;
                    }
                }
            }

            if (target != null)
            {
                builder.RegisterComponent(target).AsSelf().AsImplementedInterfaces();
                Debug.Log($"[GameLifetimeScope] NetworkManager 폴백 등록 완료: {target.gameObject.name} (InstanceID: {target.gameObject.GetInstanceID()}, 씬: {target.gameObject.scene.name})");
            }
            else
            {
                Debug.LogError("[GameLifetimeScope] 유효한 NetworkManager를 찾을 수 없습니다. (중복 인스턴스만 존재하거나 씬에 매니저가 없습니다.)");
            }
        }
        #endregion
    }
}

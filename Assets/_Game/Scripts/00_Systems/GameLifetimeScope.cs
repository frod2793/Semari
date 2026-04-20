using VContainer;
using VContainer.Unity;
using GW_Devpirot.Systems;
using GW_Devpirot.Network;
using GW_Devpirot.UI;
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
        #region 에디터 설정
        [Header("물리/네트워크 서비스")]
        [SerializeField] private GlobalPhysicsManager m_physicsManager;
        [SerializeField] private NetworkManager m_networkManager;
        [SerializeField] private PlayerSpawner m_playerSpawner;

        [Header("인게임 UI")]
        [SerializeField] private InGameUIView m_inGameUIView;
        [SerializeField] private InventoryUI m_inventoryUI;
        [SerializeField] private InteractionUI m_interactionUI;

        [Header("설정/일시정지 UI")]
        [SerializeField] private GameSettingsManager m_settingsManager;
        [SerializeField] private SettingsView m_settingsView;
        [SerializeField] private PauseMenuView m_pauseMenuView;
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
            // ----- GlobalPhysicsManager -----
            if (m_physicsManager != null)
            {
                builder.RegisterComponent(m_physicsManager);
            }
            else
            {
                builder.RegisterComponentInHierarchy<GlobalPhysicsManager>();
            }

            // ----- NetworkManager -----
            // Parent(RootLifetimeScope)가 있다면 자동 해소됩니다.
            // 없는 경우(단독 씬 진입, 에디터 직접 Play 등)에만 직접 등록합니다.
            if (Parent == null)
            {
                RegisterNetworkManagerFallback(builder);
            }

            // ----- PlayerSpawner -----
            if (m_playerSpawner != null)
            {
                builder.RegisterComponent(m_playerSpawner);
            }
            else
            {
                builder.RegisterComponentInHierarchy<PlayerSpawner>();
            }

            // ----- InGameUIView -----
            if (m_inGameUIView != null)
            {
                builder.RegisterComponent(m_inGameUIView);
            }
            else
            {
                builder.RegisterComponentInHierarchy<InGameUIView>();
            }

            // ----- InventoryUI -----
            if (m_inventoryUI != null)
            {
                builder.RegisterComponent(m_inventoryUI);
            }
            else
            {
                builder.RegisterComponentInHierarchy<InventoryUI>();
            }

            // ----- Interaction System (MVVM) -----
            builder.Register<InteractionViewModel>(Lifetime.Scoped);
            if (m_interactionUI != null)
            {
                builder.RegisterComponent(m_interactionUI);
            }
            else
            {
                builder.RegisterComponentInHierarchy<InteractionUI>();
            }

            // ----- GameSettingsManager -----
            if (m_settingsManager != null)
            {
                builder.RegisterComponent(m_settingsManager);
            }
            else
            {
                builder.RegisterComponentInHierarchy<GameSettingsManager>();
            }

            // ----- SettingsView -----
            if (m_settingsView != null)
            {
                builder.RegisterComponent(m_settingsView);
            }
            else
            {
                builder.RegisterComponentInHierarchy<SettingsView>();
            }

            // ----- NetworkObjectInjector (네트워크 스폰 객체 DI 주입 인프라) -----
            builder.RegisterComponentInHierarchy<NetworkObjectInjector>();

            // ----- PauseMenu -----
            builder.Register<PauseMenuLogic>(Lifetime.Scoped);
            builder.Register<PauseMenuViewModel>(Lifetime.Scoped);
            if (m_pauseMenuView != null)
            {
                builder.RegisterComponent(m_pauseMenuView);
            }
            else
            {
                builder.RegisterComponentInHierarchy<PauseMenuView>();
            }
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

            // [Fix]: 인스펙터에 할당된 매니저가 중복(IsDuplicate)이면 무시합니다.
            if (target != null && target.IsDuplicate)
            {
                target = null;
            }

            if (target == null)
            {
                var candidates = FindObjectsByType<NetworkManager>(FindObjectsSortMode.None);
                for (int i = 0; i < candidates.Length; i++)
                {
                    var candidate = candidates[i];
                    // [Fix]: 중복이거나 유효하지 않은 인스턴스는 후보에서 제외합니다.
                    if (candidate == null || candidate.IsDuplicate)
                    {
                        continue;
                    }

                    // DontDestroyOnLoad 씬 우선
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

using VContainer;
using VContainer.Unity;
using GW_Devpirot.Systems;
using GW_Devpirot.Network;
using GW_Devpirot.UI;
using UnityEngine;

/// <summary>
/// [설명]: 게임 씬 전역의 의존성을 관리하는 LifetimeScope입니다.
/// [작성자]: 윤승종
/// </summary>
public class GameLifetimeScope : LifetimeScope
{
    # region 에디터 설정
    [SerializeField] private GlobalPhysicsManager m_physicsManager;
    [SerializeField] private NetworkManager m_networkManager;
    [SerializeField] private PlayerSpawner m_playerSpawner;
    [SerializeField] private InGameUIView m_inGameUIView;
    [SerializeField] private InventoryUI m_inventoryUI;
    [SerializeField] private InteractionUI m_interactionUI;
    [SerializeField] private GameSettingsManager m_settingsManager;
    [SerializeField] private SettingsView m_settingsView;
    [SerializeField] private PauseMenuView m_pauseMenuView;
    # endregion

    /// <summary>
    /// [설명]: 의존성 주입을 위한 컨테이너를 구성합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-03-29
    /// [마지막 수정 작성자]: Gemini
    /// [수정 내용]: PauseMenu 및 SettingsUI 의존성 등록 추가
    /// </summary>
    /// <param name="builder">컨테이너 빌더</param>
    protected override void Configure(IContainerBuilder builder)
    {
        // GlobalPhysicsManager 등록
        // ... (이전 코드 유지)
        if (m_physicsManager != null) builder.RegisterComponent(m_physicsManager);
        else builder.RegisterComponentInHierarchy<GlobalPhysicsManager>();

        // NetworkManager 등록 (중복 인스턴스 제외 필터링)
        NetworkManager validManager = m_networkManager;
        var managers = FindObjectsByType<NetworkManager>(FindObjectsSortMode.None);
        
        foreach (var manager in managers)
        {
            if (manager != null && !manager.IsDuplicate)
            {
                // DDOL 씬에 있는 매니저를 찾으면 즉시 확정
                if (manager.gameObject.scene.name == "DontDestroyOnLoad")
                {
                    validManager = manager;
                    break;
                }
                validManager = manager; // 일단 유효한 후보로 저장
            }
        }

        if (validManager != null)
        {
            builder.RegisterComponent(validManager).AsSelf().AsImplementedInterfaces();
            Debug.Log($"[GameLifetimeScope] 유효한 NetworkManager 등록 완료: {validManager.gameObject.name} (Scene: {validManager.gameObject.scene.name}, Hash: {validManager.GetHashCode()})");
        }
        else
        {
            Debug.LogError("[GameLifetimeScope] 유효한 NetworkManager를 찾을 수 없습니다!");
        }

        // PlayerSpawner 등록
        if (m_playerSpawner != null) builder.RegisterComponent(m_playerSpawner);
        else builder.RegisterComponentInHierarchy<PlayerSpawner>();

        // InGameUIView 등록
        if (m_inGameUIView != null) builder.RegisterComponent(m_inGameUIView);
        else builder.RegisterComponentInHierarchy<InGameUIView>();

        // InventoryUI 등록
        if (m_inventoryUI != null) builder.RegisterComponent(m_inventoryUI);
        else builder.RegisterComponentInHierarchy<InventoryUI>();

        // InteractionUI 등록
        if (m_interactionUI != null) builder.RegisterComponent(m_interactionUI);
        else builder.RegisterComponentInHierarchy<InteractionUI>();

        // GameSettingsManager 등록
        if (m_settingsManager != null) builder.RegisterComponent(m_settingsManager);
        else builder.RegisterComponentInHierarchy<GameSettingsManager>();

        // SettingsView 등록
        if (m_settingsView != null) builder.RegisterComponent(m_settingsView);
        else builder.RegisterComponentInHierarchy<SettingsView>();

        // Pause Menu 등록
        builder.Register<PauseMenuLogic>(Lifetime.Scoped);
        builder.Register<PauseMenuViewModel>(Lifetime.Scoped);
        if (m_pauseMenuView != null) builder.RegisterComponent(m_pauseMenuView);
        else builder.RegisterComponentInHierarchy<PauseMenuView>();
    }
}

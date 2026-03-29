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
    # endregion

    /// <summary>
    /// [설명]: 의존성 주입을 위한 컨테이너를 구성합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-03-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: UI 컴포넌트들의 명시적 등록 방식 도입
    /// </summary>
    /// <param name="builder">컨테이너 빌더</param>
    protected override void Configure(IContainerBuilder builder)
    {
        // GlobalPhysicsManager 등록
        if (m_physicsManager != null)
        {
            builder.RegisterComponent(m_physicsManager);
        }
        else
        {
            builder.RegisterComponentInHierarchy<GlobalPhysicsManager>();
        }

        // NetworkManager 등록
        if (m_networkManager != null)
        {
            builder.RegisterComponent(m_networkManager);
        }
        else
        {
            builder.RegisterComponentInHierarchy<NetworkManager>();
        }

        // PlayerSpawner 등록
        if (m_playerSpawner != null)
        {
            builder.RegisterComponent(m_playerSpawner);
        }
        else
        {
            builder.RegisterComponentInHierarchy<PlayerSpawner>();
        }

        // InGameUIView 등록 (명시적 필드 우선, 없을 경우 하이라키 탐색)
        if (m_inGameUIView != null)
        {
            builder.RegisterComponent(m_inGameUIView);
        }
        else
        {
            builder.RegisterComponentInHierarchy<InGameUIView>();
        }

        // InventoryUI 등록
        if (m_inventoryUI != null)
        {
            builder.RegisterComponent(m_inventoryUI);
        }
        else
        {
            builder.RegisterComponentInHierarchy<InventoryUI>();
        }

        // InteractionUI 등록 (선택 사항이지만 일관성을 위해 등록)
        if (m_interactionUI != null)
        {
            builder.RegisterComponent(m_interactionUI);
        }
        else
        {
            builder.RegisterComponentInHierarchy<InteractionUI>();
        }

        // GameSettingsManager 등록
        if (m_settingsManager != null)
        {
            builder.RegisterComponent(m_settingsManager);
        }
        else
        {
            builder.RegisterComponentInHierarchy<GameSettingsManager>();
        }

        // SettingsView 등록
        if (m_settingsView != null)
        {
            builder.RegisterComponent(m_settingsView);
        }
        else
        {
            builder.RegisterComponentInHierarchy<SettingsView>();
        }
    }
}

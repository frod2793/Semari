using VContainer;
using VContainer.Unity;
using GW_Devpirot.Systems;
using GW_Devpirot.Systems.Audio;
using GW_Devpirot.Network;
using GW_Devpirot.UI;
using GW_Devpirot.Player;
using GW_Devpirot.Props;
using GW_Devpirot.Minimap;
using UnityEngine;
using GW_Devpirot.Managers;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 게임(인게임) 씬에서 유효한 전역 의존성을 관리하는 LifetimeScope입니다.
    ///         NetworkManager는 상위 RootLifetimeScope로부터 자동 주입됩니다.
    /// [작성자]: 윤승종
    /// [최적화 날짜]: 2026-06-20
    /// </summary>
    public class GameLifetimeScope : LifetimeScope
    {
        private System.IDisposable m_voiceBinding;

        #region 에디터 설정 (Inspector)
        [Header("핵심 서비스 (Managers)")]
        [SerializeField] private NetworkManager m_networkManager;
        [SerializeField] private PlayerSpawner m_playerSpawner;

        [Header("공통 데이터 및 설정")]
        [SerializeField] private GameSettingsManager m_settingsManager;
        #endregion

        #region 의존성 구성 (Dependency Configuration)
        /// <summary>
        /// [기능]: 게임 씬 전용 의존성을 컨테이너에 등록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 뷰(View) 직접 참조 SerializeField 등록 금지 규칙 준수를 위해 RegisterComponentInHierarchy로 대체 및 중괄호 누락 복구
        /// </summary>
        /// <param name="builder">VContainer 빌더 객체</param>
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

            // [NetworkManager & AudioService]: 상위 스코프가 없을 때만 폴백 등록
            if (Parent == null)
            {
                RegisterNetworkManagerFallback(builder);
                RegisterAudioServiceFallback(builder);
            }

            // [PlayerSpawner]: 플레이어 생성 관리
            if (m_playerSpawner == null)
            {
                m_playerSpawner = FindAnyObjectByType<PlayerSpawner>(FindObjectsInactive.Include);
            }

            if (m_playerSpawner != null)
            {
                builder.RegisterComponent(m_playerSpawner);
            }

            // ----- 2. UI 레이어 등록 (Central Router 기반) -----
            
            // InGameUIView & SettingsView (씬 하이어라키에서 자동 탐색하여 등록)
            builder.RegisterComponentInHierarchy<InGameUIView>().AsSelf();
            builder.RegisterComponentInHierarchy<SettingsView>().AsSelf();
            // Factory 등록은 수동 Inject와 달리 컨테이너의 IDisposable 추적 대상입니다.
            builder.Register<GW_Devpirot.Network.Voice.VoiceSettingsBinding>(resolver =>
                resolver.Resolve<SettingsView>().GetComponentInChildren<GW_Devpirot.Network.Voice.VoiceSettingsBinding>(true), Lifetime.Scoped);
            builder.RegisterComponentInHierarchy<MissionUIView>().AsSelf();
            builder.RegisterComponentInHierarchy<InGameHUDView>().AsSelf();
            builder.RegisterComponentInHierarchy<RoundResultView>().AsSelf();
            builder.RegisterComponentInHierarchy<GameManager>().AsSelf();
            builder.RegisterComponentInHierarchy<MissionManager>().AsSelf();
            builder.RegisterComponentInHierarchy<StageManager>().AsSelf();
            builder.RegisterComponentInHierarchy<EscapeZone>().AsSelf();

            // UI 비즈니스 로직 (ViewModels & Logics)
            builder.Register<InventoryViewModel>(Lifetime.Scoped);
            builder.Register<InteractionViewModel>(Lifetime.Scoped);
            builder.Register<PauseMenuLogic>(Lifetime.Scoped);
            builder.Register<PauseMenuViewModel>(Lifetime.Scoped);
            builder.Register<MissionViewModel>(Lifetime.Scoped);
            builder.Register<InGameClockLogic>(Lifetime.Scoped);
            builder.Register<LinearBagCapacityPolicy>(Lifetime.Scoped).As<IBagCapacityPolicy>();
            builder.Register<FusionMinimapWorldStateSource>(Lifetime.Scoped).As<IMinimapWorldStateSource>();
            builder.RegisterEntryPoint<InGameHUDViewModel>().AsSelf();
            builder.RegisterEntryPoint<RoundResultViewModel>().AsSelf();

            // [Common UI]: 설정 매니저
            if (m_settingsManager == null)
            {
                m_settingsManager = FindAnyObjectByType<GameSettingsManager>(FindObjectsInactive.Include);
            }

            if (m_settingsManager != null)
            {
                builder.RegisterComponent(m_settingsManager);
            }

            // ----- 3. EntryPoint 등록 (명시적 초기화 및 주입 자동화) -----
            // [Fix]: 빌드 콜백 내 무거운 수동 룩업 및 해소를 진입점 클래스(GameSceneLifecycleHandler)로 이관
            builder.RegisterEntryPoint<GameSceneLifecycleHandler>();

            // ----- 4. 명시적 주입 제어 및 오디오 설정 바인딩 (Build Callback) -----
            builder.RegisterBuildCallback(resolver =>
            {
                Debug.Log("[GameLifetimeScope] 명시적 주입 시작 (경량화 모드)");

                // 기존 등록된 SettingsView 아래의 음성 조립 객체만 주입합니다.
                if (resolver.TryResolve<SettingsView>(out var settingsView) && settingsView != null)
                {
                    var voiceBinding = resolver.Resolve<GW_Devpirot.Network.Voice.VoiceSettingsBinding>();
                    if (voiceBinding != null)
                    {
                        m_voiceBinding = voiceBinding;
                        resolver.Inject(voiceBinding);
                    }
                }

                // 매니저 주입
                if (m_playerSpawner != null)
                {
                    resolver.Inject(m_playerSpawner);
                }

                if (m_settingsManager != null)
                {
                    resolver.Inject(m_settingsManager);
                }

                // 오디오 서비스에 현재 씬의 GameSettingsManager 바인딩
                var settingsMgr = m_settingsManager;
                if (settingsMgr == null)
                {
                    resolver.TryResolve<GameSettingsManager>(out settingsMgr);
                }

                if (resolver.TryResolve<GameAudioService>(out var audioService) && settingsMgr != null)
                {
                    audioService.AttachSettings(settingsMgr);
                }
            });
        }

        /// <summary>[기능]: 씬 종료 시 관리 참조로 음성 구독을 정리하고 기존 오디오 수명을 종료합니다. [작성자]: 윤승종</summary>
        protected override void OnDestroy()
        {
            m_voiceBinding?.Dispose();
            m_voiceBinding = null;
            if (Container != null && Container.TryResolve<GameAudioService>(out var audioService))
            {
                audioService.AttachSettings(null);
            }
            base.OnDestroy();
        }
        #endregion

        #region 내부 로직 (Private Methods)
        /// <summary>
        /// [기능]: RootLifetimeScope 없이 단독으로 씬에 진입할 때 유효한 NetworkManager를 탐색합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중괄호 누락 복구 및 for 루프 최적화
        /// </summary>
        /// <param name="builder">VContainer 빌더 객체</param>
        private void RegisterNetworkManagerFallback(IContainerBuilder builder)
        {
            NetworkManager target = m_networkManager;

            if (target != null && target.gameObject == null)
            {
                target = null;
            }

            if (target == null)
            {
                var candidates = FindObjectsByType<NetworkManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < candidates.Length; i++)
                {
                    var candidate = candidates[i];
                    if (candidate == null || candidate.gameObject == null)
                    {
                        continue;
                    }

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

        /// <summary>
        /// [기능]: RootLifetimeScope 없이 단독으로 씬 진입 시 오디오 서비스 폴백을 등록합니다.
        /// </summary>
        private void RegisterAudioServiceFallback(IContainerBuilder builder)
        {
            builder.Register<GameAudioService>(resolver => new GameAudioService(null), Lifetime.Singleton)
                   .As<IGameAudioService>()
                   .AsSelf();
            Debug.Log("[GameLifetimeScope] AudioService 폴백 등록 완료 (Catalog null)");
        }
        #endregion
    }
}

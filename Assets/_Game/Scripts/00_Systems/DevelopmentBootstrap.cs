using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cysharp.Threading.Tasks;
using GW_Devpirot.Network;
using System;
using System.Threading;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 에디터 환경에서 빠른 테스트를 위해 자동으로 호스트 모드로 게임을 시작합니다.
    /// [작성자]: 윤승종
    /// </summary>
    using VContainer;

    public class DevelopmentBootstrap : MonoBehaviour
    {
        /// <summary>
        /// [설명]: VContainer를 통해 주입된 전역 네트워크 매니저입니다.
        /// </summary>
        [Inject]
        public NetworkManager NetworkManagerInjected { get; set; }

        [Header("테스트 설정")]
        [SerializeField] private bool m_autoStartInEditor = true;
        [SerializeField] private GameMode m_autoStartMode = GameMode.Single;
        [SerializeField] private string m_roomName = "DevRoom";
        [SerializeField] private bool m_useScenePlayer = false;
        [SerializeField] private GameObject m_NetworkManagerPrefab;
        public static bool UseScenePlayer { get; private set; }

        private void Awake()
        {
            Debug.Log($"[개발] 부트스트랩 Awake (에디터 여부: {Application.isEditor}, 자동시작: {m_autoStartInEditor})");
            if (Application.isEditor && m_autoStartInEditor)
            {
                UseScenePlayer = m_useScenePlayer;
                Debug.Log($"[개발] 씬 플레이어 모드 설정: {UseScenePlayer}");
            }
        }

        private void Start()
        {
            RunBootstrapAsync(this.GetCancellationTokenOnDestroy()).Forget();
        }

        /// <summary>
        /// [기능]: 에디터 자동 호스트 시작 과정을 취소 가능한 UniTask로 실행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: async void와 무제한 대기를 제거하고 생성한 NetworkManager를 즉시 연결합니다.
        /// </summary>
        private async UniTask RunBootstrapAsync(CancellationToken cancellationToken)
        {
            Debug.Log($"[개발] 부트스트랩 Start() 시작");
            
            // 에디터가 아니거나 자동 시작이 꺼져있으면 무시
            if (!Application.isEditor || !m_autoStartInEditor) 
            {
                Debug.LogWarning("[개발] 에디터가 아니거나 자동 시작이 꺼져있어 중단합니다.");
                return;
            }

            // 이미 Runner가 실행 중이면 무시 (씬 재로딩 등)
            // [Optimization] 단순 GameObject 검색보다 NetworkRunner 정적 메서드가 빠름
            if (NetworkRunner.GetRunnerForGameObject(gameObject) != null) 
            {
                 Debug.Log("[개발] 이미 실행 중인 Runner가 감지되어 중단합니다.");
                 return;
            }
            
            // [Optimization] 씬 전체 검색은 비용이 크므로, NetworkManager 인스턴스가 있으면 이미 Runner가 있을 가능성이 높음
            if (NetworkManagerInjected != null && NetworkManagerInjected.Runner != null)
            {
                 Debug.Log("[개발] NetworkManager와 Runner가 이미 존재하여 중단합니다.");
                 return;
            }

            // 굳이 FindFirstObjectByType을 또 호출할 필요가 있는지 확인 (위에서 Instance 체크로 충분할 수 있음)
            if (FindFirstObjectByType<NetworkRunner>() != null) 
            {
                 Debug.Log("[개발] 씬 내에 이미 NetworkRunner가 존재하여 중단합니다.");
                 return;
            }

            Debug.Log("[개발] 자동 부트스트랩 시퀀스 시작...");

            // NetworkManager 확인
            if (NetworkManagerInjected == null)
            {
                Debug.Log("[개발] NetworkManager 인스턴스가 없어 검색을 시도합니다.");
                var existingNM = FindFirstObjectByType<NetworkManager>(FindObjectsInactive.Include);
                if (existingNM != null)
                {
                    Debug.Log("[개발] 비활성화된 NetworkManager를 발견하여 활성화 및 할당합니다.");
                    existingNM.gameObject.SetActive(true);
                    NetworkManagerInjected = existingNM;
                }
                else
                {
                    if (m_NetworkManagerPrefab == null)
                    {
                        Debug.LogError("[DevelopmentBootstrap] NetworkManager 프리팹이 없어 자동 시작을 중단합니다.");
                        return;
                    }

                    Debug.LogWarning("[개발] NetworkManager를 찾을 수 없어 임시 매니저를 생성합니다.");
                    GameObject nmGO = GameObject.Instantiate(m_NetworkManagerPrefab); 
                    NetworkManagerInjected = nmGO.GetComponent<NetworkManager>();
                    
                    // 만약 PlayerSpawner도 없다면 추가 (씬 플레이어 감지용)
                    if (nmGO.GetComponent<PlayerSpawner>() == null)
                    {
                        var spawner = nmGO.AddComponent<PlayerSpawner>();
                        // 씬 플레이어 모드라면 프리펩 없이도 감지 로직은 동작함
                        Debug.Log("[개발] 임시 PlayerSpawner 컴포넌트를 추가했습니다.");
                    }
                }
                await UniTask.Yield(cancellationToken: cancellationToken);
            }

            if (NetworkManagerInjected != null)
            {
                Debug.Log($"[개발] 게임 시작 요청: {m_autoStartMode} (방 이름: {m_roomName})");
                await NetworkManagerInjected.StartGameAsync(m_autoStartMode, m_roomName);
                
                Debug.Log("[개발] 게임 시작 요청 완료. Runner 준비 대기 중...");
                
                await UniTask.WaitUntil(
                        () => NetworkManagerInjected.Runner != null && NetworkManagerInjected.Runner.IsRunning,
                        cancellationToken: cancellationToken)
                    .Timeout(TimeSpan.FromSeconds(10.0f));
                Debug.Log($"[개발] Runner 가동 완료. (Runner: {NetworkManagerInjected.Runner.name})");

                // [Fix] 테스트 환경을 위한 수동 스폰 트리거
                // [Optimization] 이미 NetworkManager를 알고 있으므로 Spawner 접근을 최적화할 수 있으면 좋음
                // 하지만 Spawner는 별도 컴포넌트일 수 있으므로 검색 유지 (단, 비활성 포함)
                var spawner = FindFirstObjectByType<PlayerSpawner>(FindObjectsInactive.Include);
                if (spawner != null)
                {
                    Debug.Log("[개발] PlayerSpawner 발견. 수동 스폰을 요청합니다.");
                    spawner.SpawnPlayer(NetworkManagerInjected.Runner.LocalPlayer).Forget();
                }
                else
                {
                    Debug.LogWarning("[개발-경고] PlayerSpawner를 찾을 수 없어 수동 스폰을 수행하지 못했습니다.");
                }
            }
        }
    }
}

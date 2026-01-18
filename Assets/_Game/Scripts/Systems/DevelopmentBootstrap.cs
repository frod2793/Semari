using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;
using Cysharp.Threading.Tasks;
using GW_Devpirot.Network;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 에디터 환경에서 빠른 테스트를 위해 자동으로 호스트 모드로 게임을 시작합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class DevelopmentBootstrap : MonoBehaviour
    {
        [Header("테스트 설정 (Test Settings)")]
        [SerializeField] private bool m_autoStartInEditor = true;
        [SerializeField] private GameMode m_autoStartMode = GameMode.Single;
        [SerializeField] private string m_roomName = "DevRoom";
        [SerializeField] private bool m_useScenePlayer = false;

        public static bool UseScenePlayer { get; private set; }

        private void Awake()
        {
            Debug.Log($"[Sequence-B0] DevelopmentBootstrap Awake (isEditor: {Application.isEditor}, autoStart: {m_autoStartInEditor})");
            if (Application.isEditor && m_autoStartInEditor)
            {
                UseScenePlayer = m_useScenePlayer;
                Debug.Log($"[Sequence-B1] UseScenePlayer set to {UseScenePlayer}");
            }
        }

        private async void Start()
        {
            Debug.Log($"[Sequence-B2] DevelopmentBootstrap Start() 실행됨");
            
            // 에디터가 아니거나 자동 시작이 꺼져있으면 무시
            if (!Application.isEditor || !m_autoStartInEditor) 
            {
                Debug.LogWarning("[Sequence-B2-Exit] 에디터가 아니거나 자동 시작이 꺼져있어 중단합니다.");
                return;
            }

            // 이미 Runner가 실행 중이면 무시 (씬 재로딩 등)
            if (NetworkRunner.GetRunnerForGameObject(gameObject) != null) 
            {
                 Debug.Log("[Sequence-B2-Exit] 이미 Runner가 감지되어 중단합니다.");
                 return;
            }
            if (FindFirstObjectByType<NetworkRunner>() != null) 
            {
                 Debug.Log("[Sequence-B2-Exit] 씬 내에 이미 NetworkRunner가 존재하여 중단합니다.");
                 return;
            }

            Debug.Log("[Sequence-B3] Auto-Bootstrap 시퀀스 시작...");

            // NetworkManager 확인
            if (NetworkManager.Instance == null)
            {
                Debug.Log("[Sequence-B4] NetworkManager.Instance가 없어 검색을 시작합니다.");
                var existingNM = FindFirstObjectByType<NetworkManager>(FindObjectsInactive.Include);
                if (existingNM != null)
                {
                    Debug.Log("[Sequence-B5] 비활성화된 NetworkManager 발견. 활성화합니다.");
                    existingNM.gameObject.SetActive(true);
                }
                else
                {
                    Debug.LogWarning("[Sequence-B5] NetworkManager를 찾을 수 없습니다. 테스트용 임시 매니저를 생성합니다.");
                    GameObject nmGO = new GameObject("NetworkManager_AutoStart");
                    existingNM = nmGO.AddComponent<NetworkManager>();
                    
                    // 만약 PlayerSpawner도 없다면 추가 (씬 플레이어 감지용)
                    if (nmGO.GetComponent<PlayerSpawner>() == null)
                    {
                        var spawner = nmGO.AddComponent<PlayerSpawner>();
                        // 씬 플레이어 모드라면 프리펩 없이도 감지 로직은 동작함
                        Debug.Log("[Sequence-B5-Add] 임시 PlayerSpawner 컴포넌트를 추가했습니다.");
                    }
                }
                await UniTask.Yield();
            }

            if (NetworkManager.Instance != null)
            {
                Debug.Log($"[Sequence-B6] StartGame 요청: {m_autoStartMode} (Room: {m_roomName})");
                await NetworkManager.Instance.StartGameAsync(m_autoStartMode, m_roomName);
                
                Debug.Log("[Sequence-B7] StartGameAsync 완료. Runner 준비 대기 중...");
                await UniTask.WaitUntil(() => NetworkManager.Instance.Runner != null && NetworkManager.Instance.Runner.IsRunning);
                Debug.Log($"[Sequence-B8] Runner 가동 완료. (Runner: {NetworkManager.Instance.Runner.name})");

                // [Fix] 테스트 환경을 위한 수동 스폰 트리거 (Sequence-1 시작점)
                var spawner = FindFirstObjectByType<PlayerSpawner>();
                if (spawner != null)
                {
                    Debug.Log("[Sequence-B9] PlayerSpawner 발견. 수동 스폰을 요청합니다.");
                    spawner.SpawnPlayer(NetworkManager.Instance.Runner.LocalPlayer).Forget();
                }
                else
                {
                    Debug.LogWarning("[Sequence-B9-Warning] PlayerSpawner를 찾을 수 없어 수동 스폰을 수행하지 못했습니다.");
                }
            }
        }
    }
}

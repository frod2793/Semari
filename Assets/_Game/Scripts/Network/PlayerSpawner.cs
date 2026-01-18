using UnityEngine;
using Fusion;

using System.Collections.Generic;
using System.Linq;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;
using Cysharp.Threading.Tasks;

namespace GW_Devpirot.Network
{
    /// <summary>
    /// [기능]: 게임 시작 시 플레이어 캐릭터(Avatar)를 스폰하고, 중복 스폰을 방지하는 매니저 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerSpawner : NetworkBehaviour
    {
    [SerializeField] private NetworkPrefabRef m_playerPrefab;
    [Networked] public bool GameStarted { get; set; }


    
    // [Feature] 중간 참여 허용 여부
    [SerializeField] private bool m_allowLateJoin = true;

    // [Safety] 중복 스폰 방지 및 관리용 딕셔너리
    private Dictionary<PlayerRef, NetworkObject> m_spawnedCharacters = new Dictionary<PlayerRef, NetworkObject>();
    
    // [Test] 비-네트워크 환경(Spawned 미호출)에서의 로컬 상태 관리를 위한 필드
    private bool m_isInitialized = false;
    private bool m_localGameStarted = false;

    // [Safety] Runner 접근용 헬퍼
    private NetworkRunner CurrentRunner => Runner != null ? Runner : (NetworkManager.Instance != null ? NetworkManager.Instance.Runner : null);
    
    private bool IsServer => CurrentRunner != null && (CurrentRunner.IsServer || CurrentRunner.IsSharedModeMasterClient || CurrentRunner.GameMode == GameMode.Single);
    
    public event System.Action OnGameStartedEvent;

    #region 유니티 생명주기 (Unity Lifecycle)
    private void Start()
    {
        // [Feature] 테스트 환경에서 NetworkObject가 없어 Spawned()가 호출되지 않는 경우를 대비한 보험
        if (Application.isPlaying && Application.isEditor && !m_isInitialized)
        {
            if (DevelopmentBootstrap.UseScenePlayer)
            {
                Debug.Log("[Sequence-PS-Start] 테스트 모드 감지: 수동 이벤트 구독을 시도합니다.");
                TrySubscribeEvents();
            }
        }
    }
    
    private void TrySubscribeEvents()
    {
        if (m_isInitialized) return;
        
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoinedEvent += OnPlayerJoined;
            NetworkManager.Instance.OnPlayerLeftEvent += OnPlayerLeft;
            m_isInitialized = true;
            Debug.Log("[PlayerSpawner] NetworkManager 이벤트 구독 완료.");
        }
    }

    public override void FixedUpdateNetwork()
    {
        // Networked 변수 접근 시 Object.IsValid 체크 필수
        if (Object != null && Object.IsValid)
        {
             // 동기화된 상태 사용
        }
    }
    #endregion

    #region 게임 로직 (Game Logic)
    /// <summary>
    /// [기능]: 호스트가 게임 시작을 알릴 때 UI 등에서 호출합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public void StartGameRPC()
    {
        if (Object != null && Object.HasStateAuthority)
        {
            GameStarted = true;
            RPC_StartGame();
        }
        else if (CurrentRunner != null && CurrentRunner.IsServer)
        {
            // 비-네트워크 모드에서의 로컬 처리
            m_localGameStarted = true;
            OnGameStartedEvent?.Invoke();
        }
    }

    /// <summary>
    /// [기능]: 모든 클라이언트에게 게임 시작 상태를 알립니다.
    /// [작성자]: 윤승종
    /// </summary>
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_StartGame()
    {
        Debug.Log("[PlayerSpawner] 게임 시작! (RPC received)");
        OnGameStartedEvent?.Invoke();
        
        // 참고: 스폰은 이제 게임 씬이 완전히 로드된 후 실행되도록
        // NetworkManager의 OnSceneLoadDone 로직을 통해 처리됩니다.
    }

    /// <summary>
    /// [기능]: NetworkManager가 게임 씬 로드를 완료한 후 호출하여 현재 접속 중인 모든 플레이어를 스폰합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public void SpawnAllPlayers()
    {
        var runner = CurrentRunner;
        if (runner == null || !IsServer) 
        {
            Debug.LogError("[PlayerSpawner] 전체 스폰 실패: 서버가 아니거나 Runner를 찾을 수 없습니다.");
            return;
        }

        Debug.Log($"[PlayerSpawner] 전체 플레이어 스폰 시작. 현재 접속자 수: {runner.ActivePlayers.Count()}");

        foreach (var player in runner.ActivePlayers)
        {
            SpawnPlayer(player).Forget();
        }
    }

    /// <summary>
    /// [기능]: 특정 플레이어의 캐릭터를 스폰합니다. (테스트 환경 대응을 위해 public으로 변경)
    /// </summary>
    public async UniTaskVoid SpawnPlayer(PlayerRef player)
    {
        var runner = CurrentRunner;
        if (runner == null) return;

        // [Safety] 중복 스폰 방지
        if (m_spawnedCharacters.ContainsKey(player))
        {
            Debug.LogWarning($"[PlayerSpawner] 플레이어 {player}는 이미 스폰되었습니다.");
            return;
        }

        // [Feature] 테스트 환경: 씬에 배치된 오브젝트 사용
        bool useScenePlayer = Application.isEditor && DevelopmentBootstrap.UseScenePlayer;
        
        Debug.Log($"[PlayerSpawner] 플레이어 스폰: Player={player}, Local={runner.LocalPlayer}, UseScenePlayer(Static)={DevelopmentBootstrap.UseScenePlayer}");

        if (useScenePlayer && player == runner.LocalPlayer)
        {
            Debug.Log($"[Sequence-1] 씬 배치 플레이어 감지 프로세스 시작 (Player: {player})");
            
            GameObject scenePlayer = null;
            NetworkObject targetNO = null;
            
            // 1단계: "Player" 태그가 지정된 오브젝트 우선 검색
            var taggedPlayers = GameObject.FindGameObjectsWithTag("Player");
            Debug.Log($"[PlayerSpawner] 'Player' 태그 오브젝트 {taggedPlayers.Length}개 발견.");
            
            foreach (var go in taggedPlayers)
            {
                // NetworkObject가 있는지 확인
                if (go.TryGetComponent<NetworkObject>(out var no))
                {
                    scenePlayer = go;
                    targetNO = no;
                    break;
                }
            }

            // 2단계: 태그로 못 찾았을 경우 NetworkCharacterBridge 컴포넌트로 검색 (백업)
            if (scenePlayer == null)
            {
                Debug.Log("[PlayerSpawner] 태그로 찾지 못해 NetworkCharacterBridge 컴포넌트로 검색을 시도합니다.");
                var bridges = UnityEngine.Object.FindObjectsByType<NetworkCharacterBridge>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var bridge in bridges)
                {
                    // 씬에 있는 오브젝트만 (에셋/프리펩 제외)
                    if (bridge.gameObject.scene.IsValid())
                    {
                        if (bridge.TryGetComponent<NetworkObject>(out var no))
                        {
                            scenePlayer = bridge.gameObject;
                            targetNO = no;
                            break;
                        }
                        else if (bridge.GetComponentInParent<NetworkObject>() != null)
                        {
                            scenePlayer = bridge.gameObject;
                            targetNO = bridge.GetComponentInParent<NetworkObject>();
                            break;
                        }
                    }
                }
            }

            if (scenePlayer != null && targetNO != null)
            {
                // [Fix] 씬 오브젝트가 시뮬레이션에 등록(Attach)되어 유효한 ID를 가질 때까지 대기
                Debug.Log($"[Sequence-1.5] '{scenePlayer.name}'의 NetworkObject 활성화를 대기합니다...");
                
                try 
                {
                    // 최대 2초간 대기
                    await UniTask.WaitUntil(() => targetNO.Id.IsValid, cancellationToken: this.GetCancellationTokenOnDestroy())
                                 .Timeout(System.TimeSpan.FromSeconds(2));
                }
                catch (System.TimeoutException)
                {
                    Debug.LogError($"[Sequence-E2] '{scenePlayer.name}'의 NetworkObject ID 할당이 지연되어 중단합니다.");
                    return;
                }

                Debug.Log($"[Sequence-2] 씬 캐릭터 할당 성공: '{scenePlayer.name}' (ID: {targetNO.Id})");
                if (!scenePlayer.activeSelf) scenePlayer.SetActive(true);
                
                if (!m_spawnedCharacters.ContainsKey(player))
                    m_spawnedCharacters.Add(player, targetNO);
                
                // [Fusion] 플레이어 오브젝트 및 입력 권한 설정
                runner.SetPlayerObject(player, targetNO);
                targetNO.AssignInputAuthority(player);
                
                Debug.Log($"[Sequence-3] '{targetNO.name}' 에 {player}의 입력 권한을 할당했습니다. (HasAuthority: {targetNO.HasInputAuthority})");
                return;
            }
            else
            {
                Debug.LogWarning("[Sequence-E1] 씬에서 유효한 플레이어 오브젝트를 찾지 못했습니다. 일반 프리펩 스폰으로 전환합니다.");
            }
        }

        if (m_playerPrefab.IsValid)
        {
            Debug.Log($"[PlayerSpawner] 플레이어 {player} 스폰 중. 현재 접속자 수: {runner.ActivePlayers.Count()}");
            Vector3 spawnPosition = new Vector3((player.RawEncoded % runner.Config.Simulation.PlayerCount) * 3, 1, 0);
            var obj = runner.Spawn(m_playerPrefab, spawnPosition, Quaternion.identity, player);
            
            // 딕셔너리에 등록
            m_spawnedCharacters.Add(player, obj);
            
            Debug.Log($"[PlayerSpawner] 플레이어 {player.PlayerId} 캐릭터 스폰 완료. Object: {obj}");
        }
        else
        {
             Debug.LogError($"[PlayerSpawner] 플레이어 프리팹이 유효하지 않습니다! player: {player}");
        }
    }
    #endregion

    #region 네트워크 생명주기 (Network Lifecycle)
    public override void Spawned()
    {
        if (IsServer)
        {
             Debug.Log("[PlayerSpawner] 스포너 네트워크 초기화됨 (Spawned).");
             TrySubscribeEvents();

             // [Fix] 이미 접속해 있는 플레이어(Host 등)에 대한 스폰 처리
             foreach (var player in CurrentRunner.ActivePlayers)
             {
                 SpawnPlayer(player).Forget();
             }
        }
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (runner.IsServer)
        {
             if (NetworkManager.Instance != null)
             {
                 NetworkManager.Instance.OnPlayerJoinedEvent -= OnPlayerJoined;
                 NetworkManager.Instance.OnPlayerLeftEvent -= OnPlayerLeft;
             }
        }
    }
    #endregion

    #region 네트워크 이벤트 핸들러 (Network Event Handlers)
    private void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        if (m_allowLateJoin || GameStarted)
        {
            Debug.Log($"[PlayerSpawner] OnPlayerJoined: 플레이어 {player} 캐릭터 스폰 시도.");
            SpawnPlayer(player).Forget();
        }
    }

    private void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        Debug.Log($"[PlayerSpawner] OnPlayerLeft: 플레이어 {player} 캐릭터 디스폰.");
        if (m_spawnedCharacters.TryGetValue(player, out NetworkObject obj))
        {
            if (obj != null && CurrentRunner != null) CurrentRunner.Despawn(obj);
            m_spawnedCharacters.Remove(player);
        }
    }
    #endregion
}
}

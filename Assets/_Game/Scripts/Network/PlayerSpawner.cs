using UnityEngine;
using Fusion;
using Unity.Cinemachine;
using System.Collections.Generic;

/// <summary>
/// [기능]: 게임 시작 시 플레이어 캐릭터(Avatar)를 스폰하고, 중복 스폰을 방지하는 매니저 클래스입니다.
/// [작성자]: 윤승종
/// </summary>
public class PlayerSpawner : NetworkBehaviour
{
    [SerializeField] private NetworkPrefabRef m_playerPrefab;
    [Networked] public bool GameStarted { get; set; }

    [SerializeField] private CinemachineCamera cinemachine;
    
    // [Feature] 중간 참여 허용 여부
    [SerializeField] private bool m_allowLateJoin = true;

    // [Safety] 중복 스폰 방지 및 관리용 딕셔너리
    private Dictionary<PlayerRef, NetworkObject> m_spawnedCharacters = new Dictionary<PlayerRef, NetworkObject>();
    
    public event System.Action OnGameStartedEvent;

    #region 유니티 생명주기 (Unity Lifecycle)
    private void Start()
    {
        // 아직 직접 스폰을 위해 OnPlayerJoinedEvent를 자동 구독하지 않음
    }

    public override void FixedUpdateNetwork()
    {
        // 간단한 확인: GameStarted가 true가 되면 반응할 수 있음. 
        // 하지만 ChangeDetector나 RPC를 사용하는 것이 더 좋음.
    }
    #endregion

    #region 게임 로직 (Game Logic)
    // 호스트가 UI를 통해 호출
    public void StartGameRPC()
    {
        if (Object.HasStateAuthority)
        {
            GameStarted = true;
            RPC_StartGame();
        }
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_StartGame()
    {
        Debug.Log("[PlayerSpawner] 게임 시작! (RPC received)");
        OnGameStartedEvent?.Invoke();
        
        // 참고: 스폰은 이제 게임 씬이 완전히 로드된 후 실행되도록
        // NetworkManager의 OnSceneLoadDone 로직을 통해 처리됩니다.
    }

    // NetworkManager에서 씬 로드 완료 후 호출
    public void SpawnAllPlayers()
    {
        if (!Runner.IsServer) 
        {
            Debug.LogError("[PlayerSpawner] 전체 스폰 실패: 서버(호스트)가 아닙니다.");
            return;
        }

        int count = 0;
        foreach (var p in Runner.ActivePlayers) count++;
        Debug.Log($"[PlayerSpawner] 전체 플레이어 스폰 시작. 현재 접속자 수: {count}");

        foreach (var player in Runner.ActivePlayers)
        {
            SpawnPlayer(player);
        }
    }

    private void SpawnPlayer(PlayerRef player)
    {
        // [Safety] 중복 스폰 방지
        if (m_spawnedCharacters.ContainsKey(player))
        {
            Debug.LogWarning($"[PlayerSpawner] 플레이어 {player}는 이미 스폰되었습니다. 건너뜁니다.");
            return;
        }

        if (m_playerPrefab.IsValid)
        {
            Vector3 spawnPosition = new Vector3((player.RawEncoded % Runner.Config.Simulation.PlayerCount) * 3, 1, 0);
            var obj = Runner.Spawn(m_playerPrefab, spawnPosition, Quaternion.identity, player);
            
            // 딕셔너리에 등록
            m_spawnedCharacters.Add(player, obj);
            
            Debug.Log($"[PlayerSpawner] 플레이어 {player.PlayerId} 캐릭터 스폰 완료. Object: {obj}");
        }
        else
        {
             Debug.LogError("[PlayerSpawner] 플레이어 프리팹이 유효하지 않습니다! 인스펙터를 확인하세요.");
        }
    }
    #endregion

    #region 네트워크 생명주기 (Network Lifecycle)
    public override void Spawned()
    {
        if (Runner.IsServer)
        {
             Debug.Log("[PlayerSpawner] 스포너 초기화됨 (Spawned). NetworkManager 이벤트 구독.");
             if (NetworkManager.Instance != null)
             {
                 NetworkManager.Instance.OnPlayerJoinedEvent += OnPlayerJoined;
                 NetworkManager.Instance.OnPlayerLeftEvent += OnPlayerLeft;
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
            SpawnPlayer(player);
        }
    }

    private void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        Debug.Log($"[PlayerSpawner] OnPlayerLeft: 플레이어 {player} 캐릭터 디스폰.");
        if (m_spawnedCharacters.TryGetValue(player, out NetworkObject obj))
        {
            if (obj != null) Runner.Despawn(obj);
            m_spawnedCharacters.Remove(player);
        }
    }
    #endregion
}
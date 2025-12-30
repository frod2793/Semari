using UnityEngine;
using Fusion;
using Unity.Cinemachine;
using System.Collections.Generic;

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

    private void Start()
    {
        // 아직 직접 스폰을 위해 OnPlayerJoinedEvent를 자동 구독하지 않음
    }

    public override void FixedUpdateNetwork()
    {
        // 간단한 확인: GameStarted가 true가 되면 반응할 수 있음. 
        // 하지만 ChangeDetector나 RPC를 사용하는 것이 더 좋음.
    }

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
        Debug.Log("[PlayerSpawner] Game Started! (RPC)");
        OnGameStartedEvent?.Invoke();
        
        // 참고: 스폰은 이제 게임 씬이 완전히 로드된 후 실행되도록
        // NetworkManager의 OnSceneLoadDone 로직을 통해 처리됩니다.
    }

    // NetworkManager에서 씬 로드 완료 후 호출
    public void SpawnAllPlayers()
    {
        if (!Runner.IsServer) 
        {
            Debug.LogError("[PlayerSpawner] SpawnAllPlayers blocked: Not Server.");
            return;
        }

        int count = 0;
        foreach (var p in Runner.ActivePlayers) count++;
        Debug.Log($"[PlayerSpawner] SpawnAllPlayers Called. Active Players Count: {count}");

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
            Debug.LogWarning($"[PlayerSpawner] Player {player} already spawned. Skipping.");
            return;
        }

        if (m_playerPrefab.IsValid)
        {
            Vector3 spawnPosition = new Vector3((player.RawEncoded % Runner.Config.Simulation.PlayerCount) * 3, 1, 0);
            var obj = Runner.Spawn(m_playerPrefab, spawnPosition, Quaternion.identity, player);
            
            // 딕셔너리에 등록
            m_spawnedCharacters.Add(player, obj);
            
            Debug.Log($"[PlayerSpawner] Runner.Spawn Executed for Player {player.PlayerId}. Object: {obj}");
        }
        else
        {
             Debug.LogError("[PlayerSpawner] Player Prefab is NOT valid! Check Inspector.");
        }
    }
    
    public override void Spawned()
    {
        if (Runner.IsServer)
        {
             Debug.Log("[PlayerSpawner] Spawner Initialized (Spawned). Subscribe to NetworkManager Events.");
             // NetworkManager 이벤트 구독
             if (NetworkManager.Instance != null)
             {
                 NetworkManager.Instance.OnPlayerJoinedEvent += OnPlayerJoined;
                 NetworkManager.Instance.OnPlayerLeftEvent += OnPlayerLeft;
             }
        }
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        // 이벤트 구독 해제
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoinedEvent -= OnPlayerJoined;
            NetworkManager.Instance.OnPlayerLeftEvent -= OnPlayerLeft;
        }
        m_spawnedCharacters.Clear();
    }

    private void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        if (!Runner.IsServer) return;

        Debug.Log($"[PlayerSpawner] OnPlayerJoined Detected: {player}");

        // 게임이 시작되었고(GameStarted), 중간 참여가 허용된 경우 스폰
        // 또는 아직 게임 시작 전이라도 로비/대기실 로직에 따라 다를 수 있으나, 
        // 여기서는 NetworkManager에 의해 씬이 로드된 상태이므로 스폰합니다.
        if (m_allowLateJoin)
        {
            SpawnPlayer(player);
        }
    }

    private void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        if (!Runner.IsServer) return;

        Debug.Log($"[PlayerSpawner] OnPlayerLeft Detected: {player}");

        if (m_spawnedCharacters.TryGetValue(player, out NetworkObject networkObject))
        {
            if (networkObject != null)
            {
                Runner.Despawn(networkObject);
                Debug.Log($"[PlayerSpawner] Despawned Character for Player {player}");
            }
            m_spawnedCharacters.Remove(player);
        }
    }
}
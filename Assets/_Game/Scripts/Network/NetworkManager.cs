using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Fusion;
using Fusion.Sockets;
using Cysharp.Threading.Tasks;
using GW_Devpirot.Player;

namespace GW_Devpirot.Network
{
    /// <summary>
    /// [기능]: Fusion NetworkRunner를 관리하고 세션 생성, 참가, 플레이어 이벤트를 처리하는 핵심 매니저입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class NetworkManager : MonoBehaviour, INetworkRunnerCallbacks
    {
        // 싱글톤 패턴
        private static NetworkManager s_instance;
        public static NetworkManager Instance => s_instance;

    public NetworkRunner Runner => m_runner;
    private NetworkRunner m_runner;

    [Header("네트워크 프리팹")]
    [SerializeField] private NetworkPrefabRef m_playerInfoPrefab; // 로비용 플레이어 정보 프리팹
    
    [Header("데이터베이스")]
    [SerializeField] private Items.ItemDatabase m_itemDatabase; // [Optimization] 중앙화된 아이템 DB
    public Items.ItemDatabase ItemDatabase => m_itemDatabase;

    private Dictionary<PlayerRef, NetworkObject> m_spawnedPlayerInfos = new Dictionary<PlayerRef, NetworkObject>();

    // 플레이어 닉네임
    public string LocalNickname { get; set; } = "Player";

    // 결합도 감소를 위한 이벤트
    public event Action<NetworkRunner, PlayerRef> OnPlayerJoinedEvent;
    public event Action<NetworkRunner, PlayerRef> OnPlayerLeftEvent;
    
    // 로비 및 세션 이벤트
    public event Action OnJoinedSessionEvent;
    public event Action<List<SessionInfo>> OnSessionListUpdatedEvent;
    
    // 연결 실패 및 종료 이벤트 (UI 복귀용)
    public event Action<NetConnectFailedReason> OnConnectFailedEvent;
    public event Action<ShutdownReason> OnShutdownEvent;

    // 캐시
    private List<SessionInfo> m_sessions = new List<SessionInfo>();

    #region 유니티 생명주기 (Unity Lifecycle)
    /// <summary>
    /// [기능]: 싱글톤 인스턴스를 초기화하고 랜덤 닉네임을 할당합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
        private void Awake()
        {
            if (s_instance == null)
            {
                s_instance = this;
                DontDestroyOnLoad(gameObject);
                
                // [Feature] 랜덤 닉네임 할당 (테스트용)
                LocalNickname = $"Guest_{UnityEngine.Random.Range(1000, 9999)}";
            }
        else
        {
            Destroy(gameObject);
        }
    }
    #endregion

    #region 공개 메서드 (Public Methods)

    /// <summary>
    /// [기능]: 기본 포톤 로비에 연결합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    public async UniTask JoinLobbyAsync()
    {
        await InitializeRunnerAsync();

        try 
        {
            await m_runner.JoinSessionLobby(SessionLobby.ClientServer);
            Debug.Log("[NetworkManager] 로비 참가 성공");
        }
        catch (Exception e)
        {
            Debug.LogError($"[NetworkManager] 로비 참가 실패: {e.Message}");
        }
    }

    /// <summary>
    /// [기능]: 특정 세션을 생성하거나 참가합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화 및 기능 구현
    /// </summary>
    public async UniTask StartGameAsync(GameMode mode, string sessionName = "TestRoom", Dictionary<string, SessionProperty> sessionProperties = null)
    {
        Debug.Log($"[Sequence-NM1] StartGameAsync 시작 (Mode: {mode}, Session: {sessionName})");
        await InitializeRunnerAsync();

        // 깨끗한 Runner 오브젝트에서 SceneManager를 가져옵니다
        var sceneManager = GetSceneManager();
        if (sceneManager == null) 
        {
            Debug.Log("[Sequence-NM2] SceneManager 컴포넌트 자동 추가.");
            sceneManager = m_runner.gameObject.AddComponent<NetworkSceneManagerDefault>();
        }

        try
        {
            Debug.Log("[Sequence-NM3] NetworkRunner.StartGame 호출 중...");
            var args = new StartGameArgs()
            {
                GameMode = mode,
                SessionName = sessionName,
                SessionProperties = sessionProperties,
                Scene = SceneRef.FromIndex(SceneManager.GetActiveScene().buildIndex),
                SceneManager = sceneManager
            };

            var result = await m_runner.StartGame(args);
            
            if (result.Ok)
            {
                Debug.Log($"[Sequence-NM4] StartGame 성공! (Session: {sessionName})");
            }
            else
            {
                Debug.LogError($"[Sequence-NM4-Error] StartGame 실패: {result.ShutdownReason}");
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[Sequence-NM-Exception] {e.Message}");
        }
    }

    /// <summary>
    /// [기능]: 캐시된 목록에서 무작위 세션에 참가하거나 새 세션을 생성합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    public async UniTaskVoid JoinRandomSession()
    {
        if (m_sessions.Count == 0)
        {
            Debug.Log("[NetworkManager] 참가할 세션이 없습니다. 새 세션을 생성합니다.");
            // 무작위 4자리 방 이름 생성
            string randomRoomName = $"RandomRoom_{UnityEngine.Random.Range(1000, 9999)}";
            StartGameAsync(GameMode.Host, randomRoomName).Forget();
            return;
        }

        var randomSession = m_sessions[UnityEngine.Random.Range(0, m_sessions.Count)];
        Debug.Log($"[NetworkManager] 랜덤 세션 참가: {randomSession.Name}");
        
        await StartGameAsync(GameMode.Client, randomSession.Name);
    }

    #endregion

    #region 내부 헬퍼 (Internal Helpers)

    /// <summary>
    /// [기능]: 모든 연결 시도에 대해 새로운 상태를 보장하기 위해 NetworkRunner를 다시 초기화합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private async UniTask InitializeRunnerAsync()
    {
        if (m_runner != null)
        {
            // 실행 중이면 정상 종료
            if (m_runner.IsRunning)
            {
                Debug.Log("[NetworkManager] Runner가 이미 실행 중입니다. 종료합니다...");
                await m_runner.Shutdown();
            }

            // 특정 Runner 게임 오브젝트 파괴
            if (m_runner.gameObject != null)
            {
                Destroy(m_runner.gameObject);
            }
            m_runner = null;

            // Unity 정리를 기다립니다 (네트워크 초기화에 중요)
            await UniTask.Delay(500);
        }

        // Runner를 위한 전용 자식 게임 오브젝트 생성
        var runnerGO = new GameObject("NetworkRunner");
        runnerGO.transform.SetParent(transform); // 계층 구조를 더 깔끔하게 유지
        
        // 새 게임 오브젝트에 컴포넌트 추가
        m_runner = runnerGO.AddComponent<NetworkRunner>();
        m_runner.ProvideInput = true;
        m_runner.AddCallbacks(this);

        // 새 게임 오브젝트에 SceneManager 추가
        var sceneManager = runnerGO.AddComponent<NetworkSceneManagerDefault>();
        
        Debug.Log("[NetworkManager] 새 NetworkRunner가 전용 게임 오브젝트에서 초기화되었습니다.");
    }
    
    /// <summary>
    /// [기능]: Runner 오브젝트에서 SceneManager 컴포넌트를 가져옵니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private NetworkSceneManagerDefault GetSceneManager()
    {
        if (m_runner != null)
        {
            return m_runner.GetComponent<NetworkSceneManagerDefault>();
        }
        return null;
    }

    #endregion

    #region 네트워크 콜백 (INetworkRunnerCallbacks)

    /// <summary>
    /// [기능]: 플레이어 입장 콜백. 이벤트 호출 및 캐릭터(또는 PlayerInfo) 스폰을 수행합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화 및 기능 구현
    /// </summary>
    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) 
    {
        Debug.Log($"[NetworkManager] 플레이어 입장: {player}");
        OnPlayerJoinedEvent?.Invoke(runner, player);

        if (player == runner.LocalPlayer)
        {
            OnJoinedSessionEvent?.Invoke();
        }

        // [기능] 로비 플레이어 정보 스폰 (캐릭터 없는 로비에서도 닉네임 표시)
        if (runner.IsServer && m_playerInfoPrefab.IsValid)
        {
            if (!m_spawnedPlayerInfos.ContainsKey(player))
            {
                var obj = runner.Spawn(m_playerInfoPrefab, Vector3.zero, Quaternion.identity, player);
                m_spawnedPlayerInfos.Add(player, obj);
                Debug.Log($"[NetworkManager] 플레이어 정보(PlayerInfo) 생성됨: {player}");
            }
        }
    }

    /// <summary>
    /// [기능]: 플레이어 퇴장 콜백. 이벤트 호출 및 관련 객체를 정리합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) 
    {
        Debug.Log($"[NetworkManager] 플레이어 퇴장: {player}");
        OnPlayerLeftEvent?.Invoke(runner, player);

        // [기능] 플레이어 정보 정리
        if (runner.IsServer)
        {
             if (m_spawnedPlayerInfos.TryGetValue(player, out var obj))
             {
                 runner.Despawn(obj);
                 m_spawnedPlayerInfos.Remove(player);
                 Debug.Log($"[NetworkManager] 플레이어 정보(PlayerInfo) 제거됨: {player}");
             }
        }
    }

    /// <summary>
    /// [기능]: 세션 목록 갱신 콜백. UI 갱신 이벤트를 호출합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) 
    {
        m_sessions.Clear();
        m_sessions = sessionList;
        Debug.Log($"[NetworkManager] 세션 목록 갱신됨: {sessionList.Count}개의 세션 발견");
        OnSessionListUpdatedEvent?.Invoke(sessionList);
    }

    /// <summary>
    /// [기능]: 네트워크 종료 콜백.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason) 
    {
        Debug.Log($"[NetworkManager] 네트워크 종료: {shutdownReason}");
        OnShutdownEvent?.Invoke(shutdownReason);
    }

    /// <summary>
    /// [기능]: 서버 연결 성공 콜백.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    public void OnConnectedToServer(NetworkRunner runner) 
    {
        Debug.Log("[NetworkManager] 서버에 연결되었습니다.");
    }

    /// <summary>
    /// [기능]: 입력 전송 콜백. 로컬 입력(이동, 점프, Yaw, 위치)을 서버로 전송합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    /// <summary>
    /// [기능]: 입력 전송 콜백. 로컬 입력(이동, 점프, Yaw, 위치)을 서버로 전송합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-19
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: NetworkInputData.Move 필드명 변경 반영
    /// </summary>
    public void OnInput(NetworkRunner runner, NetworkInput input) 
    {
        // 로컬 플레이어의 입력을 수집하여 서버(및 예측 실행)로 전송
        if (LocalInput != null)
        {
            var data = new NetworkInputData();
            data.Move = LocalInput.MoveInput;
            
            // [리팩토링] NetworkButtons 매핑
            data.buttons.Set(MyButtons.Jump, LocalInput.JumpInput);
            data.buttons.Set(MyButtons.Sprint, LocalInput.SprintInput);
            data.buttons.Set(MyButtons.Interact, LocalInput.InteractInput);
            data.buttons.Set(MyButtons.Drop, LocalInput.DropInput);
            data.buttons.Set(MyButtons.Throw, LocalInput.ThrowInput); // [Feature] Throw Input Mapping

            // [기능] 카메라 회전값(Yaw/Pitch) 전송
            // PlayerInputHandler에서 누적된 회전값을 사용합니다.
            data.yaw = LocalInput.ViewYaw;
            data.pitch = LocalInput.ViewPitch;

            // [기능] 클라이언트 권한: 내 위치 전송
            data.clientPos = LocalInput.transform.position;
            
            // [Feature] 핫바 입력 전송
            data.HotbarSlot = LocalInput.HotbarInput;
            
            if (data.Move != Vector2.zero || data.buttons.IsSet(MyButtons.Jump) || data.buttons.IsSet(MyButtons.Sprint))
            {
                 // Debug.Log($"[NetworkManager] OnInput Flow: LocalInput={LocalInput.name}, Move={data.Move}, Buttons={data.buttons}");
            }

            input.Set(data);

            // [Fix] One-shot 입력(핫바, 버리기 등)은 전송 후 초기화하여 놓침 방지
            LocalInput.ResetOneShotInputs();
        }
        else if (runner.LocalPlayer != PlayerRef.None)
        {
            // [Debug] LocalInput이 없을 때 한 번만 경고 출력 (매 프레임 방지하기 위해 정적 변수 등으로 제어 가능하나 여기선 간단히)
            // Debug.LogWarning("[NetworkManager] OnInput: LocalInput is NULL!");
        }
    }

    // 로컬 플레이어의 입력을 참조하기 위한 변수
    public PlayerInputHandler LocalInput { get; set; }

    public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }
    
    // ... (rest of callbacks)
    public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
    
    /// <summary>
    /// [기능]: 연결 실패 콜백.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) 
    { 
        Debug.LogError($"[NetworkManager] 연결 실패: {reason}");
        OnConnectFailedEvent?.Invoke(reason);
    }
    public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
    public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
    public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
    
    /// <summary>
    /// [기능]: 씬 로드 완료 콜백. 서버인 경우 Spawner를 찾아 플레이어를 스폰합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    public async void OnSceneLoadDone(NetworkRunner runner) 
    {
        Debug.Log($"[NetworkManager] 씬 로드 완료 (OnSceneLoadDone). Runner.IsServer: {runner.IsServer}, 씬: {SceneManager.GetActiveScene().name}, 빌드인덱스: {SceneManager.GetActiveScene().buildIndex}");
        
        if (runner.IsServer)
        {
            // 재시도를 통해 Spawner 찾기 시도
            PlayerSpawner spawner = null;
            for(int i=0; i<10; i++)
            {
                // [Fix] 비활성화된 Spawner도 찾을 수 있도록 수정
                spawner = FindFirstObjectByType<PlayerSpawner>(FindObjectsInactive.Include);
                if (spawner != null) 
                {
                    Debug.Log($"[NetworkManager] PlayerSpawner 발견 성공! (시도 횟수: {i+1})");
                    break;
                }
                Debug.Log($"[NetworkManager] 시도 {i+1}: PlayerSpawner를 찾을 수 없습니다. 대기 중...");
                await UniTask.Delay(100);
            }

            if (spawner != null)
            {
                Debug.Log("[NetworkManager] SpawnAllPlayers 호출 중...");
                spawner.SpawnAllPlayers();
            }
            else
            {
                Debug.LogError("[NetworkManager] 치명적 오류 (CRITICAL): 10회 재시도 후에도 로드된 씬에서 PlayerSpawner를 찾을 수 없습니다!");
            }
        }
    }

    /// <summary>
    /// [기능]: 연결된 모든 피어에 대해 게임 씬을 로드합니다 (호스트 전용).
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    public void LoadGameScene(int sceneIndex)
    {
        if (m_runner != null && m_runner.IsServer)
        {
            Debug.Log($"[NetworkManager] 씬 로드 요청 (인덱스: {sceneIndex}). 현재 씬: {SceneManager.GetActiveScene().name}");
            m_runner.LoadScene(SceneRef.FromIndex(sceneIndex));
        }
        else
        {
            Debug.LogError("[NetworkManager] 씬 로드 실패! Runner가 없거나 서버가 아닙니다.");
        }
    }
    
    public void OnSceneLoadStart(NetworkRunner runner) 
    {
        Debug.Log("[NetworkManager] 씬 로드 시작됨...");
    }
    public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data) { }
    public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
    
    #endregion
}
}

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
    /// [수정 날짜]: 2026-02-12
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 싱글톤 및 씬 로드 방식 개선, 입력 처리 로직 분리
    /// </summary>
    public class NetworkManager : MonoBehaviour, INetworkRunnerCallbacks
    {
        #region 싱글톤 (Singleton)
        private static NetworkManager s_instance;
        private static readonly object k_Lock = new object();

        /// <summary>
        /// [기능]: NetworkManager의 싱글톤 인스턴스를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public static NetworkManager Instance
        {
            get
            {
                lock (k_Lock)
                {
                    if (s_instance == null)
                    {
                        s_instance = FindFirstObjectByType<NetworkManager>();
                    }
                    return s_instance;
                }
            }
        }
        #endregion

        #region 네트워크 설정 및 참조 (Network Settings & References)
        [Header("네트워크 프리팹 (Prefabs)")]
        [SerializeField] private NetworkPrefabRef m_playerInfoPrefab; // 로비용 플레이어 정보 프리팹

        [Header("데이터베이스 (Databases)")]
        [SerializeField] private Items.ItemDatabase m_itemDatabase; // 중앙화된 아이템 DB

        /// <summary>
        /// [기능]: 현재 실행 중인 NetworkRunner를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public NetworkRunner Runner => m_runner;
        private NetworkRunner m_runner;

        /// <summary>
        /// [기능]: 아이템 데이터베이스를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public Items.ItemDatabase ItemDatabase => m_itemDatabase;
        private Dictionary<PlayerRef, NetworkObject> m_spawnedPlayerInfos = new Dictionary<PlayerRef, NetworkObject>();

        // 플레이어 데이터
        /// <summary>
        /// [기능]: 로컬 플레이어의 닉네임을 설정하거나 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public string LocalNickname { get; set; } = "Player";
        
        /// <summary>
        /// [기능]: 로컬 플레이어의 입력 핸들러를 설정하거나 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public PlayerInputHandler LocalInput { get; set; }
        #endregion

        #region 네트워크 이벤트 (Network Events)
        // 세션 및 플레이어 이벤트
        /// <summary>
        /// [기능]: 플레이어가 네트워크 세션에 입장했을 때 발생하는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action<NetworkRunner, PlayerRef> OnPlayerJoinedEvent;
        
        /// <summary>
        /// [기능]: 플레이어가 네트워크 세션에서 퇴장했을 때 발생하는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action<NetworkRunner, PlayerRef> OnPlayerLeftEvent;
        
        /// <summary>
        /// [기능]: 로컬 플레이어가 세션에 성공적으로 입장했을 때 발생하는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action OnJoinedSessionEvent;
        
        /// <summary>
        /// [기능]: 세션 목록이 업데이트되었을 때 발생하는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action<List<SessionInfo>> OnSessionListUpdatedEvent;

        // 연결 및 상태 이벤트
        /// <summary>
        /// [기능]: 네트워크 연결이 실패했을 때 발생하는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action<NetConnectFailedReason> OnConnectFailedEvent;
        
        /// <summary>
        /// [기능]: 네트워크 연결이 종료되었을 때 발생하는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action<ShutdownReason> OnShutdownEvent;

        // 씬 로드 완료 이벤트 (Spawner 등에서 구독)
        /// <summary>
        /// [기능]: 씬 로드가 완료되었을 때 발생하는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action<NetworkRunner> OnSceneLoadDoneEvent;
        #endregion

        #region 내부 캐시 및 상태 (Internal State)
        private List<SessionInfo> m_sessions = new List<SessionInfo>();
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        /// <summary>
        /// [기능]: 게임 오브젝트가 생성될 때 호출되며, 싱글톤 패턴을 구현합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Awake()
        {
            if (s_instance == null)
            {
                s_instance = this;
                DontDestroyOnLoad(gameObject);

                // 랜덤 닉네임 할당 (테스트용)
                LocalNickname = $"Guest_{UnityEngine.Random.Range(1000, 9999)}";
            }
            else if (s_instance != this)
            {
                Destroy(gameObject);
            }
        }

        /// <summary>
        /// [기능]: 게임 오브젝트가 파괴될 때 호출되며, 싱글톤 인스턴스를 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            if (s_instance == this)
            {
                s_instance = null;
            }
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 기본 포톤 로비에 연결을 시도합니다.
        /// [작성자]: 윤승종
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
        /// [기능]: 특정 세션을 생성하거나 참가를 시도합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTask StartGameAsync(GameMode mode, string sessionName = "TestRoom", Dictionary<string, SessionProperty> sessionProperties = null)
        {
            Debug.Log($"[네트워크] StartGameAsync 시작 (Mode: {mode}, Session: {sessionName})");
            await InitializeRunnerAsync();

            var sceneManager = GetOrCreateSceneManager();

            try
            {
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
                    Debug.Log($"[네트워크] StartGame 성공! (Session: {sessionName})");
                }
                else
                {
                    Debug.LogError($"[네트워크] StartGame 실패: {result.ShutdownReason}");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[네트워크] 예외 발생: {e.Message}");
            }
        }

        /// <summary>
        /// [기능]: 캐시된 목록에서 무작위 세션에 참가하거나 새 세션을 생성합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public async UniTaskVoid JoinRandomSession()
        {
            if (m_sessions.Count == 0)
            {
                Debug.Log("[NetworkManager] 참가할 세션이 없습니다. 새 세션을 생성합니다.");
                string randomRoomName = $"RandomRoom_{UnityEngine.Random.Range(1000, 9999)}";
                StartGameAsync(GameMode.Host, randomRoomName).Forget();
                return;
            }

            var randomSession = m_sessions[UnityEngine.Random.Range(0, m_sessions.Count)];
            Debug.Log($"[NetworkManager] 랜덤 세션 참가: {randomSession.Name}");

            await StartGameAsync(GameMode.Client, randomSession.Name);
        }

        /// <summary>
        /// [기능]: 호스트 권한으로 모든 피어의 씬을 변경합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void LoadGameScene(int sceneIndex)
        {
            if (m_runner != null && m_runner.IsServer)
            {
                Debug.Log($"[NetworkManager] 씬 로드 요청 (인덱스: {sceneIndex})");
                m_runner.LoadScene(SceneRef.FromIndex(sceneIndex));
            }
            else
            {
                Debug.LogError("[NetworkManager] 씬 로드 실패: 서버가 아니거나 Runner가 유효하지 않습니다.");
            }
        }
        #endregion

        #region 내부 헬퍼 (Internal Helpers)
        /// <summary>
        /// [기능]: NetworkRunner를 초기화하고 기존 Runner가 있다면 정리합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private async UniTask InitializeRunnerAsync()
        {
            if (m_runner != null)
            {
                if (m_runner.IsRunning)
                {
                    Debug.Log("[NetworkManager] 기존 Runner 종료 중...");
                    await m_runner.Shutdown();
                }

                if (m_runner.gameObject != null)
                {
                    Destroy(m_runner.gameObject);
                }
                m_runner = null;

                await UniTask.Delay(500); // 정리 대기
            }

            var runnerGO = new GameObject("NetworkRunner");
            runnerGO.transform.SetParent(transform);

            m_runner = runnerGO.AddComponent<NetworkRunner>();
            m_runner.ProvideInput = true;
            m_runner.AddCallbacks(this);

            runnerGO.AddComponent<NetworkSceneManagerDefault>();
            Debug.Log("[NetworkManager] 새 NetworkRunner 초기화 완료.");
        }

        /// <summary>
        /// [기능]: 존재하지 않는 경우 새로운 NetworkSceneManager를 생성하거나 기존의 것을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private INetworkSceneManager GetOrCreateSceneManager()
        {
            if (m_runner == null) return null;
            var sceneManager = m_runner.GetComponent<INetworkSceneManager>();
            if (sceneManager == null)
            {
                sceneManager = m_runner.gameObject.AddComponent<NetworkSceneManagerDefault>();
            }
            return sceneManager;
        }

        /// <summary>
        /// [기능]: 로컬 입력을 수집하여 NetworkInputData 구조체에 매핑합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void PopulateInputData(ref NetworkInputData data)
        {
            if (LocalInput == null) return;

            data.Move = LocalInput.MoveInput;

            // 버튼 상태 매핑
            data.Buttons.Set(MyButtons.Jump, LocalInput.JumpInput);
            data.Buttons.Set(MyButtons.Sprint, LocalInput.SprintInput);
            data.Buttons.Set(MyButtons.Interact, LocalInput.InteractInput);
            data.Buttons.Set(MyButtons.Drop, LocalInput.DropInput);
            data.Buttons.Set(MyButtons.Throw, LocalInput.ThrowInput);

            // 시점 및 위치 정보
            data.Yaw = LocalInput.ViewYaw;
            data.Pitch = LocalInput.ViewPitch;
            data.ClientPos = LocalInput.transform.position;

            // 핫바 슬롯
            data.HotbarSlot = LocalInput.HotbarInput;

            // 디버그: 입력 데이터 현재 상태 로깅 (진단용)
            #if UNITY_EDITOR
            Debug.Log($"[NetInput] Move={data.Move} Jump={data.Buttons.IsSet(MyButtons.Jump)} Sprint={data.Buttons.IsSet(MyButtons.Sprint)} Interact={data.Buttons.IsSet(MyButtons.Interact)} Drop={data.Buttons.IsSet(MyButtons.Drop)} Throw={data.Buttons.IsSet(MyButtons.Throw)} Yaw={data.Yaw} Pitch={data.Pitch} ClientPos={data.ClientPos} Hotbar={data.HotbarSlot}");
            #endif
        }

        #endregion

        #region 네트워크 콜백 (INetworkRunnerCallbacks)
        /// <summary>
        /// [기능]: 플레이어가 네트워크 세션에 입장했을 때 호출됩니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            Debug.Log($"[NetworkManager] 플레이어 입장: {player}");
            OnPlayerJoinedEvent?.Invoke(runner, player);

            if (player == runner.LocalPlayer)
            {
                OnJoinedSessionEvent?.Invoke();
            }

            // 서버 측: 플레이어 정보(PlayerInfo) 객체 스폰
            if (runner.IsServer && m_playerInfoPrefab.IsValid)
            {
                if (!m_spawnedPlayerInfos.ContainsKey(player))
                {
                    var obj = runner.Spawn(m_playerInfoPrefab, Vector3.zero, Quaternion.identity, player);
                    m_spawnedPlayerInfos.Add(player, obj);
                    Debug.Log($"[NetworkManager] PlayerInfo 스폰됨: {player}");
                }
            }
        }

        /// <summary>
        /// [기능]: 플레이어가 네트워크 세션에서 퇴장했을 때 호출됩니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            Debug.Log($"[NetworkManager] 플레이어 퇴장: {player}");
            OnPlayerLeftEvent?.Invoke(runner, player);

            if (runner.IsServer)
            {
                if (m_spawnedPlayerInfos.TryGetValue(player, out var obj))
                {
                    runner.Despawn(obj);
                    m_spawnedPlayerInfos.Remove(player);
                    Debug.Log($"[NetworkManager] PlayerInfo 제거됨: {player}");
                }
            }
        }

        /// <summary>
        /// [기능]: 세션 목록이 업데이트되었을 때 호출됩니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList)
        {
            m_sessions = sessionList;
            OnSessionListUpdatedEvent?.Invoke(sessionList);
        }

        /// <summary>
        /// [기능]: 네트워크 연결이 종료되었을 때 호출됩니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            Debug.Log($"[NetworkManager] 네트워크 종료: {shutdownReason}");
            OnShutdownEvent?.Invoke(shutdownReason);
        }

        /// <summary>
        /// [기능]: 서버에 연결되었을 때 호출됩니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnConnectedToServer(NetworkRunner runner)
        {
            Debug.Log("[NetworkManager] 서버 연결 성공");
        }

        /// <summary>
        /// [기능]: 네트워크 입력이 발생했을 때 호출됩니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnInput(NetworkRunner runner, NetworkInput input)
        {
            if (LocalInput != null)
            {
                var data = new NetworkInputData();
                PopulateInputData(ref data);
                input.Set(data);

                // 단발성 입력 리셋
                LocalInput.ResetOneShotInputs();
            }
        }

        /// <summary>
        /// [기능]: 씬 로드가 완료되었을 때 호출됩니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnSceneLoadDone(NetworkRunner runner)
        {
            Debug.Log($"[NetworkManager] 씬 로드 완료: {SceneManager.GetActiveScene().name}");

            // 등록된 객체들에게 씬 로드 완료 알림
            OnSceneLoadDoneEvent?.Invoke(runner);
        }

        /// <summary>
        /// [기능]: 네트워크 연결이 실패했을 때 호출됩니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason)
        {
            Debug.LogError($"[NetworkManager] 연결 실패: {reason}");
            OnConnectFailedEvent?.Invoke(reason);
        }

        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
        public void OnSceneLoadStart(NetworkRunner runner) { }
        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
        #endregion
    }
}

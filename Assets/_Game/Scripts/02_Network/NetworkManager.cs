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
    /// [설명]: Fusion NetworkRunner를 관리하고 세션 생성, 참가, 플레이어 이벤트를 처리하는 핵심 매니저입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [DefaultExecutionOrder(-150)]
    public class NetworkManager : MonoBehaviour, INetworkRunnerCallbacks
    {
        #region 에디터 설정
        [Header("네트워크 프리팹 (Prefabs)")]
        [SerializeField] private NetworkPrefabRef m_playerInfoPrefab; // 로비용 플레이어 정보 프리팹

        [Header("데이터베이스 (Databases)")]
        [SerializeField] private Items.ItemDatabase m_itemDatabase; // 중앙화된 아이템 DB

        [Header("기본 세션 설정")]
        [SerializeField] private int m_gameSceneIndex = 1; // 기본 게임 씬 인덱스
        [SerializeField] private string m_defaultSessionName = "QuickStartRoom"; // 기본 세션 이름
        #endregion

        #region 내부 필드
        /// <summary>
        /// [설명]: 현재 실행 중인 NetworkRunner 참조입니다.
        /// </summary>
        private NetworkRunner m_runner;

        /// <summary>
        /// [설명]: 스폰된 플레이어 정보 객체들을 관리하는 딕셔너리입니다.
        /// </summary>
        private Dictionary<PlayerRef, NetworkObject> m_spawnedPlayerInfos = new Dictionary<PlayerRef, NetworkObject>();

        /// <summary>
        /// [설명]: 현재 접속 중인 세션 목록입니다.
        /// </summary>
        private List<SessionInfo> m_sessions = new List<SessionInfo>();

        /// <summary>
        /// [설명]: OnInput 경고 로그 중복 출력 방지를 위한 플래그입니다.
        /// </summary>
        private bool m_hasLoggedInputNull = false;
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 현재 실행 중인 NetworkRunner를 반환합니다.
        /// </summary>
        public NetworkRunner Runner => m_runner;

        /// <summary>
        /// [설명]: 아이템 데이터베이스를 반환합니다.
        /// </summary>
        public Items.ItemDatabase ItemDatabase => m_itemDatabase;

        /// <summary>
        /// [설명]: 로컬 플레이어의 닉네임입니다.
        /// </summary>
        public string LocalNickname { get; set; } = "Player";

        /// <summary>
        /// [설명]: 로컬 플레이어의 입력 핸들러 참조입니다.
        /// </summary>
        public PlayerInputHandler LocalInput { get; set; }

        /// <summary>
        /// [설명]: 중복 인스턴스 여부를 반환합니다.
        /// </summary>
        public bool IsDuplicate { get; private set; } = false;
        #endregion

        #region 공개 API
        public event Action<NetworkRunner, PlayerRef> OnPlayerJoinedEvent;
        public event Action<NetworkRunner, PlayerRef> OnPlayerLeftEvent;
        public event Action OnJoinedSessionEvent;
        public event Action<List<SessionInfo>> OnSessionListUpdatedEvent;
        public event Action<NetConnectFailedReason> OnConnectFailedEvent;
        public event Action<ShutdownReason> OnShutdownEvent;
        public event Action<NetworkRunner> OnSceneLoadDoneEvent;
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            // [Fix]: 중복 인스턴스 방지 (DontDestroyOnLoad 객체 관리)
            var existingManagers = FindObjectsByType<NetworkManager>(FindObjectsSortMode.None);
            if (existingManagers.Length > 1)
            {
                foreach (var manager in existingManagers)
                {
                    if (manager != this)
                    {
                        IsDuplicate = true;
                        Debug.Log($"[NetworkManager] 중복 인스턴스 감지됨. 새로 생성된 객체를 파괴합니다. (InstanceId: {gameObject.GetInstanceID()})");
                        Destroy(gameObject);
                        return;
                    }
                }
            }

            // [Refactor]: 싱글톤 로직 제거. LifetimeScope에서 파괴 여부 관리.
            LocalNickname = $"Guest_{UnityEngine.Random.Range(1000, 9999)}";
            
            // [Fix]: DontDestroyOnLoad는 루트 객체에서만 동작하므로, 부모가 있다면 해제합니다.
            if (transform.parent != null)
            {
                transform.SetParent(null);
            }
            DontDestroyOnLoad(gameObject);
            Debug.Log($"[NetworkManager] NetworkManager Awake 완료. (InstanceId: {gameObject.GetInstanceID()})");
        }
        #endregion

        #region 비즈니스 로직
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

        public async UniTask StartGameAsync(GameMode mode, string sessionName = null, Dictionary<string, SessionProperty> sessionProperties = null, int? sceneIndex = null, bool isTestMode = false)
        {
            string finalSessionName = string.IsNullOrEmpty(sessionName) ? m_defaultSessionName : sessionName;
            int finalSceneIndex = sceneIndex ?? m_gameSceneIndex;

            Debug.Log($"[네트워크] StartGameAsync 시작 (Mode: {mode}, Session: {finalSessionName}, Scene: {finalSceneIndex}, TestMode: {isTestMode})");
            await InitializeRunnerAsync();

            var sceneManager = GetOrCreateSceneManager();

            try
            {
                // [설명]: 세션 속성에 테스트 모드 상태 추가
                if (sessionProperties == null) sessionProperties = new Dictionary<string, SessionProperty>();
                if (!sessionProperties.ContainsKey("TestMode"))
                {
                    sessionProperties.Add("TestMode", (SessionProperty)(isTestMode ? 1 : 0));
                }

                var args = new StartGameArgs()
                {
                    GameMode = mode,
                    SessionName = finalSessionName,
                    SessionProperties = sessionProperties,
                    Scene = SceneRef.FromIndex(finalSceneIndex),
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

        public async UniTask LeaveSession()
        {
            if (m_runner != null)
            {
                Debug.Log("[NetworkManager] 세션 나가기 요청");
                await m_runner.Shutdown();
            }
        }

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

        #region 내부 로직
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
            // [Fix]: DontDestroyOnLoad는 루트 객체에서만 동작하므로 부모 설정을 하지 않습니다.
            // NetworkRunner가 내부적으로 DontDestroyOnLoad를 호출하기 때문입니다.
            
            m_runner = runnerGO.AddComponent<NetworkRunner>();
            m_runner.ProvideInput = true;
            m_runner.AddCallbacks(this);

            runnerGO.AddComponent<NetworkSceneManagerDefault>();
            Debug.Log("[NetworkManager] 새 NetworkRunner 초기화 완료.");
        }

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

        private void PopulateInputData(ref NetworkInputData data)
        {
            if (LocalInput == null)
            {
                Debug.LogWarning("[네트워크] PopulateInputData 실패: LocalInput이 NULL입니다.");
                return;
            }

            data.Move = LocalInput.MoveInput;

            data.Buttons.Set(MyButtons.Jump, LocalInput.JumpInput);
            data.Buttons.Set(MyButtons.Sprint, LocalInput.SprintInput);
            data.Buttons.Set(MyButtons.Interact, LocalInput.InteractInput);
            data.Buttons.Set(MyButtons.Drop, LocalInput.DropInput);
            data.Buttons.Set(MyButtons.Throw, LocalInput.ThrowInput);
            data.Buttons.Set(MyButtons.Kick, LocalInput.KickInput);
            data.Buttons.Set(MyButtons.StrongKick, LocalInput.StrongKickInput);
            data.Buttons.Set(MyButtons.Crouch, LocalInput.CrouchInput);

            data.Yaw = LocalInput.ViewYaw;
            data.Pitch = LocalInput.ViewPitch;
            data.ClientPos = LocalInput.transform.position;
            data.HotbarSlot = LocalInput.HotbarInput;

            // [진단]: 특정 입력 발생 시 로그 출력 (필요 시 주석 해제)
            // if (data.Move != Vector2.zero || data.Buttons.IsSet(MyButtons.Jump))
            // {
            //     Debug.Log($"[네트워크] Input Data 준비: Move={data.Move}, Jump={data.Buttons.IsSet(MyButtons.Jump)}");
            // }
        }
        #endregion

        #region 네트워크 콜백
        public void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            Debug.Log($"[NetworkManager] 플레이어 입장: {player}");
            OnPlayerJoinedEvent?.Invoke(runner, player);

            if (player == runner.LocalPlayer)
            {
                OnJoinedSessionEvent?.Invoke();
            }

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

        public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList)
        {
            m_sessions = sessionList;
            OnSessionListUpdatedEvent?.Invoke(sessionList);
        }

        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            Debug.Log($"[NetworkManager] 네트워크 종료: {shutdownReason}");
            OnShutdownEvent?.Invoke(shutdownReason);
        }

        public void OnConnectedToServer(NetworkRunner runner)
        {
            Debug.Log("[NetworkManager] 서버 연결 성공");
        }

        public void OnInput(NetworkRunner runner, NetworkInput input)
        {
            if (LocalInput != null)
            {
                m_hasLoggedInputNull = false;
                var data = new NetworkInputData();
                PopulateInputData(ref data);
                input.Set(data);

                // [Fix]: 네트워크가 데이터를 가져간 직후에 입력을 리셋하여 프레임-네트워크 틱 불일치로 인한 입력 소실(더블 클릭 현상)을 해결합니다.
                LocalInput.ResetOneShotInputs();
            }
            else
            {
                if (!m_hasLoggedInputNull)
                {
                    m_hasLoggedInputNull = true;
                    // [Optimization]: 플레이어 스폰 전이나 씬 전환 시 발생하는 필연적인 상태이므로 
                    // Warning 대신 최초 1회 일반 Log로 기록하여 콘솔 노이즈를 줄입니다.
                    Debug.Log("[네트워크] OnInput 호출됨; 로컬 입력 핸들러(LocalInput)가 대기 중이거나 NULL입니다.");
                }
            }
        }

        public void OnSceneLoadDone(NetworkRunner runner)
        {
            Debug.Log($"[NetworkManager] 씬 로드 완료: {SceneManager.GetActiveScene().name}");
            OnSceneLoadDoneEvent?.Invoke(runner);
        }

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

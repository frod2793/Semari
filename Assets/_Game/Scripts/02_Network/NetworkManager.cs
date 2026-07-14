using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Fusion;
using Fusion.Addons.Physics;
using Fusion.Sockets;
using Cysharp.Threading.Tasks;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;
using VContainer;
using VContainer.Unity;
using Random = UnityEngine.Random;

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
        [SerializeField] private int m_lobbySceneIndex = 0; // 로비/대기실 씬 인덱스
        [SerializeField] private int m_gameSceneIndex = 1; // 실제 인게임 씬 인덱스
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
        /// [설명]: 세션 컨텍스트 서비스 참조입니다.
        /// </summary>
        private SessionContextService m_sessionContext;

        /// <summary>
        /// [설명]: VContainer 의존성 해소를위한 컨테이너 참조입니다.
        /// </summary>
        private IObjectResolver m_container;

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
        /// [설명]: 실제 인게임 씬의 빌드 인덱스를 반환합니다.
        /// </summary>
        public int GameSceneIndex => m_gameSceneIndex;

        /// <summary>
        /// [설명]: 로비/대기실 씬의 빌드 인덱스를 반환합니다.
        /// </summary>
        public int LobbySceneIndex => m_lobbySceneIndex;

        /// <summary>
        /// [설명]: 로컬 플레이어의 닉네임입니다. SessionContextService와 동기화됩니다.
        /// </summary>
        public string LocalNickname 
        { 
            get => (m_sessionContext != null && !string.IsNullOrEmpty(m_sessionContext.LocalSession.Nickname)) 
                ? m_sessionContext.LocalSession.Nickname : m_localNicknameFallback;
            set 
            {
                if (m_sessionContext != null) m_sessionContext.SetLocalNickname(value);
                else m_localNicknameFallback = value;
            }
        }
        private string m_localNicknameFallback = "Player";

        /// <summary>
        /// [설명]: 로컬 플레이어의 입력 핸들러 참조입니다.
        /// </summary>
        public PlayerInputHandler LocalInput { get; set; }

        /// <summary>
        /// [설명]: 단위 테스트 실행 환경인지를 확인하는 플래그입니다. true인 경우 씬 전환 등 환경 조작이 제한됩니다.
        /// </summary>
        public bool IsTestMode { get; set; } = false;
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

        #region 초기화 (DI)
        /// <summary>
        /// [기능]: VContainer를 통한 의존성 주입 메서드입니다.
        /// </summary>
        [Inject]
        public void Construct(SessionContextService sessionContext, IObjectResolver container)
        {
            m_sessionContext = sessionContext;
            m_container = container;
            Debug.Log($"[NetworkManager] 의존성 주입 완료: SessionContextService={(m_sessionContext != null)}, IObjectResolver={(m_container != null)}");
        }
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            // [Fix]: 중복 인스턴스 관리 및 DontDestroyOnLoad는 RootLifetimeScope(VContainer)에서 담당하므로 제거합니다.
            // NetworkManager는 이제 자신의 생명주기를 직접 제어하지 않는 순수 MonoBehaviour로 동작합니다.
            LocalNickname = $"Guest_{Random.Range(1000, 9999)}";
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

        public async UniTask StartGameAsync(GameMode mode, string sessionName = null, Dictionary<string, SessionProperty> sessionProperties = null, int? sceneIndex = null, bool isTestMode = false, int maxPlayers = 4)
        {
            string finalSessionName = string.IsNullOrEmpty(sessionName) ? m_defaultSessionName : sessionName;
            // [Fix]: 씬 인덱스가 지정되지 않은 경우, 현재 활성화된 씬을 유지하는 것을 기본값으로 하여 
            // 로비에서 시작 시 대기실을 건너뛰는 문제를 방지하고 개발 부트스트랩 호환성을 유지합니다.
            int finalSceneIndex = sceneIndex ?? SceneManager.GetActiveScene().buildIndex;

            Debug.Log($"[네트워크] StartGameAsync 시작 (Mode: {mode}, Session: {finalSessionName}, Scene: {finalSceneIndex}, TestMode: {isTestMode}, MaxPlayers: {maxPlayers})");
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
                    SceneManager = sceneManager,
                    PlayerCount = maxPlayers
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
                string randomRoomName = $"RandomRoom_{Random.Range(1000, 9999)}";
                StartGameAsync(GameMode.Host, randomRoomName).Forget();
                return;
            }

            var randomSession = m_sessions[Random.Range(0, m_sessions.Count)];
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
        /// <summary>
        /// [기능]: 기존 Runner를 정리하고 Fusion 물리 및 DI Provider가 구성된 새 Runner를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 클라이언트 상호작용 판정과 프록시 Collider 위치를 일치시키도록 SyncTransforms 물리 설정을 추가했습니다.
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
            // [Fix]: DontDestroyOnLoad는 루트 객체에서만 동작하므로 부모 설정을 하지 않습니다.
            // NetworkRunner가 내부적으로 DontDestroyOnLoad를 호출하기 때문입니다.
            
            m_runner = runnerGO.AddComponent<NetworkRunner>();
            m_runner.ProvideInput = true;
            m_runner.AddCallbacks(this);

            RunnerSimulatePhysics3D physicsRunner = runnerGO.AddComponent<RunnerSimulatePhysics3D>();
            physicsRunner.ClientPhysicsSimulation = ClientPhysicsSimulation.SyncTransforms;

            // [New]: VContainer DI를 지원하는 NetworkObjectProvider 추가 및 주입
            var provider = runnerGO.AddComponent<VContainerNetworkObjectProvider>();
            if (m_container != null)
            {
                m_container.Inject(provider);
            }
            else
            {
                Debug.LogWarning("[NetworkManager] IObjectResolver가 없어 Provider에 주입하지 못했습니다.");
            }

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
                Debug.LogWarning($"[네트워크] PopulateInputData 실패 (ID: {gameObject.GetInstanceID()}): LocalInput이 NULL입니다.");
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
            data.HotbarSlot = LocalInput.HotbarInput;

            // [진단]: 핫바 입력 발생 시 로그 출력하여 데이터 전송 확인
            if (data.HotbarSlot != 0)
            {
                Debug.Log($"[네트워크] 핫바 입력 감지됨 (ID: {gameObject.GetInstanceID()}): Slot={data.HotbarSlot}");
            }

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

            if (runner.IsServer && m_playerInfoPrefab != default && m_playerInfoPrefab.IsValid)
            {
                if (!m_spawnedPlayerInfos.ContainsKey(player))
                {
                    // [Fix]: 스폰 전에 의존성을 주입하도록 콜백을 사용하여 NetworkPlayerInfo의 [Inject] 필드를 해소합니다.
                    var obj = runner.Spawn(m_playerInfoPrefab, Vector3.zero, Quaternion.identity, player, (runner, spawnedObj) => 
                    {
                        if (m_container != null)
                        {
                            VContainer.Unity.ObjectResolverUnityExtensions.InjectGameObject(m_container, spawnedObj.gameObject);
                        }
                    });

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
            
            // [Fix]: 1. 세션 데이터 및 로컬 참조 정리
            if (m_sessionContext != null)
            {
                m_sessionContext.ClearRemoteSessions();
            }
            LocalInput = null;

            // [Fix]: 2. 비정상 종료 또는 수동 종료 시 로비/타이틀로 자동 복구
            if (Application.isPlaying && !IsTestMode)
            {
                // [Fix]: 이미 로비 씬에 있는 상태(방 생성/세션 전환 중의 기존 러너 종료)에서는 씬을 강제 리로드하지 않습니다. 
                // 로비 내 UI 복구는 LobbyViewModel의 HandleShutdown이 처리합니다.
                if (SceneManager.GetActiveScene().buildIndex != m_lobbySceneIndex)
                {
                    Debug.Log($"[NetworkManager] 인게임에서 초기 화면으로 복구를 시도합니다. (Target Scene Index: {m_lobbySceneIndex})");
                    SceneManager.LoadScene(m_lobbySceneIndex);
                }
            }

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

                // [Diagnosis]: 핫바 입력 전송 시 더 구체적인 로그 출력
                if (data.HotbarSlot != 0)
                {
                    Debug.Log($"[NetworkManager] Tick {runner.Tick}에서 핫바 슬롯 {data.HotbarSlot} 전송 완료 및 리셋 수행");
                }

                // [Fix]: 리셋 로직은 OnInput 내부에서 데이터가 성공적으로 Set된 직후 수행되어야 누락을 방지합니다.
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
            string sceneName = SceneManager.GetActiveScene().name ?? "Unknown";
            Debug.Log($"[NetworkManager] 씬 로드 완료: {sceneName}");
            OnSceneLoadDoneEvent?.Invoke(runner);
        }

        public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason)
        {
            Debug.LogError($"[NetworkManager] 연결 실패: {reason}");
            OnConnectFailedEvent?.Invoke(reason);
        }

        public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
        public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason)
        {
            Debug.LogWarning($"[NetworkManager] 서버와의 연결이 끊겼습니다. 사유: {reason}");
            // [Note]: Disconnect 이후 보통 OnShutdown이 뒤따라오므로 중복 씬 로드는 피합니다.
        }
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

using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;
using Fusion;
using Fusion.Addons.Physics;
using Fusion.Sockets;
using Cysharp.Threading.Tasks;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;
using GW_Devpirot.Managers;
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
        /// [설명]: 게임 상태 및 라운드 흐름 확인을 위한 GameManager 참조입니다.
        /// </summary>
        private GameManager m_gameManager;

        /// <summary>
        /// [설명]: OnInput 경고 로그 중복 출력 방지를 위한 플래그입니다.
        /// </summary>
        private bool m_hasLoggedInputNull = false;

        /// <summary>
        /// [설명]: Runner 생성, 참가, 종료 요청이 동시에 실행되지 않도록 보호하는 비동기 게이트입니다.
        /// </summary>
        private readonly SemaphoreSlim m_runnerOperationGate = new SemaphoreSlim(1, 1);

        /// <summary>
        /// [설명]: 게임 시작 요청의 연속 실행을 원자적으로 차단하는 상태 값입니다.
        /// </summary>
        private int m_gameStartOperationState = 0;

        /// <summary>
        /// [설명]: 게임 씬 전환 요청의 중복 실행을 차단하는 상태 값입니다.
        /// </summary>
        private int m_sceneTransitionOperationState = 0;

        /// <summary>
        /// [설명]: Runner 교체 중 발생하는 정상 종료 콜백을 사용자 연결 해제로 처리하지 않도록 구분합니다.
        /// </summary>
        private bool m_isReplacingRunner = false;

        /// <summary>
        /// [설명]: 호스트 메모리에만 보관되는 현재 잠금방 비밀번호 해시입니다.
        /// </summary>
        private string m_roomPasswordHash = string.Empty;

        /// <summary>
        /// [설명]: 비정상 종료와 호스트 마이그레이션 콜백이 중복 복구를 시작하지 않도록 보호합니다.
        /// </summary>
        private int m_recoveryOperationState = 0;

        /// <summary>
        /// [설명]: 서버 권한에서 관리하는 로컬 권위 세션 진행 상태입니다.
        /// </summary>
        private RoomPhase m_authoritativeRoomPhase = RoomPhase.Waiting;

        /// <summary>
        /// [설명]: 실제 게임 씬 전환이 진행 중인지 여부입니다.
        /// </summary>
        private bool IsSceneTransitionInProgress => Volatile.Read(ref m_sceneTransitionOperationState) != 0;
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

        /// <summary>
        /// [설명]: 현재 네트워크 연결 생명주기 상태를 관리합니다.
        /// </summary>
        public NetworkConnectionStateModel ConnectionState { get; set; }

        /// <summary>
        /// [설명]: 잠금방 연결 토큰을 호스트 권한으로 검증합니다.
        /// </summary>
        public IRoomAccessValidator RoomAccessValidator { get; set; }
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

            if (m_container != null)
            {
                if (m_container.TryResolve(out NetworkConnectionStateModel connectionState))
                {
                    ConnectionState = connectionState;
                }

                if (m_container.TryResolve(out IRoomAccessValidator roomAccessValidator))
                {
                    RoomAccessValidator = roomAccessValidator;
                }

                if (m_gameManager == null && m_container.TryResolve(out GameManager resolvedGameManager))
                {
                    m_gameManager = resolvedGameManager;
                }
            }

            if (ConnectionState == null)
            {
                ConnectionState = new NetworkConnectionStateModel();
            }

            if (RoomAccessValidator == null)
            {
                RoomAccessValidator = new RoomAccessValidator();
            }

            Debug.Log($"[NetworkManager] 의존성 주입 완료: SessionContextService={(m_sessionContext != null)}, IObjectResolver={(m_container != null)}, GameManager={(m_gameManager != null)}");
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
        /// <summary>
        /// [기능]: 중복 네트워크 작업을 차단한 뒤 Fusion 세션 로비에 참가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Runner 초기화 예외 처리와 오브젝트 생명주기 취소를 추가했습니다.
        /// </summary>
        public async UniTask<NetworkOperationResult> JoinLobbyAsync()
        {
            if (m_runner != null && m_runner.IsRunning && ConnectionState != null && ConnectionState.CurrentState == NetworkConnectionState.Lobby)
            {
                return NetworkOperationResult.Success("이미 로비에 참가되어 있습니다.");
            }

            CancellationToken cancellationToken = this.GetCancellationTokenOnDestroy();
            bool hasOperationGate = false;

            try
            {
                hasOperationGate = await m_runnerOperationGate.WaitAsync(0, cancellationToken);
                if (!hasOperationGate)
                {
                    Debug.LogWarning("[NetworkManager] 다른 네트워크 작업이 진행 중이므로 로비 참가 요청을 무시합니다.");
                    return NetworkOperationResult.Rejected("다른 네트워크 작업이 진행 중입니다.");
                }

                ChangeConnectionState(NetworkConnectionState.JoiningLobby);
                await InitializeRunnerAsync(cancellationToken);
                await m_runner.JoinSessionLobby(SessionLobby.ClientServer);
                ChangeConnectionState(NetworkConnectionState.Lobby);
                Debug.Log("[NetworkManager] 로비 참가 성공");
                return NetworkOperationResult.Success("로비 참가에 성공했습니다.");
            }
            catch (OperationCanceledException)
            {
                ChangeConnectionState(NetworkConnectionState.Idle);
                Debug.Log("[NetworkManager] 오브젝트 생명주기 종료로 로비 참가 작업이 취소되었습니다.");
                return NetworkOperationResult.Cancelled("로비 참가 작업이 취소되었습니다.");
            }
            catch (Exception e)
            {
                ChangeConnectionState(NetworkConnectionState.Idle);
                Debug.LogError($"[NetworkManager] 로비 참가 실패: {e.Message}");
                OnConnectFailedEvent?.Invoke(NetConnectFailedReason.ServerRefused);
                return NetworkOperationResult.Failed(e.Message);
            }
            finally
            {
                if (hasOperationGate)
                {
                    m_runnerOperationGate.Release();
                }
            }
        }

        /// <summary>
        /// [기능]: Runner를 안전하게 재생성하고 지정한 Fusion 게임 세션을 시작하거나 참가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중복 요청 차단, 초기화 예외 처리, 실패 사유 분류를 추가했습니다.
        /// </summary>
        public async UniTask<NetworkOperationResult> StartGameAsync(
            GameMode mode,
            string sessionName = null,
            Dictionary<string, SessionProperty> sessionProperties = null,
            int? sceneIndex = null,
            bool isTestMode = false,
            int maxPlayers = 4,
            byte[] connectionToken = null,
            string hostPassword = null)
        {
            if (Interlocked.CompareExchange(ref m_gameStartOperationState, 1, 0) != 0)
            {
                Debug.LogWarning("[NetworkManager] 게임 시작 작업이 이미 진행 중이므로 중복 요청을 무시합니다.");
                return NetworkOperationResult.Rejected("게임 시작 작업이 이미 진행 중입니다.");
            }

            string finalSessionName = string.IsNullOrEmpty(sessionName) ? m_defaultSessionName : sessionName;
            // [Fix]: 씬 인덱스가 지정되지 않은 경우, 현재 활성화된 씬을 유지하는 것을 기본값으로 하여 
            // 로비에서 시작 시 대기실을 건너뛰는 문제를 방지하고 개발 부트스트랩 호환성을 유지합니다.
            int finalSceneIndex = sceneIndex ?? SceneManager.GetActiveScene().buildIndex;

            Debug.Log($"[NetworkManager] StartGameAsync 시작 (Mode: {mode}, Session: {finalSessionName}, Scene: {finalSceneIndex}, TestMode: {isTestMode}, MaxPlayers: {maxPlayers})");
            CancellationToken cancellationToken = this.GetCancellationTokenOnDestroy();
            bool hasOperationGate = false;

            try
            {
                await m_runnerOperationGate.WaitAsync(cancellationToken);
                hasOperationGate = true;

                ChangeConnectionState(mode == GameMode.Host
                    ? NetworkConnectionState.CreatingRoom
                    : NetworkConnectionState.JoiningRoom);

                if (mode == GameMode.Host)
                {
                    m_roomPasswordHash = RoomAccessValidator != null
                        ? RoomAccessValidator.CreatePasswordHash(hostPassword)
                        : string.Empty;
                }

                await InitializeRunnerAsync(cancellationToken);
                INetworkSceneManager sceneManager = GetOrCreateSceneManager();

                // [설명]: 세션 속성에 테스트 모드 상태 추가
                if (sessionProperties == null)
                {
                    sessionProperties = new Dictionary<string, SessionProperty>();
                }
                else
                {
                    sessionProperties = new Dictionary<string, SessionProperty>(sessionProperties);
                }

                if (!sessionProperties.ContainsKey(RoomSessionPropertyKeys.TestMode))
                {
                    sessionProperties.Add(RoomSessionPropertyKeys.TestMode, (SessionProperty)(isTestMode ? 1 : 0));
                }

                var args = new StartGameArgs()
                {
                    GameMode = mode,
                    SessionName = finalSessionName,
                    SessionProperties = sessionProperties,
                    Scene = SceneRef.FromIndex(finalSceneIndex),
                    SceneManager = sceneManager,
                    PlayerCount = maxPlayers,
                    ConnectionToken = connectionToken,
                    EnableClientSessionCreation = false
                };

                var result = await m_runner.StartGame(args);

                if (result.Ok)
                {
                    ChangeConnectionState(NetworkConnectionState.RoomWaiting);
                    Debug.Log($"[NetworkManager] StartGame 성공! (Session: {finalSessionName})");
                    return NetworkOperationResult.Success("세션 연결에 성공했습니다.");
                }
                else
                {
                    ChangeConnectionState(NetworkConnectionState.Lobby);
                    NetConnectFailedReason failureReason = MapShutdownReasonToConnectFailure(result.ShutdownReason);
                    Debug.LogError($"[NetworkManager] StartGame 실패: {result.ShutdownReason} (UI 전달 사유: {failureReason})");
                    OnConnectFailedEvent?.Invoke(failureReason);
                    return NetworkOperationResult.Failed(result.ShutdownReason.ToString());
                }
            }
            catch (OperationCanceledException)
            {
                ChangeConnectionState(NetworkConnectionState.Idle);
                Debug.Log("[NetworkManager] 오브젝트 생명주기 종료로 게임 시작 작업이 취소되었습니다.");
                return NetworkOperationResult.Cancelled("게임 시작 작업이 취소되었습니다.");
            }
            catch (Exception e)
            {
                ChangeConnectionState(NetworkConnectionState.Lobby);
                Debug.LogError($"[NetworkManager] 게임 시작 중 예외가 발생했습니다: {e.Message}");
                OnConnectFailedEvent?.Invoke(NetConnectFailedReason.ServerRefused);
                return NetworkOperationResult.Failed(e.Message);
            }
            finally
            {
                if (hasOperationGate)
                {
                    m_runnerOperationGate.Release();
                }

                Volatile.Write(ref m_gameStartOperationState, 0);
            }
        }

        /// <summary>
        /// [기능]: 빠른 참가 허용 조건을 모두 만족하는 기존 대기방에만 참가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 무조건 무작위 참가와 자동 방 생성을 제거했습니다.
        /// </summary>
        public async UniTask<NetworkOperationResult> JoinRandomSession(IQuickJoinPolicy quickJoinPolicy)
        {
            if (quickJoinPolicy == null || !quickJoinPolicy.TrySelect(m_sessions, out SessionInfo selectedSession))
            {
                Debug.Log("[NetworkManager] 빠른 참가 조건을 만족하는 방이 없습니다.");
                return NetworkOperationResult.Rejected("참가 가능한 랜덤 방이 없습니다.");
            }

            Debug.Log($"[NetworkManager] 빠른 참가 세션 선택: {selectedSession.Name}");

            return await StartGameAsync(GameMode.Client, selectedSession.Name);
        }

        /// <summary>
        /// [기능]: 진행 중인 Runner 작업과 충돌하지 않도록 대기한 뒤 현재 세션을 종료합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Runner 작업 게이트와 오브젝트 생명주기 취소를 적용했습니다.
        /// </summary>
        public async UniTask<NetworkOperationResult> LeaveSession()
        {
            CancellationToken cancellationToken = this.GetCancellationTokenOnDestroy();
            bool hasOperationGate = false;

            try
            {
                await m_runnerOperationGate.WaitAsync(cancellationToken);
                hasOperationGate = true;
                ChangeConnectionState(NetworkConnectionState.Disconnecting);

                if (m_runner != null)
                {
                    NetworkRunner runnerToShutdown = m_runner;
                    Debug.Log("[NetworkManager] 세션 나가기 요청");
                    m_isReplacingRunner = true;
                    try
                    {
                        await runnerToShutdown.Shutdown();
                    }
                    finally
                    {
                        m_isReplacingRunner = false;
                    }

                    if (runnerToShutdown.gameObject != null)
                    {
                        Destroy(runnerToShutdown.gameObject);
                    }

                    if (m_runner == runnerToShutdown)
                    {
                        m_runner = null;
                    }
                }

                ClearSessionState();
                ChangeConnectionState(NetworkConnectionState.Idle);
                return NetworkOperationResult.Success("세션에서 퇴장했습니다.");
            }
            catch (OperationCanceledException)
            {
                ChangeConnectionState(NetworkConnectionState.Idle);
                Debug.Log("[NetworkManager] 오브젝트 생명주기 종료로 세션 나가기 작업이 취소되었습니다.");
                return NetworkOperationResult.Cancelled("세션 나가기 작업이 취소되었습니다.");
            }
            catch (Exception e)
            {
                ChangeConnectionState(NetworkConnectionState.Recovering);
                Debug.LogError($"[NetworkManager] 세션 종료 중 예외가 발생했습니다: {e.Message}");
                return NetworkOperationResult.Failed(e.Message);
            }
            finally
            {
                if (hasOperationGate)
                {
                    m_runnerOperationGate.Release();
                }
            }
        }

        /// <summary>
        /// [기능]: 서버 권한에서 방을 잠그고 모든 플레이어 상태를 씬 로딩으로 전환한 뒤 네트워크 씬을 로드합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 목적지 검증, 명시적 요청 결과 및 씬 전환 게이트 실패 해제를 추가했습니다.
        /// </summary>
        public NetworkOperationResult LoadGameScene(int sceneIndex)
        {
            if (m_runner == null || !m_runner.IsRunning || !m_runner.IsServer)
            {
                Debug.LogError("[NetworkManager] 씬 로드 실패: 서버가 아니거나 Runner가 유효하지 않습니다.");
                return NetworkOperationResult.Rejected("서버 권한의 실행 중인 Runner가 필요합니다.");
            }

            if (!IsSupportedNetworkScene(sceneIndex))
            {
                Debug.LogError($"[NetworkManager] 지원하지 않는 네트워크 씬 인덱스입니다: {sceneIndex}");
                return NetworkOperationResult.Rejected("지원하지 않는 네트워크 씬입니다.");
            }

            if (!TryAcquireSceneTransitionGate())
            {
                Debug.LogWarning("[NetworkManager] 이미 네트워크 씬 전환이 진행 중이므로 중복 요청을 무시합니다.");
                return NetworkOperationResult.Rejected("네트워크 씬 전환이 이미 진행 중입니다.");
            }

            // 동기 예외 발생 시 복원할 상태 스냅샷
            NetworkRunner targetRunner = m_runner;
            RoomPhase previousRoomPhase = m_authoritativeRoomPhase;
            bool previousIsOpen = targetRunner.SessionInfo != null && targetRunner.SessionInfo.IsOpen;
            NetworkConnectionState previousConnectionState = ConnectionState != null
                ? ConnectionState.CurrentState
                : NetworkConnectionState.RoomWaiting;

            List<KeyValuePair<NetworkPlayerInfo, PlayerRoomState>> playerSnapshots =
                new List<KeyValuePair<NetworkPlayerInfo, PlayerRoomState>>();

            List<NetworkPlayerInfo> playerInfos = NetworkPlayerInfo.SpawnedInstances;
            for (int index = 0; index < playerInfos.Count; index++)
            {
                NetworkPlayerInfo playerInfo = playerInfos[index];
                if (playerInfo != null && playerInfo.Runner == targetRunner && playerInfo.Object != null && playerInfo.Object.IsValid)
                {
                    playerSnapshots.Add(new KeyValuePair<NetworkPlayerInfo, PlayerRoomState>(playerInfo, playerInfo.RoomState));
                }
            }

            bool isTransitionStarted = false;
            try
            {
                UpdateRoomPhase(RoomPhase.LoadingGame);
                ChangePlayerRoomStates(PlayerRoomState.SceneLoading);
                ChangeConnectionState(NetworkConnectionState.LoadingGame);
                Debug.Log($"[NetworkManager] 방을 잠그고 씬 로드를 시작합니다. 인덱스: {sceneIndex}");
                m_runner.LoadScene(SceneRef.FromIndex(sceneIndex));
                isTransitionStarted = true;
                return NetworkOperationResult.Success("네트워크 씬 전환을 시작했습니다.");
            }
            catch (Exception exception)
            {
                Debug.LogError($"[NetworkManager] 씬 로드 요청 중 예외가 발생했습니다: {exception.Message}");

                bool isRunnerValid = m_runner != null && m_runner == targetRunner && m_runner.IsRunning && m_runner.IsServer;

                bool restorationSucceeded = TryRestoreSceneTransitionFailure(
                    isRunnerValid,
                    previousRoomPhase,
                    previousIsOpen,
                    previousConnectionState,
                    playerSnapshots,
                    UpdateRoomPhase,
                    ChangeConnectionState,
                    isOpen =>
                    {
                        if (m_runner != null && m_runner.SessionInfo != null)
                        {
                            m_runner.SessionInfo.IsOpen = isOpen;
                        }
                    });

                if (!restorationSucceeded)
                {
                    if (m_runner != null && m_runner.SessionInfo != null)
                    {
                        try { m_runner.SessionInfo.IsOpen = false; } catch { }
                    }

                    if (m_runner != null && m_runner.IsRunning)
                    {
                        RecoverToLobbyAsync(m_runner, ShutdownReason.Error).Forget();
                    }
                }

                return NetworkOperationResult.Failed(exception.Message);
            }
            finally
            {
                if (!isTransitionStarted)
                {
                    ReleaseSceneTransitionGate();
                }
            }
        }

        /// <summary>
        /// [기능]: 동기 씬 로드 요청 실패 시 이전 방 진행 상태, 플레이어 상태 및 세션 열림 상태를 안전하게 복원합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool TryRestoreSceneTransitionFailure(
            bool isCurrentRunnerValid,
            RoomPhase previousRoomPhase,
            bool previousIsOpen,
            NetworkConnectionState previousConnectionState,
            IReadOnlyList<KeyValuePair<NetworkPlayerInfo, PlayerRoomState>> playerSnapshots,
            Action<RoomPhase> updateRoomPhase,
            Action<NetworkConnectionState> changeConnectionState,
            Action<bool> setSessionIsOpen)
        {
            if (!isCurrentRunnerValid)
            {
                return false;
            }

            try
            {
                if (playerSnapshots != null)
                {
                    for (int i = 0; i < playerSnapshots.Count; i++)
                    {
                        var pair = playerSnapshots[i];
                        NetworkPlayerInfo player = pair.Key;
                        if (player != null && player.Object != null && player.Object.IsValid)
                        {
                            player.SetRoomStateByAuthority(pair.Value);
                        }
                    }
                }

                updateRoomPhase?.Invoke(previousRoomPhase);
                changeConnectionState?.Invoke(previousConnectionState);
                setSessionIsOpen?.Invoke(previousIsOpen);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"[NetworkManager] 동기 씬 로드 실패 복원 중 예외 발생: {exception.Message}");
                return false;
            }
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [기능]: 기존 Runner를 정리하고 Fusion 물리 및 DI Provider가 구성된 새 Runner를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: SyncTransforms 물리 설정을 유지하며 Runner 교체 작업에 생명주기 취소와 이전 인스턴스 검증을 추가했습니다.
        /// </summary>
        private async UniTask InitializeRunnerAsync(CancellationToken cancellationToken)
        {
            if (m_runner != null)
            {
                NetworkRunner runnerToShutdown = m_runner;
                if (runnerToShutdown.IsRunning)
                {
                    Debug.Log("[NetworkManager] 기존 Runner 종료 중...");
                    m_isReplacingRunner = true;
                    try
                    {
                        await runnerToShutdown.Shutdown();
                    }
                    finally
                    {
                        m_isReplacingRunner = false;
                    }
                }

                if (runnerToShutdown.gameObject != null)
                {
                    Destroy(runnerToShutdown.gameObject);
                }

                if (m_runner == runnerToShutdown)
                {
                    m_runner = null;
                }

                await UniTask.Delay(500, cancellationToken: cancellationToken); // 정리 대기
            }

            cancellationToken.ThrowIfCancellationRequested();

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

        /// <summary>
        /// [기능]: 서버 권한으로 세션의 공개 진행 상태를 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 빠른 참가 및 방 목록이 씬 전환 중인 방을 제외하도록 RoomPhase를 갱신합니다.
        /// </summary>
        private void UpdateRoomPhase(RoomPhase roomPhase)
        {
            m_authoritativeRoomPhase = roomPhase;

            if (m_runner == null || !m_runner.IsRunning || !m_runner.IsServer || m_runner.SessionInfo == null)
            {
                return;
            }

            m_runner.SessionInfo.IsOpen = (roomPhase == RoomPhase.Waiting);

            Dictionary<string, SessionProperty> properties = new Dictionary<string, SessionProperty>
            {
                { RoomSessionPropertyKeys.RoomPhase, (int)roomPhase }
            };
            m_runner.SessionInfo.UpdateCustomProperties(properties);
        }

        /// <summary>
        /// [기능]: 서버가 소유한 모든 플레이어 정보 객체의 진행 상태를 일괄 변경합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 로딩과 씬 로드 완료 상태를 참가자 전체에 동기화합니다.
        private void ChangePlayerRoomStates(PlayerRoomState roomState)
        {
            List<NetworkPlayerInfo> playerInfos = NetworkPlayerInfo.SpawnedInstances;
            for (int index = 0; index < playerInfos.Count; index++)
            {
                NetworkPlayerInfo playerInfo = playerInfos[index];
                if (playerInfo != null && playerInfo.Runner == m_runner)
                {
                    playerInfo.SetRoomStateByAuthority(roomState);
                }
            }
        }

        /// <summary>
        /// [기능]: 연결 상태 모델이 주입된 경우 상태를 변경하고 한글 진단 로그를 남깁니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Runner 작업과 UI가 공유하는 연결 상태 전이를 추가했습니다.
        /// </summary>
        private void ChangeConnectionState(NetworkConnectionState nextState)
        {
            if (ConnectionState == null)
            {
                return;
            }

            NetworkConnectionState previousState = ConnectionState.CurrentState;
            ConnectionState.ChangeState(nextState);
            if (previousState != nextState)
            {
                Debug.Log($"[NetworkManager] 연결 상태 변경: {previousState} -> {nextState}");
            }
        }

        /// <summary>
        /// [기능]: 지정한 씬 인덱스가 네트워크 전환 대상으로 구성됐는지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 대상 검증을 게이트 획득과 분리해 순서 계약을 명확히 했습니다.
        /// </summary>
        private bool IsSupportedNetworkScene(int sceneIndex)
        {
            return sceneIndex == m_gameSceneIndex || sceneIndex == m_lobbySceneIndex;
        }

        /// <summary>
        /// [기능]: 진행 중인 전환이 없을 때 네트워크 씬 전환 게이트를 원자적으로 획득합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중복 요청 판정을 독립된 private 게이트 경계로 분리했습니다.
        /// </summary>
        private bool TryAcquireSceneTransitionGate()
        {
            return Interlocked.CompareExchange(ref m_sceneTransitionOperationState, 1, 0) == 0;
        }

        /// <summary>
        /// [기능]: 진행 중인 네트워크 씬 전환 게이트를 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 정상 완료, 요청 실패 및 세션 종료가 공유하는 게이트 해제 경로를 추가했습니다.
        /// </summary>
        private void ReleaseSceneTransitionGate()
        {
            Interlocked.Exchange(ref m_sceneTransitionOperationState, 0);
        }

        /// <summary>
        /// [기능]: 활성 씬에 대응하는 방, 플레이어 및 연결 완료 상태를 적용합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 순수 씬 전환 정책의 완료 상태를 NetworkManager 수명주기에 연결했습니다.
        /// </summary>
        private bool CompleteSceneTransition(int activeSceneIndex)
        {
            if (!NetworkSceneTransitionPolicy.TryResolveCompletion(
                    activeSceneIndex,
                    m_lobbySceneIndex,
                    m_gameSceneIndex,
                    out NetworkSceneCompletionState state))
            {
                return false;
            }

            ApplySceneCompletionState(state);
            return true;
        }

        /// <summary>
        /// [기능]: 씬 전환 완료 상태의 방, 플레이어 및 연결 상태를 모두 적용합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 세 완료 상태의 적용 책임을 단일 private 경계로 통합했습니다.
        /// </summary>
        private void ApplySceneCompletionState(NetworkSceneCompletionState state)
        {
            ApplySceneCompletionState(
                state,
                UpdateRoomPhase,
                ChangePlayerRoomStates,
                ChangeConnectionState);
        }

        /// <summary>
        /// [기능]: 씬 전환 완료 상태의 각 값을 대응하는 적용 경로에 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 방, 플레이어 및 연결 상태 전달을 직접 관찰 가능한 private core로 분리했습니다.
        /// </summary>
        private static void ApplySceneCompletionState(
            NetworkSceneCompletionState state,
            Action<RoomPhase> applyRoomPhase,
            Action<PlayerRoomState> applyPlayerState,
            Action<NetworkConnectionState> applyConnectionState)
        {
            applyRoomPhase(state.RoomPhase);
            applyPlayerState(state.PlayerRoomState);
            applyConnectionState(state.ConnectionState);
        }

        /// <summary>
        /// [기능]: 종료된 세션의 로컬 입력, 플레이어 정보, 방 인증 및 세션 목록 캐시를 정리합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 방 퇴장 후 오래된 로비 및 인증 상태가 남지 않도록 정리 경로를 통합했습니다.
        /// </summary>
        private void ClearSessionState()
        {
            ReleaseSceneTransitionGate();
            m_authoritativeRoomPhase = RoomPhase.Waiting;

            if (m_sessionContext != null)
            {
                m_sessionContext.ClearRemoteSessions();
            }

            LocalInput = null;
            m_roomPasswordHash = string.Empty;
            m_spawnedPlayerInfos.Clear();
            m_sessions.Clear();
            OnSessionListUpdatedEvent?.Invoke(new List<SessionInfo>());
        }

        /// <summary>
        /// [기능]: 비정상 종료 또는 호스트 이탈 시 Runner를 정리하고 로비 씬과 세션 로비 연결을 복구합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중복 복구 차단, Runner 파기, 씬 복귀 및 로비 재참가를 단일 경로로 통합했습니다.
        /// </summary>
        private async UniTaskVoid RecoverToLobbyAsync(NetworkRunner failedRunner, ShutdownReason shutdownReason)
        {
            if (Interlocked.CompareExchange(ref m_recoveryOperationState, 1, 0) != 0)
            {
                return;
            }

            try
            {
                ChangeConnectionState(NetworkConnectionState.Recovering);

                if (failedRunner != null && failedRunner.IsRunning)
                {
                    m_isReplacingRunner = true;
                    try
                    {
                        await failedRunner.Shutdown();
                    }
                    finally
                    {
                        m_isReplacingRunner = false;
                    }
                }

                if (failedRunner != null && failedRunner.gameObject != null)
                {
                    Destroy(failedRunner.gameObject);
                }

                if (m_runner == failedRunner)
                {
                    m_runner = null;
                }

                ClearSessionState();
                OnShutdownEvent?.Invoke(shutdownReason);

                if (!Application.isPlaying || IsTestMode)
                {
                    ChangeConnectionState(NetworkConnectionState.Idle);
                    return;
                }

                if (SceneManager.GetActiveScene().buildIndex != m_lobbySceneIndex)
                {
                    Debug.Log($"[NetworkManager] 안전한 로비 씬 복구를 수행합니다. 인덱스: {m_lobbySceneIndex}");
                    SceneManager.LoadScene(m_lobbySceneIndex);
                    await UniTask.Yield();
                }

                NetworkOperationResult result = await JoinLobbyAsync();
                if (!result.IsSuccess)
                {
                    ChangeConnectionState(NetworkConnectionState.Idle);
                    Debug.LogWarning($"[NetworkManager] 세션 로비 자동 복귀에 실패했습니다: {result.Message}");
                }
            }
            catch (OperationCanceledException)
            {
                ChangeConnectionState(NetworkConnectionState.Idle);
                Debug.Log("[NetworkManager] 네트워크 복구 작업이 오브젝트 종료로 취소되었습니다.");
            }
            catch (Exception exception)
            {
                ChangeConnectionState(NetworkConnectionState.Idle);
                Debug.LogError($"[NetworkManager] 네트워크 복구 중 예외가 발생했습니다: {exception.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref m_recoveryOperationState, 0);
            }
        }

        /// <summary>
        /// [기능]: 게임 시작 작업 중 발생한 종료 콜백의 복구 지연 필요 여부를 판정합니다.
        /// </summary>
        private static bool ShouldDeferShutdownRecovery(bool isGameStartOperationInProgress)
        {
            return isGameStartOperationInProgress;
        }

        /// <summary>
        /// [기능]: StartGameAsync가 Runner 작업 게이트를 해제한 뒤 세션 로비 복구를 시작합니다.
        /// </summary>
        private async UniTaskVoid RecoverAfterGameStartAsync(NetworkRunner failedRunner, ShutdownReason shutdownReason)
        {
            CancellationToken cancellationToken = this.GetCancellationTokenOnDestroy();

            try
            {
                while (Volatile.Read(ref m_gameStartOperationState) != 0 && !cancellationToken.IsCancellationRequested)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                RecoverToLobbyAsync(failedRunner, shutdownReason).Forget();
            }
        }

        /// <summary>
        /// [기능]: Fusion 종료 사유를 로비 UI가 처리할 수 있는 연결 실패 분류로 변환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 정원 초과와 시간 초과를 ServerRefused로 뭉개지 않고 대응되는 실패 사유로 분류합니다.
        /// </summary>
        private static NetConnectFailedReason MapShutdownReasonToConnectFailure(ShutdownReason shutdownReason)
        {
            switch (shutdownReason)
            {
                case ShutdownReason.GameIsFull:
                case ShutdownReason.MaxCcuReached:
                    return NetConnectFailedReason.ServerFull;

                case ShutdownReason.ConnectionTimeout:
                case ShutdownReason.OperationTimeout:
                case ShutdownReason.PhotonCloudTimeout:
                    return NetConnectFailedReason.Timeout;

                default:
                    return NetConnectFailedReason.ServerRefused;
            }
        }

        private GameManager GetGameManager()
        {
            if (m_gameManager != null)
            {
                return m_gameManager;
            }

            if (m_container != null && m_container.TryResolve(out GameManager gameManager))
            {
                m_gameManager = gameManager;
                return m_gameManager;
            }

            m_gameManager = FindFirstObjectByType<GameManager>();
            return m_gameManager;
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
            bool storeInBagPressed = LocalInput.StoreInBagInput;
            if (LocalInput.TryReadStoreInBagPressed(out bool sampledStoreInBag))
            {
                storeInBagPressed = sampledStoreInBag;
            }

            data.Buttons.Set(MyButtons.StoreInBag, storeInBagPressed);

            data.Yaw = LocalInput.ViewYaw;
            data.Pitch = LocalInput.ViewPitch;
            Vector3 cameraDir = Camera.main != null ? Camera.main.transform.forward : (Quaternion.Euler(LocalInput.ViewPitch, LocalInput.ViewYaw, 0) * Vector3.forward);
            data.CameraForward = cameraDir.normalized;
            data.HotbarSlot = LocalInput.HotbarInput;
            data.HotbarDirection = LocalInput.HotbarDirectionInput;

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
            m_sessions = sessionList == null ? new List<SessionInfo>() : new List<SessionInfo>(sessionList);
            OnSessionListUpdatedEvent?.Invoke(new List<SessionInfo>(m_sessions));
        }

        public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason)
        {
            if (runner != m_runner)
            {
                Debug.Log($"[NetworkManager] 이전 Runner의 종료 콜백을 무시합니다: {shutdownReason}");
                return;
            }

            ReleaseSceneTransitionGate();

            Debug.Log($"[NetworkManager] 네트워크 종료: {shutdownReason}");

            if (m_isReplacingRunner)
            {
                Debug.Log("[NetworkManager] Runner 교체 과정의 정상 종료 콜백을 연결 해제로 처리하지 않습니다.");
                return;
            }

            if (ShouldDeferShutdownRecovery(Volatile.Read(ref m_gameStartOperationState) != 0))
            {
                Debug.Log("[NetworkManager] 게임 시작 작업이 끝난 뒤 네트워크 종료 복구를 시작합니다.");
                RecoverAfterGameStartAsync(runner, shutdownReason).Forget();
                return;
            }

            RecoverToLobbyAsync(runner, shutdownReason).Forget();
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

                GameManager gameManager = GetGameManager();
                if (gameManager != null
                    && gameManager.Object != null
                    && gameManager.Object.IsValid
                    && gameManager.Runner == runner
                    && gameManager.CurrentState == GameState.Ending)
                {
                    var emptyData = new NetworkInputData();
                    input.Set(emptyData);
                    LocalInput.ResetOneShotInputs();
                    return;
                }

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

        /// <summary>
        /// [기능]: 네트워크 씬 로드 완료 후 방, 연결 및 플레이어 진행 상태를 확정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 인게임 진입 상태 확정과 플레이어 SceneLoaded 상태 전환을 추가했습니다.
        /// </summary>
        public void OnSceneLoadDone(NetworkRunner runner)
        {
            if (runner != m_runner)
            {
                Debug.Log("[NetworkManager] 이전 Runner의 씬 로드 완료 콜백을 무시합니다.");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            string sceneName = string.IsNullOrEmpty(activeScene.name) ? "Unknown" : activeScene.name;

            try
            {
                if (!CompleteSceneTransition(activeScene.buildIndex))
                {
                    Debug.LogWarning($"[NetworkManager] 관리 대상이 아닌 씬 로드 완료를 상태 전이에서 제외합니다: {activeScene.buildIndex}");
                }

                Debug.Log($"[NetworkManager] 씬 로드 완료: {sceneName}");
                OnSceneLoadDoneEvent?.Invoke(runner);
            }
            finally
            {
                ReleaseSceneTransitionGate();
            }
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
            ChangeConnectionState(NetworkConnectionState.Recovering);
        }
        public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token)
        {
            if (CanAcceptConnectRequest(runner, token))
            {
                request.Accept();
                Debug.Log($"[NetworkManager] 참가 요청을 승인했습니다: {request.RemoteAddress}");
            }
            else
            {
                request.Refuse();
                Debug.LogWarning($"[NetworkManager] 세션 진행 상태, 게이트 또는 잠금방 인증 실패로 참가 요청을 거부했습니다: {request.RemoteAddress}");
            }
        }

        /// <summary>
        /// [기능]: 신규 연결 요청이 현재 권위 세션 상태, 전환 게이트 및 비밀번호 조건을 만족하는지 판정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private bool CanAcceptConnectRequest(NetworkRunner runner, byte[] token)
        {
            bool isCurrentRunner = runner != null && runner == m_runner;
            bool isServer = runner != null && runner.IsServer;

            return RoomSessionPolicy.CanAcceptConnectRequest(
                isCurrentRunner,
                isServer,
                IsSceneTransitionInProgress,
                m_authoritativeRoomPhase,
                token,
                m_roomPasswordHash,
                RoomAccessValidator);
        }
        public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
        public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
        /// <summary>
        /// [기능]: 호스트 마이그레이션 발생 시 상태 스냅샷 승격 대신 검증 가능한 안전한 로비 복구를 수행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 호스트 이탈 후 클라이언트가 인게임에 고립되는 문제를 방지했습니다.
        /// </summary>
        public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken)
        {
            Debug.LogWarning("[NetworkManager] 호스트 연결이 종료되어 안전한 로비 복구를 시작합니다.");
            RecoverToLobbyAsync(runner, ShutdownReason.HostMigration).Forget();
        }
        public void OnSceneLoadStart(NetworkRunner runner) { }
        public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
        public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ArraySegment<byte> data) { }
        public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
        #endregion
    }
}

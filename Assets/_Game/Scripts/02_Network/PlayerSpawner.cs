using UnityEngine;
using Fusion;
using System.Collections.Generic;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;
using Cysharp.Threading.Tasks;
using UnityEngine.SceneManagement;
using VContainer;

namespace GW_Devpirot.Network
{
    /// <summary>
    /// [설명]: 게임 시작 시 플레이어 캐릭터(Avatar)를 스폰하고 관리하는 네트워크 매니저 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerSpawner : NetworkBehaviour
    {
        private enum TestCharacterSelection
        {
            [InspectorName("자동 순환 (-1)")]
            Automatic = -1,
            [InspectorName("고양이 (1)")]
            Cat = 1,
            [InspectorName("강아지 (2)")]
            Dog = 2
        }

        #region 에디터 설정
        [Header("프리팹 (Prefabs)")]
        [SerializeField] private NetworkPrefabRef m_playerPrefab;
        [Tooltip("플레이어블 고양이(1), 강아지(2) 순서의 프리팹입니다. 기본 원숭이 프리팹은 보존용입니다.")]
        [SerializeField] private NetworkPrefabRef[] m_additionalPlayerPrefabs = System.Array.Empty<NetworkPrefabRef>();

        [Header("에디터 테스트 (Editor Test)")]
        [Tooltip("에디터 테스트에서 사용할 캐릭터를 선택합니다.")]
        [SerializeField] private TestCharacterSelection m_testCharacterIndex = TestCharacterSelection.Automatic;

        [Header("스폰 설정 (Spawn Settings)")]
        [SerializeField] private bool m_allowLateJoin = false;

        [Header("스폰 영역 설정 (Area Spawn)")]
        [Tooltip("영역 내 임의의 위치에서 스폰됩니다. (BoxCollider 필수)")]
        [SerializeField] private BoxCollider m_spawnArea;
        [SerializeField] private StartSpawnPointSet m_startSpawnPointSet;
        #endregion

        #region 내부 필드
        /// <summary>
        /// [설명]: 주입된 네트워크 매니저 참조입니다.
        /// </summary>
        private NetworkManager m_networkManager;

        /// <summary>
        /// [설명]: VContainer의 컨테이너 리졸버입니다.
        /// 스폰된 오브젝트에 명시적으로 의존성을 주입하기 위해 사용됩니다.
        /// </summary>
        private IObjectResolver m_resolver;

        /// <summary>
        /// [설명]: 세션 컨텍스트 서비스입니다.
        /// </summary>
        private SessionContextService m_sessionContext;

        /// <summary>
        /// [설명]: 스폰된 캐릭터들을 플레이어 참조별로 관리하는 딕셔너리입니다.
        /// </summary>
        private Dictionary<PlayerRef, NetworkObject> m_spawnedCharacters = new Dictionary<PlayerRef, NetworkObject>();

        /// <summary>
        /// [설명]: 이벤트 구독 여부를 나타내는 플래그입니다.
        /// </summary>
        private bool m_isEventsSubscribed = false;
        #endregion

        #region 네트워크 프로퍼티
        /// <summary>
        /// [설명]: 게임이 시작되었는지 여부를 동기화합니다.
        /// </summary>
        [Networked] public bool GameStarted { get; set; }

        /// <summary>
        /// [Fix]: 스폰 순서를 모든 클라이언트가 동일하게 공유하기 위해 네트워크 변수로 승격합니다.
        /// </summary>
        [Networked] private int SpawnIndexCounter { get; set; }
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 현재 실행 중인 NetworkRunner를 반환합니다.
        /// </summary>
        private NetworkRunner CurrentRunner => Runner != null ? Runner : (m_networkManager != null ? m_networkManager.Runner : null);

        /// <summary>
        /// [설명]: 현재 Runner가 서버인지 여부를 반환합니다.
        /// </summary>
        private bool IsServer => CurrentRunner != null && (CurrentRunner.IsServer || CurrentRunner.GameMode == GameMode.Single);
        #endregion

        #region 이벤트
        /// <summary>
        /// [설명]: 게임이 시작되었을 때 발생하는 이벤트입니다.
        /// </summary>
        public event System.Action OnGameStartedEvent;
        #endregion

        #region 초기화 및 바인딩 로직
        /// <summary>
        /// [설명]: VContainer를 통한 의존성 주입 메서드입니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-04-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: IObjectResolver 주입 추가 — 스폰 시 명시적 DI 지원
        /// </summary>
        /// <param name="networkManager">네트워크 매니저</param>
        /// <param name="resolver">VContainer 리졸버</param>
        [Inject]
        public void Construct(NetworkManager networkManager, IObjectResolver resolver)
        {
            m_networkManager = networkManager;
            m_resolver = resolver;
        }

        /// <summary>
        /// [설명]: NetworkManager의 이벤트를 구독합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void TrySubscribeNetworkManagerEvents()
        {
            if (m_isEventsSubscribed)
            {
                return;
            }

            if (m_networkManager != null)
            {
                m_networkManager.OnPlayerJoinedEvent += OnPlayerJoined;
                m_networkManager.OnPlayerLeftEvent += OnPlayerLeft;
                m_networkManager.OnSceneLoadDoneEvent += OnSceneLoadDone;
                m_isEventsSubscribed = true;
            }
        }

        /// <summary>
        /// [설명]: NetworkManager의 이벤트 구독을 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UnsubscribeNetworkManagerEvents()
        {
            if (!m_isEventsSubscribed)
            {
                return;
            }

            if (m_networkManager != null)
            {
                m_networkManager.OnPlayerJoinedEvent -= OnPlayerJoined;
                m_networkManager.OnPlayerLeftEvent -= OnPlayerLeft;
                m_networkManager.OnSceneLoadDoneEvent -= OnSceneLoadDone;
            }
            m_isEventsSubscribed = false;
        }
        #endregion

        #region 유니티 생명주기
        /// <summary>
        /// [설명]: 게임 오브젝트가 시작될 때 호출되며, 이벤트를 구독합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Start()
        {
            TrySubscribeNetworkManagerEvents();
        }

        /// <summary>
        /// [설명]: 게임 오브젝트가 파괴될 때 호출되며, 이벤트를 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            UnsubscribeNetworkManagerEvents();
        }
        #endregion

        #region 네트워크 생명주기
        /// <summary>
        /// [설명]: 네트워크 객체가 스폰되었을 때 초기화 로직을 수행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public override void Spawned()
        {
            if (IsServer)
            {
                // [Fix]: 새로운 세션 시작 시 서버 카운터 초기화 보장
                SpawnIndexCounter = 0;

                foreach (var player in CurrentRunner.ActivePlayers)
                {
                    SpawnPlayer(player).Forget();
                }
            }
        }

        /// <summary>
        /// [설명]: 네트워크 객체가 데스폰될 때 호출됩니다.
        /// [작성자]: 윤승종
        /// </summary>
        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            UnsubscribeNetworkManagerEvents();
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [설명]: 현재 접속 중인 모든 플레이어를 스폰합니다. 서버 전용입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SpawnAllPlayers()
        {
            var runner = CurrentRunner;
            if (runner == null || !IsServer)
            {
                return;
            }

            // [Optimization]: LINQ Count() GC 할당 방지 — 수동 카운팅 사용
            int playerCount = 0;
            for (var it = runner.ActivePlayers.GetEnumerator(); it.MoveNext();)
            {
                playerCount++;
            }

            Debug.Log($"[PlayerSpawner] 전체 플레이어 스폰 시작 (접속자 수: {playerCount})");

            foreach (var player in runner.ActivePlayers)
            {
                SpawnPlayer(player).Forget();
            }
        }

        /// <summary>
        /// [설명]: 특정 플레이어의 캐릭터를 스폰하거나 연결합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="player">대상 플레이어 참조</param>
        public async UniTaskVoid SpawnPlayer(PlayerRef player)
        {
            var runner = CurrentRunner;
            if (runner == null || !IsServer)
            {
                return;
            }

            if (m_spawnedCharacters.ContainsKey(player))
            {
                return;
            }

            bool useScenePlayer = Application.isEditor && DevelopmentBootstrap.UseScenePlayer;
            if (useScenePlayer && player == runner.LocalPlayer)
            {
                Debug.Log($"[PlayerSpawner] 씬 플레이어 모드 활성. 연결을 시도합니다. (PlayerRef: {player})");
                if (await TryConnectToScenePlayer(player))
                {
                    // 씬 플레이어를 사용하더라도 카운터는 소비해야 다음 유저가 올바른 자리에 배치됩니다.
                    SpawnIndexCounter++;
                    return;
                }
                Debug.LogWarning("[PlayerSpawner] 씬 플레이어 연결 실패. 일반 프리팹 스폰으로 전환합니다.");
            }

            NetworkPrefabRef playerPrefab = ResolvePlayerPrefabForSpawn(SpawnIndexCounter);
            if (!playerPrefab.IsValid)
            {
                Debug.LogError("[PlayerSpawner] 플레이어블 Cat/Dog 프리팹이 없어 스폰하지 않습니다.");
                return;
            }
            {
                int spawnIndex = SpawnIndexCounter;
                SpawnIndexCounter++;

                Vector3 spawnPos;
                Quaternion spawnRot = Quaternion.identity;

                if (m_startSpawnPointSet == null)
                {
                    m_startSpawnPointSet = GetComponentInChildren<StartSpawnPointSet>();
                }

                if (m_startSpawnPointSet != null && m_startSpawnPointSet.TryResolve(spawnIndex, m_spawnArea != null ? m_spawnArea.bounds : new Bounds(Vector3.zero, Vector3.one * 10), out Pose pose))
                {
                    spawnPos = pose.position;
                    spawnRot = pose.rotation;
                    Debug.Log($"[PlayerSpawner] StartSpawnPointSet 스폰 수행: Index={spawnIndex}, Pos={spawnPos}");
                }
                // [Fix]: 영역(Area) 기반 랜덤 스폰
                else if (m_spawnArea != null)
                {
                    spawnPos = GetRandomPointInBounds(m_spawnArea.bounds);
                    spawnRot = m_spawnArea.transform.rotation;
                    Debug.Log($"[PlayerSpawner] 영역 기반 스폰 수행: {spawnPos}");
                }
                // [Fix]: 스폰 영역이 없을 경우의 폴백(Fallback) 처리
                else
                {
                    spawnPos = new Vector3((spawnIndex % 10) * 3, 1, 0);
                    Debug.Log($"[PlayerSpawner] 스폰 영역이 없어 기본 좌표 스폰 수행: Index={spawnIndex}, Pos={spawnPos}");
                }

                // [Fix]: OnBeforeSpawned 콜백을 사용하여 네트워크 트랜스폼의 초기 위치를 확실하게 강제합니다.
                var obj = runner.Spawn(playerPrefab, spawnPos, spawnRot, player, (r, spawnedObj) =>
                {
                    // [Fix]: VContainerNetworkObjectProvider가 상위 스코프를 참조할 경우
                    // 하위(Game) 스코프의 InteractionViewModel 등을 주입받지 못하는 문제를 해결하기 위해 명시적 주입 수행
                    if (m_resolver != null)
                    {
                        var comps = spawnedObj.GetComponentsInChildren<MonoBehaviour>(true);
                        foreach (var comp in comps)
                        {
                            if (comp != null)
                            {
                                m_resolver.Inject(comp);
                            }
                        }
                    }

                    // [Fix]: CharacterController가 켜져 있으면 위치 강제 이동이 무시되므로 잠시 끕니다.
                    var cc = spawnedObj.GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;

                    spawnedObj.transform.position = spawnPos;
                    spawnedObj.transform.rotation = spawnRot;

                    if (cc != null) cc.enabled = true;
                });

                if (!m_spawnedCharacters.ContainsKey(player))
                {
                    m_spawnedCharacters.Add(player, obj);
                    // [Fix]: 서버가 GetPlayerObject(PlayerRef)로 캐릭터를 찾을 수 있도록 등록
                    runner.SetPlayerObject(player, obj);
                    MarkPlayerAsSpawned(player);
                }
                else
                {
                    Debug.LogWarning($"[PlayerSpawner] 플레이어 {player}는 이미 스폰된 캐릭터가 존재합니다. 새로 스폰된 객체를 제거합니다.");
                    runner.Despawn(obj);
                }
            }
        }

        /// <summary>
        /// [기능]: 스폰 순서에 대응하는 플레이어 캐릭터 프리팹을 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-21
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Cat/Dog만 순환하며 기존 캐릭터 ID 1/2와 직렬화 필드를 보존합니다.
        /// </summary>
        /// <param name="spawnIndex">0부터 시작하는 서버 스폰 순서입니다.</param>
        /// <returns>Cat/Dog 중 유효한 프리팹이며 둘 다 없으면 Empty입니다.</returns>
        private NetworkPrefabRef ResolvePlayerPrefabForSpawn(int spawnIndex)
        {
            NetworkPrefabRef cat = m_additionalPlayerPrefabs != null && m_additionalPlayerPrefabs.Length > 0
                ? m_additionalPlayerPrefabs[0] : NetworkPrefabRef.Empty;
            NetworkPrefabRef dog = m_additionalPlayerPrefabs != null && m_additionalPlayerPrefabs.Length > 1
                ? m_additionalPlayerPrefabs[1] : NetworkPrefabRef.Empty;
            // 기존 기본 프리팹이 추가 슬롯에 중복 등록돼도 원숭이를 다시 선택하지 않습니다.
            if (cat.Equals(m_playerPrefab)) { cat = NetworkPrefabRef.Empty; }
            if (dog.Equals(m_playerPrefab)) { dog = NetworkPrefabRef.Empty; }
            int characterId = PlayerCharacterSelectionLogic.ResolveVariantIndex(spawnIndex, 2) + 1;
            int testCharacterIndex = (int)m_testCharacterIndex;
            if (Application.isEditor && testCharacterIndex >= 0 && testCharacterIndex <= 2)
            {
                characterId = testCharacterIndex == 0 ? 1 : testCharacterIndex;
            }
            NetworkPrefabRef selected = characterId == 1 ? cat : dog;
            return selected.IsValid ? selected : (characterId == 1 ? dog : cat);
        }

        /// <summary>
        /// [기능]: 바운드 영역 내의 임의의 지점을 계산하여 반환합니다.
        /// </summary>
        private Vector3 GetRandomPointInBounds(Bounds bounds)
        {
            return new Vector3(
                Random.Range(bounds.min.x, bounds.max.x),
                bounds.min.y, // 바닥 높이에 맞춤
                Random.Range(bounds.min.z, bounds.max.z)
            );
        }

        /// <summary>
        /// [설명]: 게임 시작 RPC를 모든 클라이언트에 발송합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void StartGameRPC()
        {
            if (Object != null && Object.HasStateAuthority)
            {
                GameStarted = true;
                RPC_StartGame();
            }
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [설명]: 씬 내에 미리 배치된 플레이어 오브젝트와의 연결을 시도합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private async UniTask<bool> TryConnectToScenePlayer(PlayerRef player)
        {
            // [Strict DI]: FindGameObjectWithTag 및 FindFirstObjectByType 제거.
            // 씬 플레이어 연결이 필요한 경우, NetworkManager의 Runner를 통해 이미 등록된 객체를 탐색하거나
            // 개발용 프리셋에서 명시적으로 참조를 전달해야 합니다.

            // 대체 로직: Runner에 등록된 모든 네트워크 객체 중 InputAuthority가 없는 로컬 가능 객체 검색
            NetworkObject sceneObject = null;
            foreach (var no in CurrentRunner.GetAllNetworkObjects())
            {
                var character = no.GetComponent<NetworkCharacterBridge>();
                if (character != null && (character.CharacterId == 1 || character.CharacterId == 2))
                {
                    sceneObject = no;
                    break;
                }
            }

            if (sceneObject != null)
            {
                Debug.Log($"[PlayerSpawner] {sceneObject.name} 오브젝트 발견. NetworkObject ID 유효성 대기 중...");
                try
                {
                    await UniTask.WaitUntil(() => sceneObject.Id.IsValid, cancellationToken: this.GetCancellationTokenOnDestroy())
                        .Timeout(System.TimeSpan.FromSeconds(2));

                    if (!m_spawnedCharacters.ContainsKey(player))
                    {
                        // [Note]: 씬 플레이어는 이미 씬에 존재하므로 GameLifetimeScope에서 주입이 완료된 상태입니다.
                        // 별도의 추가 주입 없이 연결만 수행합니다.

                        m_spawnedCharacters.Add(player, sceneObject);
                        CurrentRunner.SetPlayerObject(player, sceneObject);
                        sceneObject.AssignInputAuthority(player);
                        MarkPlayerAsSpawned(player);

                        Debug.Log($"[PlayerSpawner] 씬 캐릭터 연결 성공: {sceneObject.name}");
                    }
                    return true;
                }
                catch (System.TimeoutException)
                {
                    Debug.LogWarning("[PlayerSpawner] 씬 캐릭터 연결 타임아웃.");
                }
            }
            else
            {
                Debug.LogWarning($"[PlayerSpawner] 씬 캐릭터를 찾지 못했거나 NetworkObject가 없습니다.");
            }
            return false;
        }

        /// <summary>
        /// [설명]: 씬 로드 완료 이벤트 핸들러입니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnSceneLoadDone(NetworkRunner runner)
        {
            if (IsServer)
            {
                Debug.Log("[PlayerSpawner] 씬 로드 완료. 전체 플레이어 스폰을 시도합니다.");
                SpawnAllPlayers();
            }
        }

        /// <summary>
        /// [설명]: 플레이어 참가 이벤트 핸들러입니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            if (IsServer && (!IsGameAlreadyRunning() || m_allowLateJoin))
            {
                SpawnPlayer(player).Forget();
            }
            else if (IsServer)
            {
                runner.Disconnect(player, null);
                Debug.LogWarning($"[PlayerSpawner] 게임 진행 중 참가가 차단되어 플레이어 연결을 종료했습니다: {player}");
            }
            // [Fix]: 클라이언트 측에서도 자신의 캐릭터를 인지하고 등록할 수 있도록 합니다.
            else if (player == runner.LocalPlayer)
            {
                TryRegisterLocalPlayerCharacter(runner, player).Forget();
            }
        }

        /// <summary>
        /// [기능]: 현재 게임 씬 진입 또는 동기화된 시작 상태를 기준으로 게임 진행 여부를 판정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 인게임 진입 직후의 지연 참가 경쟁 조건을 차단했습니다.
        /// </summary>
        private bool IsGameAlreadyRunning()
        {
            if (GameStarted)
            {
                return true;
            }

            return m_networkManager != null
                && SceneManager.GetActiveScene().buildIndex == m_networkManager.GameSceneIndex;
        }

        /// <summary>
        /// [기능]: 서버 권한 플레이어 정보 객체에 캐릭터 스폰 완료 상태를 기록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 로드와 캐릭터 스폰 완료를 분리하여 추적할 수 있도록 추가했습니다.
        /// </summary>
        private void MarkPlayerAsSpawned(PlayerRef player)
        {
            List<NetworkPlayerInfo> playerInfos = NetworkPlayerInfo.SpawnedInstances;
            for (int index = 0; index < playerInfos.Count; index++)
            {
                NetworkPlayerInfo playerInfo = playerInfos[index];
                if (playerInfo != null
                    && playerInfo.Object != null
                    && playerInfo.Object.InputAuthority == player)
                {
                    playerInfo.SetRoomStateByAuthority(PlayerRoomState.Spawned);
                    return;
                }
            }
        }

        /// <summary>
        /// [설명]: 클라이언트 측에서 자신의 캐릭터를 찾아 NetworkRunner에 등록합니다.
        /// </summary>
        private async UniTaskVoid TryRegisterLocalPlayerCharacter(NetworkRunner runner, PlayerRef player)
        {
            int retryCount = 0;
            while (retryCount < 20)
            {
                var existingObj = runner.GetPlayerObject(player);
                if (existingObj != null)
                {
                    Debug.Log($"[PlayerSpawner] 로컬 캐릭터 기등록 확인: {existingObj.name}");
                    return;
                }

                // [Optimization]: FindObjectsByType 대신 Runner API 활용
                foreach (var no in runner.GetAllNetworkObjects())
                {
                    if (no.InputAuthority == player)
                    {
                        Debug.Log($"[PlayerSpawner] 클라이언트 로컬 캐릭터 등록 성공: {no.name}");
                        runner.SetPlayerObject(player, no);
                        return;
                    }
                }

                retryCount++;
                await UniTask.Delay(System.TimeSpan.FromSeconds(0.5f), cancellationToken: this.GetCancellationTokenOnDestroy());
            }
        }


        /// <summary>
        /// [설명]: 플레이어 퇴장 이벤트 핸들러입니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            if (IsServer)
            {
                var carryStates = FindObjectsByType<Items.CooperativeCarryState>(FindObjectsSortMode.None);
                foreach (var cs in carryStates)
                {
                    if (cs != null && cs.Object != null && cs.Object.IsValid)
                    {
                        cs.RemoveCarrier(player);
                    }
                }

                if (m_spawnedCharacters.TryGetValue(player, out NetworkObject obj))
                {
                    if (obj != null)
                    {
                        runner.Despawn(obj);
                    }
                    m_spawnedCharacters.Remove(player);
                    Debug.Log($"[PlayerSpawner] 플레이어 {player} 캐릭터 제거됨.");
                }
            }
        }

        /// <summary>
        /// [설명]: 모든 클라이언트에서 실행되는 게임 시작 RPC입니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_StartGame()
        {
            Debug.Log("[PlayerSpawner] 게임 시작 RPC 수신.");
            OnGameStartedEvent?.Invoke();
        }
        #endregion
    }
}

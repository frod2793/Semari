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
    /// [기능]: 게임 시작 시 플레이어 캐릭터(Avatar)를 스폰하고 관리하는 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    using VContainer;

    public class PlayerSpawner : NetworkBehaviour
    {
        [Inject] private NetworkManager m_networkManagerInjected;
        #region 네트워크 설정 및 참조 (Network Settings & References)
        [Header("프리팹 (Prefabs)")]
        [SerializeField] private NetworkPrefabRef m_playerPrefab;

        [Header("스폰 설정 (Spawn Settings)")]
        [SerializeField] private bool m_allowLateJoin = true;

        [Networked] public bool GameStarted { get; set; }

        private Dictionary<PlayerRef, NetworkObject> m_spawnedCharacters = new Dictionary<PlayerRef, NetworkObject>();
        private bool m_isEventsSubscribed = false;

        public event System.Action OnGameStartedEvent;
        #endregion

        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 현재 실행 중인 NetworkRunner를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 문서화 작업
        /// </summary>
        private NetworkRunner CurrentRunner => Runner != null ? Runner : (m_networkManagerInjected != null ? m_networkManagerInjected.Runner : null);

        /// <summary>
        /// [기능]: 현재 Runner가 서버인지 여부를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 문서화 작업
        /// </summary>
        private bool IsServer => CurrentRunner != null && (CurrentRunner.IsServer || CurrentRunner.GameMode == GameMode.Single);
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        /// <summary>
        /// [기능]: 게임 오브젝트가 시작될 때 호출되며, NetworkManager 이벤트를 구독합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private void Start()
        {
            // NetworkManager 이벤트 구독 시도
            TrySubscribeNetworkManagerEvents();
        }

        /// <summary>
        /// [기능]: 게임 오브젝트가 파괴될 때 호출되며, NetworkManager 이벤트 구독을 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            UnsubscribeNetworkManagerEvents();
        }
        #endregion

        #region 네트워크 생명주기 (Network Lifecycle)
        /// <summary>
        /// [기능]: 네트워크 오브젝트가 생성되었을 때 호출되며, 서버일 경우 기존 플레이어들을 스폰합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        public override void Spawned()
        {
            if (IsServer)
            {
                Debug.Log("[PlayerSpawner] 스포너 네트워크 초기화됨 (Spawned).");

                // 이미 접속해 있는 플레이어들에 대한 스폰 처리
                foreach (var player in CurrentRunner.ActivePlayers)
                {
                    SpawnPlayer(player).Forget();
                }
            }
        }

        /// <summary>
        /// [기능]: 네트워크 오브젝트가 제거될 때 호출되며, 이벤트 구독을 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            UnsubscribeNetworkManagerEvents();
        }
        #endregion

        #region 내부 메서드 (Internal Methods)
        /// <summary>
        /// [기능]: NetworkManager의 이벤트를 구독합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private void TrySubscribeNetworkManagerEvents()
        {
            if (m_isEventsSubscribed) return;

            if (m_networkManagerInjected != null)
            {
                m_networkManagerInjected.OnPlayerJoinedEvent += OnPlayerJoined;
                m_networkManagerInjected.OnPlayerLeftEvent += OnPlayerLeft;
                m_networkManagerInjected.OnSceneLoadDoneEvent += OnSceneLoadDone;
                m_isEventsSubscribed = true;
                Debug.Log("[PlayerSpawner] NetworkManager 이벤트 구독 완료.");
            }
        }

        /// <summary>
        /// [기능]: NetworkManager의 이벤트 구독을 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private void UnsubscribeNetworkManagerEvents()
        {
            if (!m_isEventsSubscribed) return;

            if (m_networkManagerInjected != null)
            {
                m_networkManagerInjected.OnPlayerJoinedEvent -= OnPlayerJoined;
                m_networkManagerInjected.OnPlayerLeftEvent -= OnPlayerLeft;
                m_networkManagerInjected.OnSceneLoadDoneEvent -= OnSceneLoadDone;
            }
            m_isEventsSubscribed = false;
        }

        /// <summary>
        /// [기능]: 씬 로드가 완료되었을 때 호출되며, 모든 플레이어를 스폰합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private void OnSceneLoadDone(NetworkRunner runner)
        {
            if (IsServer)
            {
                Debug.Log("[PlayerSpawner] 씬 로드 완료 이벤트 수신. 전체 플레이어 스폰 시도.");
                SpawnAllPlayers();
            }
        }

        /// <summary>
        /// [기능]: 모든 플레이어를 스폰합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        public void SpawnAllPlayers()
        {
            var runner = CurrentRunner;
            if (runner == null || !IsServer) return;

            Debug.Log($"[PlayerSpawner] 전체 플레이어 스폰 시작 (접속자 수: {runner.ActivePlayers.Count()})");

            foreach (var player in runner.ActivePlayers)
            {
                SpawnPlayer(player).Forget();
            }
        }

        /// <summary>
        /// [기능]: 특정 플레이어의 캐릭터를 스폰합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        public async UniTaskVoid SpawnPlayer(PlayerRef player)
        {
            var runner = CurrentRunner;
            if (runner == null || !IsServer) return;

            // 중복 스폰 방지
            if (m_spawnedCharacters.ContainsKey(player)) return;

            // 에디터 테스트용: 씬에 배치된 플레이어 오브젝트 사용 여부 확인
            bool useScenePlayer = Application.isEditor && DevelopmentBootstrap.UseScenePlayer;

            if (useScenePlayer && player == runner.LocalPlayer)
            {
                if (await TryConnectToScenePlayer(player)) return;
            }

            // 일반 프리팹 스폰
            if (m_playerPrefab.IsValid)
            {
                Vector3 spawnPos = new Vector3((player.RawEncoded % 10) * 3, 1, 0);
                var obj = runner.Spawn(m_playerPrefab, spawnPos, Quaternion.identity, player);

                // [수정]: 스폰 직후 딕셔너리에 추가하기 전 다시 한 번 중복 체크 (Race Condition 방지)
                if (!m_spawnedCharacters.ContainsKey(player))
                {
                    m_spawnedCharacters.Add(player, obj);
                    Debug.Log($"[PlayerSpawner] 플레이어 {player} 프리팹 스폰 완료.");
                }
                else
                {
                    Debug.LogWarning($"[PlayerSpawner] 플레이어 {player}는 이미 스폰된 캐릭터가 존재합니다. 새로 스폰된 객체를 제거합니다.");
                    runner.Despawn(obj);
                }
            }
        }

        /// <summary>
        /// [기능]: 씬에 있는 플레이어 오브젝트와 연결 시도합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private async UniTask<bool> TryConnectToScenePlayer(PlayerRef player)
        {
            // 씬에 "Player" 태그가 있거나 NetworkCharacterBridge가 있는 오브젝트 검색
            GameObject scenePlayer = GameObject.FindGameObjectWithTag("Player");

            if (scenePlayer == null)
            {
                var bridge = FindFirstObjectByType<NetworkCharacterBridge>(FindObjectsInactive.Include);
                if (bridge != null) scenePlayer = bridge.gameObject;
            }

            if (scenePlayer != null && scenePlayer.TryGetComponent<NetworkObject>(out var no))
            {
                try
                {
                    // NetworkObject ID 할당 대기
                    await UniTask.WaitUntil(() => no.Id.IsValid, cancellationToken: this.GetCancellationTokenOnDestroy())
                        .Timeout(System.TimeSpan.FromSeconds(2));

                    // [수정]: 딕셔너리에 추가하기 전 중복 체크 (Await 이후 상태 변화 확인)
                    if (!m_spawnedCharacters.ContainsKey(player))
                    {
                        m_spawnedCharacters.Add(player, no);
                        CurrentRunner.SetPlayerObject(player, no);
                        no.AssignInputAuthority(player);

                        Debug.Log($"[PlayerSpawner] 씬 캐릭터 연결 성공: {scenePlayer.name}");
                    }
                    else
                    {
                        Debug.LogWarning($"[PlayerSpawner] 플레이어 {player}는 이미 등록된 캐릭터가 존재하여 씬 캐릭터 연결을 취소합니다.");
                    }
                    return true;
                }
                catch (System.TimeoutException)
                {
                    Debug.LogWarning("[PlayerSpawner] 씬 캐릭터 연결 타임아웃.");
                }
            }
            return false;
        }
        #endregion

        #region 네트워크 이벤트 핸들러 (Network Event Handlers)
        /// <summary>
        /// [기능]: 플레이어가 접속했을 때 호출됩니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            if (IsServer && (m_allowLateJoin || GameStarted))
            {
                SpawnPlayer(player).Forget();
            }
        }

        /// <summary>
        /// [기능]: 플레이어가 나갔을 때 호출됩니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            if (IsServer && m_spawnedCharacters.TryGetValue(player, out NetworkObject obj))
            {
                if (obj != null) CurrentRunner.Despawn(obj);
                m_spawnedCharacters.Remove(player);
                Debug.Log($"[PlayerSpawner] 플레이어 {player} 캐릭터 제거됨.");
            }
        }

        /// <summary>
        /// [기능]: 게임 시작 RPC를 수신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_StartGame()
        {
            Debug.Log("[PlayerSpawner] 게임 시작 RPC 수신.");
            OnGameStartedEvent?.Invoke();
        }

        /// <summary>
        /// [기능]: 게임 시작 RPC를 발송합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-12
        /// [마지막 수정 작성자]: 윤승종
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
    }
}
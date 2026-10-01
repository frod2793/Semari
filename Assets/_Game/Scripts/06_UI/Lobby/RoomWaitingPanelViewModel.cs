using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Systems;
using UnityEngine;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 대기실 플레이어 목록, 준비 상태, 게임 시작 조건 및 안전한 퇴장을 관리합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class RoomWaitingPanelViewModel : IDisposable
    {
        #region 내부 필드 (Private Fields)

        private readonly NetworkManager m_networkManager;
        private readonly SessionContextService m_sessionService;
        private readonly Dictionary<PlayerRef, NetworkPlayerInfo> m_playerInfoCache = new Dictionary<PlayerRef, NetworkPlayerInfo>();
        private readonly List<PlayerRef> m_activePlayers = new List<PlayerRef>();
        private CancellationTokenSource m_refreshCts;
        private bool m_isLeavingRoom;

        #endregion

        #region 이벤트 (Actions)

        public event Action<string, string, int, bool, bool> OnRoomDataUpdated;
        public event Action<List<PlayerRef>> OnPlayerListUpdated;
        public event Action<PlayerRef, string, bool, bool> OnPlayerItemUpdated;
        public event Action OnReturnedToLobby;
        public event Action<string> OnStartRejected;

        #endregion

        #region 초기화 및 해제 (Initialization and Disposal)

        /// <summary>
        /// [기능]: 의존성을 저장하고 플레이어 참가, 퇴장, 프로필 및 준비 상태 이벤트를 구독합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 서버 권한 준비 상태와 안전한 로비 복귀 흐름을 연결했습니다.
        /// </summary>
        public RoomWaitingPanelViewModel(NetworkManager networkManager, SessionContextService sessionService)
        {
            m_networkManager = networkManager;
            m_sessionService = sessionService;

            if (m_networkManager != null)
            {
                m_networkManager.OnPlayerJoinedEvent += OnPlayerJoined;
                m_networkManager.OnPlayerLeftEvent += OnPlayerLeft;
            }

            NetworkPlayerInfo.OnNicknameChanged += OnPlayerInfoChanged;
            NetworkPlayerInfo.OnRoomStateChanged += OnPlayerInfoChanged;
            Debug.Log("[RoomWaitingPanelViewModel] 대기실 상태 구독을 완료했습니다.");
        }

        /// <summary>
        /// [기능]: 갱신 루프를 중지하고 모든 이벤트 구독을 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비 상태 이벤트 구독 해제를 추가했습니다.
        /// </summary>
        public void Dispose()
        {
            StopViewModelLoop();

            if (m_networkManager != null)
            {
                m_networkManager.OnPlayerJoinedEvent -= OnPlayerJoined;
                m_networkManager.OnPlayerLeftEvent -= OnPlayerLeft;
            }

            NetworkPlayerInfo.OnNicknameChanged -= OnPlayerInfoChanged;
            NetworkPlayerInfo.OnRoomStateChanged -= OnPlayerInfoChanged;
        }

        #endregion

        #region 공개 제어 메서드 (Public Methods)

        /// <summary>
        /// [기능]: 1초 간격의 대기실 상태 갱신 루프를 시작합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 기존 루프를 취소한 뒤 단일 루프만 실행하도록 유지했습니다.
        /// </summary>
        public void StartViewModelLoop()
        {
            StopViewModelLoop();
            m_refreshCts = new CancellationTokenSource();
            RefreshLoopAsync(m_refreshCts.Token).Forget();
        }

        /// <summary>
        /// [기능]: 대기실 상태 갱신 루프를 취소하고 토큰 리소스를 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 취소 토큰 수명 관리를 명시적으로 유지했습니다.
        /// </summary>
        public void StopViewModelLoop()
        {
            if (m_refreshCts == null)
            {
                return;
            }

            m_refreshCts.Cancel();
            m_refreshCts.Dispose();
            m_refreshCts = null;
        }

        /// <summary>
        /// [기능]: 로컬 플레이어의 준비 상태를 반전하여 서버에 요청합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비 및 준비 취소 명령을 추가했습니다.
        /// </summary>
        public void RequestToggleReady()
        {
            NetworkPlayerInfo localPlayerInfo = GetLocalPlayerInfo();
            if (localPlayerInfo == null)
            {
                Debug.LogWarning("[RoomWaitingPanelViewModel] 로컬 플레이어 정보가 준비되지 않아 준비 상태를 변경할 수 없습니다.");
                return;
            }

            bool isReady = localPlayerInfo.RoomState == PlayerRoomState.Ready;
            localPlayerInfo.SetReady(!isReady);
        }

        /// <summary>
        /// [기능]: 호스트이며 모든 참가자가 준비된 경우에만 게임 씬 전환을 요청합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 호스트 권한과 전원 준비 조건 검증을 추가했습니다.
        /// </summary>
        public void RequestStartGame()
        {
            NetworkRunner runner = GetRunningRunner();
            if (runner == null || !runner.IsServer)
            {
                Debug.LogWarning("[RoomWaitingPanelViewModel] 호스트만 게임을 시작할 수 있습니다.");
                return;
            }

            CachePlayerInfos(runner);
            BuildActivePlayerList(runner);
            if (!AreAllPlayersReady())
            {
                OnStartRejected?.Invoke("레디하세요");
                Debug.LogWarning("[RoomWaitingPanelViewModel] 모든 플레이어가 준비되어야 게임을 시작할 수 있습니다.");
                return;
            }

            NetworkOperationResult result = m_networkManager.LoadGameScene(m_networkManager.GameSceneIndex);
            if (result.IsSuccess)
            {
                return;
            }

            if (result.Status == NetworkOperationStatus.Rejected)
            {
                Debug.LogWarning($"[RoomWaitingPanelViewModel] 게임 시작 요청이 거절되었습니다: {result.Message}");
                return;
            }

            Debug.LogError($"[RoomWaitingPanelViewModel] 게임 시작 요청에 실패했습니다: {result.Message}");
            UpdateRoomState();
        }

        /// <summary>
        /// [기능]: 현재 세션을 안전하게 종료한 뒤 세션 로비에 다시 참가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Runner 직접 종료를 네트워크 매니저의 직렬화된 퇴장 흐름으로 교체했습니다.
        /// </summary>
        public void RequestLeaveRoom()
        {
            LeaveRoomAndReturnToLobbyAsync().Forget();
        }

        /// <summary>
        /// [기능]: 현재 네트워크 데이터로 방과 플레이어 표시 상태를 즉시 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비 상태 및 게임 시작 가능 여부를 UI 상태에 추가했습니다.
        /// </summary>
        public void UpdateRoomState()
        {
            NetworkRunner runner = GetRunningRunner();
            if (runner == null)
            {
                OnRoomDataUpdated?.Invoke("연결되지 않음", "플레이어: 0/0", 0, false, false);
                return;
            }

            string roomName = runner.SessionInfo != null && !string.IsNullOrEmpty(runner.SessionInfo.Name)
                ? runner.SessionInfo.Name
                : "대기방";
            int maxPlayers = runner.SessionInfo != null ? runner.SessionInfo.MaxPlayers : 0;

            CachePlayerInfos(runner);
            BuildActivePlayerList(runner);

            string playerCount = $"플레이어: {m_activePlayers.Count}/{maxPlayers}";
            bool isHost = runner.IsServer;
            bool canStart = isHost && AreAllPlayersReady();
            OnRoomDataUpdated?.Invoke(roomName, playerCount, maxPlayers, isHost, canStart);
            OnPlayerListUpdated?.Invoke(m_activePlayers);

            for (int index = 0; index < m_activePlayers.Count; index++)
            {
                PlayerRef player = m_activePlayers[index];
                string displayName = GetPlayerDisplayName(player, runner);
                bool isLocal = player == runner.LocalPlayer;
                bool isReady = IsPlayerReady(player);
                OnPlayerItemUpdated?.Invoke(player, displayName, isLocal, isReady);
            }
        }

        #endregion

        #region 내부 로직 (Private Methods)

        /// <summary>
        /// [기능]: 취소되기 전까지 1초 간격으로 대기실 표시 상태를 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: UniTask 취소 예외를 정상 종료로 처리합니다.
        /// </summary>
        private async UniTaskVoid RefreshLoopAsync(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    UpdateRoomState();
                    await UniTask.Delay(1000, cancellationToken: token);
                }
            }
            catch (OperationCanceledException)
            {
                Debug.Log("[RoomWaitingPanelViewModel] 대기실 갱신 루프가 종료되었습니다.");
            }
        }

        /// <summary>
        /// [기능]: 중복 요청을 차단하고 세션 퇴장 및 로비 재참가를 순서대로 수행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 퇴장 이후 로비 세션 목록 수신이 가능한 Runner를 재구성합니다.
        /// </summary>
        private async UniTaskVoid LeaveRoomAndReturnToLobbyAsync()
        {
            if (m_isLeavingRoom || m_networkManager == null)
            {
                return;
            }

            m_isLeavingRoom = true;
            try
            {
                NetworkOperationResult leaveResult = await m_networkManager.LeaveSession();
                if (!leaveResult.IsSuccess)
                {
                    Debug.LogWarning($"[RoomWaitingPanelViewModel] 방 퇴장에 실패했습니다: {leaveResult.Message}");
                    return;
                }

                NetworkOperationResult lobbyResult = await m_networkManager.JoinLobbyAsync();
                if (!lobbyResult.IsSuccess)
                {
                    Debug.LogWarning($"[RoomWaitingPanelViewModel] 로비 복귀에 실패했습니다: {lobbyResult.Message}");
                    return;
                }

                OnReturnedToLobby?.Invoke();
            }
            catch (OperationCanceledException)
            {
                Debug.Log("[RoomWaitingPanelViewModel] 방 퇴장 작업이 취소되었습니다.");
            }
            finally
            {
                m_isLeavingRoom = false;
            }
        }

        /// <summary>
        /// [기능]: 현재 실행 중인 Runner가 유효할 때 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 반복되는 Runner 유효성 검사를 단일 메서드로 통합했습니다.
        /// </summary>
        private NetworkRunner GetRunningRunner()
        {
            if (m_networkManager == null || m_networkManager.Runner == null || !m_networkManager.Runner.IsRunning)
            {
                return null;
            }

            return m_networkManager.Runner;
        }

        /// <summary>
        /// [기능]: Runner의 현재 참가자 목록을 할당 없이 재사용 리스트에 구성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: LINQ Count 및 ToList 호출을 제거했습니다.
        /// </summary>
        private void BuildActivePlayerList(NetworkRunner runner)
        {
            m_activePlayers.Clear();
            foreach (PlayerRef player in runner.ActivePlayers)
            {
                m_activePlayers.Add(player);
            }

            if (!runner.LocalPlayer.IsNone && !m_activePlayers.Contains(runner.LocalPlayer))
            {
                m_activePlayers.Add(runner.LocalPlayer);
            }
        }

        /// <summary>
        /// [기능]: 현재 Runner에 속한 플레이어 정보 객체를 PlayerRef 기준 캐시에 구성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 정적 스폰 캐시를 사용해 씬 검색과 중복 키 등록을 방지했습니다.
        /// </summary>
        private void CachePlayerInfos(NetworkRunner currentRunner)
        {
            m_playerInfoCache.Clear();
            List<NetworkPlayerInfo> allInfos = NetworkPlayerInfo.SpawnedInstances;

            for (int index = 0; index < allInfos.Count; index++)
            {
                NetworkPlayerInfo info = allInfos[index];
                if (info == null || info.Object == null || info.Runner != currentRunner)
                {
                    continue;
                }

                PlayerRef player = info.Object.InputAuthority;
                if (!m_playerInfoCache.ContainsKey(player))
                {
                    m_playerInfoCache.Add(player, info);
                }
            }
        }

        /// <summary>
        /// [기능]: 모든 활성 플레이어의 프로필이 존재하고 준비 상태인지 검사합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 전환 전 서버 측 준비 장벽을 추가했습니다.
        /// </summary>
        private bool AreAllPlayersReady()
        {
            if (m_activePlayers.Count == 0)
            {
                return false;
            }

            for (int index = 0; index < m_activePlayers.Count; index++)
            {
                if (!IsPlayerReady(m_activePlayers[index]))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// [기능]: 지정 플레이어의 서버 동기화 준비 상태를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 플레이어별 준비 표시 판정을 추가했습니다.
        /// </summary>
        private bool IsPlayerReady(PlayerRef player)
        {
            return m_playerInfoCache.TryGetValue(player, out NetworkPlayerInfo info)
                && info != null
                && info.RoomState == PlayerRoomState.Ready;
        }

        /// <summary>
        /// [기능]: 로컬 PlayerRef에 대응하는 플레이어 정보 객체를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비 명령 대상 탐색을 캐시 기반으로 구현했습니다.
        /// </summary>
        private NetworkPlayerInfo GetLocalPlayerInfo()
        {
            NetworkRunner runner = GetRunningRunner();
            if (runner == null)
            {
                return null;
            }

            CachePlayerInfos(runner);
            m_playerInfoCache.TryGetValue(runner.LocalPlayer, out NetworkPlayerInfo localInfo);
            return localInfo;
        }

        /// <summary>
        /// [기능]: 플레이어의 네트워크 닉네임 또는 로컬 세션 닉네임을 화면 표시 문자열로 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 캐시된 플레이어 정보를 로컬 플레이어에도 우선 적용했습니다.
        /// </summary>
        private string GetPlayerDisplayName(PlayerRef player, NetworkRunner runner)
        {
            if (m_playerInfoCache.TryGetValue(player, out NetworkPlayerInfo info)
                && info != null
                && !string.IsNullOrEmpty(info.Nickname.ToString()))
            {
                return info.Nickname.ToString();
            }

            if (player == runner.LocalPlayer)
            {
                if (m_sessionService != null && !string.IsNullOrEmpty(m_sessionService.LocalSession.Nickname))
                {
                    return m_sessionService.LocalSession.Nickname;
                }

                if (m_networkManager != null && !string.IsNullOrEmpty(m_networkManager.LocalNickname))
                {
                    return m_networkManager.LocalNickname;
                }
            }

            return $"Player {player.PlayerId}";
        }

        /// <summary>
        /// [기능]: 플레이어 프로필 또는 준비 상태 변경 시 대기실 표시를 즉시 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 닉네임과 준비 상태 이벤트를 단일 처리기로 통합했습니다.
        /// </summary>
        private void OnPlayerInfoChanged(NetworkPlayerInfo info)
        {
            UpdateRoomState();
        }

        /// <summary>
        /// [기능]: 플레이어 참가 이벤트 수신 시 대기실 표시를 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 참가자 준비 장벽을 즉시 다시 계산합니다.
        /// </summary>
        private void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            UpdateRoomState();
        }

        /// <summary>
        /// [기능]: 플레이어 퇴장 이벤트 수신 시 대기실 표시를 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 퇴장한 플레이어를 시작 조건에서 즉시 제외합니다.
        /// </summary>
        private void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            UpdateRoomState();
        }

        #endregion
    }
}

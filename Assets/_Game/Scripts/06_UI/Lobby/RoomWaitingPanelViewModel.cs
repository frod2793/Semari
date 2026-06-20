using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using Cysharp.Threading.Tasks;
using UnityEngine;
using GW_Devpirot.Network;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 방 대기실(Room Waiting)의 비즈니스 로직과 상태 관리를 담당하는 순수 C# 뷰모델 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class RoomWaitingPanelViewModel : IDisposable
    {
        #region 내부 필드 (Private Fields)
        private readonly NetworkManager m_networkManager;
        private readonly SessionContextService m_sessionService;
        private System.Threading.CancellationTokenSource m_refreshCts;
        private Dictionary<PlayerRef, NetworkPlayerInfo> m_playerInfoCache = new Dictionary<PlayerRef, NetworkPlayerInfo>();
        #endregion

        #region 이벤트 (Actions)
        public event Action<string, string, bool> OnRoomDataUpdated;
        public event Action<List<PlayerRef>> OnPlayerListUpdated;
        public event Action<PlayerRef, string, bool> OnPlayerItemUpdated;
        #endregion

        #region 초기화 및 해제 (Initialization and Disposal)
        /// <summary>
        /// [기능]: 의존성을 주입받고 네트워크 관련 플레이어 조인/리브 이벤트를 바인딩합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        /// <param name="networkManager">네트워크 매니저 객체</param>
        /// <param name="sessionService">세션 컨텍스트 서비스 객체</param>
        public RoomWaitingPanelViewModel(NetworkManager networkManager, SessionContextService sessionService)
        {
            m_networkManager = networkManager;
            m_sessionService = sessionService;
            
            Debug.Log($"[RoomWaitingPanelViewModel] 생성 및 의존성 주입 완료");

            if (m_networkManager != null)
            {
                m_networkManager.OnPlayerJoinedEvent += OnPlayerJoined;
                m_networkManager.OnPlayerLeftEvent += OnPlayerLeft;
            }
            
            NetworkPlayerInfo.OnNicknameChanged += OnNicknameChanged;
        }

        /// <summary>
        /// [기능]: 뷰모델 비동기 루프를 중지하고 이벤트를 구독 해제하여 리소스를 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        public void Dispose()
        {
            StopViewModelLoop();
            
            if (m_networkManager != null)
            {
                m_networkManager.OnPlayerJoinedEvent -= OnPlayerJoined;
                m_networkManager.OnPlayerLeftEvent -= OnPlayerLeft;
            }
            
            NetworkPlayerInfo.OnNicknameChanged -= OnNicknameChanged;
        }
        #endregion

        #region 공개 제어 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 방 정보를 주기적으로 갱신하는 비동기 루프를 구동합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        public void StartViewModelLoop()
        {
            StopViewModelLoop();
            m_refreshCts = new System.Threading.CancellationTokenSource();
            RefreshLoopAsync(m_refreshCts.Token).Forget();
        }

        /// <summary>
        /// [기능]: 방 정보 갱신 루프 취소 토큰을 발행하여 루프를 멈춥니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        public void StopViewModelLoop()
        {
            if (m_refreshCts != null)
            {
                m_refreshCts.Cancel();
                m_refreshCts.Dispose();
                m_refreshCts = null;
            }
        }

        /// <summary>
        /// [기능]: 네트워크 매니저에 게임 씬 로드를 요청합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        public void RequestStartGame()
        {
            if (m_networkManager != null)
            {
                m_networkManager.LoadGameScene(m_networkManager.GameSceneIndex);
            }
        }

        /// <summary>
        /// [기능]: 접속을 해제하고 방에서 퇴장합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        public void RequestLeaveRoom()
        {
            if (m_networkManager != null && m_networkManager.Runner != null)
            {
                m_networkManager.Runner.Shutdown();
            }
        }
        #endregion

        #region 내부 로직 (Private Methods)
        /// <summary>
        /// [기능]: 1초 간격으로 방 상태 갱신 메서드를 반복 실행하는 비동기 루프입니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        /// <param name="token">취소 토큰</param>
        private async UniTaskVoid RefreshLoopAsync(System.Threading.CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    UpdateRoomState();
                    await UniTask.Delay(1000, cancellationToken: token);
                }
            }
            catch (OperationCanceledException) { }
        }

        /// <summary>
        /// [기능]: 네트워크 데이터 및 플레이어 정보를 취합하여 갱신 이벤트를 트리거합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        public void UpdateRoomState()
        {
            if (m_networkManager == null || m_networkManager.Runner == null || !m_networkManager.Runner.IsRunning)
            {
                OnRoomDataUpdated?.Invoke("연결되지 않음", "플레이어: 0/0", false);
                return;
            }

            var runner = m_networkManager.Runner;

            // 방 정보 취합
            string roomName = runner.SessionInfo != null && !string.IsNullOrEmpty(runner.SessionInfo.Name) 
                ? runner.SessionInfo.Name 
                : "대기방";

            int maxPlayers = (runner.SessionInfo != null) ? runner.SessionInfo.MaxPlayers : 0;
            string playerCount = $"플레이어: {runner.ActivePlayers.Count()}/{maxPlayers}";
            bool isHost = runner.IsServer;

            if (OnRoomDataUpdated != null)
            {
                OnRoomDataUpdated.Invoke(roomName, playerCount, isHost);
            }

            // 플레이어 리스트 갱신
            CachePlayerInfos(runner);
            
            var activePlayers = runner.ActivePlayers.ToList();
            
            if (!activePlayers.Contains(runner.LocalPlayer) && !runner.LocalPlayer.IsNone)
            {
                activePlayers.Add(runner.LocalPlayer);
            }

            if (OnPlayerListUpdated != null)
            {
                OnPlayerListUpdated.Invoke(activePlayers);
            }

            for (int i = 0; i < activePlayers.Count; i++)
            {
                var player = activePlayers[i];
                string displayName = GetPlayerDisplayName(player, runner);
                bool isLocal = (player == runner.LocalPlayer);
                
                if (OnPlayerItemUpdated != null)
                {
                    OnPlayerItemUpdated.Invoke(player, displayName, isLocal);
                }
            }
        }

        /// <summary>
        /// [기능]: 플레이어 식별값에 대응되는 화면 표시용 이름을 연산하여 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        /// <param name="player">플레이어 Ref</param>
        /// <param name="runner">네트워크 러너 인스턴스</param>
        /// <returns>닉네임 문자열</returns>
        private string GetPlayerDisplayName(PlayerRef player, NetworkRunner runner)
        {
            string name = $"Player {player.PlayerId}";

            if (player == runner.LocalPlayer)
            {
                if (m_sessionService != null && !string.IsNullOrEmpty(m_sessionService.LocalSession.Nickname))
                {
                    name = m_sessionService.LocalSession.Nickname;
                }
                else if (m_networkManager != null && !string.IsNullOrEmpty(m_networkManager.LocalNickname))
                {
                    name = m_networkManager.LocalNickname;
                }
            }
            else if (m_playerInfoCache.TryGetValue(player, out NetworkPlayerInfo info))
            {
                if (info != null && !string.IsNullOrEmpty(info.Nickname.ToString()))
                {
                    name = info.Nickname.ToString();
                }
            }

            return name;
        }

        /// <summary>
        /// [기능]: 씬 내의 NetworkPlayerInfo를 검색하여 로컬 딕셔너리 캐시에 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중괄호 생략 복구 및 루프 최적화
        /// </summary>
        /// <param name="currentRunner">현재 네트워크 러너 인스턴스</param>
        private void CachePlayerInfos(NetworkRunner currentRunner)
        {
            m_playerInfoCache.Clear();
            var allInfos = NetworkPlayerInfo.SpawnedInstances;
            
            for (int i = 0; i < allInfos.Count; i++)
            {
                var info = allInfos[i];
                if (info != null && info.Object != null)
                {
                    if (info.Runner != currentRunner)
                    {
                        continue;
                    }

                    if (!m_playerInfoCache.ContainsKey(info.Object.InputAuthority))
                    {
                        m_playerInfoCache.Add(info.Object.InputAuthority, info);
                    }
                }
            }
        }

        /// <summary>
        /// [기능]: 플레이어 닉네임이 업데이트되었을 때 방 상태를 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        /// <param name="info">업데이트된 플레이어 정보 객체</param>
        private void OnNicknameChanged(NetworkPlayerInfo info)
        {
            UpdateRoomState();
        }

        /// <summary>
        /// [기능]: 새로운 플레이어가 참가했을 때 방 상태를 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            UpdateRoomState();
        }

        /// <summary>
        /// [기능]: 플레이어가 퇴장했을 때 방 상태를 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        private void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            UpdateRoomState();
        }
        #endregion
    }
}

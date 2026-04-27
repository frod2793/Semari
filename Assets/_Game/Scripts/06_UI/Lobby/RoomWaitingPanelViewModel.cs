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
        #region 내부 필드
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

        #region 초기화 및 해제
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

        #region 공개 제어 메서드
        public void StartViewModelLoop()
        {
            StopViewModelLoop();
            m_refreshCts = new System.Threading.CancellationTokenSource();
            RefreshLoopAsync(m_refreshCts.Token).Forget();
        }

        public void StopViewModelLoop()
        {
            if (m_refreshCts != null)
            {
                m_refreshCts.Cancel();
                m_refreshCts.Dispose();
                m_refreshCts = null;
            }
        }

        public void RequestStartGame()
        {
            if (m_networkManager != null)
            {
                m_networkManager.LoadGameScene(m_networkManager.GameSceneIndex);
            }
        }

        public void RequestLeaveRoom()
        {
            if (m_networkManager != null && m_networkManager.Runner != null)
            {
                m_networkManager.Runner.Shutdown();
            }
        }
        #endregion

        #region 내부 로직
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

            foreach (var player in activePlayers)
            {
                string displayName = GetPlayerDisplayName(player, runner);
                bool isLocal = (player == runner.LocalPlayer);
                
                if (OnPlayerItemUpdated != null)
                {
                    OnPlayerItemUpdated.Invoke(player, displayName, isLocal);
                }
            }
        }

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

        private void CachePlayerInfos(NetworkRunner currentRunner)
        {
            m_playerInfoCache.Clear();
            var allInfos = NetworkPlayerInfo.SpawnedInstances;
            
            foreach (var info in allInfos)
            {
                if (info != null && info.Object != null)
                {
                    if (info.Runner != currentRunner) continue;

                    if (!m_playerInfoCache.ContainsKey(info.Object.InputAuthority))
                    {
                        m_playerInfoCache.Add(info.Object.InputAuthority, info);
                    }
                }
            }
        }

        private void OnNicknameChanged(NetworkPlayerInfo info) => UpdateRoomState();
        private void OnPlayerJoined(NetworkRunner runner, PlayerRef player) => UpdateRoomState();
        private void OnPlayerLeft(NetworkRunner runner, PlayerRef player) => UpdateRoomState();
        #endregion
    }
}

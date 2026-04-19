using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using Cysharp.Threading.Tasks;
using UnityEngine;
using GW_Devpirot.Network;
using GW_Devpirot.Player;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 대기실의 비즈니스 로직과 상태 관리를 담당하는 순수 C# 뷰모델 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class WaitingRoomViewModel : IDisposable
    {
        #region 내부 필드
        private readonly NetworkManager m_networkManager;
        private System.Threading.CancellationTokenSource m_refreshCts;
        private Dictionary<PlayerRef, NetworkPlayerInfo> m_playerInfoCache = new Dictionary<PlayerRef, NetworkPlayerInfo>();
        #endregion

        #region 이벤트 (Actions)
        public event Action<string, string, bool> OnRoomDataUpdated;
        public event Action<List<PlayerRef>> OnPlayerListUpdated;
        public event Action<PlayerRef, string, bool> OnPlayerItemUpdated;
        #endregion

        #region 초기화 및 해제
        /// <summary>
        /// [기능]: 뷰모델을 초기화하고 네트워크 이벤트 및 닉네임 변경 이벤트를 구독합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public WaitingRoomViewModel(NetworkManager networkManager)
        {
            m_networkManager = networkManager;
            
            if (m_networkManager != null)
            {
                m_networkManager.OnPlayerJoinedEvent += OnPlayerJoined;
                m_networkManager.OnPlayerLeftEvent += OnPlayerLeft;
            }
            
            NetworkPlayerInfo.OnNicknameChanged += OnNicknameChanged;
        }

        /// <summary>
        /// [기능]: 뷰모델 해제 시 이벤트 구독을 중단하고 루프를 정지합니다.
        /// [작성자]: 윤승종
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

        #region 공개 제어 메서드
        /// <summary>
        /// [기능]: 대기실 상태 갱신을 위한 비동기 루프를 시작합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void StartViewModelLoop()
        {
            StopViewModelLoop();
            m_refreshCts = new System.Threading.CancellationTokenSource();
            RefreshLoopAsync(m_refreshCts.Token).Forget();
        }

        /// <summary>
        /// [기능]: 진행 중인 비동기 갱신 루프를 안전하게 중단합니다.
        /// [작성자]: 윤승종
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
        /// [기능]: 모든 플레이어가 준비되었을 때 방장이 게임 씬을 로드하도록 요청합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void RequestStartGame()
        {
            if (m_networkManager != null)
            {
                m_networkManager.LoadGameScene(1);
            }
        }

        /// <summary>
        /// [기능]: 현재 대기실에서 나가 네트워크 연결을 종료합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void RequestLeaveRoom()
        {
            if (m_networkManager != null && m_networkManager.Runner != null)
            {
                m_networkManager.Runner.Shutdown();
            }
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [기능]: 1초 주기로 방 상태를 갱신하는 비동기 루프입니다.
        /// [작성자]: 윤승종
        /// </summary>
        private async UniTaskVoid RefreshLoopAsync(System.Threading.CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    UpdateRoomState();
                    
                    await UniTask.Delay(1000, cancellationToken: token);
                    
                    if (token.IsCancellationRequested)
                    {
                        break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // 정상 취소
            }
        }

        /// <summary>
        /// [기능]: 현재 네트워크 상태를 확인하여 방 정보 및 플레이어 명단을 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-04-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 로컬 플레이어 강제 포함 로직 및 널 안정성 강화
        /// </summary>
        public void UpdateRoomState()
        {
            if (m_networkManager == null || m_networkManager.Runner == null || !m_networkManager.Runner.IsRunning)
            {
                // Debug.Log("[WaitingRoom] Runner가 준비되지 않아 상태 갱신을 스킵합니다.");
                return;
            }

            // Debug.Log("[WaitingRoom] UpdateRoomState 실행 중...");
            var runner = m_networkManager.Runner;

            // 방 정보 취합
            string roomName = "Staging Room";
            if (runner.SessionInfo != null && !string.IsNullOrEmpty(runner.SessionInfo.Name))
            {
                roomName = runner.SessionInfo.Name;
            }

            int maxPlayers = (runner.SessionInfo != null) ? runner.SessionInfo.MaxPlayers : 0;
            string playerCount = $"Players: {runner.ActivePlayers.Count()}/{maxPlayers}";
            bool isHost = runner.IsServer;

            if (OnRoomDataUpdated != null)
            {
                OnRoomDataUpdated.Invoke(roomName, playerCount, isHost);
            }

            // 플레이어 리스트 갱신
            CachePlayerInfos(runner);
            
            // 현재 명단 리스트 생성
            var activePlayers = runner.ActivePlayers.ToList();
            
            // [보강]: 만약 ActivePlayers에 본인이 아직 없더라도, IsRunning 중이면 강제로 본인을 포함시켜 UI 누락 방지
            if (!activePlayers.Contains(runner.LocalPlayer) && !runner.LocalPlayer.IsNone)
            {
                Debug.Log("[WaitingRoom] LocalPlayer가 명단에 없어 강제 포함합니다.");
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
                
                Debug.Log($"[WaitingRoom] 플레이어 UI 갱신 항목: {player.PlayerId} (Name: {displayName}, Local: {isLocal})");
                
                if (OnPlayerItemUpdated != null)
                {
                    OnPlayerItemUpdated.Invoke(player, displayName, isLocal);
                }
            }
        }

        /// <summary>
        /// [기능]: 캐시된 정보를 기반으로 플레이어의 표시 이름을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private string GetPlayerDisplayName(PlayerRef player, NetworkRunner runner)
        {
            string name = $"Player {player.PlayerId}";

            if (player == runner.LocalPlayer)
            {
                if (m_networkManager != null && !string.IsNullOrEmpty(m_networkManager.LocalNickname))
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
        /// [기능]: 플레이어 정보를 캐싱하고 UI 데이터를 구성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-04-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 닉네임 및 상태 데이터 바인딩 로직 개선
        /// </summary>
        private void CachePlayerInfos(NetworkRunner currentRunner)
        {
            m_playerInfoCache.Clear();
            var allInfos = NetworkPlayerInfo.SpawnedInstances;
            
            foreach (var info in allInfos)
            {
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
        /// [기능]: 네트워크 오브젝트의 닉네임 변경 콜백을 수신하여 UI를 갱신합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnNicknameChanged(NetworkPlayerInfo info)
        {
            UpdateRoomState();
        }

        private void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            UpdateRoomState();
        }

        private void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            UpdateRoomState();
        }
        #endregion
    }
}

using UnityEngine;
using System;
using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Player;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 일시 정지 메뉴의 비즈니스 로직을 담당하며, 플레이어 리스트 데이터를 관리합니다.
    /// [작성자]: 윤승종 (Refactored by Gemini)
    /// </summary>
    public class PauseMenuLogic : IDisposable
    {
        #region 내부 필드
        private readonly NetworkManager m_networkManager;
        private readonly InGameUIModel m_model;
        private bool m_isPaused = false;
        private bool m_isResultInputBlocked;
        #endregion

        #region 이벤트
        /// <summary>
        /// [기능]: 일시 정지 상태가 변경되었을 때 호출됩니다.
        /// </summary>
        public event Action<bool> OnPauseStateChanged;
        public event Action<bool> OnInputBlockChanged;

        /// <summary>
        /// [기능]: 플레이어 목록이 업데이트되었을 때 호출됩니다.
        /// </summary>
        public event Action OnPlayerListUpdated;
        #endregion

        #region 프로퍼티
        public bool IsPaused => m_isPaused;
        public bool IsResultInputBlocked => m_isResultInputBlocked;
        public bool IsInputBlocked => m_isPaused || m_isResultInputBlocked;
        public IReadOnlyList<InGamePlayerInfo> PlayerList => m_model.PlayerList;
        #endregion

        #region 생성자 및 초기화
        public PauseMenuLogic(NetworkManager networkManager)
        {
            m_networkManager = networkManager;
            m_model = new InGameUIModel();

            // 네트워크 이벤트 구독
            if (m_networkManager != null)
            {
                m_networkManager.OnPlayerJoinedEvent += OnPlayerJoined;
                m_networkManager.OnPlayerLeftEvent += OnPlayerLeft;

                // 기존 플레이어 추가
                if (m_networkManager.Runner != null && m_networkManager.Runner.IsRunning)
                {
                    foreach (var player in m_networkManager.Runner.ActivePlayers)
                    {
                        AddPlayerToModel(player);
                    }
                }
            }

            // 닉네임 변경 시스템 구독
            NetworkPlayerInfo.OnNicknameChanged += OnNicknameChanged;
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 일시 정지 상태를 설정합니다. Time.timeScale은 조작하지 않습니다.
        /// </summary>
        public void SetPause(bool pause)
        {
            if (pause && m_isResultInputBlocked)
            {
                return;
            }
            m_isPaused = pause;
            
            // [Refactor]: 동기화 문제 방지를 위해 Time.timeScale을 조작하지 않습니다. (사용자 요청)
            // Cursor State
            if (pause || m_isResultInputBlocked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                RefreshPlayerList(); // 열 때 목록 갱신
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            OnPauseStateChanged?.Invoke(pause);
            OnInputBlockChanged?.Invoke(IsInputBlocked);
        }

        /// <summary>
        /// [기능]: pause 패널을 닫고 결과 전용 입력 차단을 설정합니다. 해제할 때 커서를 재잠그지 않습니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetResultInputBlocked(bool blocked)
        {
            if (m_isResultInputBlocked == blocked)
            {
                return;
            }
            m_isResultInputBlocked = blocked;
            if (blocked)
            {
                if (m_isPaused)
                {
                    m_isPaused = false;
                    OnPauseStateChanged?.Invoke(false);
                }
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            OnInputBlockChanged?.Invoke(IsInputBlocked);
        }

        public void Resume()
        {
            SetPause(false);
        }

        public void QuitGame()
        {
            int lobbyIndex = 0;
            // 네트워크 연결 종료 및 씬 이동 로직
            if (m_networkManager != null)
            {
                lobbyIndex = m_networkManager.LobbySceneIndex;
                if (m_networkManager.Runner != null)
                {
                    m_networkManager.Runner.Shutdown();
                }
            }
            
            UnityEngine.SceneManagement.SceneManager.LoadScene(lobbyIndex); // 로비 씬으로 이동
        }

        public void RefreshPlayerList()
        {
            if (m_model == null) return;

            foreach (var info in m_model.PlayerList)
            {
                info.Nickname = GetNicknameFromNetwork(info.PlayerRef);
            }
            OnPlayerListUpdated?.Invoke();
        }
        #endregion

        #region 네트워크 콜백
        private void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            AddPlayerToModel(player);
            OnPlayerListUpdated?.Invoke();
        }

        private void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            m_model.RemovePlayer(player);
            OnPlayerListUpdated?.Invoke();
        }

        private void OnNicknameChanged(NetworkPlayerInfo info)
        {
            RefreshPlayerList();
        }

        private void AddPlayerToModel(PlayerRef player)
        {
            string nickname = GetNicknameFromNetwork(player);
            bool isLocal = false;

            if (m_networkManager != null && m_networkManager.Runner != null)
            {
                isLocal = (player == m_networkManager.Runner.LocalPlayer);
            }

            m_model.AddPlayer(new InGamePlayerInfo(player, nickname, isLocal));
        }

        private string GetNicknameFromNetwork(PlayerRef player)
        {
            string displayName = $"Player {player.PlayerId}";

            if (m_networkManager != null && m_networkManager.Runner != null && player == m_networkManager.Runner.LocalPlayer)
            {
                if (!string.IsNullOrEmpty(m_networkManager.LocalNickname))
                    displayName = m_networkManager.LocalNickname;
            }
            else
            {
                // NetworkPlayerInfo에서 원격 플레이어 닉네임 탐색
                foreach (var info in NetworkPlayerInfo.SpawnedInstances)
                {
                    if (info != null && info.Object != null && info.Object.InputAuthority == player)
                    {
                        string nick = info.Nickname.ToString();
                        if (!string.IsNullOrEmpty(nick)) displayName = nick;
                        break;
                    }
                }
            }
            return displayName;
        }
        #endregion

        #region 인터페이스 구현
        public void Dispose()
        {
            SetResultInputBlocked(false);
            if (m_networkManager != null)
            {
                m_networkManager.OnPlayerJoinedEvent -= OnPlayerJoined;
                m_networkManager.OnPlayerLeftEvent -= OnPlayerLeft;
            }
            NetworkPlayerInfo.OnNicknameChanged -= OnNicknameChanged;
        }
        #endregion
    }
}

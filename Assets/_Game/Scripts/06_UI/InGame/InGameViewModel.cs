using System;
using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 인게임 UI의 비즈니스 로직을 담당하는 뷰모델 클래스입니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-02-11
    /// [수정 내용]: README 규칙에 따른 주석 및 리전 정리
    /// </summary>
    public class InGameViewModel : IDisposable
    {
        #region 내부 필드 (Private Fields)
        /// <summary>
        /// [작성자]: 윤승종
        /// [설명]: UI 모델 인스턴스
        /// </summary>
        private readonly InGameUIModel m_model;
        private readonly NetworkManager m_networkManager;

        /// <summary>
        /// [작성자]: 윤승종
        /// [설명]: 플레이어 목록 토글 상태 변경을 위한 액션 (Observer 패턴)
        /// </summary>
        public Action<bool> OnPlayerListToggleStateChanged;

        /// <summary>
        /// [작성자]: 윤승종
        /// [설명]: 플레이어 목록 업데이트를 위한 액션
        /// </summary>
        public Action OnPlayerListUpdated;
        #endregion

        #region 데이터 프로퍼티 (Properties)
        /// <summary>
        /// [작성자]: 윤승종
        /// [설명]: 플레이어 목록이 활성화되어 있는지 여부를 반환합니다.
        /// </summary>
        public bool IsPlayerListActive => m_model.IsPlayerListActive;

        /// <summary>
        /// [작성자]: 윤승종
        /// [설명]: 현재 플레이어 목록을 읽기 전용으로 반환합니다.
        /// </summary>
        public IReadOnlyList<InGamePlayerInfo> PlayerList => m_model.PlayerList;
        #endregion

        #region 초기화 (Initialization)
        /// <summary>
        /// [작성자]: 윤승종
        /// [설명]: 생성자: InGameViewModel 인스턴스를 초기화하고 네트워크 이벤트를 구독합니다.
        /// </summary>
        public InGameViewModel(NetworkManager networkManager)
        {
            m_model = new InGameUIModel();
            m_networkManager = networkManager;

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
            NetworkCharacterBridge.OnNicknameChanged += OnNicknameChanged;
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [작성자]: 윤승종
        /// [설명]: 플레이어 목록의 활성화 상태를 토글합니다.
        /// </summary>
        public void TogglePlayerList()
        {
            m_model.IsPlayerListActive = !m_model.IsPlayerListActive;
            OnPlayerListToggleStateChanged?.Invoke(m_model.IsPlayerListActive);
        }

        /// <summary>
        /// [작성자]: 윤승종
        /// [설명]: 현재 게임 세션을 종료하고 메인 화면으로 돌아갑니다.
        /// </summary>
        public void LeaveGame()
        {
            if (m_networkManager != null && m_networkManager.Runner != null)
            {
                int lobbyIndex = m_networkManager.LobbySceneIndex;
                m_networkManager.Runner.Shutdown();
                SceneManager.LoadScene(lobbyIndex);
            }
        }

        /// <summary>
        /// [작성자]: 윤승종
        /// [설명]: 플레이어 목록 정보를 최신화합니다.
        /// </summary>
        public void RefreshPlayerList()
        {
            // 모델의 닉네임 정보를 최신화
            foreach (var info in m_model.PlayerList)
            {
                info.Nickname = GetNicknameFromNetwork(info.PlayerRef);
            }
            OnPlayerListUpdated?.Invoke();
        }
        #endregion

        #region 네트워크 콜백 (Network Callbacks)
        /// <summary>
        /// [작성자]: 윤승종
        /// [설명]: 새로운 플레이어가 입장했을 때 호출됩니다.
        /// </summary>
        private void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            AddPlayerToModel(player);
            OnPlayerListUpdated?.Invoke();
        }

        /// <summary>
        /// [작성자]: 윤승종
        /// [설명]: 플레이어가 나갔을 때 호출됩니다.
        /// </summary>
        private void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
        {
            m_model.RemovePlayer(player);
            OnPlayerListUpdated?.Invoke();
        }

        /// <summary>
        /// [작성자]: 윤승종
        /// [설명]: 닉네임이 변경되었을 때 호출됩니다.
        /// </summary>
        private void OnNicknameChanged(NetworkCharacterBridge bridge)
        {
            RefreshPlayerList();
        }

        /// <summary>
        /// [작성자]: 윤승종
        /// [설명]: 모델에 새로운 플레이어를 추가합니다.
        /// </summary>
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

        /// <summary>
        /// [작성자]: 윤승종
        /// [설명]: 네트워크 상의 플레이어에 대한 닉네임을 가져옵니다.
        /// </summary>
        private string GetNicknameFromNetwork(PlayerRef player)
        {
            string displayName = $"Player {player.PlayerId}";

            // 로컬 플레이어인 경우 로컬 닉네임 사용
            if (m_networkManager != null && m_networkManager.Runner != null && player == m_networkManager.Runner.LocalPlayer)
            {
                if (!string.IsNullOrEmpty(m_networkManager.LocalNickname))
                    displayName = m_networkManager.LocalNickname;
            }
            else
            {
                // 원격 플레이어의 닉네임을 가져오기 위해 NetworkCharacterBridge에서 탐색
                foreach (var character in NetworkCharacterBridge.ActiveInstances)
                {
                    if (character != null && character.Object != null && character.Object.InputAuthority == player)
                    {
                        string nick = character.Nickname.ToString();
                        if (!string.IsNullOrEmpty(nick)) displayName = nick;
                        break;
                    }
                }
            }

            return displayName;
        }
        #endregion

        #region 인터페이스 구현 (Interface Implementations)
        /// <summary>
        /// [작성자]: 윤승종
        /// [설명]: 리소스를 해제하고 이벤트 구독을 해제합니다.
        /// </summary>
        public void Dispose()
        {
            if (m_networkManager != null)
            {
                m_networkManager.OnPlayerJoinedEvent -= OnPlayerJoined;
                m_networkManager.OnPlayerLeftEvent -= OnPlayerLeft;
            }
            NetworkCharacterBridge.OnNicknameChanged -= OnNicknameChanged;
        }
        #endregion
    }
}

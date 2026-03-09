using System;
using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Network;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 로비 UI의 비즈니스 로직을 처리하는 ViewModel 클래스입니다.
    /// 네트워크 매니저와의 상호작용 및 UI 상태 관리를 담당합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class LobbyViewModel : IDisposable
    {
        #region 내부 필드 (Private Fields)
        private readonly LobbyUIModel m_model;
        
        // UI 이벤트를 위한 Action
        public event Action<LobbyPanelType> OnPanelChanged;
        public event Action<List<SessionInfo>> OnSessionListUpdated;
        public event Action<string> OnNicknameChanged;
        public event Action<bool> OnLoadingStateChanged; // 로딩 화면 표시 여부

        public string CurrentNickname => m_model.Nickname;
        public List<SessionInfo> CurrentSessionList => m_model.SessionList;
        #endregion

        #region 초기화 (Initialization)
        public LobbyViewModel()
        {
            m_model = new LobbyUIModel();
            Initialize();
        }

        private void Initialize()
        {
            // 초기 닉네임 로드
            string savedName = PlayerPrefs.GetString("PlayerNickname", "Player" + UnityEngine.Random.Range(1000, 9999));
            UpdateNickname(savedName);

            // 네트워크 이벤트 구독
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.OnSessionListUpdatedEvent += HandleSessionListUpdated;
                NetworkManager.Instance.OnJoinedSessionEvent += HandleJoinedSession;
                NetworkManager.Instance.OnConnectFailedEvent += HandleConnectFailed;
                NetworkManager.Instance.OnShutdownEvent += HandleShutdown;
                
                // 이미 연결된 상태라면 대기실로 이동
                if (NetworkManager.Instance.Runner != null && NetworkManager.Instance.Runner.IsRunning)
                {
                    ChangePanel(LobbyPanelType.WaitingRoom);
                }
                else
                {
                    ChangePanel(LobbyPanelType.Main);
                    NetworkManager.Instance.JoinLobbyAsync().Forget();
                }
            }
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 표시되는 패널을 변경합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-11
        /// [마지막 수정 작성자]: Antigravity
        /// [수정 내용]: README 규칙에 따른 주석 업데이트
        /// </summary>
        public void ChangePanel(LobbyPanelType panelType)
        {
            m_model.CurrentPanel = panelType;
            OnPanelChanged?.Invoke(panelType);
        }

        /// <summary>
        /// [기능]: 닉네임을 변경하고 저장합니다.
        /// </summary>
        public void UpdateNickname(string newName)
        {
            if (string.IsNullOrEmpty(newName)) return;

            m_model.Nickname = newName;
            
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.LocalNickname = newName;
            }

            PlayerPrefs.SetString("PlayerNickname", newName);
            PlayerPrefs.Save();
            
            OnNicknameChanged?.Invoke(newName);
        }

        /// <summary>
        /// [기능]: 랜덤 매칭을 시작합니다.
        /// </summary>
        public void StartMatchmaking()
        {
            if (NetworkManager.Instance != null)
            {
                OnLoadingStateChanged?.Invoke(true);
                NetworkManager.Instance.JoinRandomSession().Forget();
            }
        }

        /// <summary>
        /// [기능]: 호스트로서 게임 세션을 시작합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-11
        /// [마지막 수정 작성자]: Antigravity
        /// [수정 내용]: README 규칙에 따른 주석 업데이트
        /// </summary>
        public void StartHostGame()
        {
            if (NetworkManager.Instance != null)
            {
                string quickName = "Host_" + UnityEngine.Random.Range(1000, 9999);
                var props = new Dictionary<string, SessionProperty>() { { "HostName", m_model.Nickname } };
                
                OnLoadingStateChanged?.Invoke(true);
                NetworkManager.Instance.StartGameAsync(GameMode.Host, quickName, props).Forget();
            }
        }

        /// <summary>
        /// [기능]: 선택한 세션에 참가합니다.
        /// </summary>
        public void JoinSession(SessionInfo session)
        {
            if (NetworkManager.Instance != null)
            {
                OnLoadingStateChanged?.Invoke(true);
                NetworkManager.Instance.StartGameAsync(GameMode.Client, session.Name).Forget();
            }
        }

        /// <summary>
        /// [기능]: 방을 생성합니다.
        /// </summary>
        public void CreateRoom(string roomName)
        {
            string finalRoomName = string.IsNullOrEmpty(roomName) ? "Room_" + UnityEngine.Random.Range(1000, 9999) : roomName;
            
            if (NetworkManager.Instance != null)
            {
                var props = new Dictionary<string, SessionProperty>() { { "HostName", m_model.Nickname } };
                
                OnLoadingStateChanged?.Invoke(true);
                NetworkManager.Instance.StartGameAsync(GameMode.Host, finalRoomName, props).Forget();
            }
        }
        #endregion

        #region 네트워크 콜백 (Network Callbacks)
        private void HandleSessionListUpdated(List<SessionInfo> sessions)
        {
            m_model.UpdateSessionList(sessions);
            OnSessionListUpdated?.Invoke(sessions);
        }

        private void HandleJoinedSession()
        {
            OnLoadingStateChanged?.Invoke(false);
            ChangePanel(LobbyPanelType.WaitingRoom);
        }

        private void HandleConnectFailed(Fusion.Sockets.NetConnectFailedReason reason)
        {
            OnLoadingStateChanged?.Invoke(false);
            ChangePanel(LobbyPanelType.Main);
            Debug.LogError($"[LobbyViewModel] Connection Failed: {reason}");
        }

        private void HandleShutdown(ShutdownReason reason)
        {
            OnLoadingStateChanged?.Invoke(false);
            ChangePanel(LobbyPanelType.Main);
        }
        #endregion

        #region 인터페이스 구현 (Interface Implementations)
        public void Dispose()
        {
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.OnSessionListUpdatedEvent -= HandleSessionListUpdated;
                NetworkManager.Instance.OnJoinedSessionEvent -= HandleJoinedSession;
                NetworkManager.Instance.OnConnectFailedEvent -= HandleConnectFailed;
                NetworkManager.Instance.OnShutdownEvent -= HandleShutdown;
            }
        }
        #endregion
    }
}

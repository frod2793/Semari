using System;
using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Network;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 로비 UI의 비즈니스 로직 및 상태 관리를 담당하는 뷰모델 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class LobbyViewModel : IDisposable
    {
        #region 내부 필드
        private readonly LobbyUIModel m_model;
        private readonly NetworkManager m_networkManager;
        private bool m_isConnecting = false; // [New]: 세션 연결 중 Shutdown 호출 시 UI 복구 방지용 플래그
        #endregion

        #region 이벤트
        public event Action<LobbyPanelType> OnPanelChanged;
        public event Action<List<SessionInfo>> OnSessionListUpdated;
        public event Action<string> OnNicknameChanged;
        public event Action<bool> OnLoadingStateChanged;
        #endregion

        #region 프로퍼티
        public string CurrentNickname => m_model.Nickname;
        public List<SessionInfo> CurrentSessionList => m_model.SessionList;
        public LobbyPanelType CurrentPanel => m_model != null ? m_model.CurrentPanel : LobbyPanelType.Title;
        public bool IsTestMode => m_model != null && m_model.IsTestMode;
        #endregion

        #region 초기화 및 해제 로직
        /// <summary>
        /// [기능]: 뷰모델을 생성하고 초기화 로직을 실행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public LobbyViewModel(LobbyUIModel model, NetworkManager networkManager)
        {
            m_model = model;
            m_networkManager = networkManager;
            
            Debug.Log($"[LobbyViewModel] 생성 및 의존성 주입 완료: Model={(m_model != null)}, NetworkManager={(m_networkManager != null)}");
            Initialize();
        }

        /// <summary>
        /// [기능]: 저장된 닉네임을 로드하고 네트워크 매니저 이벤트를 구독합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Initialize()
        {
            string savedName = PlayerPrefs.GetString("PlayerNickname", "Player" + UnityEngine.Random.Range(1000, 9999));
            UpdateNickname(savedName);

            if (m_networkManager != null)
            {
                m_networkManager.OnSessionListUpdatedEvent += HandleSessionListUpdated;
                m_networkManager.OnJoinedSessionEvent += HandleJoinedSession;
                m_networkManager.OnConnectFailedEvent += HandleConnectFailed;
                m_networkManager.OnShutdownEvent += HandleShutdown;
                
                if (m_networkManager.Runner != null && m_networkManager.Runner.IsRunning)
                {
                    ChangePanel(LobbyPanelType.WaitingRoom);
                }
                else
                {
                    // [설명]: 최초 시작은 타이틀 화면으로 설정합니다.
                    ChangePanel(LobbyPanelType.Title);
                    m_networkManager.JoinLobbyAsync().Forget();
                }
            }
        }

        /// <summary>
        /// [기능]: 뷰모델 해제 시 네트워크 매니저 이벤트 구독을 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Dispose()
        {
            if (m_networkManager != null)
            {
                m_networkManager.OnSessionListUpdatedEvent -= HandleSessionListUpdated;
                m_networkManager.OnJoinedSessionEvent -= HandleJoinedSession;
                m_networkManager.OnConnectFailedEvent -= HandleConnectFailed;
                m_networkManager.OnShutdownEvent -= HandleShutdown;
            }
        }
        #endregion

        #region 공개 명령 (Commands)
        /// <summary>
        /// [기능]: 타이틀 화면에서 로비 메인 화면으로 진입합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void EnterLobby()
        {
            ChangePanel(LobbyPanelType.Main);
        }

        /// <summary>
        /// [기능]: 게임 프로그램을 종료합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void RequestExitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void ChangePanel(LobbyPanelType panelType)
        {
            if (m_model == null)
            {
                return;
            }

            Debug.Log($"[LobbyViewModel] 패널 변경 요청: {panelType}");
            m_model.CurrentPanel = panelType;
            
            if (OnPanelChanged != null)
            {
                OnPanelChanged.Invoke(panelType);
            }
        }

        /// <summary>
        /// [기능]: 사용자의 닉네임을 변경하고 로컬에 저장합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void UpdateNickname(string newName)
        {
            if (string.IsNullOrEmpty(newName)) return;
            if (m_model == null) return;

            m_model.Nickname = newName;
            
            if (m_networkManager != null)
            {
                m_networkManager.LocalNickname = newName;
            }

            PlayerPrefs.SetString("PlayerNickname", newName);
            PlayerPrefs.Save();
            
            if (OnNicknameChanged != null)
            {
                OnNicknameChanged.Invoke(newName);
            }
        }

        /// <summary>
        /// [기능]: 테스트 모드 활성화 여부를 업데이트합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void UpdateTestMode(bool isTestMode)
        {
            if (m_model == null) return;
            m_model.IsTestMode = isTestMode;
            Debug.Log($"[LobbyViewModel] 테스트 모드 설정 변경: {isTestMode}");
        }

        public void StartMatchmaking()
        {
            if (m_networkManager != null)
            {
                if (OnLoadingStateChanged != null)
                {
                    OnLoadingStateChanged.Invoke(true);
                }
                m_isConnecting = true;
                m_networkManager.JoinRandomSession().Forget();
            }
        }

        public void StartHostGame()
        {
            if (m_networkManager != null && m_model != null)
            {
                Debug.Log("[LobbyViewModel] 호스트 게임 시작 요청 (Quick Start)");
                string quickName = "Host_" + UnityEngine.Random.Range(1000, 9999);
                var props = new Dictionary<string, SessionProperty>() { { "HostName", m_model.Nickname } };
                
                OnLoadingStateChanged?.Invoke(true);
                m_isConnecting = true;
                m_networkManager.StartGameAsync(GameMode.Host, quickName, props, null, m_model.IsTestMode).Forget();
            }
        }

        public void JoinSession(SessionInfo session)
        {
            if (m_networkManager != null && session != null)
            {
                if (OnLoadingStateChanged != null)
                {
                    OnLoadingStateChanged.Invoke(true);
                }
                m_isConnecting = true;
                m_networkManager.StartGameAsync(GameMode.Client, session.Name, null, null).Forget();
            }
        }

        public void CreateRoom(string roomName)
        {
            string finalRoomName = string.IsNullOrEmpty(roomName) ? "Room_" + UnityEngine.Random.Range(1000, 9999) : roomName;
            Debug.Log($"[LobbyViewModel] 방 생성 요청: {finalRoomName}");

            if (m_networkManager != null && m_model != null)
            {
                var props = new Dictionary<string, SessionProperty>() { { "HostName", m_model.Nickname } };
                
                Debug.Log($"[LobbyViewModel] 로딩 화면 활성화 및 StartGameAsync 호출 (Room: {finalRoomName})");
                OnLoadingStateChanged?.Invoke(true);
                m_isConnecting = true;
                m_networkManager.StartGameAsync(GameMode.Host, finalRoomName, props, null, m_model.IsTestMode).Forget();
            }
        }
        #endregion

        #region 내부 로직
        private void HandleSessionListUpdated(List<SessionInfo> sessions)
        {
            if (m_model == null)
            {
                return;
            }
            m_model.UpdateSessionList(sessions);
            
            if (OnSessionListUpdated != null)
            {
                OnSessionListUpdated.Invoke(sessions);
            }
        }

        private void HandleJoinedSession()
        {
            m_isConnecting = false;
            if (OnLoadingStateChanged != null)
            {
                OnLoadingStateChanged.Invoke(false);
            }
            ChangePanel(LobbyPanelType.WaitingRoom);
        }

        private void HandleConnectFailed(Fusion.Sockets.NetConnectFailedReason reason)
        {
            m_isConnecting = false;
            OnLoadingStateChanged?.Invoke(false);
            ChangePanel(LobbyPanelType.Main);
            Debug.LogError($"[LobbyViewModel] 연결 실패: {reason}");
        }

        private void HandleShutdown(ShutdownReason reason)
        {
            // [Fix]: 세션 전환 중 발생하는 Shutdown 시에는 로딩 화면을 유지하고 메인 패널로 돌아가지 않습니다.
            if (m_isConnecting)
            {
                Debug.Log($"[LobbyViewModel] 세션 연결 중 Shutdown 발생 (Reason: {reason}) - UI 복구를 무시합니다.");
                return;
            }

            OnLoadingStateChanged?.Invoke(false);
            ChangePanel(LobbyPanelType.Main);
        }
        #endregion
    }
}

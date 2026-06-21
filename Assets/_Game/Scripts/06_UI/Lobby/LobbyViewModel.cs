using System;
using System.Collections.Generic;
using System.Linq;
using Fusion;
using Fusion.Sockets;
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
        
        // [Refactor]: 실제 로딩 화면과 방 대기실 뷰모델을 분리합니다.
        private readonly LoadingPanelViewModel m_actualLoadingViewModel;
        private readonly RoomWaitingPanelViewModel m_roomWaitingViewModel;
        
        private bool m_isConnecting = false;
        #endregion

        #region 이벤트
        public event Action<LobbyPanelType> OnPanelChanged;
        public event Action<List<SessionInfo>> OnSessionListUpdated;
        public event Action<string> OnNicknameChanged;
        public event Action<SessionInfo, Action<string>> OnRequestPasswordInput; // [New]: 비밀번호 입력 요구 이벤트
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
        /// </summary>
        public LobbyViewModel(
            LobbyUIModel model, 
            NetworkManager networkManager, 
            LoadingPanelViewModel actualLoadingViewModel,
            RoomWaitingPanelViewModel roomWaitingViewModel)
        {
            m_model = model;
            m_networkManager = networkManager;
            m_actualLoadingViewModel = actualLoadingViewModel;
            m_roomWaitingViewModel = roomWaitingViewModel;
            
            Debug.Log($"[LobbyViewModel] 생성 및 의존성 주입 완료");
            Initialize();
        }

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
                    ChangePanel(LobbyPanelType.RoomWaiting);
                }
                else
                {
                    ChangePanel(LobbyPanelType.Title);
                    m_networkManager.JoinLobbyAsync().Forget();
                }
            }
        }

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
        public void EnterLobby()
        {
            ChangePanel(LobbyPanelType.Main);
        }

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
            if (m_model == null) return;

            Debug.Log($"[LobbyViewModel] 패널 변경 요청: {panelType}");
            m_model.CurrentPanel = panelType;
            
            if (OnPanelChanged != null)
            {
                OnPanelChanged.Invoke(panelType);
            }
        }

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
                ChangePanel(LobbyPanelType.Loading);
                m_actualLoadingViewModel?.Show("세션 매칭 중");
                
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
                
                ChangePanel(LobbyPanelType.Loading);
                m_actualLoadingViewModel?.Show("빠른 시작 생성 중");
                
                m_isConnecting = true;
                m_networkManager.StartGameAsync(GameMode.Host, quickName, props, null, m_model.IsTestMode).Forget();
            }
        }

        public void JoinSession(SessionInfo session, string inputPassword = null)
        {
            if (m_networkManager == null || session == null) return;

            // [New]: 세션 프로퍼티 검사를 통해 비밀번호 방 선제적 필터링
            if (session.Properties != null && session.Properties.TryGetValue("Password", out var correctPwdVal) && !string.IsNullOrEmpty(correctPwdVal.ToString()))
            {
                string correctPwd = correctPwdVal.ToString();
                
                if (string.IsNullOrEmpty(inputPassword))
                {
                    Debug.Log($"[LobbyViewModel] 세션 '{session.Name}' 진입을 위해 비밀번호 입력을 요청합니다.");
                    OnRequestPasswordInput?.Invoke(session, (password) => JoinSession(session, password));
                    return;
                }

                if (inputPassword != correctPwd)
                {
                    Debug.LogError("[LobbyViewModel] 비밀번호 불일치. 조인을 거부합니다.");
                    HandleConnectFailed(NetConnectFailedReason.ServerRefused); // [Fix]: UserRequest -> ServerRefused 매핑 교정
                    return;
                }
            }

            ChangePanel(LobbyPanelType.Loading);
            m_actualLoadingViewModel?.Show($"{session.Name} 접속 중");
            
            m_isConnecting = true;
            m_networkManager.StartGameAsync(GameMode.Client, session.Name, null, null).Forget();
        }

        public void CreateRoom(string roomName, string password)
        {
            string finalRoomName = string.IsNullOrEmpty(roomName) ? "Room_" + UnityEngine.Random.Range(1000, 9999) : roomName;
            Debug.Log($"[LobbyViewModel] 방 생성 요청: {finalRoomName} (비밀번호 설정 여부: {!string.IsNullOrEmpty(password)})");

            if (m_networkManager != null && m_model != null)
            {
                var props = new Dictionary<string, SessionProperty>() { { "HostName", m_model.Nickname } };
                if (!string.IsNullOrEmpty(password))
                {
                    props.Add("Password", password);
                }
                
                ChangePanel(LobbyPanelType.Loading);
                m_actualLoadingViewModel?.Show($"방 생성 중: {finalRoomName}");
                
                m_isConnecting = true;
                m_networkManager.StartGameAsync(GameMode.Host, finalRoomName, props, null, m_model.IsTestMode).Forget();
            }
        }
        #endregion

        #region 내부 로직
        private void HandleSessionListUpdated(List<SessionInfo> sessions)
        {
            if (m_model == null) return;
            m_model.UpdateSessionList(sessions);
            
            if (OnSessionListUpdated != null)
            {
                OnSessionListUpdated.Invoke(sessions);
            }
        }

        private void HandleJoinedSession()
        {
            // [Fix]: 연결은 되었으나 데이터 동기화가 완료될 때까지 로딩 화면을 유지합니다.
            WaitForRoomReadyAsync().Forget();
        }

        /// <summary>
        /// [기능]: 세션 조인 후 실제 데이터(방 이름, 플레이어)가 동기화될 때까지 대기합니다.
        /// </summary>
        private async UniTaskVoid WaitForRoomReadyAsync()
        {
            Debug.Log("[LobbyViewModel] 세션 접속 성공, 데이터 동기화 대기 시작...");
            
            float timeout = 5f; // 최대 5초 대기
            float elapsed = 0f;

            while (elapsed < timeout && m_isConnecting)
            {
                var runner = m_networkManager.Runner;
                if (runner != null && runner.IsRunning)
                {
                    // 세션 이름이 들어오고, 최소 1명 이상의 플레이어(본인 포함)가 확인될 때까지 대기
                    bool isSessionReady = runner.SessionInfo != null && !string.IsNullOrEmpty(runner.SessionInfo.Name);
                    bool isPlayerReady = runner.ActivePlayers.Count() > 0;

                    if (isSessionReady && isPlayerReady)
                    {
                        Debug.Log($"[LobbyViewModel] 데이터 동기화 완료: {runner.SessionInfo.Name}");
                        break;
                    }
                }
                
                await UniTask.Delay(200);
                elapsed += 0.2f;
            }

            m_isConnecting = false;
            ChangePanel(LobbyPanelType.RoomWaiting);
            
            // [Fix]: 방 대기 패널이 팝업 애니메이션(0.3초)을 완료할 때까지 로딩 화면을 유지하여 UX 자연스럽게 개선
            await UniTask.Delay(300);
            m_actualLoadingViewModel?.Hide();
        }

        private void HandleConnectFailed(Fusion.Sockets.NetConnectFailedReason reason)
        {
            m_isConnecting = false;
            m_actualLoadingViewModel?.Hide();
            ChangePanel(LobbyPanelType.Main);
            Debug.LogError($"[LobbyViewModel] 연결 실패: {reason}");
        }

        private void HandleShutdown(ShutdownReason reason)
        {
            if (m_isConnecting)
            {
                Debug.Log($"[LobbyViewModel] 세션 연결 중 Shutdown 발생 (Reason: {reason}) - UI 복구를 무시합니다.");
                return;
            }

            m_actualLoadingViewModel?.Hide();
            ChangePanel(LobbyPanelType.Main);
        }
        #endregion
    }
}

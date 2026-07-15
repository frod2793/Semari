using System;
using System.Collections.Generic;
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
        private readonly IQuickJoinPolicy m_quickJoinPolicy;
        private readonly System.Threading.CancellationTokenSource m_lifetimeCts;
        
        private bool m_isDisposed = false;
        private bool m_isWaitingForRoomReady = false;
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
            RoomWaitingPanelViewModel roomWaitingViewModel,
            IQuickJoinPolicy quickJoinPolicy)
        {
            m_model = model;
            m_networkManager = networkManager;
            m_actualLoadingViewModel = actualLoadingViewModel;
            m_roomWaitingViewModel = roomWaitingViewModel;
            m_quickJoinPolicy = quickJoinPolicy;
            m_lifetimeCts = new System.Threading.CancellationTokenSource();

            if (m_roomWaitingViewModel != null)
            {
                m_roomWaitingViewModel.OnReturnedToLobby += HandleReturnedToLobby;
            }
            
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
                }
            }
        }

        public void Dispose()
        {
            if (m_isDisposed)
            {
                return;
            }

            m_isDisposed = true;
            m_lifetimeCts.Cancel();
            m_lifetimeCts.Dispose();

            if (m_networkManager != null)
            {
                m_networkManager.OnSessionListUpdatedEvent -= HandleSessionListUpdated;
                m_networkManager.OnJoinedSessionEvent -= HandleJoinedSession;
                m_networkManager.OnConnectFailedEvent -= HandleConnectFailed;
                m_networkManager.OnShutdownEvent -= HandleShutdown;
            }

            if (m_roomWaitingViewModel != null)
            {
                m_roomWaitingViewModel.OnReturnedToLobby -= HandleReturnedToLobby;
            }
        }
        #endregion

        #region 공개 명령 (Commands)
        public void EnterLobby()
        {
            ChangePanel(LobbyPanelType.Main);
            EnterLobbyAsync().Forget();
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
            if (m_model == null)
            {
                return;
            }

            m_model.IsTestMode = isTestMode;

            if (m_networkManager != null)
            {
                m_networkManager.IsTestMode = isTestMode;
            }

            Debug.Log($"[LobbyViewModel] 테스트 모드 설정 변경: {isTestMode}");
        }

        public void StartMatchmaking()
        {
            StartMatchmakingAsync().Forget();
        }

        public void StartHostGame()
        {
            if (m_networkManager != null && m_model != null)
            {
                Debug.Log("[LobbyViewModel] 호스트 게임 시작 요청 (Quick Start)");
                string quickName = "Host_" + UnityEngine.Random.Range(1000, 9999);
                RoomCreateOptionsDTO options = new RoomCreateOptionsDTO
                {
                    RoomName = quickName,
                    Password = string.Empty,
                    MaxPlayers = 4,
                    AllowQuickJoin = true,
                    IsTestMode = m_model.IsTestMode
                };

                CreateRoomAsync(options, "빠른 시작 생성 중").Forget();
            }
        }

        public void JoinSession(SessionInfo session, string inputPassword = null)
        {
            if (m_networkManager == null || session == null) return;

            bool isLocked = TryGetIntProperty(session, RoomSessionPropertyKeys.IsLocked, out int lockedValue)
                && lockedValue == 1;

            if (isLocked && string.IsNullOrWhiteSpace(inputPassword))
            {
                Debug.Log($"[LobbyViewModel] 세션 '{session.Name}' 진입을 위해 비밀번호 입력을 요청합니다.");
                OnRequestPasswordInput?.Invoke(session, password => JoinSession(session, password));
                return;
            }

            JoinSessionAsync(session, inputPassword).Forget();
        }

        public void CreateRoom(string roomName, string password)
        {
            CreateRoom(roomName, password, string.IsNullOrWhiteSpace(password), 4);
        }

        /// <summary>
        /// [기능]: 사용자가 지정한 방 이름, 비밀번호, 빠른 참가 허용 및 정원 설정으로 방 생성을 요청합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 설정형 방 생성 사양을 반영했습니다.
        /// </summary>
        public void CreateRoom(string roomName, string password, bool allowQuickJoin, int maxPlayers)
        {
            string finalRoomName = string.IsNullOrEmpty(roomName) ? "Room_" + UnityEngine.Random.Range(1000, 9999) : roomName;
            Debug.Log($"[LobbyViewModel] 방 생성 요청: {finalRoomName} (비밀번호 설정 여부: {!string.IsNullOrEmpty(password)})");

            if (m_networkManager != null && m_model != null)
            {
                RoomCreateOptionsDTO options = new RoomCreateOptionsDTO
                {
                    RoomName = finalRoomName,
                    Password = password,
                    MaxPlayers = Mathf.Clamp(maxPlayers, 2, 8),
                    AllowQuickJoin = allowQuickJoin && string.IsNullOrWhiteSpace(password),
                    IsTestMode = m_model.IsTestMode
                };

                CreateRoomAsync(options, $"방 생성 중: {finalRoomName}").Forget();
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
            if (m_isWaitingForRoomReady)
            {
                return;
            }

            // [Fix]: 연결은 되었으나 데이터 동기화가 완료될 때까지 로딩 화면을 유지합니다.
            WaitForRoomReadyAsync(m_lifetimeCts.Token).Forget();
        }

        /// <summary>
        /// [기능]: 세션 조인 후 실제 데이터(방 이름, 플레이어)가 동기화될 때까지 대기합니다.
        /// </summary>
        private async UniTaskVoid WaitForRoomReadyAsync(System.Threading.CancellationToken cancellationToken)
        {
            Debug.Log("[LobbyViewModel] 세션 접속 성공, 데이터 동기화 대기 시작...");
            
            float timeout = 5f; // 최대 5초 대기
            float elapsed = 0f;

            bool isReady = false;

            try
            {
                m_isWaitingForRoomReady = true;
                while (elapsed < timeout && !cancellationToken.IsCancellationRequested)
                {
                    var runner = m_networkManager.Runner;
                    if (runner != null && runner.IsRunning)
                    {
                        // 세션 이름이 들어오고, 최소 1명 이상의 플레이어(본인 포함)가 확인될 때까지 대기
                        bool isSessionReady = runner.SessionInfo != null && !string.IsNullOrEmpty(runner.SessionInfo.Name);
                        bool isPlayerReady = IsLocalProfileReady(runner);

                        if (isSessionReady && isPlayerReady)
                        {
                            isReady = true;
                            Debug.Log($"[LobbyViewModel] 데이터 동기화 완료: {runner.SessionInfo.Name}");
                            break;
                        }
                    }

                    await UniTask.Delay(200, cancellationToken: cancellationToken);
                    elapsed += 0.2f;
                }
            }
            catch (OperationCanceledException)
            {
                m_isWaitingForRoomReady = false;
                return;
            }

            if (!isReady)
            {
                m_isWaitingForRoomReady = false;
                m_actualLoadingViewModel?.Hide();
                await RecoverToLobbyAsync(cancellationToken);
                ChangePanel(LobbyPanelType.Main);
                Debug.LogWarning("[LobbyViewModel] 세션 데이터 동기화 시간이 초과되어 메인 패널로 복구합니다.");
                return;
            }

            m_isWaitingForRoomReady = false;
            ChangePanel(LobbyPanelType.RoomWaiting);
            
            // [Fix]: 방 대기 패널이 팝업 애니메이션(0.3초)을 완료할 때까지 로딩 화면을 유지하여 UX 자연스럽게 개선
            try
            {
                await UniTask.Delay(300, cancellationToken: cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            m_actualLoadingViewModel?.Hide();
        }

        private void HandleConnectFailed(Fusion.Sockets.NetConnectFailedReason reason)
        {
            m_isWaitingForRoomReady = false;
            m_actualLoadingViewModel?.Hide();
            ChangePanel(LobbyPanelType.Main);
            Debug.LogError($"[LobbyViewModel] 연결 실패: {reason}");
        }

        private void HandleShutdown(ShutdownReason reason)
        {
            m_isWaitingForRoomReady = false;
            m_actualLoadingViewModel?.Hide();
            ChangePanel(LobbyPanelType.Main);
        }

        /// <summary>
        /// [기능]: 대기실의 정상 퇴장 및 세션 로비 재참가 완료 후 메인 로비 패널로 전환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 정상 종료 콜백이 복구 콜백으로 처리되지 않는 경우에도 UI가 대기실에 남지 않도록 추가했습니다.
        /// </summary>
        private void HandleReturnedToLobby()
        {
            m_actualLoadingViewModel?.Hide();
            ChangePanel(LobbyPanelType.Main);
        }

        /// <summary>
        /// [기능]: 현재 Runner 상태를 확인하고 필요할 때 Photon 로비에 참가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 종료된 Runner가 남아 로비 재접속이 누락되는 문제를 수정했습니다.
        /// </summary>
        private async UniTaskVoid EnterLobbyAsync()
        {
            if (m_networkManager == null)
            {
                return;
            }

            if (m_networkManager.Runner != null && m_networkManager.Runner.IsRunning)
            {
                return;
            }

            NetworkOperationResult result = await m_networkManager.JoinLobbyAsync();
            if (!result.IsSuccess)
            {
                Debug.LogWarning($"[LobbyViewModel] 로비 참가 미완료: {result.Message}");
            }
        }

        /// <summary>
        /// [기능]: 빠른 참가 정책으로 허용된 기존 대기방에만 참가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 후보 부재 시 자동 호스트 생성을 제거했습니다.
        /// </summary>
        private async UniTaskVoid StartMatchmakingAsync()
        {
            if (m_networkManager == null)
            {
                return;
            }

            ChangePanel(LobbyPanelType.Loading);
            m_actualLoadingViewModel?.Show("빠른 참가 방 검색 중");

            NetworkOperationResult result = await m_networkManager.JoinRandomSession(m_quickJoinPolicy);
            if (!result.IsSuccess)
            {
                m_actualLoadingViewModel?.Hide();
                ChangePanel(LobbyPanelType.Main);
                Debug.LogWarning($"[LobbyViewModel] 빠른 참가 실패: {result.Message}");
            }
        }

        /// <summary>
        /// [기능]: 방 생성 DTO를 세션 공개 속성과 호스트 전용 비밀번호로 분리하여 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비밀번호 원문 공개를 제거하고 방 상태 속성을 추가했습니다.
        /// </summary>
        private async UniTaskVoid CreateRoomAsync(RoomCreateOptionsDTO options, string loadingMessage)
        {
            if (m_networkManager == null || m_model == null || options == null)
            {
                return;
            }

            ChangePanel(LobbyPanelType.Loading);
            m_actualLoadingViewModel?.Show(loadingMessage);

            Dictionary<string, SessionProperty> properties = CreateSessionProperties(options);
            NetworkOperationResult result = await m_networkManager.StartGameAsync(
                GameMode.Host,
                options.RoomName,
                properties,
                null,
                options.IsTestMode,
                options.MaxPlayers,
                null,
                options.Password);

            if (!result.IsSuccess)
            {
                m_actualLoadingViewModel?.Hide();
                ChangePanel(LobbyPanelType.Main);
                Debug.LogWarning($"[LobbyViewModel] 방 생성 실패: {result.Message}");
            }
        }

        /// <summary>
        /// [기능]: 선택한 세션에 잠금방 연결 토큰을 포함하여 참가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 클라이언트 로컬 비밀번호 비교를 서버 권한 검증으로 교체했습니다.
        /// </summary>
        private async UniTaskVoid JoinSessionAsync(SessionInfo session, string inputPassword)
        {
            ChangePanel(LobbyPanelType.Loading);
            m_actualLoadingViewModel?.Show($"{session.Name} 접속 중");

            byte[] connectionToken = m_networkManager.RoomAccessValidator != null
                ? m_networkManager.RoomAccessValidator.CreateConnectionToken(inputPassword)
                : null;
            NetworkOperationResult result = await m_networkManager.StartGameAsync(
                GameMode.Client,
                session.Name,
                null,
                null,
                m_model.IsTestMode,
                session.MaxPlayers,
                connectionToken);

            if (!result.IsSuccess)
            {
                m_actualLoadingViewModel?.Hide();
                ChangePanel(LobbyPanelType.Main);
                Debug.LogWarning($"[LobbyViewModel] 세션 참가 실패: {result.Message}");
            }
        }

        /// <summary>
        /// [기능]: 방 생성 옵션을 공개 가능한 Fusion 세션 속성으로 변환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 빠른 참가, 잠금 및 방 진행 상태 속성을 표준화했습니다.
        /// </summary>
        private Dictionary<string, SessionProperty> CreateSessionProperties(RoomCreateOptionsDTO options)
        {
            bool isLocked = !string.IsNullOrWhiteSpace(options.Password);
            return new Dictionary<string, SessionProperty>
            {
                { RoomSessionPropertyKeys.HostName, m_model.Nickname },
                { RoomSessionPropertyKeys.RoomPhase, (int)RoomPhase.Waiting },
                { RoomSessionPropertyKeys.AllowQuickJoin, options.AllowQuickJoin && !isLocked ? 1 : 0 },
                { RoomSessionPropertyKeys.IsLocked, isLocked ? 1 : 0 },
                { RoomSessionPropertyKeys.RoomDisplayName, options.RoomName },
                { RoomSessionPropertyKeys.RoomVersion, Application.version }
            };
        }

        /// <summary>
        /// [기능]: 세션 속성에서 정수 값을 읽습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 잠금방 공개 상태 판정을 추가했습니다.
        /// </summary>
        private static bool TryGetIntProperty(SessionInfo session, string key, out int value)
        {
            value = 0;
            if (session.Properties == null || !session.Properties.TryGetValue(key, out SessionProperty property))
            {
                return false;
            }

            value = property;
            return true;
        }

        /// <summary>
        /// [기능]: 로컬 플레이어의 NetworkPlayerInfo와 프로필이 서버에서 동기화되었는지 검사합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 단순 참가자 수 대신 로컬 프로필 준비 상태를 대기실 진입 장벽으로 사용합니다.
        /// </summary>
        private static bool IsLocalProfileReady(NetworkRunner runner)
        {
            List<NetworkPlayerInfo> playerInfos = NetworkPlayerInfo.SpawnedInstances;
            for (int index = 0; index < playerInfos.Count; index++)
            {
                NetworkPlayerInfo playerInfo = playerInfos[index];
                if (playerInfo == null || playerInfo.Object == null || playerInfo.Runner != runner)
                {
                    continue;
                }

                if (playerInfo.Object.InputAuthority == runner.LocalPlayer
                    && playerInfo.RoomState >= PlayerRoomState.ProfileReady)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// [기능]: 준비 타임아웃 또는 연결 오류 후 세션을 종료하고 Photon 로비에 다시 참가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: UI만 메인으로 복구되어 실제 세션이 남는 문제를 수정했습니다.
        /// </summary>
        private async UniTask RecoverToLobbyAsync(System.Threading.CancellationToken cancellationToken)
        {
            if (m_networkManager == null || cancellationToken.IsCancellationRequested)
            {
                return;
            }

            await m_networkManager.LeaveSession();
            cancellationToken.ThrowIfCancellationRequested();
            await m_networkManager.JoinLobbyAsync();
        }
        #endregion
    }
}

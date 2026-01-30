using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Fusion;
using Fusion.Sockets; // [Fix] NetConnectFailedReason
using DG.Tweening; // DOTween
using Cysharp.Threading.Tasks;
using TMPro;

using GW_Devpirot.Network;
using GW_Devpirot.Player;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 로비(타이틀 화면) UI를 관리하는 클래스입니다.
    /// 매칭, 호스트 방 생성, 방 목록 조회 기능을 제공하며, 로딩 화면 및 닉네임 설정을 처리합니다.
    /// [작성자]: 윤승종
    /// </summary>
public class LobbyIUManager : MonoBehaviour
{
    // 필드 순서: Serialized Fields -> Private Fields -> Methods
    #region UI 참조 (Inspector)
    [Header("메인 메뉴 버튼")]
    [SerializeField] private Button m_matchingButton;    // 랜덤 매칭
    [SerializeField] private Button m_hostButton;        // 빠른 호스트
    [SerializeField] private Button m_roomListButton;    // 목록 열기
        [SerializeField] private Button m_createRoomButton;  // 생성 패널 열기
    [SerializeField] private Button m_settingsButton;    // 설정 패널 열기


    [Header("패널")]
    [SerializeField] private GameObject m_mainPanel;
    [SerializeField] private GameObject m_roomListPanel;
    [SerializeField] private GameObject m_createRoomPanel;
    [SerializeField] private GameObject m_waitingRoomPanel; 
        [SerializeField] private GameObject m_loadingPanel; // [Feature] 로딩 패널 추가
    [SerializeField] private SettingsUI m_settingsUI;  // 설정 UI 참조
    [SerializeField] private TextMeshProUGUI m_loadingText; // [Feature] 로딩 텍스트 애니메이션

    
    [Header("방 목록 UI")]
    [SerializeField] private Transform m_sessionListContent;
    [SerializeField] private SessionEntryUI m_sessionEntryPrefab;
    [SerializeField] private Button m_closeListButton;

    [Header("방 생성 UI")]
    [SerializeField] private TMP_InputField m_roomNameInput;
    [SerializeField] private Button m_confirmCreateButton;
    [SerializeField] private Button m_cancelCreateButton;

    [Header("설정")]
    [SerializeField] private TMP_InputField m_nicknameInput;
    #endregion

    // 로딩 애니메이션 취소 토큰
    private System.Threading.CancellationTokenSource m_loadingCts;

    // [Fix] 세션 전환 중(로비 -> 게임)에는 Shutdown 이벤트로 인한 로딩 해제를 무시하기 위한 플래그
    private bool m_isSwitchingSession = false;

    #region 유니티 생명주기 (Unity Lifecycle)
    private void Start()
    {
        InitializeButtons();
        InitializeNickname();
        
        // NetworkManager가 존재하면 이벤트 구독 및 상태 초기화
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnSessionListUpdatedEvent += UpdateSessionList;
            NetworkManager.Instance.OnJoinedSessionEvent += OnJoinedSession; // 입장 시 로딩 해제 및 대기실 표시
            NetworkManager.Instance.OnConnectFailedEvent += OnConnectFailed; // 연결 실패 시 로딩 해제
            NetworkManager.Instance.OnShutdownEvent += OnDisconnected; // 연결 종료 시 로딩 해제

            // 이미 연결된 상태라면 (예: 씬 리로드) 즉시 대기실 표시
            if (NetworkManager.Instance.Runner != null && NetworkManager.Instance.Runner.IsRunning)
            {
                Debug.Log("[LobbyIUManager] 러너가 이미 실행 중입니다. 대기실을 표시합니다.");
                ShowWaitingRoomPanel();
            }
            else
            {
                Debug.Log("[LobbyIUManager] 러너가 실행 중이지 않습니다. 로비에 접속합니다.");
                // [Modified] 앱 시작 시 로딩 화면 제거 (유저 요청)
                // 로비 접속은 백그라운드에서 진행하고 메인 패널을 바로 표시합니다.
                ShowMainPanel(); 
                NetworkManager.Instance.JoinLobbyAsync().Forget();
            }
        }
        else
        {
             Debug.LogError("[LobbyIUManager] NetworkManager 인스턴스가 NULL입니다!");
             ShowMainPanel();
        }
    }

    private void OnDestroy()
    {
        // 이벤트 구독 해제 및 리소스 정리
        StopLoadingAnimation();

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnSessionListUpdatedEvent -= UpdateSessionList;
            NetworkManager.Instance.OnJoinedSessionEvent -= OnJoinedSession;
            NetworkManager.Instance.OnConnectFailedEvent -= OnConnectFailed;
            NetworkManager.Instance.OnShutdownEvent -= OnDisconnected;
        }
    }
    #endregion

    #region 초기화 (Initialization)
    /// <summary>
    /// 버튼 이벤트 리스너를 등록합니다.
    /// </summary>
    private void InitializeButtons()
    {
        // 메인 메뉴
        m_matchingButton?.onClick.AddListener(() => OnButtonClick(m_matchingButton, OnMatchClicked));
        m_hostButton?.onClick.AddListener(() => OnButtonClick(m_hostButton, OnHostClicked));
        m_roomListButton?.onClick.AddListener(() => OnButtonClick(m_roomListButton, OnRoomListClicked));
                m_createRoomButton?.onClick.AddListener(() => OnButtonClick(m_createRoomButton, OnCreateRoomClicked));
        m_settingsButton?.onClick.AddListener(() => OnButtonClick(m_settingsButton, OnSettingsClicked));


        // 서브 패널
        m_closeListButton?.onClick.AddListener(ShowMainPanel);
        m_confirmCreateButton?.onClick.AddListener(() => OnButtonClick(m_confirmCreateButton, OnConfirmCreate));
        m_cancelCreateButton?.onClick.AddListener(ShowMainPanel);
    }

    /// <summary>
    /// 저장된 닉네임을 불러오고 입력 필드를 초기화합니다.
    /// </summary>
    private void InitializeNickname()
    {
        if (NetworkManager.Instance != null)
        {
            // PlayerPrefs에서 닉네임 로드 (기본값: Player + 난수)
            string savedName = PlayerPrefs.GetString("PlayerNickname", "Player" + Random.Range(1000, 9999));
            NetworkManager.Instance.LocalNickname = savedName;

            if (m_nicknameInput != null)
            {
                m_nicknameInput.text = savedName;
                m_nicknameInput.onValueChanged.AddListener(OnNicknameChanged);
            }
        }
    }

    /// <summary>
    /// 닉네임 변경 시 호출되는 콜백입니다.
    /// </summary>
    private void OnNicknameChanged(string newName)
    {
        if (string.IsNullOrEmpty(newName)) return;

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.LocalNickname = newName;
        }
        
        PlayerPrefs.SetString("PlayerNickname", newName);
        PlayerPrefs.Save();
    }
    
    /// <summary>
    /// 버튼 클릭 시 DOTween 애니메이션 후 액션을 실행합니다.
    /// </summary>
    private void OnButtonClick(Button button, System.Action action)
    {
        button.transform.DOPunchScale(Vector3.one * 0.1f, 0.2f, 10, 1)
            .OnComplete(() => action?.Invoke());
    }
    #endregion

    #region 버튼 액션 (Button Actions)
    private void OnMatchClicked()
    {
        Debug.Log("[LobbyUIManager] 매칭 시작...");
        if (NetworkManager.Instance != null)
        {
            m_isSwitchingSession = true; // 세션 전환 시작
            ShowLoadingPanel();
            NetworkManager.Instance.JoinRandomSession().Forget();
        }
    }

    private void OnHostClicked()
    {
        Debug.Log("[LobbyUIManager] 빠른 호스트 시작...");
        if (NetworkManager.Instance != null)
        {
            string quickName = "Host_" + Random.Range(1000, 9999);
            string hostName = NetworkManager.Instance.LocalNickname;
            var props = new Dictionary<string, SessionProperty>() { { "HostName", hostName } };
            
            m_isSwitchingSession = true; // 세션 전환 시작
            ShowLoadingPanel();
            NetworkManager.Instance.StartGameAsync(GameMode.Host, quickName, props).Forget();
        }
    }

    private void OnRoomListClicked()
    {
        ShowRoomListPanel();
    }

    private void OnCreateRoomClicked()
    {
        ShowCreateRoomPanel();
    }

    private void OnConfirmCreate()
    {
        string roomName = "Room_" + Random.Range(1000, 9999);
        if (m_roomNameInput != null && !string.IsNullOrEmpty(m_roomNameInput.text))
        {
            roomName = m_roomNameInput.text;
        }

        if (NetworkManager.Instance != null)
        {
            string hostName = NetworkManager.Instance.LocalNickname;
            var props = new Dictionary<string, SessionProperty>() { { "HostName", hostName } };
            
            m_isSwitchingSession = true; // 세션 전환 시작
            ShowLoadingPanel();
            NetworkManager.Instance.StartGameAsync(GameMode.Host, roomName, props).Forget();
        }
    }
        private void OnSettingsClicked()
    {
        if (m_settingsUI != null)
        {
            m_settingsUI.OpenPanel();
        }
    }

    #endregion


    #region 패널 관리 (Panel Management)
    private void ShowMainPanel()
    {
        HideLoadingPanel(); // 메인 복귀 시 로딩 해제

        m_mainPanel?.SetActive(true);
        m_roomListPanel?.SetActive(false);
        m_createRoomPanel?.SetActive(false);
        m_waitingRoomPanel?.SetActive(false);
    }

    private void ShowRoomListPanel()
    {
        m_mainPanel?.SetActive(false);
        m_roomListPanel?.SetActive(true);
        m_waitingRoomPanel?.SetActive(false);
        AnimatePanel(m_roomListPanel);
    }

    private void ShowCreateRoomPanel()
    {
        m_mainPanel?.SetActive(false);
        m_createRoomPanel?.SetActive(true);
        m_waitingRoomPanel?.SetActive(false);
        AnimatePanel(m_createRoomPanel);
    }

    public void ShowWaitingRoomPanel()
    {
        Debug.Log("[LobbyIUManager] 대기실 패널 표시 호출됨.");
        m_mainPanel?.SetActive(false);
        m_roomListPanel?.SetActive(false);
        m_createRoomPanel?.SetActive(false);

        if(m_waitingRoomPanel != null)
        {
            m_waitingRoomPanel.SetActive(true);
            AnimatePanel(m_waitingRoomPanel);
        }
        else
        {
            Debug.LogError("[LobbyIUManager] 대기실 패널이 할당되지 않았습니다!");
        }
    }

    /// <summary>
    /// 패널 등장 애니메이션 (Scale Up)
    /// </summary>
    private void AnimatePanel(GameObject panel)
    {
        if (panel != null)
        {
            panel.transform.localScale = Vector3.zero;
            panel.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack);
        }
    }
    #endregion

    #region 로딩 화면 로직 (Loading Screen Logic)
    private void ShowLoadingPanel()
    {
        m_loadingPanel?.SetActive(true);
        PlayLoadingAnimation();
    }

    private void HideLoadingPanel()
    {
        StopLoadingAnimation();
        m_loadingPanel?.SetActive(false);
    }
    
    /// <summary>
    /// 로딩 텍스트 애니메이션을 시작합니다. ("접속 중..." 타이핑 효과)
    /// </summary>
    private void PlayLoadingAnimation()
    {
        if (m_loadingText == null) return;
        
        StopLoadingAnimation();
        m_loadingCts = new System.Threading.CancellationTokenSource();
        
        AnimateLoadingTextAsync(m_loadingCts.Token).Forget();
    }

    private void StopLoadingAnimation()
    {
        if (m_loadingCts != null)
        {
            m_loadingCts.Cancel();
            m_loadingCts.Dispose();
            m_loadingCts = null;
        }
    }

    /// <summary>
    /// UniTask를 이용한 비동기 텍스트 애니메이션 코루틴입니다.
    /// </summary>
    private async UniTaskVoid AnimateLoadingTextAsync(System.Threading.CancellationToken token)
    {
        string baseText = "접속 중";
        int dotCount = 0;

        try 
        {
            while (!token.IsCancellationRequested)
            {
                m_loadingText.text = baseText + new string('.', dotCount);
                dotCount = (dotCount + 1) % 4; // 0, 1, 2, 3

                await UniTask.Delay(500, cancellationToken: token);
            }
        }
        catch (System.OperationCanceledException)
        {
            // 정상적인 취소 처리
        }
    }
    #endregion

    #region 이벤트 콜백 (Event Callbacks)
    private void OnJoinedSession()
    {
        HideLoadingPanel();
        ShowWaitingRoomPanel();
    }

    private void OnConnectFailed(NetConnectFailedReason reason)
    {
        // 연결 실패 시에는 플래그 초기화 및 로딩 해제
        m_isSwitchingSession = false;
        HideLoadingPanel();
        Debug.LogError($"[LobbyIUManager] 연결 실패: {reason}");
        // 추후 에러 팝업 표시 가능
        ShowMainPanel();
    }

    private void OnDisconnected(ShutdownReason reason)
    {
        // [Fix] 세션 전환을 위한 의도적인 Shutdown일 경우 로딩 화면을 유지합니다.
        if (m_isSwitchingSession)
        {
            m_isSwitchingSession = false; // 플래그 소비 (다음 Shutdown은 정상 처리)
            return;
        }

        HideLoadingPanel();
        ShowMainPanel();
    }
    #endregion

    #region 세션 목록 로직 (Session List Logic - Optimized with Pooling)
    
    // [Optimization] 오브젝트 풀링을 위한 자료구조
    private Queue<SessionEntryUI> m_entryPool = new Queue<SessionEntryUI>();
    private List<SessionEntryUI> m_activeEntries = new List<SessionEntryUI>();

    private void UpdateSessionList(List<SessionInfo> sessions)
    {
        if (m_sessionListContent == null) return;

        // 1. 기존 활성 항목을 모두 풀로 반환
        foreach (var entry in m_activeEntries)
        {
            if (entry != null)
            {
                entry.gameObject.SetActive(false);
                m_entryPool.Enqueue(entry);
            }
        }
        m_activeEntries.Clear();

        // 2. 새 항목 생성 또는 재사용
        foreach (var session in sessions)
        {
            if (session.IsVisible && session.IsOpen)
            {
                SessionEntryUI entry = null;

                if (m_entryPool.Count > 0)
                {
                    entry = m_entryPool.Dequeue();
                    entry.gameObject.SetActive(true);
                    // 순서 보장을 위해 형제 인덱스 조정이 필요할 수 있음
                    entry.transform.SetAsLastSibling(); 
                }
                else
                {
                    if (m_sessionEntryPrefab != null)
                    {
                        entry = Instantiate(m_sessionEntryPrefab, m_sessionListContent);
                    }
                }

                if (entry != null)
                {
                    entry.Initialize(session, JoinSession);
                    m_activeEntries.Add(entry);
                }
            }
        }
    }

    private void JoinSession(SessionInfo session)
    {
        if (NetworkManager.Instance != null)
        {
            m_isSwitchingSession = true; // 세션 전환 시작
            ShowLoadingPanel();
            NetworkManager.Instance.StartGameAsync(GameMode.Client, session.Name).Forget();
        }
    }
    #endregion
}
}

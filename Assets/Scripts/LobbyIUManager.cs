using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Fusion;
using DG.Tweening; // DOTween
using Cysharp.Threading.Tasks;
using TMPro;

public class LobbyIUManager : MonoBehaviour
{
    [Header("메인 메뉴 버튼")]
    [SerializeField] private Button m_matchingButton;    // 랜덤 매칭
    [SerializeField] private Button m_hostButton;        // 빠른 호스트
    [SerializeField] private Button m_roomListButton;    // 목록 열기
    [SerializeField] private Button m_createRoomButton;  // 생성 패널 열기

    [Header("패널")]
    [SerializeField] private GameObject m_mainPanel;
    [SerializeField] private GameObject m_roomListPanel;
    [SerializeField] private GameObject m_createRoomPanel;
    [SerializeField] private GameObject m_waitingRoomPanel; // 신규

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

    private void Start()
    {
        InitializeButtons();
        InitializeNickname();
        
        // 세션 업데이트 구독
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnSessionListUpdatedEvent += UpdateSessionList;
            NetworkManager.Instance.OnJoinedSessionEvent += ShowWaitingRoomPanel; // 입장 시 대기실 표시

            // 이미 연결된 상태라면 (씬 리로드 등) 대기실 표시
            if (NetworkManager.Instance.Runner != null && NetworkManager.Instance.Runner.IsRunning)
            {
                Debug.Log("[LobbyIUManager] Runner is already running. Showing Waiting Room.");
                ShowWaitingRoomPanel();
            }
            else
            {
                Debug.Log("[LobbyIUManager] Runner is NOT running. Joining Lobby.");
                // 업데이트를 받기 위해 로비 자동 접속
                NetworkManager.Instance.JoinLobbyAsync().Forget();
                // 초기 상태
                ShowMainPanel();
            }
        }
        else
        {
             Debug.LogError("[LobbyIUManager] NetworkManager Instance is NULL!");
             ShowMainPanel();
        }
    }

    private void OnDestroy()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnSessionListUpdatedEvent -= UpdateSessionList;
            NetworkManager.Instance.OnJoinedSessionEvent -= ShowWaitingRoomPanel;
        }
    }

    private void InitializeButtons()
    {
        // 메인 메뉴
        m_matchingButton?.onClick.AddListener(() => OnButtonClick(m_matchingButton, OnMatchClicked));
        m_hostButton?.onClick.AddListener(() => OnButtonClick(m_hostButton, OnHostClicked));
        m_roomListButton?.onClick.AddListener(() => OnButtonClick(m_roomListButton, OnRoomListClicked));
        m_createRoomButton?.onClick.AddListener(() => OnButtonClick(m_createRoomButton, OnCreateRoomClicked));

        // 서브 패널
        m_closeListButton?.onClick.AddListener(ShowMainPanel);
        m_confirmCreateButton?.onClick.AddListener(() => OnButtonClick(m_confirmCreateButton, OnConfirmCreate));
        m_cancelCreateButton?.onClick.AddListener(ShowMainPanel);
    }

    private void InitializeNickname()
    {
        if (NetworkManager.Instance != null)
        {
            // Load from PlayerPrefs
            string savedName = PlayerPrefs.GetString("PlayerNickname", "Player" + Random.Range(1000, 9999));
            NetworkManager.Instance.LocalNickname = savedName;

            if (m_nicknameInput != null)
            {
                m_nicknameInput.text = savedName;
                m_nicknameInput.onValueChanged.AddListener(OnNicknameChanged);
            }
        }
    }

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
    
    // 일반 버튼 애니메이션 래퍼
    private void OnButtonClick(Button button, System.Action action)
    {
        button.transform.DOPunchScale(Vector3.one * 0.1f, 0.2f, 10, 1)
            .OnComplete(() => action?.Invoke());
    }

    #region Button Actions

    private void OnMatchClicked()
    {
        Debug.Log("[LobbyUIManager] Matching...");
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.JoinRandomSession().Forget();
        }
    }

    private void OnHostClicked()
    {
        Debug.Log("[LobbyUIManager] Quick Hosting...");
        if (NetworkManager.Instance != null)
        {
            string quickName = "Host_" + Random.Range(1000, 9999);
            // 호스트 이름 속성 설정
            string hostName = NetworkManager.Instance.LocalNickname;
            var props = new Dictionary<string, SessionProperty>() { { "HostName", hostName } };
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
            NetworkManager.Instance.StartGameAsync(GameMode.Host, roomName, props).Forget();
        }
    }

    #endregion

    #region Panel Management

    private void ShowMainPanel()
    {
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
        Debug.Log("[LobbyIUManager] ShowWaitingRoomPanel Called.");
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
            Debug.LogError("[LobbyIUManager] Waiting Room Panel is NOT assigned!");
        }
    }

    private void AnimatePanel(GameObject panel)
    {
        if (panel != null)
        {
            panel.transform.localScale = Vector3.zero;
            panel.transform.DOScale(1f, 0.3f).SetEase(Ease.OutBack);
        }
    }

    #endregion

    #region Session List Logic

    private void UpdateSessionList(List<SessionInfo> sessions)
    {
        if (m_sessionListContent == null) return;

        // Clear existing
        foreach (Transform child in m_sessionListContent)
        {
            Destroy(child.gameObject);
        }

        // Populate
        foreach (var session in sessions)
        {
            if (session.IsVisible && session.IsOpen)
            {
                if (m_sessionEntryPrefab != null)
                {
                    var entry = Instantiate(m_sessionEntryPrefab, m_sessionListContent);
                    entry.Initialize(session, JoinSession);
                }
            }
        }
    }

    private void JoinSession(SessionInfo session)
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.StartGameAsync(GameMode.Client, session.Name).Forget();
        }
    }

    #endregion
}
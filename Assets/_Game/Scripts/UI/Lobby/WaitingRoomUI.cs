using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Fusion;
using TMPro;
using UnityEngine.Serialization;
using System.Linq;
using Cysharp.Threading.Tasks;

using GW_Devpirot.Network;
using GW_Devpirot.Player;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 대기실(Wait Room) UI를 관리하는 클래스입니다.
    /// 플레이어 입장/퇴장 목록을 표시하고, 호스트의 게임 시작 및 클라이언트의 방 나가기를 처리합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-02-11
    /// [마지막 수정 작성자]: Antigravity
    /// [수정 내용]: README 규칙에 따른 주석 및 리전 정리
    /// </summary>
public class WaitingRoomUI : MonoBehaviour
{
    // 필드 순서: Serialized Fields -> Private Fields -> Methods

    #region UI 참조 (Inspector)
    [Header("UI 참조")]
    [FormerlySerializedAs("m_roomNameText")]
    [SerializeField] private TextMeshProUGUI m_roomNameText;

    [FormerlySerializedAs("m_playerCountText")]
    [SerializeField] private TextMeshProUGUI m_playerCountText;

    [FormerlySerializedAs("m_playerListContent")]
    [SerializeField] private Transform m_playerListContent;

    [FormerlySerializedAs("m_playerItemPrefab")]
    [SerializeField] private TextMeshProUGUI m_playerItemPrefab; // 단순 텍스트 프리팹 (TMP)

    [FormerlySerializedAs("m_startGameButton")]
    [SerializeField] private Button m_startGameButton;

    [FormerlySerializedAs("m_leaveButton")]
    [SerializeField] private Button m_leaveButton;
    #endregion

    #region 내부 필드 (Private Fields)
    // 플레이어 UI 항목 캐싱 (Key: PlayerRef, Value: UI GameObject)
    private Dictionary<PlayerRef, GameObject> m_playerListEntries = new Dictionary<PlayerRef, GameObject>();
    
    // 현재 Runner 컨텍스트 캐싱 (멀티피어 환경 대응)
    private NetworkRunner m_currentRunner;

    // UI 자동 갱신을 위한 취소 토큰
    private System.Threading.CancellationTokenSource m_refreshCts;

    // [Optimization] NetworkPlayerInfo 검색 최적화를 위한 캐시
    // 매 프레임 FindObjectsByType을 호출하지 않고, 변경 시점에만 갱신하거나 주기적으로 갱신
    private Dictionary<PlayerRef, NetworkPlayerInfo> m_playerInfoCache = new Dictionary<PlayerRef, NetworkPlayerInfo>();
    #endregion



    #region 유니티 생명주기 (Unity Lifecycle)
    private void Start()
    {
        InitializeButtons();
        InitializeEvents();
    }

    private void OnEnable()
    {
        // UI 표시 시점 초기화
        UpdateUI();
        
        // 정적 이벤트 구독 (닉네임 변경 감지)
        NetworkPlayerInfo.OnNicknameChanged += OnNicknameChanged;
        
        // 주기적 갱신 시작 (UniTask Loop)
        StartRefreshLoop();
    }

    private void OnDisable()
    {
        // 정적 이벤트 구독 해제
        NetworkPlayerInfo.OnNicknameChanged -= OnNicknameChanged;
        
        // 갱신 루프 중지
        StopRefreshLoop();
    }

    private void OnDestroy()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoinedEvent -= OnPlayerJoined;
            NetworkManager.Instance.OnPlayerLeftEvent -= OnPlayerLeft;
        }
    }
    #endregion



    #region 초기화 (Initialization)
    private void InitializeButtons()
    {
        // 게임 시작 버튼
        if (m_startGameButton != null)
        {
            m_startGameButton.onClick.AddListener(OnStartGameClicked);
        }
        else
        {
            Debug.LogError("[WaitingRoomUI] 게임 시작 버튼이 할당되지 않았습니다!");
        }

        // 나가기 버튼
        if (m_leaveButton != null)
        {
            m_leaveButton.onClick.AddListener(OnLeaveClicked);
        }
    }

    private void InitializeEvents()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoinedEvent += OnPlayerJoined;
            NetworkManager.Instance.OnPlayerLeftEvent += OnPlayerLeft;
        }
    }
    #endregion



    #region 갱신 루프 (Update Loop - UniTask)
    /// <summary>
    /// UI 갱신 루프를 시작합니다. (InvokeRepeating 대체)
    /// </summary>
    private void StartRefreshLoop()
    {
        StopRefreshLoop();
        m_refreshCts = new System.Threading.CancellationTokenSource();
        RefreshLoopAsync(m_refreshCts.Token).Forget();
    }

    private void StopRefreshLoop()
    {
        if (m_refreshCts != null)
        {
            m_refreshCts.Cancel();
            m_refreshCts.Dispose();
            m_refreshCts = null;
        }
    }

    private async UniTaskVoid RefreshLoopAsync(System.Threading.CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            // 1초마다 갱신
            await UniTask.Delay(1000, cancellationToken: token);
            
            if (token.IsCancellationRequested) break;

            if (NetworkManager.Instance != null && NetworkManager.Instance.Runner != null)
            {
                // [Optimization] 정기적으로 PlayerInfo 캐시 갱신 (새로 들어온 플레이어 등)
                CachePlayerInfos();
                UpdatePlayerList(NetworkManager.Instance.Runner);
            }
        }
    }
    #endregion



    #region UI 로직 (UI Logic)
    /// <summary>
    /// UI 전체를 갱신합니다. (방 정보, 버튼 상태, 플레이어 목록)
    /// </summary>
    private void UpdateUI()
    {
        if (NetworkManager.Instance == null || NetworkManager.Instance.Runner == null) return;
        var runner = NetworkManager.Instance.Runner;

        // 방 이름 표시
        if (m_roomNameText != null) m_roomNameText.text = runner.SessionInfo?.Name ?? "Staging Room";
        
        // 호스트에게만 시작 버튼 표시
        if (m_startGameButton != null)
        {
            bool isHost = runner.IsServer;
            m_startGameButton.gameObject.SetActive(isHost);
        }

        CachePlayerInfos(); // UI 갱신 전 캐시 업데이트
        UpdatePlayerList(runner);
    }

    /// <summary>
    /// [기능]: 씬 내의 모든 NetworkPlayerInfo를 찾아 캐싱합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-19
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: FindObjectsByType 제거 및 정적 리스트(SpawnedInstances) 사용으로 최적화 (O(N) -> O(1))
    /// </summary>
    private void CachePlayerInfos()
    {
        m_playerInfoCache.Clear();
        // [Optimization] 정적 리스트 사용
        var allInfos = NetworkPlayerInfo.SpawnedInstances;
        
        foreach (var info in allInfos)
        {
            if (info != null && info.Object != null)
            {
                // Multi-Peer: 현재 실행 중인 Runner에 속한 객체만 캐싱
                if (m_currentRunner != null && info.Runner != m_currentRunner) continue;

                if (!m_playerInfoCache.ContainsKey(info.Object.InputAuthority))
                {
                    m_playerInfoCache.Add(info.Object.InputAuthority, info);
                }
            }
        }
    }

    /// <summary>
    /// 현재 접속 중인 플레이어 목록을 동기화합니다.
    /// </summary>
    private void UpdatePlayerList(NetworkRunner runner)
    {
        if (m_playerListContent == null || m_playerItemPrefab == null) return;

        m_currentRunner = runner;

        // 1. 나간 플레이어 제거
        // 딕셔너리 키(UI에 있는 플레이어) 중 현재 ActivePlayers에 없는 플레이어 식별
        var activePlayerSet = new HashSet<PlayerRef>(runner.ActivePlayers);
        var toRemove = m_playerListEntries.Keys.Where(p => !activePlayerSet.Contains(p)).ToList();

        foreach (var player in toRemove)
        {
            RemovePlayerFromList(player);
        }

        // 2. 새로운 플레이어 추가
        foreach (var player in runner.ActivePlayers)
        {
            AddPlayerToList(player);
        }
        
        // 3. 닉네임 텍스트 갱신
        RefreshPlayerNames();

        // 4. 인원 수 텍스트 갱신
        if (m_playerCountText != null) 
        {
            m_playerCountText.text = $"Players: {runner.ActivePlayers.Count()}/{runner.SessionInfo.MaxPlayers}";
        }
    }

    private void AddPlayerToList(PlayerRef player)
    {
        if (m_playerListEntries.ContainsKey(player)) return;

        if (m_playerItemPrefab != null && m_playerListContent != null)
        {
            var textObj = Instantiate(m_playerItemPrefab, m_playerListContent);
            GameObject entry = textObj.gameObject;
            
            m_playerListEntries.Add(player, entry);
            UpdateEntryText(player, entry);
        }
    }

    private void RemovePlayerFromList(PlayerRef player)
    {
        if (m_playerListEntries.TryGetValue(player, out GameObject entry))
        {
            if (entry != null) Destroy(entry);
            m_playerListEntries.Remove(player);
        }
    }

    private void OnNicknameChanged(NetworkPlayerInfo info)
    {
        // 닉네임 변경 이벤트 발생 시 즉시 갱신
        CachePlayerInfos(); // 변경된 정보 반영을 위해 캐시 갱신 (이름만 바뀌었어도 안전하게)
        RefreshPlayerNames();
    }

    public void RefreshPlayerNames()
    {
        if (m_currentRunner == null) return;

        foreach (var kvp in m_playerListEntries)
        {
            if (kvp.Value != null)
            {
                UpdateEntryText(kvp.Key, kvp.Value);
            }
        }
    }

    /// <summary>
    /// 특정 UI 항목의 텍스트(닉네임 등)를 갱신합니다.
    /// </summary>
    private void UpdateEntryText(PlayerRef player, GameObject entry)
    {
        var textObj = entry.GetComponent<TextMeshProUGUI>();
        if (textObj == null) return;

        string displayName = $"Player {player.PlayerId}";
        bool foundNickname = false;

        // 1. 로컬 플레이어 우선 확인 (PlayerPrefs/NetworkManager)
        if (m_currentRunner != null && player == m_currentRunner.LocalPlayer)
        {
            if (NetworkManager.Instance != null && 
                NetworkManager.Instance.Runner == m_currentRunner && 
                !string.IsNullOrEmpty(NetworkManager.Instance.LocalNickname))
            {
                displayName = NetworkManager.Instance.LocalNickname;
                foundNickname = true;
            }
        }

        // 2. 캐시된 NetworkPlayerInfo에서 검색 (이전 FindObjectsByType 대체)
        if (!foundNickname)
        {
            if (m_playerInfoCache.TryGetValue(player, out NetworkPlayerInfo info))
            {
                if (info != null && !string.IsNullOrEmpty(info.Nickname.ToString()))
                {
                    displayName = info.Nickname.ToString();
                    foundNickname = true;
                }
            }
        }
        
        // 텍스트 설정
        textObj.text = displayName;
        
        // 부가 정보 표시 (You / Host)
        if(m_currentRunner != null && player == m_currentRunner.LocalPlayer) {
             textObj.text += " (You)";
        }
        
        if (m_currentRunner != null && m_currentRunner.IsServer && player == m_currentRunner.LocalPlayer)
        {
             textObj.text += " [Host]";
        }
    }
    #endregion



    #region 이벤트 핸들러 (Event Handlers)
    private void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        // [Fix] Multi-Peer 환경 대응: 이벤트가 발생한 Runner가 현재 UI의 Runner인지 확인 필요할 수 있음
        // 하지만 UpdatePlayerList에서 m_currentRunner를 갱신하므로 일단 호출
        UpdatePlayerList(runner);
    }

    private void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        UpdatePlayerList(runner);
    }

    private void OnStartGameClicked()
    {
        Debug.Log("[WaitingRoomUI] 'Start Game' 버튼 클릭.");
        
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.LoadGameScene(1);
        }
        else
        {
            Debug.LogError("[WaitingRoomUI] NetworkManager 인스턴스를 찾을 수 없습니다!");
        }
    }

    private void OnLeaveClicked()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.Runner.Shutdown();
        }
    }
    #endregion
}
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Fusion;
using TMPro;
using UnityEngine.Serialization;
using System.Linq;

/// <summary>
/// 대기실(Waiting Room) UI를 관리하는 클래스입니다.
/// 참여자 목록 표시, 방 정보 갱신, 게임 시작 및 나가기 기능을 처리합니다.
/// </summary>
public class WaitingRoomUI : MonoBehaviour
{
    [Header("UI References")]
    [FormerlySerializedAs("m_roomNameText")]
    [SerializeField] private TextMeshProUGUI m_roomNameText;

    [FormerlySerializedAs("m_playerCountText")]
    [SerializeField] private TextMeshProUGUI m_playerCountText;

    [FormerlySerializedAs("m_playerListContent")]
    [SerializeField] private Transform m_playerListContent;

    [FormerlySerializedAs("m_playerItemPrefab")]
    [SerializeField] private TextMeshProUGUI m_playerItemPrefab; // 단순 텍스트 프리팹

    [FormerlySerializedAs("m_startGameButton")]
    [SerializeField] private Button m_startGameButton;

    [FormerlySerializedAs("m_leaveButton")]
    [SerializeField] private Button m_leaveButton;

    // 플레이어 목록 관리를 위한 딕셔너리 (InGameUIManager와 동일 방식)
    private Dictionary<PlayerRef, GameObject> m_playerListEntries = new Dictionary<PlayerRef, GameObject>();

    // [Fix] 현재 관리 중인 Runner 캐싱 (멀티피어 환경 대응)
    private NetworkRunner m_currentRunner;

    private void Start()
    {
        // 게임 시작 버튼 리스너
        if (m_startGameButton != null)
        {
            Debug.Log("[WaitingRoomUI] 게임 시작 버튼이 할당되었습니다. 리스너를 추가합니다.");
            m_startGameButton.onClick.AddListener(OnStartGameClicked);
            // 기본 활성 여부는 UpdateUI에서 처리
        }
        else
        {
            Debug.LogError("[WaitingRoomUI] Inspector에 Start Game Button이 할당되지 않았습니다!");
        }

        // 나가기 버튼 리스너
        if (m_leaveButton != null)
        {
            m_leaveButton.onClick.AddListener(OnLeaveClicked);
        }

        // NetworkManager 이벤트 구독
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoinedEvent += OnPlayerJoined;
            NetworkManager.Instance.OnPlayerLeftEvent += OnPlayerLeft;
        }
    }

    private void OnDestroy()
    {
        // 이벤트 구독 해제
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoinedEvent -= OnPlayerJoined;
            NetworkManager.Instance.OnPlayerLeftEvent -= OnPlayerLeft;
        }
    }

    private void OnEnable()
    {
        UpdateUI();
        NetworkPlayerInfo.OnNicknameChanged += OnNicknameChanged;
        // [Fix] 이벤트 누락 방지를 위한 주기적 갱신 (1초마다)
        InvokeRepeating(nameof(RefreshUI), 1f, 1f);
    }

    private void OnDisable()
    {
        NetworkPlayerInfo.OnNicknameChanged -= OnNicknameChanged;
        CancelInvoke(nameof(RefreshUI));
    }

    private void RefreshUI()
    {
        if (NetworkManager.Instance != null && NetworkManager.Instance.Runner != null)
        {
            // 주기적 갱신: 텍스트 정보만 새로고침 (Add/Remove는 이벤트로 처리됨)
            UpdatePlayerList(NetworkManager.Instance.Runner); // 필요하다면 동기화 체크
        }
    }

    private void OnNicknameChanged(NetworkPlayerInfo info)
    {
        // 최적화: 특정 플레이어의 항목만 갱신할 수도 있지만, 안전하게 전체 갱신 호출
        RefreshPlayerNames();
    }

    /// <summary>
    /// 목록 내 모든 플레이어의 닉네임을 최신화합니다.
    /// </summary>
    /// <summary>
    /// 목록 내 모든 플레이어의 닉네임을 최신화합니다.
    /// </summary>
    public void RefreshPlayerNames()
    {
        if (m_currentRunner == null) return;

        // 딕셔너리가 수정되는 것을 방지하기 위해 키 리스트를 별도로 순회하거나, 
        // 단순히 값만 변경하므로 foreach 가능
        foreach (var kvp in m_playerListEntries)
        {
            if (kvp.Value != null)
            {
                UpdateEntryText(kvp.Key, kvp.Value);
            }
        }
    }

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
            Debug.Log($"[WaitingRoomUI] UpdateUI - Start Button Active: {isHost} (IsServer: {runner.IsServer})");
        }

        UpdatePlayerList(runner);
    }

    /// <summary>
    /// 현재 접속 중인 플레이어 목록을 초기화합니다. (기존 목록 제거 후 재생성 방식 대신 동기화)
    /// </summary>
    private void UpdatePlayerList(NetworkRunner runner)
    {
        if (m_playerListContent == null || m_playerItemPrefab == null) return;

        m_currentRunner = runner; // [Fix] Runner 컨텍스트 저장

        // 1. 현재 UI에 있는데 실제로는 나간 플레이어 제거
        List<PlayerRef> toRemove = new List<PlayerRef>();
        foreach (var playerKey in m_playerListEntries.Keys)
        {
            bool isStillActive = false;
            foreach (var activePlayer in runner.ActivePlayers)
            {
                if (activePlayer == playerKey)
                {
                    isStillActive = true;
                    break;
                }
            }
            if (!isStillActive) toRemove.Add(playerKey);
        }

        foreach (var player in toRemove)
        {
            RemovePlayerFromList(player);
        }

        // 2. 접속 중인데 UI에 없는 플레이어 추가
        foreach (var player in runner.ActivePlayers)
        {
            AddPlayerToList(player);
        }
        
        // 3. 텍스트 갱신 (호스트 여부 등 변경 가능성)
        RefreshPlayerNames();

        if (m_playerCountText != null) m_playerCountText.text = $"Players: {runner.ActivePlayers.Count()}/{runner.SessionInfo.MaxPlayers}";
    }

    private void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        AddPlayerToList(player);
        if (m_playerCountText != null) m_playerCountText.text = $"Players: {runner.ActivePlayers.Count()}/{runner.SessionInfo.MaxPlayers}";
    }

    private void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        RemovePlayerFromList(player);
        if (m_playerCountText != null) m_playerCountText.text = $"Players: {runner.ActivePlayers.Count()}/{runner.SessionInfo.MaxPlayers}";
    }

    private void AddPlayerToList(PlayerRef player)
    {
        if (m_playerListEntries.ContainsKey(player)) return;

        if (m_playerItemPrefab != null && m_playerListContent != null)
        {
            // WaitingRoomUI는 Prefab이 TMP_Text 컴포넌트임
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
            Destroy(entry);
            m_playerListEntries.Remove(player);
        }
    }

    private void UpdateEntryText(PlayerRef player, GameObject entry)
    {
        // 텍스트 컴포넌트 가져오기 (WaitingRoomUI는 프리팹 자체가 TMP일 수 있고, GameObject일 수도 있음. 안전하게 Get)
        var textObj = entry.GetComponent<TextMeshProUGUI>();
        if (textObj == null) return;

        string displayName = $"Player {player.PlayerId}";
        bool foundNickname = false;

        // 1. 나 자신이라면 로컬 저장소 우선 확인 (단, Runner가 내 것인지 확인)
        // [Fix] Multi-Peer 환경에서 Singleton(NetworkManager.Instance)이 현재 Runner와 일치하는지 확인해야 함
        if (m_currentRunner != null && player == m_currentRunner.LocalPlayer)
        {
            if (NetworkManager.Instance != null && NetworkManager.Instance.Runner == m_currentRunner && !string.IsNullOrEmpty(NetworkManager.Instance.LocalNickname))
            {
                displayName = NetworkManager.Instance.LocalNickname;
                foundNickname = true;
            }
        }

        // 2. 닉네임을 못 찾았거나 다른 플레이어라면 네트워크 객체 검색
        if (!foundNickname)
        {
            if (m_currentRunner != null)
            {
                // 현재 씬의 캐릭터 데이터(NetworkPlayerInfo) 검색
                // 로비에는 캐릭터(Avatar)가 없으므로 NetworkPlayerInfo를 참조해야 함
                NetworkPlayerInfo[] infos = FindObjectsByType<NetworkPlayerInfo>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                int matchCount = 0;
                foreach (var info in infos)
                {
                    // [Fix] 반드시 현재 Runner에 속한 객체만 필터링해야 함 (멀티피어 대응)
                    if (info.Runner == m_currentRunner && info.Object != null && info.Object.InputAuthority == player)
                    {
                        matchCount++;
                        if (!string.IsNullOrEmpty(info.Nickname.ToString()))
                        {
                            displayName = info.Nickname.ToString();
                            foundNickname = true;
                            // Debug.Log($"[WaitingRoomUI] Resolved Nickname '{displayName}' for Player {player.PlayerId}");
                        }
                        else 
                        {
                            // Debug.LogWarning($"[WaitingRoomUI] Info found for Player {player.PlayerId} but Nickname is EMPTY.");
                        }
                        break;
                    }
                }
            }
        }
        
        // Debug fallback
        if (!foundNickname)
        {
             // Debug.Log($"[WaitingRoomUI] Failed to resolve nickname for Player {player.PlayerId}.");
        }

        textObj.text = displayName;
        
        if(m_currentRunner != null && player == m_currentRunner.LocalPlayer) {
             textObj.text += " (You)";
        }
        
        // 호스트 표시
        if (m_currentRunner != null && m_currentRunner.IsServer && player == m_currentRunner.LocalPlayer)
        {
             textObj.text += " [Host]";
        }
    }

    private void OnStartGameClicked()
    {
        Debug.Log("[WaitingRoomUI] 'Start Game' 버튼이 클릭되었습니다!");
        
        // NetworkManager를 통해 게임 씬(Build Index 1 가정) 로딩
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.LoadGameScene(1);
        }
        else
        {
            Debug.LogError("[WaitingRoomUI] NetworkManager Instance를 찾을 수 없습니다!");
        }
    }

    private void OnLeaveClicked()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.Runner.Shutdown();
        }
    }
}
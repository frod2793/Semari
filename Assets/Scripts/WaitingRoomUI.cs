using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Fusion;
using TMPro;

public class WaitingRoomUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TextMeshProUGUI m_roomNameText;
    [SerializeField] private TextMeshProUGUI m_playerCountText;
    [SerializeField] private Transform m_playerListContent;
    [SerializeField] private TextMeshProUGUI m_playerItemPrefab; // 단순 텍스트 프리팹
    [SerializeField] private Button m_startGameButton;
    [SerializeField] private Button m_leaveButton;

    private void Start()
    {
        if (m_startGameButton != null)
        {
            Debug.Log("[WaitingRoomUI] Start Game Button Assigned. Adding Listener.");
            m_startGameButton.onClick.AddListener(OnStartGameClicked);
            // Default visibility is handled by UpdateUI called by OnEnable or events
        }
        else
        {
            Debug.LogError("[WaitingRoomUI] Start Game Button is NOT assigned in Inspector!");
        }

        if (m_leaveButton != null)
        {
            m_leaveButton.onClick.AddListener(OnLeaveClicked);
        }

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoinedEvent += OnPlayerJoined;
            NetworkManager.Instance.OnPlayerLeftEvent += OnPlayerLeft;
        }
    }

    private void OnDestroy()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoinedEvent -= OnPlayerJoined;
            NetworkManager.Instance.OnPlayerLeftEvent -= OnPlayerLeft;
        }
    }

    private void OnEnable()
    {
        UpdateUI();
    }

    private void UpdateUI()
    {
        if (NetworkManager.Instance == null || NetworkManager.Instance.Runner == null) return;
        var runner = NetworkManager.Instance.Runner;

        if (m_roomNameText != null) m_roomNameText.text = runner.SessionInfo?.Name ?? "Staging Room";
        
        // Show Start Button for Host
        if (m_startGameButton != null)
        {
            bool isHost = runner.IsServer;
            m_startGameButton.gameObject.SetActive(isHost);
            Debug.Log($"[WaitingRoomUI] UpdateUI - Start Button Active: {isHost} (IsServer: {runner.IsServer})");
        }

        UpdatePlayerList(runner);
    }

    private void UpdatePlayerList(NetworkRunner runner)
    {
        if (m_playerListContent == null || m_playerItemPrefab == null) return;

        // Clear
        foreach (Transform child in m_playerListContent) Destroy(child.gameObject);

        // Populate
        int count = 0;
        foreach (var player in runner.ActivePlayers)
        {
            var textObj = Instantiate(m_playerItemPrefab, m_playerListContent);
            textObj.text = $"Player {player.PlayerId}";
            if(player == runner.LocalPlayer) textObj.text += " (You)";
            
            // Host Check (Simple)
            if(runner.IsServer && player == runner.LocalPlayer) textObj.text += " [Host]";
            
            count++;
        }

        if (m_playerCountText != null) m_playerCountText.text = $"Players: {count}/{runner.SessionInfo.MaxPlayers}";
    }

    private void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        UpdateUI();
    }

    private void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        UpdateUI();
    }

    private void OnStartGameClicked()
    {
        Debug.Log("[WaitingRoomUI] 'Start Game' Button Clicked!");
        
        // NetworkManager를 통해 게임 씬(Build Index 1 가정) 로딩
        if (NetworkManager.Instance != null)
        {
            // Note: Assuming Scene Index 1 is the 'Game' scene.
            NetworkManager.Instance.LoadGameScene(1);
        }
        else
        {
            Debug.LogError("[WaitingRoomUI] NetworkManager Instance is missing!");
        }
    }

    private void OnLeaveClicked()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.Runner.Shutdown();
            // Go back to Lobby UI?? Manager handles shutdown callback usually.
        }
    }
}
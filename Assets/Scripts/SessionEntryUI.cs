using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SessionEntryUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI m_sessionNameText;
    [SerializeField] private TextMeshProUGUI m_hostNameText; // Added
    [SerializeField] private TextMeshProUGUI m_playerCountText;
    [SerializeField] private Button m_joinButton;

    private SessionInfo m_sessionInfo;

    public void Initialize(SessionInfo session, System.Action<SessionInfo> onJoin)
    {
        m_sessionInfo = session;

        if (m_sessionNameText != null) m_sessionNameText.text = session.Name;
        
        if (m_hostNameText != null)
        {
            if (session.Properties != null && session.Properties.TryGetValue("HostName", out var hostName))
            {
                m_hostNameText.text = hostName;
            }
            else
            {
                m_hostNameText.text = "Unknown";
            }
        }

        if (m_playerCountText != null) m_playerCountText.text = $"{session.PlayerCount}/{session.MaxPlayers}";

        if (m_joinButton != null)
        {
            m_joinButton.onClick.RemoveAllListeners();
            m_joinButton.onClick.AddListener(() => onJoin?.Invoke(m_sessionInfo));
        }
    }
}
using Fusion;
using GW_Devpirot.Network;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 세션 목록의 개별 방 정보를 표시하고 입장 버튼 기능을 제공하는 UI 클래스입니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-02-11
    /// [수정 내용]: README 규칙에 따른 주석 업데이트
    /// </summary>
public class SessionEntryUI : MonoBehaviour
{
    #region UI 참조 (Inspector)
    [SerializeField] private TextMeshProUGUI m_sessionNameText;
    [SerializeField] private TextMeshProUGUI m_hostNameText; // Added
    [SerializeField] private TextMeshProUGUI m_playerCountText;
    [SerializeField] private Button m_joinButton;
    #endregion

    #region 내부 필드 (Private Fields)
    private SessionInfo m_sessionInfo;
    #endregion

    #region 공개 메서드 (Public Methods)
    public void Initialize(SessionInfo session, System.Action<SessionInfo> onJoin)
    {
        m_sessionInfo = session;

        if (m_sessionNameText != null)
        {
            bool isLocked = session.Properties != null
                && session.Properties.TryGetValue(RoomSessionPropertyKeys.IsLocked, out SessionProperty lockedProperty)
                && (int)lockedProperty == 1;
            m_sessionNameText.text = isLocked ? $"🔒 {session.Name}" : session.Name;
        }
        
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
    #endregion
}
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Fusion;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 서버 세션 목록을 표시하고 참가 명령을 전달하는 뷰 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class RoomListPanelView : LobbySubViewBase
    {
        [Header("방 목록 UI 요소")]
        [SerializeField] private Transform m_sessionListContent;
        [SerializeField] private SessionEntryUI m_sessionEntryPrefab;
        [SerializeField] private Button m_closeListButton;

        private Queue<SessionEntryUI> m_entryPool = new Queue<SessionEntryUI>();
        private List<SessionEntryUI> m_activeEntries = new List<SessionEntryUI>();

        protected override void BindEvents()
        {
            if (m_closeListButton != null) 
                m_closeListButton.onClick.AddListener(() => 
                    OnButtonClick(m_closeListButton, () => m_viewModel.ChangePanel(LobbyPanelType.Main)));

            m_viewModel.OnSessionListUpdated += UpdateSessionListUI;
            
            // 초기 리스트가 있다면 갱신
            if (m_viewModel.CurrentSessionList != null)
                UpdateSessionListUI(m_viewModel.CurrentSessionList);
        }

        protected override void UnbindEvents()
        {
            if (m_viewModel != null)
                m_viewModel.OnSessionListUpdated -= UpdateSessionListUI;
        }

        private void UpdateSessionListUI(List<SessionInfo> sessions)
        {
            if (m_sessionListContent == null) return;

            foreach (var entry in m_activeEntries)
            {
                if (entry != null)
                {
                    entry.gameObject.SetActive(false);
                    m_entryPool.Enqueue(entry);
                }
            }
            m_activeEntries.Clear();

            if (sessions == null) return;

            foreach (var session in sessions)
            {
                if (session.IsVisible && session.IsOpen)
                {
                    SessionEntryUI entry = null;

                    if (m_entryPool.Count > 0)
                    {
                        entry = m_entryPool.Dequeue();
                        if (entry != null)
                        {
                            entry.gameObject.SetActive(true);
                            entry.transform.SetAsLastSibling();
                        }
                    }
                    else if (m_sessionEntryPrefab != null)
                    {
                        entry = Instantiate(m_sessionEntryPrefab, m_sessionListContent);
                    }

                    if (entry != null)
                    {
                        entry.Initialize(session, (s) => m_viewModel.JoinSession(s));
                        m_activeEntries.Add(entry);
                    }
                }
            }
        }
    }
}
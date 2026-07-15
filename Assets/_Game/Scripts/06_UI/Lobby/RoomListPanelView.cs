using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Fusion;
using GW_Devpirot.Network;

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
                if (session.IsVisible
                    && session.IsOpen
                    && session.PlayerCount < session.MaxPlayers
                    && IsWaitingRoom(session))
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

        /// <summary>
        /// [기능]: 방 목록에 대기 중인 세션만 표시하도록 공개 방 진행 상태를 검사합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 진행 중인 게임이 일반 대기방으로 표시되는 문제를 방지했습니다.
        /// </summary>
        private static bool IsWaitingRoom(SessionInfo session)
        {
            if (session.Properties == null
                || !session.Properties.TryGetValue(RoomSessionPropertyKeys.RoomPhase, out SessionProperty phaseProperty))
            {
                return false;
            }

            return (int)phaseProperty == (int)RoomPhase.Waiting;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Fusion;
using TMPro;
using System.Linq;
using VContainer;
using Cysharp.Threading.Tasks;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 방 대기실(Room Waiting) UI를 관리하는 뷰(View) 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class RoomWaitingPanelView : LobbySubViewBase
    {
        #region UI 참조 (Inspector)
        [Header("UI 참조")]
        [SerializeField] private TextMeshProUGUI m_roomNameText;
        [SerializeField] private TextMeshProUGUI m_playerCountText;
        [SerializeField] private Transform m_playerListContent;
        [SerializeField] private TextMeshProUGUI m_playerItemPrefab;
        [SerializeField] private Button m_startGameButton;
        [SerializeField] private Button m_leaveButton;
        #endregion

        #region 내부 변수
        private RoomWaitingPanelViewModel m_waitingPanelViewModel;
        private Dictionary<PlayerRef, GameObject> m_playerListEntries = new Dictionary<PlayerRef, GameObject>();
        #endregion

        #region 초기화 (DI)
        /// <summary>
        /// [기능]: VContainer로부터 전용 뷰모델을 주입받습니다.
        /// </summary>
        [Inject]
        public void Construct(RoomWaitingPanelViewModel viewModel)
        {
            m_waitingPanelViewModel = viewModel;
            Debug.Log("[RoomWaitingPanelView] 전용 ViewModel 주입 완료");
        }

        public override void Initialize(LobbyViewModel viewModel)
        {
            base.Initialize(viewModel);
        }

        protected override void BindEvents()
        {
            if (m_waitingPanelViewModel != null)
            {
                m_waitingPanelViewModel.OnRoomDataUpdated += UpdateRoomInfo;
                m_waitingPanelViewModel.OnPlayerItemUpdated += UpdatePlayerEntry;
                m_waitingPanelViewModel.OnPlayerListUpdated += CleanMissingPlayers;
                
                m_waitingPanelViewModel.StartViewModelLoop();
                m_waitingPanelViewModel.UpdateRoomState();
            }

            if (m_startGameButton != null)
            {
                m_startGameButton.onClick.AddListener(() => m_waitingPanelViewModel?.RequestStartGame());
            }

            if (m_leaveButton != null)
            {
                m_leaveButton.onClick.AddListener(() => m_waitingPanelViewModel?.RequestLeaveRoom());
            }
        }

        protected override void UnbindEvents()
        {
            if (m_waitingPanelViewModel != null)
            {
                m_waitingPanelViewModel.OnRoomDataUpdated -= UpdateRoomInfo;
                m_waitingPanelViewModel.OnPlayerItemUpdated -= UpdatePlayerEntry;
                m_waitingPanelViewModel.OnPlayerListUpdated -= CleanMissingPlayers;
                
                m_waitingPanelViewModel.StopViewModelLoop();
            }
        }
        #endregion

        #region 뷰 업데이트 로직
        /// <summary>
        /// [기능]: 방 이름과 플레이어 상태를 업데이트합니다.
        /// </summary>
        private void UpdateRoomInfo(string roomName, string playerCount, bool isHost)
        {
            if (m_roomNameText != null) m_roomNameText.text = roomName;
            if (m_playerCountText != null) m_playerCountText.text = playerCount;
            if (m_playerListContent != null) m_playerListContent.gameObject.SetActive(true);
            if (m_startGameButton != null) m_startGameButton.gameObject.SetActive(isHost);
        }

        private void UpdatePlayerEntry(PlayerRef player, string displayName, bool isLocal)
        {
            if (!m_playerListEntries.TryGetValue(player, out GameObject entry))
            {
                if (m_playerItemPrefab != null && m_playerListContent != null)
                {
                    entry = Instantiate(m_playerItemPrefab.gameObject, m_playerListContent);
                    if (entry != null)
                    {
                        entry.SetActive(true);
                        m_playerListEntries.Add(player, entry);
                    }
                }
            }

            if (entry != null)
            {
                var textObj = entry.GetComponent<TextMeshProUGUI>();
                if (textObj != null)
                {
                    textObj.text = isLocal ? $"{displayName} (You)" : displayName;
                }
            }
        }

        private void CleanMissingPlayers(List<PlayerRef> activePlayers)
        {
            var activeSet = new HashSet<PlayerRef>(activePlayers);
            var toRemove = m_playerListEntries.Keys.Where(p => !activeSet.Contains(p)).ToList();

            foreach (var player in toRemove)
            {
                if (m_playerListEntries.TryGetValue(player, out GameObject entry))
                {
                    if (entry != null) Destroy(entry);
                    m_playerListEntries.Remove(player);
                }
            }
        }
        #endregion
    }
}

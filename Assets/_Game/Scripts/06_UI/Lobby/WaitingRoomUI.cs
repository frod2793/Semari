using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Fusion;
using TMPro;
using System.Linq;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 대기실 UI의 시각화 및 사용자 입력을 관리하는 뷰(View) 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class WaitingRoomUI : MonoBehaviour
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
        private WaitingRoomViewModel m_viewModel;
        private Dictionary<PlayerRef, GameObject> m_playerListEntries = new Dictionary<PlayerRef, GameObject>();
        #endregion

        #region 초기화 (DI)
        /// <summary>
        /// [기능]: VContainer로부터 의존성을 주입받습니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public void Construct(WaitingRoomViewModel viewModel)
        {
            m_viewModel = viewModel;
            Debug.Log("[WaitingRoomUI] ViewModel 주입 완료");
        }

        /// <summary>
        /// [기능]: UI 초기 설정 및 버튼 리스너를 등록합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Start()
        {
            InitializeButtons();
        }

        /// <summary>
        /// [기능]: 뷰가 활성화될 때 뷰모델 이벤트를 구독하고 갱신 루프를 시작합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnEnable()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnRoomDataUpdated += UpdateRoomInfo;
                m_viewModel.OnPlayerItemUpdated += UpdatePlayerEntry;
                m_viewModel.OnPlayerListUpdated += CleanMissingPlayers;
                
                m_viewModel.StartViewModelLoop();
                m_viewModel.UpdateRoomState(); // 최초 갱신
            }
        }

        /// <summary>
        /// [기능]: 뷰가 비활성화될 때 뷰모델 이벤트 구독을 해제하고 루프를 정지합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDisable()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnRoomDataUpdated -= UpdateRoomInfo;
                m_viewModel.OnPlayerItemUpdated -= UpdatePlayerEntry;
                m_viewModel.OnPlayerListUpdated -= CleanMissingPlayers;
                
                m_viewModel.StopViewModelLoop();
            }
        }
        #endregion

        #region 버튼 핸들러
        /// <summary>
        /// [기능]: 게임 시작 및 나가기 버튼의 클릭 이벤트를 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void InitializeButtons()
        {
            if (m_startGameButton != null)
            {
                m_startGameButton.onClick.AddListener(() =>
                {
                    if (m_viewModel != null)
                    {
                        m_viewModel.RequestStartGame();
                    }
                });
            }

            if (m_leaveButton != null)
            {
                m_leaveButton.onClick.AddListener(() =>
                {
                    if (m_viewModel != null)
                    {
                        m_viewModel.RequestLeaveRoom();
                    }
                });
            }
        }
        #endregion

        #region 뷰 업데이트 로직
        /// <summary>
        /// [기능]: 방 이름과 플레이어 인원수 텍스트를 업데이트합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateRoomInfo(string roomName, string playerCount, bool isHost)
        {
            if (m_roomNameText != null)
            {
                m_roomNameText.text = roomName;
            }

            if (m_playerCountText != null)
            {
                m_playerCountText.text = playerCount;
            }

            if (m_startGameButton != null)
            {
                m_startGameButton.gameObject.SetActive(isHost);
            }
        }

        /// <summary>
        /// [기능]: 개별 플레이어 리스트 항목을 생성하거나 기존 항목의 정보를 업데이트합니다.
        /// [작성자]: 윤승종
        /// </summary>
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
                        Debug.Log($"[WaitingRoomUI] 플레이어 항목 신규 생성: {displayName} (ID: {player.PlayerId})");
                    }
                }
            }
            else
            {
                Debug.Log($"[WaitingRoomUI] 기존 플레이어 항목 갱신: {displayName} (ID: {player.PlayerId})");
            }

            if (entry != null)
            {
                var textObj = entry.GetComponent<TextMeshProUGUI>();
                if (textObj != null)
                {
                    string finalName = displayName;
                    if (isLocal)
                    {
                        finalName += " (You)";
                    }
                    textObj.text = finalName;
                }
            }
        }

        /// <summary>
        /// [기능]: 현재 네트워크 명단에 없는 플레이어의 UI 항목을 제거합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void CleanMissingPlayers(List<PlayerRef> activePlayers)
        {
            var activeSet = new HashSet<PlayerRef>(activePlayers);
            var toRemove = m_playerListEntries.Keys.Where(p => !activeSet.Contains(p)).ToList();

            foreach (var player in toRemove)
            {
                if (m_playerListEntries.TryGetValue(player, out GameObject entry))
                {
                    if (entry != null)
                    {
                        Destroy(entry);
                    }
                    m_playerListEntries.Remove(player);
                }
            }
        }
        #endregion
    }
}

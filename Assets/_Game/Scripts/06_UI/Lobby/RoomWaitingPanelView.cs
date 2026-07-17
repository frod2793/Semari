using System.Collections.Generic;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 대기실 상태를 표시하고 준비, 시작 및 퇴장 입력을 ViewModel에 전달합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class RoomWaitingPanelView : LobbySubViewBase
    {
        #region UI 참조 (Inspector)

        [Header("UI 참조")]
        [SerializeField] private TextMeshProUGUI m_roomNameText;
        [SerializeField] private TextMeshProUGUI m_playerCountText;
        [SerializeField] private Transform m_playerListContent;
        [SerializeField] private PlayerWaitingCardView m_playerCardPrefab;
        [SerializeField] private Button m_readyButton;
        [SerializeField] private TextMeshProUGUI m_readyButtonText;
        [SerializeField] private Button m_startGameButton;
        [SerializeField] private Button m_leaveButton;

        #endregion

        #region 내부 필드 (Private Fields)

        private static readonly Color[] s_PlayerAccentColors =
        {
            new Color(0.93f, 0.28f, 0.42f, 1f),
            new Color(1f, 0.85f, 0.20f, 1f),
            new Color(0.45f, 0.75f, 0.28f, 1f),
            new Color(0.35f, 0.58f, 0.85f, 1f)
        };

        private readonly Dictionary<PlayerRef, PlayerWaitingCardView> m_playerListEntries =
            new Dictionary<PlayerRef, PlayerWaitingCardView>();
        private readonly List<PlayerWaitingCardView> m_playerCardSlots = new List<PlayerWaitingCardView>();
        private readonly HashSet<PlayerRef> m_activePlayerSet = new HashSet<PlayerRef>();
        private readonly List<PlayerRef> m_playersToRemove = new List<PlayerRef>();
        private RoomWaitingPanelViewModel m_waitingPanelViewModel;

        #endregion

        #region 초기화 (Initialization)

        /// <summary>
        /// [기능]: VContainer로부터 대기실 ViewModel을 주입받습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비 상태 UI를 포함한 ViewModel 바인딩을 유지합니다.
        /// </summary>
        [Inject]
        public void Construct(RoomWaitingPanelViewModel viewModel)
        {
            m_waitingPanelViewModel = viewModel;
            Debug.Log("[RoomWaitingPanelView] 대기실 ViewModel 주입을 완료했습니다.");
        }

        /// <summary>
        /// [기능]: 공통 로비 ViewModel을 기반 View에 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 기존 초기화 흐름을 유지했습니다.
        /// </summary>
        public override void Initialize(LobbyViewModel viewModel)
        {
            base.Initialize(viewModel);
        }

        #endregion

        #region 이벤트 바인딩 (Event Binding)

        /// <summary>
        /// [기능]: ViewModel 상태 이벤트와 버튼 입력 이벤트를 구독합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비 버튼 입력과 시작 가능 상태 바인딩을 추가했습니다.
        /// </summary>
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

            if (m_readyButton != null)
            {
                m_readyButton.onClick.AddListener(func_OnReadyButtonClick);
            }

            if (m_startGameButton != null)
            {
                m_startGameButton.onClick.AddListener(func_OnStartGameButtonClick);
            }

            if (m_leaveButton != null)
            {
                m_leaveButton.onClick.AddListener(func_OnLeaveButtonClick);
            }
        }

        /// <summary>
        /// [기능]: ViewModel 상태 이벤트와 버튼 입력 이벤트를 구독 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 모든 런타임 버튼 리스너를 대칭적으로 제거합니다.
        /// </summary>
        protected override void UnbindEvents()
        {
            if (m_waitingPanelViewModel != null)
            {
                m_waitingPanelViewModel.OnRoomDataUpdated -= UpdateRoomInfo;
                m_waitingPanelViewModel.OnPlayerItemUpdated -= UpdatePlayerEntry;
                m_waitingPanelViewModel.OnPlayerListUpdated -= CleanMissingPlayers;
                m_waitingPanelViewModel.StopViewModelLoop();
            }

            if (m_readyButton != null)
            {
                m_readyButton.onClick.RemoveListener(func_OnReadyButtonClick);
            }

            if (m_startGameButton != null)
            {
                m_startGameButton.onClick.RemoveListener(func_OnStartGameButtonClick);
            }

            if (m_leaveButton != null)
            {
                m_leaveButton.onClick.RemoveListener(func_OnLeaveButtonClick);
            }
        }

        #endregion

        #region UI 이벤트 콜백 (UI Event Callbacks)

        /// <summary>
        /// [기능]: 준비 버튼 입력을 ViewModel 명령으로 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비 토글 명령을 추가했습니다.
        /// </summary>
        public void func_OnReadyButtonClick()
        {
            if (m_waitingPanelViewModel != null)
            {
                m_waitingPanelViewModel.RequestToggleReady();
            }
        }

        /// <summary>
        /// [기능]: 게임 시작 버튼 입력을 ViewModel 명령으로 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 전원 준비 검증 명령으로 연결했습니다.
        /// </summary>
        public void func_OnStartGameButtonClick()
        {
            if (m_waitingPanelViewModel != null)
            {
                m_waitingPanelViewModel.RequestStartGame();
            }
        }

        /// <summary>
        /// [기능]: 퇴장 버튼 입력을 ViewModel의 안전한 세션 종료 명령으로 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 직접 Runner 종료 대신 로비 복귀 명령으로 연결했습니다.
        /// </summary>
        public void func_OnLeaveButtonClick()
        {
            if (m_waitingPanelViewModel != null)
            {
                m_waitingPanelViewModel.RequestLeaveRoom();
            }
        }

        #endregion

        #region 뷰 갱신 (View Updates)

        /// <summary>
        /// [기능]: 방 이름, 인원수, 호스트 여부 및 게임 시작 가능 상태를 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 시작 버튼 상호작용 가능 상태를 전원 준비 조건에 연결했습니다.
        /// </summary>
        private void UpdateRoomInfo(string roomName, string playerCount, int maxPlayers, bool isHost, bool canStart)
        {
            if (m_roomNameText != null)
            {
                m_roomNameText.text = roomName;
            }

            if (m_playerCountText != null)
            {
                m_playerCountText.text = playerCount;
            }

            if (m_playerListContent != null)
            {
                m_playerListContent.gameObject.SetActive(true);
                EnsureCardSlotCount(maxPlayers);
            }

            if (m_startGameButton != null)
            {
                m_startGameButton.gameObject.SetActive(isHost);
                m_startGameButton.interactable = canStart;
            }
        }

        /// <summary>
        /// [기능]: 플레이어별 닉네임, 로컬 여부 및 준비 상태를 목록 항목에 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비 표시와 로컬 준비 버튼 문구를 추가했습니다.
        /// </summary>
        private void UpdatePlayerEntry(PlayerRef player, string displayName, bool isLocal, bool isReady)
        {
            if (!m_playerListEntries.TryGetValue(player, out PlayerWaitingCardView entry))
            {
                entry = CreatePlayerEntry(player);
            }

            if (entry != null)
            {
                int slotIndex = m_playerCardSlots.IndexOf(entry);
                Color accentColor = s_PlayerAccentColors[slotIndex % s_PlayerAccentColors.Length];
                entry.Apply(displayName, isLocal, isReady, accentColor);
            }

            if (isLocal && m_readyButtonText != null)
            {
                m_readyButtonText.text = isReady ? "준비 취소" : "준비";
            }
        }

        /// <summary>
        /// [기능]: 활성 플레이어 목록에 없는 UI 항목을 할당 재사용 컬렉션으로 제거합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: LINQ 및 반복 중 컬렉션 변경을 제거했습니다.
        /// </summary>
        private void CleanMissingPlayers(List<PlayerRef> activePlayers)
        {
            m_activePlayerSet.Clear();
            for (int index = 0; index < activePlayers.Count; index++)
            {
                m_activePlayerSet.Add(activePlayers[index]);
            }

            m_playersToRemove.Clear();
            foreach (KeyValuePair<PlayerRef, PlayerWaitingCardView> pair in m_playerListEntries)
            {
                if (!m_activePlayerSet.Contains(pair.Key))
                {
                    m_playersToRemove.Add(pair.Key);
                }
            }

            for (int index = 0; index < m_playersToRemove.Count; index++)
            {
                PlayerRef player = m_playersToRemove[index];
                if (m_playerListEntries.TryGetValue(player, out PlayerWaitingCardView entry) && entry != null)
                {
                    entry.SetEmpty();
                }

                m_playerListEntries.Remove(player);
            }
        }

        /// <summary>
        /// [기능]: 플레이어 목록 프리팹을 복제하고 PlayerRef 캐시에 등록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 목록 항목 생성 책임을 별도 메서드로 분리했습니다.
        /// </summary>
        private PlayerWaitingCardView CreatePlayerEntry(PlayerRef player)
        {
            if (m_playerCardPrefab == null || m_playerListContent == null)
            {
                return null;
            }

            PlayerWaitingCardView entry = FindAvailableCardSlot();
            if (entry == null)
            {
                entry = Instantiate(m_playerCardPrefab, m_playerListContent);
                m_playerCardSlots.Add(entry);
            }

            if (entry != null)
            {
                entry.gameObject.SetActive(true);
                m_playerListEntries.Add(player, entry);
            }

            return entry;
        }

        /// <summary>
        /// [기능]: 방 최대 인원만큼 빈 플레이어 카드 슬롯을 준비합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="maxPlayers">현재 방의 최대 참가 인원입니다.</param>
        private void EnsureCardSlotCount(int maxPlayers)
        {
            if (m_playerCardPrefab == null || m_playerListContent == null)
            {
                return;
            }

            int requiredSlotCount = Mathf.Clamp(maxPlayers, 0, 8);
            while (m_playerCardSlots.Count < requiredSlotCount)
            {
                PlayerWaitingCardView card = Instantiate(m_playerCardPrefab, m_playerListContent);
                card.gameObject.SetActive(true);
                card.SetEmpty();
                card.SetAccentColor(s_PlayerAccentColors[m_playerCardSlots.Count % s_PlayerAccentColors.Length]);
                m_playerCardSlots.Add(card);
            }
        }

        /// <summary>
        /// [기능]: 아직 플레이어에게 할당되지 않은 첫 번째 카드 슬롯을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <returns>사용 가능한 카드 슬롯 또는 null입니다.</returns>
        private PlayerWaitingCardView FindAvailableCardSlot()
        {
            for (int slotIndex = 0; slotIndex < m_playerCardSlots.Count; slotIndex++)
            {
                PlayerWaitingCardView candidate = m_playerCardSlots[slotIndex];
                if (!m_playerListEntries.ContainsValue(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        #endregion
    }
}

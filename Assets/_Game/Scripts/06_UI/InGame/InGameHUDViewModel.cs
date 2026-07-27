using System;
using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Managers;
using GW_Devpirot.Minimap;
using GW_Devpirot.Network;
using GW_Devpirot.Player;
using GW_Devpirot.Projectiles;
using GW_Devpirot.Props;
using UnityEngine;
using VContainer.Unity;
using GW_Devpirot.Systems;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 최근 이모지 피드 View가 표시할 플레이어 번호와 최대 3개의 Sprite 상태입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public struct EmojiFeedEntryViewState
    {
        public int PlayerRawId;
        public Sprite FirstEmojiIcon;
        public Sprite SecondEmojiIcon;
        public Sprite ThirdEmojiIcon;
        public int EmojiCount;
    }

    /// <summary>
    /// [기능]: 인게임 HUD에 필요한 네트워크 상태를 View 친화적 상태로 가공합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class InGameHUDViewModel : ITickable, IDisposable
    {
        #region 상수
        private const int k_MaxMinimapMarkers = 8;
        private const int k_MaxEmojiFeedEntries = 3;
        private const int k_MaxEmojiIconsPerPlayer = 3;
        private const float k_UpdateInterval = 0.1f;
        private const float k_EmojiAggregationInterval = 1.0f;
        #endregion

        #region 이벤트
        public event Action<string> OnClueChanged;
        public event Action<string> OnWalletChanged;
        public event Action<BagCapacityHudState> OnBagChanged;
        public event Action<string, bool> OnClockChanged;
        public event Action<MinimapExitMarkerDTO> OnExitMarkerChanged;
        public event Action<EmojiFeedEntryViewState[], int> OnEmojiFeedChanged;
        public event Action<int, float, float> OnEmojiMapWorldChanged;
        public event Action<MinimapMarkerDTO[], int, MinimapFrameDTO> OnMinimapFrameChanged;
        #endregion

        #region 내부 필드
        private readonly NetworkManager m_networkManager;
        private readonly GameManager m_gameManager;
        private readonly MissionViewModel m_missionViewModel;
        private readonly InGameClockLogic m_clockLogic;
        private readonly IBagCapacityPolicy m_bagCapacityPolicy;
        private readonly IMinimapWorldStateSource m_minimapWorldStateSource;
        private readonly MinimapMarkerDTO[] m_markerBuffer = new MinimapMarkerDTO[k_MaxMinimapMarkers];
        private readonly MinimapWorldPlayerState[] m_worldPlayerBuffer =
            new MinimapWorldPlayerState[k_MaxMinimapMarkers];
        private readonly EmojiFeedHistory m_emojiFeedHistory = new EmojiFeedHistory(k_MaxEmojiFeedEntries, k_MaxEmojiIconsPerPlayer);
        private readonly EmojiFeedEntryViewState[] m_emojiFeedBuffer = new EmojiFeedEntryViewState[k_MaxEmojiFeedEntries];
        private EscapeZone m_escapeZone;
        private PlayerInventory m_inventory;
        private PlayerRoundClueHandler m_roundClueHandler;
        private IReadOnlyList<RoundClueDTO> m_roundClues;
        private float m_nextUpdateTime;
        private int m_lastWallet = int.MinValue;
        private int m_lastUsedBagCapacity = -1;
        private int m_lastMaxBagCapacity = -1;
        private int m_lastClockMinutes = -1;
        private string m_lastClue = string.Empty;
        private float m_nextEmojiAggregationTime;
        private bool m_isEmojiFeedDirty;
        private bool m_hasObservedTrapPenalty;
        private bool m_isExitMarkerVisible;
        private int m_lastArrestDeadline = -1;
        private RoundObjectivePhase? m_lastObjectivePhase;
        #endregion

        #region 초기화
        /// <summary>
        /// [기능]: HUD가 사용하는 네트워크 모델과 미션 뷰모델을 주입받습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: PDF HUD 통합 상태 가공기를 생성했습니다.
        /// </summary>
        public InGameHUDViewModel(
            NetworkManager networkManager,
            GameManager gameManager,
            MissionViewModel missionViewModel,
            InGameClockLogic clockLogic,
            IBagCapacityPolicy bagCapacityPolicy,
            IMinimapWorldStateSource minimapWorldStateSource)
        {
            m_networkManager = networkManager;
            m_gameManager = gameManager;
            m_missionViewModel = missionViewModel;
            m_clockLogic = clockLogic;
            m_bagCapacityPolicy = bagCapacityPolicy;
            m_minimapWorldStateSource = minimapWorldStateSource;
            EmojiProjectile.OnEmojiUsed += HandleEmojiUsed;
            if (m_gameManager != null)
            {
                m_gameManager.OnObjectivePhaseChanged += HandleObjectivePhaseChanged;
                m_gameManager.OnArrestDeadlineChanged += HandleArrestDeadlineChanged;
            }
        }

        /// <summary>
        /// [기능]: 정적 이모지 이벤트 및 게임 매니저 이벤트 구독을 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 전환 시 구독 누수를 방지합니다.
        /// </summary>
        public void Dispose()
        {
            EmojiProjectile.OnEmojiUsed -= HandleEmojiUsed;
            if (m_gameManager != null)
            {
                m_gameManager.OnObjectivePhaseChanged -= HandleObjectivePhaseChanged;
                m_gameManager.OnArrestDeadlineChanged -= HandleArrestDeadlineChanged;
            }

            if (m_roundClueHandler != null)
            {
                m_roundClueHandler.CluesChanged -= HandleRoundCluesChanged;
            }

            if (m_inventory != null)
            {
                m_inventory.OnStageCurrencyChangedEvent -= HandleStageCurrencyChanged;
            }
        }
        #endregion

        #region VContainer 생명주기
        /// <summary>
        /// [기능]: 0.1초 간격으로 HUD 상태와 미니맵 좌표를 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 프레임당 할당을 피하는 고정 버퍼 갱신을 구현했습니다.
        /// </summary>
        public void Tick()
        {
            if (Time.unscaledTime < m_nextUpdateTime)
            {
                return;
            }

            m_nextUpdateTime = Time.unscaledTime + k_UpdateInterval;
            BindLocalInventory();
            UpdateObjectivePhase();
            UpdateClue();
            UpdateClock();
            UpdateInventoryState();
            UpdateMinimap();
            FlushEmojiFeed();
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [기능]: 로컬 플레이어의 인벤토리를 한 번 탐색하여 캐시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 반복 탐색 없이 로컬 HUD 상태 원본을 연결합니다.
        /// </summary>
        private void BindLocalInventory()
        {
            if (m_inventory != null || m_networkManager == null || m_networkManager.Runner == null || !m_networkManager.Runner.IsRunning)
            {
                return;
            }

            NetworkObject playerObject = m_networkManager.Runner.GetPlayerObject(m_networkManager.Runner.LocalPlayer);
            if (playerObject != null)
            {
                PlayerInventory inv = playerObject.GetComponentInChildren<PlayerInventory>();
                if (inv != null && inv != m_inventory)
                {
                    if (m_inventory != null)
                    {
                        m_inventory.OnStageCurrencyChangedEvent -= HandleStageCurrencyChanged;
                    }
                    m_inventory = inv;
                    m_inventory.OnStageCurrencyChangedEvent += HandleStageCurrencyChanged;
                    HandleStageCurrencyChanged(m_inventory.StageCurrency);
                }

                PlayerRoundClueHandler handler = playerObject.GetComponentInChildren<PlayerRoundClueHandler>();
                if (handler != null && handler != m_roundClueHandler)
                {
                    if (m_roundClueHandler != null)
                    {
                        m_roundClueHandler.CluesChanged -= HandleRoundCluesChanged;
                    }

                    m_roundClueHandler = handler;
                    m_roundClueHandler.CluesChanged += HandleRoundCluesChanged;
                    HandleRoundCluesChanged(m_roundClueHandler.Clues);
                }
            }
        }

        /// <summary>
        /// [기능]: 미션 단서 변경 여부를 검사하여 View에 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 동일 문자열의 중복 UI 갱신을 방지합니다.
        /// </summary>
        private void UpdateClue()
        {
            string missionClue = m_missionViewModel != null ? m_missionViewModel.CurrentClueText : "단서를 수집하세요";
            int escapeCountdownSeconds = 0;
            if (m_escapeZone == null)
            {
                m_escapeZone = UnityEngine.Object.FindFirstObjectByType<EscapeZone>();
            }

            if (m_escapeZone != null)
            {
                escapeCountdownSeconds = m_escapeZone.EscapeCountdownRemainingSeconds;
            }

            string clue = RoundClueFormatter.ResolvePriorityText(m_roundClues, missionClue, escapeCountdownSeconds);
            if (clue == m_lastClue)
            {
                return;
            }

            m_lastClue = clue;
            OnClueChanged?.Invoke(clue);
        }

        /// <summary>
        /// [기능]: 네트워크 공통 시각과 경고 상태를 View에 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 분 단위 변경 시에만 시계를 갱신합니다.
        /// </summary>
        private void UpdateClock()
        {
            if (m_gameManager == null || m_gameManager.Object == null || !m_gameManager.Object.IsValid)
            {
                return;
            }

            int totalMinutes = (m_gameManager.CurrentGameHour * 60) + m_gameManager.CurrentGameMinute;
            if (totalMinutes == m_lastClockMinutes)
            {
                return;
            }

            m_lastClockMinutes = totalMinutes;
            bool isWarning = RoundClueFormatter.IsClockRiskActive(
                m_gameManager.ObjectivePhase,
                m_hasObservedTrapPenalty);
            OnClockChanged?.Invoke($"{m_gameManager.CurrentGameHour:00}:{m_gameManager.CurrentGameMinute:00}", isWarning);
        }

        private void UpdateObjectivePhase()
        {
            if (m_gameManager == null || m_gameManager.Object == null || !m_gameManager.Object.IsValid)
            {
                return;
            }

            RoundObjectivePhase phase = m_gameManager.ObjectivePhase;
            if (m_lastObjectivePhase == phase)
            {
                return;
            }

            m_lastObjectivePhase = phase;
            m_isExitMarkerVisible =
                RoundClueFormatter.ShouldShowExitMarker(phase);
            m_lastClockMinutes = -1;
        }

        private void HandleRoundCluesChanged(IReadOnlyList<RoundClueDTO> clues)
        {
            m_roundClues = clues;
            m_lastClue = string.Empty;
            UpdateClue();
        }

        private void HandleObjectivePhaseChanged(RoundObjectivePhase phase)
        {
            m_lastObjectivePhase = null;
            UpdateObjectivePhase();
        }

        private void HandleArrestDeadlineChanged(int deadline)
        {
            if (m_lastArrestDeadline >= 0 && deadline < m_lastArrestDeadline
                && (m_gameManager == null || m_gameManager.ObjectivePhase == RoundObjectivePhase.Locked))
            {
                m_hasObservedTrapPenalty = true;
            }

            m_lastArrestDeadline = deadline;
            m_lastClockMinutes = -1;
        }

        private void HandleStageCurrencyChanged(int stageCurrency)
        {
            if (stageCurrency == m_lastWallet)
            {
                return;
            }

            m_lastWallet = stageCurrency;
            OnWalletChanged?.Invoke($"${m_lastWallet}");
        }

        /// <summary>
        /// [기능]: 로컬 지갑과 가방 무게의 변경 상태를 View에 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 변경 감지 기반으로 UI 갱신 횟수를 제한합니다.
        /// </summary>
        private void UpdateInventoryState()
        {
            if (m_inventory != null)
            {
                if (m_inventory.StageCurrency != m_lastWallet)
                {
                    m_lastWallet = m_inventory.StageCurrency;
                    OnWalletChanged?.Invoke($"${m_lastWallet}");
                }
            }

            if (m_inventory == null)
            {
                return;
            }

            if (m_inventory.UsedBagCapacity != m_lastUsedBagCapacity ||
                m_inventory.MaxBagCapacity != m_lastMaxBagCapacity)
            {
                m_lastUsedBagCapacity = m_inventory.UsedBagCapacity;
                m_lastMaxBagCapacity = m_inventory.MaxBagCapacity;
                OnBagChanged?.Invoke(BagCapacityHudState.Create(
                    m_bagCapacityPolicy,
                    m_lastUsedBagCapacity,
                    m_lastMaxBagCapacity));
            }
        }

        /// <summary>
        /// [기능]: 스폰된 플레이어 위치를 고정 버퍼의 미니맵 좌표로 투영합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 빈번한 갱신 구간에서 for 루프와 고정 버퍼를 사용합니다.
        /// </summary>
        private void UpdateMinimap()
        {
            MinimapWorldPlayerState localPlayer = default;
            int capturedCount = m_minimapWorldStateSource != null
                ? m_minimapWorldStateSource.CapturePlayers(
                    m_worldPlayerBuffer,
                    out localPlayer)
                : 0;
            int markerCount = Mathf.Clamp(
                capturedCount,
                0,
                k_MaxMinimapMarkers);
            MinimapFrameDTO frame = default;

            for (int index = 0; index < markerCount; index++)
            {
                MinimapWorldPlayerState player =
                    m_worldPlayerBuffer[index];
                m_markerBuffer[index] = new MinimapMarkerDTO
                {
                    WorldX = player.WorldX,
                    WorldZ = player.WorldZ,
                    IsLocalPlayer = player.IsLocalPlayer,
                    IsActive = player.IsActive
                };
            }

            if (localPlayer.IsLocalPlayer && localPlayer.IsActive)
            {
                frame.LocalWorldX = localPlayer.WorldX;
                frame.LocalWorldZ = localPlayer.WorldZ;
                frame.LocalHeadingDegrees = localPlayer.HeadingDegrees;
                frame.HasLocalPlayer = true;
            }

            OnMinimapFrameChanged?.Invoke(
                m_markerBuffer,
                markerCount,
                frame);

            float exitX = 0.0f;
            float exitZ = 0.0f;
            bool hasExit = m_minimapWorldStateSource != null
                && m_minimapWorldStateSource.TryGetExitWorldPosition(
                    out exitX,
                    out exitZ);
            OnExitMarkerChanged?.Invoke(new MinimapExitMarkerDTO
            {
                IsVisible = m_isExitMarkerVisible,
                HasWorldPosition = hasExit,
                WorldX = exitX,
                WorldZ = exitZ
            });
        }

        /// <summary>
        /// [기능]: 이모지 사용 순서를 기록하고 미니맵 위치를 즉시 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 피드는 1초 단위 집계를 위해 지연하고 위치 마커는 즉시 갱신합니다.
        /// </summary>
        private void HandleEmojiUsed(int playerRawId, int itemId, float worldX, float worldZ)
        {
            m_emojiFeedHistory.Add(playerRawId, itemId);

            m_isEmojiFeedDirty = true;
            OnEmojiMapWorldChanged?.Invoke(itemId, worldX, worldZ);
        }

        /// <summary>
        /// [기능]: 누적된 최근 이모지 사용 내역을 1초 단위로 묶어 View에 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실제 사용 순서를 보존하는 주기 집계를 구현했습니다.
        /// </summary>
        private void FlushEmojiFeed()
        {
            if (!m_isEmojiFeedDirty || Time.unscaledTime < m_nextEmojiAggregationTime)
            {
                return;
            }

            m_isEmojiFeedDirty = false;
            m_nextEmojiAggregationTime = Time.unscaledTime + k_EmojiAggregationInterval;
            int visibleCount = 0;
            for (int playerIndex = 0; playerIndex < m_emojiFeedHistory.Count; playerIndex++)
            {
                EmojiFeedEntryViewState state = default;
                state.PlayerRawId = m_emojiFeedHistory.GetPlayerRawId(playerIndex);
                int emojiCount = m_emojiFeedHistory.GetEmojiCount(playerIndex);
                for (int emojiIndex = 0; emojiIndex < emojiCount; emojiIndex++)
                {
                    int itemId = m_emojiFeedHistory.GetItemId(playerIndex, emojiIndex);
                    ItemData itemData = m_networkManager != null && m_networkManager.ItemDatabase != null
                        ? m_networkManager.ItemDatabase.GetItem(itemId)
                        : null;

                    if (itemData == null || itemData.Icon == null)
                    {
                        Debug.LogWarning($"[InGameHUDViewModel] 이모지 아이콘을 찾지 못해 최근 사용 피드에서 제외했습니다: ItemID={itemId}");
                        continue;
                    }

                    SetEmojiIcon(ref state, state.EmojiCount, itemData.Icon);
                    state.EmojiCount++;
                }

                if (state.EmojiCount > 0)
                {
                    m_emojiFeedBuffer[visibleCount] = state;
                    visibleCount++;
                }
            }

            OnEmojiFeedChanged?.Invoke(m_emojiFeedBuffer, visibleCount);
        }

        /// <summary>
        /// [기능]: 할당 없이 고정된 이모지 Sprite 슬롯에 값을 기록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 사용자별 3개 이미지 피드 상태를 구성하도록 추가했습니다.
        /// </summary>
        private static void SetEmojiIcon(ref EmojiFeedEntryViewState state, int index, Sprite icon)
        {
            switch (index)
            {
                case 0:
                    state.FirstEmojiIcon = icon;
                    break;
                case 1:
                    state.SecondEmojiIcon = icon;
                    break;
                case 2:
                    state.ThirdEmojiIcon = icon;
                    break;
            }
        }
        #endregion
    }
}

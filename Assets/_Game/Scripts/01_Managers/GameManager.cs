using Fusion;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using GW_Devpirot.Data;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;
using GW_Devpirot.Network;
using VContainer;

namespace GW_Devpirot.Managers
{
    /// <summary>
    /// Clears replicated bag state for every active player on the authoritative runner.
    /// Wallet cash is intentionally preserved because bag storage credits it immediately.
    /// </summary>
    public static class StageEndBagClearer
    {
        public static void ClearAll(NetworkRunner runner)
        {
            if (runner == null)
            {
                return;
            }

            foreach (PlayerRef player in runner.ActivePlayers)
            {
                NetworkObject playerObject = runner.GetPlayerObject(player);
                if (playerObject == null)
                {
                    continue;
                }

                PlayerInventory inventory = playerObject.GetComponentInChildren<PlayerInventory>();
                if (inventory != null)
                {
                    inventory.ClearBagForStageEnd();
                }
            }
        }
    }

    /// <summary>
    /// Applies the authoritative Playing-to-Ending transition and runs stage-end cleanup once.
    /// </summary>
    public static class StageEndTransition
    {
        public static bool TryEnd(bool hasServerAuthority, ref GameState state, Action clearBags)
        {
            if (!hasServerAuthority || state != GameState.Playing)
            {
                return false;
            }

            state = GameState.Ending;
            clearBags?.Invoke();
            return true;
        }
    }

    /// <summary>
    /// [기능]: 게임의 전반적인 상태(대기, 진행, 종료)와 타이머, 점수 등을 관리하는 핵심 매니저 클래스입니다.
    /// [설명]: 이 클래스는 네트워크 상태를 관리하고 게임 흐름을 제어합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class GameManager : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("게임 설정")]
        [Tooltip("[설명]: 한 라운드의 지속 시간(초)입니다.")]
        [SerializeField, Min(0.1f)] private float m_roundTime = 180f;

        [Tooltip("활성화 시 서버 시작 즉시 게임을 시작하고, 플레이어에게 초기 아이템을 지급합니다.")]
        [SerializeField] private bool m_isTestMode = false;

        [Header("인게임 시계 설정")]
        [FormerlySerializedAs("m_startHour")]
        [SerializeField, Range(0, 23)] private int m_testStartHour = 16;
        [FormerlySerializedAs("m_startMinute")]
        [SerializeField, Range(0, 59)] private int m_testStartMinute = 30;
        [SerializeField, Min(0)] private int m_testArrestDeadlineElapsedMinutes = 180;
        [SerializeField] private VaultKeyColor m_testCorrectKeyColor = VaultKeyColor.Red;
        [SerializeField] private VaultKeyColor m_testTrapKeyColor = VaultKeyColor.Blue;
        [SerializeField, Min(0.1f)] private float m_realSecondsPerGameMinute = 2.0f;

        [Tooltip("게임 종료 연출 후 로비로 복귀하기까지의 시간입니다.")]
        [SerializeField, Min(0.1f)] private float m_endingDuration = 5.0f;
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 테스트 모드 여부를 반환합니다.
        /// </summary>
        public bool IsTestMode => m_isTestMode;

        /// <summary>
        /// [설명]: 현재 게임의 네트워크 동기화 상태입니다.
        /// </summary>
        [Networked, OnChangedRender(nameof(OnStateChanged))]
        public GW_Devpirot.Managers.GameState CurrentState { get; set; }

        /// <summary>
        /// [설명]: 현재 상태의 남은 시간을 관리하는 네트워크 타이머입니다.
        /// </summary>
        [Networked]
        public TickTimer StateTimer { get; set; }

        /// <summary>
        /// [설명]: 게임 시작 이후 경과한 게임 내 분입니다.
        /// </summary>
        [Networked, OnChangedRender(nameof(OnClockChanged))]
        public int ElapsedGameMinutes { get; set; }

        [Networked, OnChangedRender(nameof(OnClockChanged))]
        public int StartMinuteOfDay { get; set; }

        [Networked, OnChangedRender(nameof(OnArrestDeadlineNetworkChanged))]
        public int ArrestDeadlineElapsedMinutes { get; set; }

        [Networked]
        public VaultKeyColor CorrectKeyColor { get; set; }

        [Networked]
        public VaultKeyColor TrapKeyColor { get; set; }

        [Networked, OnChangedRender(nameof(OnObjectivePhaseNetworkChanged))]
        public RoundObjectivePhase ObjectivePhase { get; set; }

        /// <summary>
        /// [설명]: 다음 게임 내 1분 갱신 시점을 나타냅니다.
        /// </summary>
        [Networked]
        private TickTimer GameMinuteTimer { get; set; }

        public int CurrentGameHour
        {
            get
            {
                int totalMinutes = RoundClockRules.ToMinuteOfDay(StartMinuteOfDay, ElapsedGameMinutes);
                return ClockLogic != null ? ClockLogic.CalculateHour(totalMinutes) : totalMinutes / 60;
            }
        }

        public int CurrentGameMinute
        {
            get
            {
                int totalMinutes = RoundClockRules.ToMinuteOfDay(StartMinuteOfDay, ElapsedGameMinutes);
                return ClockLogic != null ? ClockLogic.CalculateMinute(totalMinutes) : totalMinutes % 60;
            }
        }

        [Inject]
        public InGameClockLogic ClockLogic { get; set; }

        [Inject]
        public NetworkManager NetworkManagerInjected { get; set; }

        [Inject]
        public PlayerSpawner PlayerSpawnerInjected { get; set; }
        #endregion

        #region 내부 필드
        private bool m_hasRequestedLobbyReturn;
        private bool m_hasDistributedRoundClues;
        private static readonly int[] s_deadlineCandidates = { 120, 150, 180 };
        #endregion

        #region 이벤트
        /// <summary>
        /// [설명]: 게임 상태가 변경되었을 때 발생하며, 새로운 상태를 인자로 전달합니다.
        /// </summary>
        public event Action<GW_Devpirot.Managers.GameState> OnGameStateChanged;
        public event Action<int, int> OnGameClockChanged;
        public event Action<RoundObjectivePhase> OnObjectivePhaseChanged;
        public event Action<int> OnArrestDeadlineChanged;
        #endregion

        #region 유니티 생명주기
        /// <summary>
        /// [설명]: 네트워크 객체가 스폰되었을 때 초기화 로직을 수행합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-03-10
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 테스트 모드 시 즉시 시작 로직 추가
        /// </summary>
        public override void Spawned()
        {
            if (Runner.IsServer)
            {
                // [설명]: 세션 속성에서 테스트 모드 설정을 가져와 동기화합니다.
                if (Runner.SessionInfo.Properties.TryGetValue("TestMode", out var testModeProp))
                {
                    m_isTestMode = (int)testModeProp == 1;
                    Debug.Log($"[GameManager] 세션 속성으로부터 테스트 모드 설정 로드: {m_isTestMode}");
                }

                Debug.Log($"[GameManager] 인게임 씬 진입 완료. 게임을 시작합니다. 테스트 모드={m_isTestMode}");
                StartGame();
            }
        }

        /// <summary>
        /// [설명]: 서버 측에서 게임 상태를 업데이트하기 위해 매 틱마다 실행됩니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-03-10
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 파일 헤더 규칙 적용 및 메서드 주석 보강
        /// </summary>
        public override void FixedUpdateNetwork()
        {
            if (Runner.IsServer)
            {
                SynchronizePlayerSpawnerState();
                TryDistributeRoundClues();
                UpdateGameState();
                UpdateGameClock();
            }
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [설명]: 서버에서 게임 시작을 트리거합니다. 상태를 Playing으로 변경하고 타이머를 시작합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-03-10
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 파일 헤더 규칙 적용 및 메서드 주석 보강
        /// </summary>
        public void StartGame()
        {
            if (!Runner.IsServer)
            {
                return;
            }

            CurrentState = GameState.Playing;
            StateTimer = m_isTestMode ? TickTimer.CreateFromSeconds(Runner, m_roundTime) : TickTimer.None;
            InitializeRoundObjective();
            GameMinuteTimer = TickTimer.CreateFromSeconds(Runner, m_realSecondsPerGameMinute);
            m_hasRequestedLobbyReturn = false;
            m_hasDistributedRoundClues = false;
            Debug.Log("[GameManager] 게임 시작!");
        }

        /// <summary>
        /// [설명]: 서버에서 게임 종료를 트리거합니다. 상태를 Ending으로 변경합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-03-10
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 파일 헤더 규칙 적용 및 메서드 주석 보강
        /// </summary>
        public void EndGame()
        {
            EndGame(RoundObjectivePhase.Arrested);
        }

        public bool TryOpenVault(VaultKeyColor usedColor)
        {
            RoundObjectiveState state = CreateObjectiveState();
            if (!RoundObjectiveTransition.TryOpenVault(ref state, Runner.IsServer && CurrentState == GameState.Playing, usedColor, CorrectKeyColor))
            {
                return false;
            }

            ApplyObjectiveState(state);
            return true;
        }

        public bool TryApplyTrapPenalty(VaultKeyColor usedColor)
        {
            RoundObjectiveState state = CreateObjectiveState();
            if (!RoundObjectiveTransition.TryApplyTrapPenalty(ref state, Runner.IsServer && CurrentState == GameState.Playing, usedColor, TrapKeyColor))
            {
                return false;
            }

            ApplyObjectiveState(state);
            ResolveObjectiveTick(false);
            return true;
        }

        public bool TryCompleteEscape(IReadOnlyCollection<int> insidePlayerIds)
        {
            if (!Runner.IsServer || CurrentState != GameState.Playing || RoundObjectiveTransition.IsTerminal(ObjectivePhase))
            {
                return false;
            }

            var activePlayerIds = new List<int>();
            foreach (PlayerRef player in Runner.ActivePlayers)
            {
                activePlayerIds.Add(player.RawEncoded);
            }

            bool allActiveInside = EscapeCompletionPolicy.AreAllActivePlayersInside(activePlayerIds, insidePlayerIds);
            RoundObjectivePhase before = ObjectivePhase;
            ResolveObjectiveTick(allActiveInside);
            return before != ObjectivePhase && ObjectivePhase == RoundObjectivePhase.Cleared;
        }

        private void EndGame(RoundObjectivePhase outcome)
        {
            if (!RoundObjectiveTransition.IsTerminal(outcome))
            {
                return;
            }

            GameState nextState = CurrentState;
            if (!StageEndTransition.TryEnd(Runner.IsServer, ref nextState, ClearPlayerBagsForStageEnd))
            {
                return;
            }

            CurrentState = nextState;
            ObjectivePhase = outcome;
            StateTimer = TickTimer.CreateFromSeconds(Runner, m_endingDuration);
            GameMinuteTimer = TickTimer.None;
            Debug.Log("[GameManager] 게임 종료!");
        }

        /// <summary>
        /// [설명]: CurrentState 프로퍼티 변경 시 모든 클라이언트에서 호출되는 콜백 메서드입니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-03-10
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 파일 헤더 규칙 적용 및 메서드 주석 보강
        /// </summary>
        public void OnStateChanged()
        {
            Debug.Log($"[GameManager] 상태 동기화: {CurrentState}");
            OnGameStateChanged?.Invoke(CurrentState);
        }

        /// <summary>
        /// [기능]: 네트워크 시계 변경을 HUD 구독자에게 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 공통 인게임 시계 이벤트를 추가했습니다.
        /// </summary>
        public void OnClockChanged()
        {
            OnGameClockChanged?.Invoke(CurrentGameHour, CurrentGameMinute);
        }

        public void OnObjectivePhaseNetworkChanged()
        {
            OnObjectivePhaseChanged?.Invoke(ObjectivePhase);
        }

        public void OnArrestDeadlineNetworkChanged()
        {
            OnArrestDeadlineChanged?.Invoke(ArrestDeadlineElapsedMinutes);
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [설명]: 서버에서 현재 상태에 따른 지속적인 업데이트 로직을 처리합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-03-10
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 파일 헤더 규칙 적용 및 메서드 주석 보강
        /// </summary>
        private void UpdateGameState()
        {
            switch (CurrentState)
            {
                case GameState.Waiting:
                    // [참고]: 플레이어 준비 완료 체크 등 추가 가능
                    break;
                case GameState.Playing:
                    ResolveObjectiveTick(false);
                    if (m_isTestMode && StateTimer.Expired(Runner))
                    {
                        EndGame(RoundObjectivePhase.Arrested);
                    }
                    break;
                case GameState.Ending:
                    if (!m_hasRequestedLobbyReturn && StateTimer.Expired(Runner))
                    {
                        ReturnToLobby();
                    }
                    break;
            }
        }

        /// <summary>
        /// [기능]: 현실 2초를 게임 내 1분으로 환산하여 서버에서 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 네트워크 공통 시계 갱신을 구현했습니다.
        /// </summary>
        private void UpdateGameClock()
        {
            if (CurrentState != GameState.Playing || !GameMinuteTimer.Expired(Runner))
            {
                return;
            }

            ElapsedGameMinutes++;
            GameMinuteTimer = TickTimer.CreateFromSeconds(Runner, m_realSecondsPerGameMinute);
            ResolveObjectiveTick(false);
        }

        private void InitializeRoundObjective()
        {
            if (m_isTestMode)
            {
                StartMinuteOfDay = (m_testStartHour * 60) + m_testStartMinute;
                ElapsedGameMinutes = 0;
                ArrestDeadlineElapsedMinutes = m_testArrestDeadlineElapsedMinutes;
                CorrectKeyColor = m_testCorrectKeyColor;
                TrapKeyColor = m_testTrapKeyColor == m_testCorrectKeyColor
                    ? (VaultKeyColor)(((int)m_testCorrectKeyColor % 5) + 1)
                    : m_testTrapKeyColor;
            }
            else
            {
                StartMinuteOfDay = UnityEngine.Random.Range(0, 24) * 60;
                ElapsedGameMinutes = 0;
                ArrestDeadlineElapsedMinutes = s_deadlineCandidates[UnityEngine.Random.Range(0, s_deadlineCandidates.Length)];
                (CorrectKeyColor, TrapKeyColor) = RoundKeyRules.DrawDistinct(UnityEngine.Random.Range);
            }

            ObjectivePhase = RoundObjectivePhase.Locked;
        }

        private RoundObjectiveState CreateObjectiveState()
        {
            return new RoundObjectiveState(ObjectivePhase, ElapsedGameMinutes, ArrestDeadlineElapsedMinutes);
        }

        private void ApplyObjectiveState(RoundObjectiveState state)
        {
            ObjectivePhase = state.Phase;
            ArrestDeadlineElapsedMinutes = state.ArrestDeadlineMinutes;
        }

        private void ResolveObjectiveTick(bool allActiveInside)
        {
            if (CurrentState != GameState.Playing || RoundObjectiveTransition.IsTerminal(ObjectivePhase))
            {
                return;
            }

            RoundObjectiveState state = CreateObjectiveState();
            RoundObjectiveTransition.ResolveTick(ref state, allActiveInside);
            if (state.Phase == ObjectivePhase)
            {
                return;
            }

            ApplyObjectiveState(state);
            if (RoundObjectiveTransition.IsTerminal(state.Phase))
            {
                EndGame(state.Phase);
            }
        }

        private void TryDistributeRoundClues()
        {
            if (m_hasDistributedRoundClues || CurrentState != GameState.Playing)
            {
                return;
            }

            var players = new List<PlayerRef>();
            foreach (PlayerRef player in Runner.ActivePlayers)
            {
                if (Runner.GetPlayerObject(player) == null)
                {
                    return;
                }

                players.Add(player);
            }

            if (players.Count == 0)
            {
                return;
            }

            players.Sort((left, right) => left.RawEncoded.CompareTo(right.RawEncoded));
            var playerIds = new List<int>(players.Count);
            var handlers = new List<PlayerRoundClueHandler>(players.Count);
            for (int index = 0; index < players.Count; index++)
            {
                playerIds.Add(players[index].RawEncoded);
                NetworkObject playerObject = Runner.GetPlayerObject(players[index]);
                PlayerRoundClueHandler handler = playerObject.GetComponentInChildren<PlayerRoundClueHandler>();
                if (handler == null)
                {
                    return;
                }

                handlers.Add(handler);
            }

            var clues = new[]
            {
                new RoundClueDTO { Kind = RoundClueKind.ArrestTime, IntegerValue = RoundClockRules.ToMinuteOfDay(StartMinuteOfDay, ArrestDeadlineElapsedMinutes) },
                new RoundClueDTO { Kind = RoundClueKind.CorrectKey, IntegerValue = (int)CorrectKeyColor },
                new RoundClueDTO { Kind = RoundClueKind.TrapKey, IntegerValue = (int)TrapKeyColor }
            };
            IReadOnlyDictionary<int, IReadOnlyList<RoundClueDTO>> assignments = RoundClueDistributor.Distribute(playerIds, clues);
            for (int index = 0; index < players.Count; index++)
            {
                var assignedClues = assignments[players[index].RawEncoded];
                var payload = new RoundClueDTO[assignedClues.Count];
                for (int clueIndex = 0; clueIndex < assignedClues.Count; clueIndex++)
                {
                    payload[clueIndex] = assignedClues[clueIndex];
                }

                handlers[index].RPC_ReceiveRoundClues(payload);
            }

            m_hasDistributedRoundClues = true;
        }

        private void ClearPlayerBagsForStageEnd()
        {
            StageEndBagClearer.ClearAll(Runner);
        }

        /// <summary>
        /// [기능]: 종료 연출이 끝난 뒤 서버 권한으로 모든 참가자를 로비 씬으로 이동시킵니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Ending 상태가 종착 상태로 남지 않도록 로비 복귀 전이를 추가했습니다.
        /// </summary>
        private void ReturnToLobby()
        {
            if (!Runner.IsServer || NetworkManagerInjected == null)
            {
                return;
            }

            m_hasRequestedLobbyReturn = true;
            StateTimer = TickTimer.None;
            NetworkManagerInjected.LoadGameScene(NetworkManagerInjected.LobbySceneIndex);
        }

        /// <summary>
        /// [기능]: 플레이어 스포너의 네트워크 시작 상태를 게임 FSM과 동일하게 맞춥니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 네트워크 오브젝트 스폰 순서와 무관하게 늦은 참가 정책이 실제 게임 상태를 사용하도록 보장합니다.
        /// </summary>
        private void SynchronizePlayerSpawnerState()
        {
            if (CurrentState == GameState.Playing && PlayerSpawnerInjected != null && PlayerSpawnerInjected.Object != null && PlayerSpawnerInjected.Object.IsValid && !PlayerSpawnerInjected.GameStarted)
            {
                PlayerSpawnerInjected.StartGameRPC();
            }
        }
        #endregion
    }
}

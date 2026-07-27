using Fusion;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Items.Lab;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;
using GW_Devpirot.Network;
using GW_Devpirot.Props;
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
    /// [기능]: 로비 복귀 씬 전환 요청의 수락 여부와 제한된 재시도 횟수를 기록합니다.
    /// [설명]: 구조화된 영구 오류 구분이 없으므로 실패와 거절 모두 같은 재시도 제한을 적용합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public struct LobbyReturnRequestState
    {
        /// <summary>
        /// [기능]: 로비 복귀 씬 전환의 최대 시도 횟수입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public const int MaxAttempts = 5;

        /// <summary>
        /// [기능]: 로비 복귀 요청이 성공 결과로 수락되었는지 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool HasAcceptedRequest { get; private set; }

        /// <summary>
        /// [기능]: 현재 라운드에서 수행한 로비 복귀 씬 전환 시도 횟수를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public int AttemptCount { get; private set; }

        /// <summary>
        /// [기능]: 성공 요청이 없고 최대 시도 횟수에 도달하지 않아 다시 시도할 수 있는지 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool CanAttempt => !HasAcceptedRequest && AttemptCount < MaxAttempts;

        /// <summary>
        /// [기능]: 허용된 네트워크 작업 결과를 기록하고 성공 결과를 최초 한 번만 수락합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실패와 거절 모두 시도 횟수에 포함하며 최대 다섯 번까지만 재시도하도록 제한합니다.
        /// </summary>
        public bool RecordResult(NetworkOperationResult result)
        {
            if (!CanAttempt)
            {
                return false;
            }

            AttemptCount++;
            if (!result.IsSuccess)
            {
                return false;
            }

            HasAcceptedRequest = true;
            return true;
        }

        /// <summary>
        /// [기능]: 새 라운드를 시작할 때 로비 복귀 요청 상태를 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이전 라운드의 수락 상태를 제거합니다.
        /// </summary>
        public void Reset()
        {
            HasAcceptedRequest = false;
            AttemptCount = 0;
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
        [SerializeField] private LabKeyIdentity m_testCorrectLabKeyIdentity = LabKeyIdentity.CardRed;
        [SerializeField] private LabKeyIdentity m_testTrapLabKeyIdentity = LabKeyIdentity.FloppyBlue;
        [SerializeField, Min(0.1f)] private float m_realSecondsPerGameMinute = 2.0f;

        [Tooltip("로비 복귀 씬 전환 요청이 실패하거나 거절된 뒤 다시 시도하기까지의 시간입니다.")]
        [SerializeField, Min(0.1f)] private float m_lobbyReturnRetryDelaySeconds = 1.0f;

        [Tooltip("게임 시작 시 플레이어에게 초기 지급할 이모지 카드 로드아웃 데이터입니다.")]
        [SerializeField] private EmojiStartingLoadoutData m_startingEmojiLoadout;

        [Header("일반문 근접 오픈")]
        [SerializeField, Min(StandardDoorProximityRules.MinimumOpenDistance)]
        private float m_standardDoorOpenDistance = 3f;
        [SerializeField] private DoorTweenController[] m_standardDoors;
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 테스트 모드 여부를 반환합니다.
        /// </summary>
        public bool IsTestMode => m_isTestMode;

        /// <summary>
        /// [설명]: 서버 및 클라이언트에 공유되는 일반문 개방 비트마스크입니다.
        /// </summary>
        [Networked, OnChangedRender(nameof(OnStandardDoorOpenMaskChanged))]
        public uint StandardDoorOpenMask { get; set; }

        /// <summary>
        /// [설명]: 활성 플레이어 전체의 스테이지 재화 합산을 반환하는 순수 읽기 전용 헬퍼입니다.
        /// </summary>
        public int TotalStageCurrency
        {
            get
            {
                if (Runner == null || !Runner.IsRunning)
                {
                    return 0;
                }

                int sum = 0;
                foreach (PlayerRef player in Runner.ActivePlayers)
                {
                    NetworkObject playerObj = Runner.GetPlayerObject(player);
                    if (playerObj != null)
                    {
                        PlayerInventory inv = playerObj.GetComponentInChildren<PlayerInventory>();
                        if (inv != null)
                        {
                            sum += inv.StageCurrency;
                        }
                    }
                }
                return sum;
            }
        }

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

        /// <summary>라운드가 시작된 하루 중 분을 반환합니다.</summary>
        [Networked, OnChangedRender(nameof(OnClockChanged))]
        public int StartMinuteOfDay { get; set; }

        /// <summary>게임 시작 이후 체포가 확정되는 경과 분을 반환합니다.</summary>
        [Networked, OnChangedRender(nameof(OnArrestDeadlineNetworkChanged))]
        public int ArrestDeadlineElapsedMinutes { get; set; }

        /// <summary>금고를 여는 올바른 열쇠 색상을 반환합니다.</summary>
        [Networked]
        public VaultKeyColor CorrectKeyColor { get; set; }

        /// <summary>금고를 여는 올바른 연구소 열쇠 식별자를 반환합니다.</summary>
        [Networked]
        public LabKeyIdentity CorrectLabKeyIdentity { get; set; }

        /// <summary>체포 마감을 앞당기는 함정 열쇠 색상을 반환합니다.</summary>
        [Networked]
        public VaultKeyColor TrapKeyColor { get; set; }

        /// <summary>체포 마감을 앞당기는 함정 연구소 열쇠 식별자를 반환합니다.</summary>
        [Networked]
        public LabKeyIdentity TrapLabKeyIdentity { get; set; }

        /// <summary>현재 라운드 목표 단계를 반환합니다.</summary>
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
        private LobbyReturnRequestState m_lobbyReturnRequestState;
        private TickTimer m_lobbyReturnRetryTimer;
        private bool m_hasDistributedRoundClues;
        private readonly List<PlayerRef> m_initialRoundPlayers = new List<PlayerRef>();
        private RoundClockEventGate m_clockEventGate = new RoundClockEventGate();
        private bool m_hasValidatedStandardDoorConfiguration;
        private readonly List<Vector3> m_standardDoorClosedWorldCenters = new List<Vector3>();
        private readonly List<bool> m_standardDoorValidEntries = new List<bool>();
        private readonly List<Vector3> m_standardDoorActivePlayerPositions = new List<Vector3>();
        private readonly List<float?> m_standardDoorNearestPlayerSquaredDistances = new List<float?>();
        #endregion

        #region 이벤트
        /// <summary>
        /// [설명]: 게임 상태가 변경되었을 때 발생하며, 새로운 상태를 인자로 전달합니다.
        /// </summary>
        public event Action<GW_Devpirot.Managers.GameState> OnGameStateChanged;
        /// <summary>표시용 게임 시각이 실제로 다른 분으로 변경될 때 발생합니다.</summary>
        public event Action<int, int> OnGameClockChanged;
        /// <summary>라운드 목표 단계가 변경될 때 발생합니다.</summary>
        public event Action<RoundObjectivePhase> OnObjectivePhaseChanged;
        /// <summary>체포 마감 경과 분이 변경될 때 발생합니다.</summary>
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
            ValidateStandardDoorConfiguration();
            if (Runner.IsServer)
            {
                // [설명]: 세션 속성에서 테스트 모드 설정을 가져와 동기화합니다.
                if (Runner.SessionInfo != null
                    && Runner.SessionInfo.Properties != null
                    && Runner.SessionInfo.Properties.TryGetValue("TestMode", out var testModeProp))
                {
                    m_isTestMode = (int)testModeProp == 1;
                    Debug.Log($"[GameManager] 세션 속성으로부터 테스트 모드 설정 로드: {m_isTestMode}");
                }

                Debug.Log($"[GameManager] 인게임 씬 진입 완료. 게임을 시작합니다. 테스트 모드={m_isTestMode}");
                StartGame();
            }

            OnStateChanged();
            OnClockChanged();
            OnObjectivePhaseNetworkChanged();
            OnArrestDeadlineNetworkChanged();
            ApplyStandardDoorOpenMask(m_standardDoors, StandardDoorOpenMask, true);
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
                UpdateStandardDoorOpenMask();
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

            if (!ValidateItemAcquisitionConfiguration(out string validationError))
            {
                Debug.LogError($"[GameManager] 아이템 획득 설정 검증 실패로 게임 시작 중단: {validationError}");
                return;
            }

            if (!ValidateRoundObjectiveConfiguration(out string roundObjectiveError))
            {
                Debug.LogError($"[GameManager] 라운드 목표 설정 검증 실패로 게임 시작 중단: {roundObjectiveError}");
                return;
            }

            CurrentState = GameState.Playing;
            StateTimer = RoundTimeoutPolicy.ShouldCreateLegacyTimer(m_isTestMode)
                ? TickTimer.CreateFromSeconds(Runner, m_roundTime)
                : TickTimer.None;
            InitializeRoundObjective();
            GameMinuteTimer = TickTimer.CreateFromSeconds(Runner, m_realSecondsPerGameMinute);
            m_lobbyReturnRequestState.Reset();
            m_lobbyReturnRetryTimer = TickTimer.None;
            m_hasDistributedRoundClues = false;
            m_clockEventGate = new RoundClockEventGate();
            CaptureInitialRoundPlayers();
            Debug.Log("[GameManager] 게임 시작!");
        }

        /// <summary>
        /// [설명]: 레거시 무인자 종료 진입점입니다. 서버의 기존 호출을 체포(Arrested) 결과로 종료합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-03-10
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 기존 무인자 호출의 결과를 체포 종료로 명시했습니다.
        /// </summary>
        public void EndGame()
        {
            EndGame(RoundObjectivePhase.Arrested);
        }

        /// <summary>
        /// [기능]: 로컬 UI가 종료 상태에서 로비 복귀 씬 전환을 요청하는 공개 진입점입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void RequestReturnToLobby()
        {
            if (Runner == null || !Runner.IsRunning || CurrentState != GameState.Ending)
            {
                return;
            }

            if (Runner.IsServer)
            {
                ReturnToLobby();
                return;
            }

            RpcRequestReturnToLobby();
        }

        /// <summary>
        /// [기능]: 클라이언트 피어가 State Authority(서버)에게 로비 복귀 씬 전환을 요청하는 RPC 메서드입니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RpcRequestReturnToLobby()
        {
            if (CurrentState == GameState.Ending)
            {
                ReturnToLobby();
            }
        }

        /// <summary>
        /// 서버가 올바른 색상의 열쇠로 잠긴 금고를 한 번 개방합니다.
        /// </summary>
        /// <param name="usedColor">사용한 금고 열쇠 색상입니다.</param>
        /// <returns>금고 상태가 변경됐으면 true입니다.</returns>
        public bool TryOpenVault(VaultKeyColor usedColor)
        {
            if (!RoundRequestPolicy.CanMutate(Runner.IsServer, CurrentState == GameState.Playing, ObjectivePhase))
            {
                return false;
            }

            RoundObjectiveState state = CreateObjectiveState();
            if (!RoundObjectiveTransition.TryOpenVault(ref state, true, usedColor, CorrectKeyColor))
            {
                return false;
            }

            ApplyObjectiveState(state);
            return true;
        }

        /// <summary>
        /// [설명]: 게임 시작 시 지급할 초기 이모지 카드 로드아웃 데이터입니다.
        /// </summary>
        public EmojiStartingLoadoutData StartingEmojiLoadout => m_startingEmojiLoadout;

        /// <summary>
        /// 서버가 올바른 연구소 열쇠로 잠긴 금고를 한 번 개방합니다.
        /// </summary>
        /// <param name="usedIdentity">사용한 연구소 열쇠 식별자입니다.</param>
        /// <returns>금고 상태가 변경됐으면 true입니다.</returns>
        public bool TryOpenVault(LabKeyIdentity usedIdentity)
        {
            if (!RoundRequestPolicy.CanMutate(Runner.IsServer, CurrentState == GameState.Playing, ObjectivePhase))
            {
                return false;
            }

            RoundObjectiveState state = CreateObjectiveState();
            if (!RoundObjectiveTransition.TryOpenVault(ref state, true, usedIdentity, CorrectLabKeyIdentity))
            {
                return false;
            }

            ApplyObjectiveState(state);
            return true;
        }

        /// <summary>
        /// 서버가 함정 연구소 열쇠 페널티를 현재 체포 마감에 적용합니다.
        /// </summary>
        /// <param name="usedIdentity">사용한 연구소 열쇠 식별자입니다.</param>
        /// <returns>체포 마감이 갱신됐으면 true입니다.</returns>
        public bool TryApplyTrapPenalty(LabKeyIdentity usedIdentity)
        {
            if (!RoundRequestPolicy.CanMutate(Runner.IsServer, CurrentState == GameState.Playing, ObjectivePhase))
            {
                return false;
            }

            RoundObjectiveState state = CreateObjectiveState();
            if (!RoundObjectiveTransition.TryApplyTrapPenalty(ref state, true, usedIdentity, TrapLabKeyIdentity))
            {
                return false;
            }

            ApplyObjectiveState(state);
            ResolveObjectiveTick(false);
            return true;
        }

        /// <summary>
        /// 서버가 함정 색상의 열쇠 페널티를 현재 체포 마감에 적용합니다.
        /// </summary>
        /// <param name="usedColor">사용한 금고 열쇠 색상입니다.</param>
        /// <returns>체포 마감이 갱신됐으면 true입니다.</returns>
        public bool TryApplyTrapPenalty(VaultKeyColor usedColor)
        {
            if (!RoundRequestPolicy.CanMutate(Runner.IsServer, CurrentState == GameState.Playing, ObjectivePhase))
            {
                return false;
            }

            RoundObjectiveState state = CreateObjectiveState();
            if (!RoundObjectiveTransition.TryApplyTrapPenalty(ref state, true, usedColor, TrapKeyColor))
            {
                return false;
            }

            ApplyObjectiveState(state);
            ResolveObjectiveTick(false);
            return true;
        }

        /// <summary>
        /// 서버가 현재 활성 참가자 전원의 탈출 완료를 시도하며 같은 틱의 체포를 우선합니다.
        /// </summary>
        /// <param name="insidePlayerIds">탈출 구역 안에 있는 플레이어 ID입니다.</param>
        /// <returns>라운드가 탈출 성공으로 끝났으면 true입니다.</returns>
        public bool TryCompleteEscape(IReadOnlyCollection<int> insidePlayerIds)
        {
            if (!RoundRequestPolicy.CanMutate(Runner.IsServer, CurrentState == GameState.Playing, ObjectivePhase))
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
            StateTimer = TickTimer.None;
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
            if (!m_clockEventGate.TryObserve(StartMinuteOfDay, ElapsedGameMinutes, out int minuteOfDay))
            {
                return;
            }

            int hour = ClockLogic != null ? ClockLogic.CalculateHour(minuteOfDay) : minuteOfDay / 60;
            int minute = ClockLogic != null ? ClockLogic.CalculateMinute(minuteOfDay) : minuteOfDay % 60;
            OnGameClockChanged?.Invoke(hour, minute);
        }

        /// <summary>복제된 목표 단계 변경을 구독자에게 전달합니다.</summary>
        public void OnObjectivePhaseNetworkChanged()
        {
            OnObjectivePhaseChanged?.Invoke(ObjectivePhase);
        }

        /// <summary>복제된 체포 마감 변경을 구독자에게 전달합니다.</summary>
        public void OnArrestDeadlineNetworkChanged()
        {
            OnArrestDeadlineChanged?.Invoke(ArrestDeadlineElapsedMinutes);
        }

        /// <summary>
        /// [기능]: 서버 단일 트랜잭션 진입점으로 가방 저장 계획을 생성하고 스테이지 공용 재화, 플레이어 가방 상태 갱신 및 월드 오브젝트 제거를 원자적으로 수행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryStoreLoot(PlayerInventory inventory, ItemPickup pickup, NetworkId heldObjectId)
        {
            if (Runner == null || !Runner.IsServer || inventory == null || pickup == null)
            {
                return false;
            }

            NetworkObject pickupObject = pickup.Object;
            if (pickupObject == null || !pickupObject.IsValid)
            {
                return false;
            }

            if (pickup.IsPicked && heldObjectId != pickupObject.Id)
            {
                return false;
            }

            ItemData itemData = pickup.ItemData;
            if (itemData == null && pickup.ItemID > 0 && NetworkManagerInjected != null && NetworkManagerInjected.ItemDatabase != null)
            {
                itemData = NetworkManagerInjected.ItemDatabase.GetItem(pickup.ItemID);
            }

            if (itemData == null || itemData is EmojiCardData || !itemData.CanStoreInBag)
            {
                return false;
            }

            if (!inventory.Internal_TryCreateBagStoragePlan(itemData, pickup.Amount, inventory.StageCurrency, out BagStoragePlan plan))
            {
                return false;
            }

            if (pickupObject == null || !pickupObject.IsValid)
            {
                return false;
            }

            if (inventory.StageCurrency != plan.PreviousStageCurrency)
            {
                return false;
            }

            if (!inventory.Internal_TryCommitBagStorage(plan))
            {
                return false;
            }

            Runner.Despawn(pickupObject);
            return true;
        }

        /// <summary>
        /// [기능]: 시작 로드아웃과 정적 필드 이모지 배치를 수집하여 스테이지 수용량 규칙을 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool ValidateItemAcquisitionConfiguration(out string error)
        {
            if (m_startingEmojiLoadout == null)
            {
                error = "시작 로드아웃(EmojiStartingLoadoutData)이 설정되지 않았습니다.";
                return false;
            }

            if (!m_startingEmojiLoadout.ValidateLoadout(out string loadoutError))
            {
                error = $"시작 로드아웃 검증 실패: {loadoutError}";
                return false;
            }

            Dictionary<int, (int starting, int staticWorld)> dict = new Dictionary<int, (int, int)>();

            dict[m_startingEmojiLoadout.Card1.ID] = (m_startingEmojiLoadout.Card1Count, 0);
            dict[m_startingEmojiLoadout.Card2.ID] = (m_startingEmojiLoadout.Card2Count, 0);
            dict[m_startingEmojiLoadout.Card3.ID] = (m_startingEmojiLoadout.Card3Count, 0);

            ItemPickup[] staticPickups = CollectSceneItemPickups(gameObject.scene, out string sceneError);
            if (!string.IsNullOrEmpty(sceneError))
            {
                error = sceneError;
                return false;
            }

            for (int i = 0; i < staticPickups.Length; i++)
            {
                ItemPickup pickup = staticPickups[i];
                if (pickup == null)
                {
                    continue;
                }

                ItemData itemData = pickup.ItemData;
                if (itemData == null && pickup.ItemID > 0 && NetworkManagerInjected != null && NetworkManagerInjected.ItemDatabase != null)
                {
                    itemData = NetworkManagerInjected.ItemDatabase.GetItem(pickup.ItemID);
                }

                if (itemData is EmojiCardData emojiCard)
                {
                    int id = emojiCard.ID;
                    int currentStarting = dict.TryGetValue(id, out var pair) ? pair.starting : 0;
                    int currentStatic = dict.TryGetValue(id, out pair) ? pair.staticWorld : 0;
                    dict[id] = (currentStarting, currentStatic + pickup.Amount);
                }
            }

            List<EmojiStageCapacityEntry> entries = new List<EmojiStageCapacityEntry>(dict.Count);
            foreach (var kvp in dict)
            {
                entries.Add(new EmojiStageCapacityEntry(kvp.Key, kvp.Value.starting, kvp.Value.staticWorld));
            }

            return EmojiStageCapacityRules.Validate(entries, out error);
        }

        /// <summary>
        /// [기능]: 지정한 씬의 활성·비활성 루트 아래에 있는 ItemPickup을 수집합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="scene">검증 대상 씬</param>
        /// <param name="error">씬이 유효하지 않을 때의 오류 메시지</param>
        /// <returns>지정한 씬에 속한 ItemPickup 배열</returns>
        private static ItemPickup[] CollectSceneItemPickups(Scene scene, out string error)
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
                error = "검증 대상 씬이 유효하지 않거나 로드되지 않았습니다.";
                return Array.Empty<ItemPickup>();
            }

            List<ItemPickup> pickups = new List<ItemPickup>();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                pickups.AddRange(roots[i].GetComponentsInChildren<ItemPickup>(true));
            }

            error = string.Empty;
            return pickups.ToArray();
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
                    TryGrantStartingEmojiLoadout();
                    if (m_isTestMode && StateTimer.Expired(Runner))
                    {
                        EndGame(RoundObjectivePhase.Arrested);
                    }
                    break;
                case GameState.Ending:
                    if (m_lobbyReturnRequestState.AttemptCount > 0
                        && !m_lobbyReturnRequestState.HasAcceptedRequest
                        && m_lobbyReturnRequestState.CanAttempt
                        && m_lobbyReturnRetryTimer.ExpiredOrNotRunning(Runner))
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
            InitializeRoundObjective(UnityEngine.Random.Range);
        }

        public void InitializeRoundObjective(Func<int, int, int> rng)
        {
            if (rng == null)
            {
                rng = UnityEngine.Random.Range;
            }

            StartMinuteOfDay = RoundClockRules.DrawStartMinuteOfDay(rng);
            ElapsedGameMinutes = 0;
            IReadOnlyList<int> deadlineCandidates = RoundClockRules.ArrestDeadlineCandidates;
            ArrestDeadlineElapsedMinutes = deadlineCandidates[rng(0, deadlineCandidates.Count)];
            RoundKeySelection selection = RoundKeyRules.DrawDistinct(rng);
            CorrectLabKeyIdentity = selection.Correct;
            TrapLabKeyIdentity = selection.Trap;

            (LabKeyKind _, VaultKeyColor correctColor) = RoundClueDistributor.ExtractKindAndColor(CorrectLabKeyIdentity);
            (LabKeyKind _, VaultKeyColor trapColor) = RoundClueDistributor.ExtractKindAndColor(TrapLabKeyIdentity);
            CorrectKeyColor = correctColor;
            TrapKeyColor = trapColor;

            ObjectivePhase = RoundObjectivePhase.Locked;
        }

        public void InitializeRoundObjectiveForTest(int startMinuteOfDay, int arrestDeadlineElapsedMinutes, LabKeyIdentity correctKey, LabKeyIdentity trapKey)
        {
            StartMinuteOfDay = startMinuteOfDay;
            ElapsedGameMinutes = 0;
            ArrestDeadlineElapsedMinutes = arrestDeadlineElapsedMinutes;
            CorrectLabKeyIdentity = correctKey;
            TrapLabKeyIdentity = trapKey != LabKeyIdentity.None
                ? trapKey
                : RoundKeyRules.DrawDistinct(UnityEngine.Random.Range).Trap;

            (LabKeyKind _, VaultKeyColor correctColor) = RoundClueDistributor.ExtractKindAndColor(CorrectLabKeyIdentity);
            (LabKeyKind _, VaultKeyColor trapColor) = RoundClueDistributor.ExtractKindAndColor(TrapLabKeyIdentity);
            CorrectKeyColor = correctColor;
            TrapKeyColor = trapColor;

            ObjectivePhase = RoundObjectivePhase.Locked;
        }

        private bool ValidateRoundObjectiveConfiguration(out string validationError)
        {
            validationError = null;
            return true;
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

            var readyPlayerIds = new List<int>(m_initialRoundPlayers.Count);
            var handlers = new List<PlayerRoundClueHandler>(m_initialRoundPlayers.Count);
            for (int index = 0; index < m_initialRoundPlayers.Count; index++)
            {
                PlayerRef player = m_initialRoundPlayers[index];
                if (Runner.GetPlayerObject(player) == null)
                {
                    return;
                }

                NetworkObject playerObject = Runner.GetPlayerObject(player);
                PlayerRoundClueHandler handler = playerObject.GetComponentInChildren<PlayerRoundClueHandler>();
                if (handler == null)
                {
                    return;
                }

                readyPlayerIds.Add(player.RawEncoded);
                handlers.Add(handler);
            }

            var playerIds = new List<int>(m_initialRoundPlayers.Count);
            for (int index = 0; index < m_initialRoundPlayers.Count; index++)
            {
                playerIds.Add(m_initialRoundPlayers[index].RawEncoded);
            }

            if (!InitialRoundParticipants.AreAllReady(playerIds, readyPlayerIds))
            {
                return;
            }

            int arrestMinuteOfDay = RoundClockRules.ToMinuteOfDay(StartMinuteOfDay, ArrestDeadlineElapsedMinutes);
            IReadOnlyDictionary<int, IReadOnlyList<RoundClueDTO>> assignments = RoundClueDistributor.Distribute(
                playerIds,
                CorrectLabKeyIdentity,
                TrapLabKeyIdentity,
                arrestMinuteOfDay);
            for (int index = 0; index < m_initialRoundPlayers.Count; index++)
            {
                var assignedClues = assignments[m_initialRoundPlayers[index].RawEncoded];
                var payload = new RoundClueDTO[assignedClues.Count];
                for (int clueIndex = 0; clueIndex < assignedClues.Count; clueIndex++)
                {
                    payload[clueIndex] = assignedClues[clueIndex];
                }

                handlers[index].RPC_ReceiveRoundClues(payload);
            }

            m_hasDistributedRoundClues = true;
        }

        private void TryGrantStartingEmojiLoadout()
        {
            if (m_startingEmojiLoadout == null || !HasStateAuthority || CurrentState != GameState.Playing)
            {
                return;
            }

            foreach (PlayerRef player in Runner.ActivePlayers)
            {
                NetworkObject playerObj = Runner.GetPlayerObject(player);
                if (playerObj != null)
                {
                    PlayerInventory inventory = playerObj.GetComponentInChildren<PlayerInventory>();
                    if (inventory != null && !inventory.HasGrantedStartingLoadout)
                    {
                        inventory.Internal_TryGrantStartingLoadout(m_startingEmojiLoadout);
                    }
                }
            }
        }

        private void CaptureInitialRoundPlayers()
        {
            m_initialRoundPlayers.Clear();
            foreach (PlayerRef player in Runner.ActivePlayers)
            {
                m_initialRoundPlayers.Add(player);
            }

            m_initialRoundPlayers.Sort((left, right) => left.RawEncoded.CompareTo(right.RawEncoded));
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
            if (Runner == null || !Runner.IsServer || NetworkManagerInjected == null || !m_lobbyReturnRequestState.CanAttempt)
            {
                return;
            }

            NetworkOperationResult result = NetworkManagerInjected.LoadGameScene(NetworkManagerInjected.LobbySceneIndex);
            if (m_lobbyReturnRequestState.RecordResult(result))
            {
                StateTimer = TickTimer.None;
                m_lobbyReturnRetryTimer = TickTimer.None;
                return;
            }

            if (m_lobbyReturnRequestState.CanAttempt)
            {
                m_lobbyReturnRetryTimer = TickTimer.CreateFromSeconds(Runner, m_lobbyReturnRetryDelaySeconds);
            }
            else
            {
                m_lobbyReturnRetryTimer = TickTimer.None;
                Debug.LogError($"[GameManager] 로비 복귀 씬 전환 요청이 {LobbyReturnRequestState.MaxAttempts}회 실패하여 재시도를 중단합니다. 마지막 상태: {result.Status}, 사유: {result.Message}");
            }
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

        #region 일반문 근접 제어
        /// <summary>
        /// [기능]: 등록된 일반문 목록과 닫힘 중심 좌표의 유효성을 검사하고 최초 1회만 캐싱합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ValidateStandardDoorConfiguration()
        {
            if (m_hasValidatedStandardDoorConfiguration)
            {
                return;
            }

            m_hasValidatedStandardDoorConfiguration = true;
            m_standardDoorClosedWorldCenters.Clear();
            m_standardDoorValidEntries.Clear();

            if (m_standardDoors == null)
            {
                Debug.LogError("[GameManager] 일반문 배열이 null입니다.", this);
                return;
            }

            if (m_standardDoors.Length > StandardDoorProximityRules.MaxDoorCount)
            {
                Debug.LogError($"[GameManager] 일반문 설정 수가 최대 지원 수량({StandardDoorProximityRules.MaxDoorCount}개)을 초과했습니다: {m_standardDoors.Length}개", this);
                for (int i = 0; i < m_standardDoors.Length; i++)
                {
                    m_standardDoorClosedWorldCenters.Add(Vector3.zero);
                    m_standardDoorValidEntries.Add(false);
                    Debug.LogError($"[GameManager] 일반문 {i}번이 최대 수량 초과로 무효 처리되었습니다.", this);
                }
                return;
            }

            Vector3[] centers = new Vector3[m_standardDoors.Length];
            bool[] validFlags = ValidateStandardDoorEntries(m_standardDoors, centers);

            for (int i = 0; i < m_standardDoors.Length; i++)
            {
                m_standardDoorClosedWorldCenters.Add(centers[i]);
                m_standardDoorValidEntries.Add(validFlags[i]);

                if (!validFlags[i])
                {
                    Debug.LogError($"[GameManager] 일반문 {i}번이 유효하지 않습니다. 문 오브젝트가 없거나 초기화에 실패했습니다.", this);
                }
            }
        }

        /// <summary>
        /// [기능]: 활성 플레이어들의 위치를 수집하여 서버 권위로 일반문 개방 비트마스크를 계산하고 갱신합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateStandardDoorOpenMask()
        {
            if (m_standardDoors == null || m_standardDoors.Length == 0)
            {
                return;
            }

            ValidateStandardDoorConfiguration();

            m_standardDoorActivePlayerPositions.Clear();
            foreach (PlayerRef player in Runner.ActivePlayers)
            {
                NetworkObject playerObject = Runner.GetPlayerObject(player);
                if (playerObject != null && playerObject.IsValid)
                {
                    m_standardDoorActivePlayerPositions.Add(playerObject.transform.position);
                }
            }

            if (TryCalculateStandardDoorOpenMaskForServer(
                m_standardDoorClosedWorldCenters,
                m_standardDoorValidEntries,
                m_standardDoorActivePlayerPositions,
                m_standardDoorOpenDistance,
                m_standardDoorNearestPlayerSquaredDistances,
                out uint calculatedMask,
                out string error))
            {
                if (StandardDoorProximityRules.ShouldWriteNetworkMask(Runner.IsServer, StandardDoorOpenMask, calculatedMask))
                {
                    StandardDoorOpenMask = calculatedMask;
                }
            }
            else if (!string.IsNullOrEmpty(error))
            {
                Debug.LogError($"[GameManager] 일반문 비트마스크 계산 실패: {error}", this);
            }
        }

        /// <summary>
        /// [기능]: 복제된 일반문 개방 비트마스크 변경 시 문 개방 상태를 클라이언트 렌더링 트윈과 함께 적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OnStandardDoorOpenMaskChanged()
        {
            ApplyStandardDoorOpenMask(m_standardDoors, StandardDoorOpenMask, false);
        }

        /// <summary>
        /// [기능]: 일반문 목록 및 닫힘 중심 좌표의 유효성을 판정하고 유효 여부와 좌표를 반환하는 seam 메서드입니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool[] ValidateStandardDoorEntries(IReadOnlyList<DoorTweenController> doors, Vector3[] closedWorldCenters)
        {
            if (doors == null)
            {
                return Array.Empty<bool>();
            }

            int count = doors.Count;
            bool[] validFlags = new bool[count];

            for (int i = 0; i < count; i++)
            {
                DoorTweenController door = doors[i];
                if (door != null && door.TryGetClosedWorldCenter(out Vector3 center))
                {
                    validFlags[i] = true;
                    if (closedWorldCenters != null && i < closedWorldCenters.Length)
                    {
                        closedWorldCenters[i] = center;
                    }
                }
                else
                {
                    validFlags[i] = false;
                    if (closedWorldCenters != null && i < closedWorldCenters.Length)
                    {
                        closedWorldCenters[i] = Vector3.zero;
                    }
                }
            }

            return validFlags;
        }

        /// <summary>
        /// [기능]: 유효한 일반문별로 가장 가까운 플레이어와의 제곱거리를 수집하여 출력 버퍼에 저장하는 seam 메서드입니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void CollectStandardDoorNearestDistances(
            IReadOnlyList<Vector3> closedWorldCenters,
            IReadOnlyList<bool> validDoors,
            IReadOnlyList<Vector3> activePlayerPositions,
            List<float?> output)
        {
            if (output == null)
            {
                return;
            }

            output.Clear();

            if (closedWorldCenters == null || validDoors == null)
            {
                return;
            }

            int count = Math.Min(closedWorldCenters.Count, validDoors.Count);
            bool hasPlayers = activePlayerPositions != null && activePlayerPositions.Count > 0;

            for (int i = 0; i < count; i++)
            {
                if (!validDoors[i] || !hasPlayers)
                {
                    output.Add(null);
                    continue;
                }

                Vector3 doorCenter = closedWorldCenters[i];
                float minSqrDist = float.MaxValue;

                for (int p = 0; p < activePlayerPositions.Count; p++)
                {
                    float sqrDist = (activePlayerPositions[p] - doorCenter).sqrMagnitude;
                    if (sqrDist < minSqrDist)
                    {
                        minSqrDist = sqrDist;
                    }
                }

                output.Add(minSqrDist);
            }
        }

        /// <summary>
        /// [기능]: 거리 수집 결과를 기반으로 서버용 일반문 개방 비트마스크를 계산하는 seam 메서드입니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool TryCalculateStandardDoorOpenMaskForServer(
            IReadOnlyList<Vector3> closedWorldCenters,
            IReadOnlyList<bool> validDoors,
            IReadOnlyList<Vector3> activePlayerPositions,
            float openDistance,
            List<float?> distanceBuffer,
            out uint mask,
            out string error)
        {
            CollectStandardDoorNearestDistances(closedWorldCenters, validDoors, activePlayerPositions, distanceBuffer);
            return StandardDoorProximityRules.TryCalculateOpenMask(distanceBuffer, openDistance, out mask, out error);
        }

        /// <summary>
        /// [기능]: 일반문 목록에 비트마스크 개방 상태를 적용하는 seam 메서드입니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void ApplyStandardDoorOpenMask(IReadOnlyList<DoorTweenController> doors, uint openMask, bool immediate)
        {
            if (doors == null)
            {
                return;
            }

            int count = doors.Count;
            for (int i = 0; i < count; i++)
            {
                DoorTweenController door = doors[i];
                if (door != null)
                {
                    bool isOpen = (openMask & (1u << i)) != 0u;
                    door.SetOpen(isOpen, immediate);
                }
            }
        }
        #endregion
    }
}

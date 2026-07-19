using Fusion;
using System;
using UnityEngine;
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
        [SerializeField] private float m_roundTime = 180f;

        [Tooltip("활성화 시 서버 시작 즉시 게임을 시작하고, 플레이어에게 초기 아이템을 지급합니다.")]
        [SerializeField] private bool m_isTestMode = false;

        [Header("인게임 시계 설정")]
        [SerializeField, Range(0, 23)] private int m_startHour = 16;
        [SerializeField, Range(0, 59)] private int m_startMinute = 30;
        [SerializeField, Min(0.1f)] private float m_realSecondsPerGameMinute = 2.0f;

        [Tooltip("게임 종료 연출 후 로비로 복귀하기까지의 시간입니다.")]
        [SerializeField, Min(0.1f)] private float m_endingDuration = 5.0f;

        [Tooltip("로비 복귀 씬 전환 요청이 실패하거나 거절된 뒤 다시 시도하기까지의 시간입니다.")]
        [SerializeField, Min(0.1f)] private float m_lobbyReturnRetryDelaySeconds = 1.0f;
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

        /// <summary>
        /// [설명]: 다음 게임 내 1분 갱신 시점을 나타냅니다.
        /// </summary>
        [Networked]
        private TickTimer GameMinuteTimer { get; set; }

        public int CurrentGameHour
        {
            get
            {
                int totalMinutes = ClockLogic != null
                    ? ClockLogic.CalculateTotalMinutes(m_startHour, m_startMinute, ElapsedGameMinutes)
                    : ((m_startHour * 60) + m_startMinute + ElapsedGameMinutes) % (24 * 60);
                return ClockLogic != null ? ClockLogic.CalculateHour(totalMinutes) : totalMinutes / 60;
            }
        }

        public int CurrentGameMinute
        {
            get
            {
                int totalMinutes = ClockLogic != null
                    ? ClockLogic.CalculateTotalMinutes(m_startHour, m_startMinute, ElapsedGameMinutes)
                    : ((m_startHour * 60) + m_startMinute + ElapsedGameMinutes) % (24 * 60);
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
        #endregion

        #region 이벤트
        /// <summary>
        /// [설명]: 게임 상태가 변경되었을 때 발생하며, 새로운 상태를 인자로 전달합니다.
        /// </summary>
        public event Action<GW_Devpirot.Managers.GameState> OnGameStateChanged;
        public event Action<int, int> OnGameClockChanged;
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
            StateTimer = TickTimer.CreateFromSeconds(Runner, m_roundTime);
            ElapsedGameMinutes = 0;
            GameMinuteTimer = TickTimer.CreateFromSeconds(Runner, m_realSecondsPerGameMinute);
            m_lobbyReturnRequestState.Reset();
            m_lobbyReturnRetryTimer = TickTimer.None;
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
            GameState nextState = CurrentState;
            if (!StageEndTransition.TryEnd(Runner.IsServer, ref nextState, ClearPlayerBagsForStageEnd))
            {
                return;
            }

            CurrentState = nextState;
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
                    if (StateTimer.Expired(Runner))
                    {
                        EndGame();
                    }
                    break;
                case GameState.Ending:
                    if (!m_lobbyReturnRequestState.HasAcceptedRequest
                        && m_lobbyReturnRequestState.CanAttempt
                        && StateTimer.Expired(Runner)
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
    }
}

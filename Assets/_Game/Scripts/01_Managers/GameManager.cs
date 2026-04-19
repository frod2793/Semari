using Fusion;
using System;
using UnityEngine;

namespace GW_Devpirot.Managers
{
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
        #endregion

        #region 이벤트
        /// <summary>
        /// [설명]: 게임 상태가 변경되었을 때 발생하며, 새로운 상태를 인자로 전달합니다.
        /// </summary>
        public event Action<GW_Devpirot.Managers.GameState> OnGameStateChanged;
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

                if (m_isTestMode)
                {
                    Debug.Log("[GameManager] 테스트 모드 활성화됨. 즉시 게임을 시작합니다.");
                    StartGame();
                }
                else
                {
                    CurrentState = GameState.Waiting;
                }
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
                UpdateGameState();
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
            if (!Runner.IsServer) return;

            CurrentState = GameState.Playing;
            StateTimer = TickTimer.CreateFromSeconds(Runner, m_roundTime);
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
            if (!Runner.IsServer) return;

            CurrentState = GameState.Ending;
            StateTimer = TickTimer.None;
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
                    // [참고]: 결과 연출 후 대기 로비로의 전환 로직 필요
                    break;
            }
        }
        #endregion
    }
}

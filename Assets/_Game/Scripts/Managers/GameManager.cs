using Fusion;
using System;
using UnityEngine;

namespace GW_Devpirot.Managers
{
    public enum GameState
    {
        Waiting = 0,
        Playing = 1,
        Ending = 2
    }

    /// <summary>
    /// [기능]: 게임의 전반적인 상태(대기, 진행, 종료)와 타이머, 점수 등을 관리하는 매니저입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class GameManager : NetworkBehaviour
    {
        private static GameManager s_instance;
        public static GameManager Instance => s_instance;

        [Header("게임 설정 (Game Settings)")]
        [SerializeField] private float m_roundTime = 180f; // 3분

        [Header("네트워크 상태 (Network State)")]
        [Networked, OnChangedRender(nameof(OnStateChanged))] 
        public GameState CurrentState { get; set; }
        
        [Networked] public TickTimer StateTimer { get; set; }

        public event Action<GameState> OnGameStateChanged;

        private void Awake()
        {
            if (s_instance == null) s_instance = this;
            else Destroy(gameObject);
        }

        public override void Spawned()
        {
            if (Runner.IsServer)
            {
                CurrentState = GameState.Waiting;
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (Runner.IsServer)
            {
                UpdateGameState();
            }
        }

        private void UpdateGameState()
        {
            switch (CurrentState)
            {
                case GameState.Waiting:
                    // TODO: 플레이어 수 체크 후 자동 시작 로직 추가 가능
                    break;
                case GameState.Playing:
                    if (StateTimer.Expired(Runner))
                    {
                        EndGame();
                    }
                    break;
                case GameState.Ending:
                    // 결과 화면 표시 후 대기 상태로 복귀 or 방 폭파
                    break;
            }
        }

        public void StartGame()
        {
            if (!Runner.IsServer) return;

            CurrentState = GameState.Playing;
            StateTimer = TickTimer.CreateFromSeconds(Runner, m_roundTime);
            Debug.Log("[GameManager] Game Started!");
        }

        public void EndGame()
        {
            if (!Runner.IsServer) return;

            CurrentState = GameState.Ending;
            StateTimer = TickTimer.None;
            Debug.Log("[GameManager] Game Ended!");
        }

        public void OnStateChanged()
        {
            Debug.Log($"[GameManager] State Sync: {CurrentState}");
            OnGameStateChanged?.Invoke(CurrentState);
        }
    }
}

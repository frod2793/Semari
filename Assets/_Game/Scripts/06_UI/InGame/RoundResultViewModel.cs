using System;
using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Managers;
using GW_Devpirot.Network;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;
using VContainer.Unity;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 인게임 라운드 결과 단계(Cleared/Arrested)를 감지하여 결과 UI 표시 및 로비 이동 요청을 중계하는 뷰모델입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class RoundResultViewModel : IStartable, IDisposable
    {
        #region 내부 필드
        private readonly GameManager m_gameManager;
        private readonly NetworkManager m_networkManager;
        private readonly RoundResultView m_view;
        private bool m_hasStartedResult;
        #endregion

        public RoundResultDTO CurrentResultDTO { get; private set; }

        #region 초기화
        /// <summary>
        /// [기능]: GameManager, NetworkManager와 RoundResultView 의존성을 주입받아 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public RoundResultViewModel(GameManager gameManager, NetworkManager networkManager, RoundResultView view)
        {
            m_gameManager = gameManager;
            m_networkManager = networkManager;
            m_view = view;
        }

        public RoundResultViewModel(GameManager gameManager, RoundResultView view)
            : this(gameManager, null, view)
        {
        }
        #endregion

        #region VContainer 생명주기
        public void Start()
        {
            if (m_gameManager != null)
            {
                m_gameManager.OnObjectivePhaseChanged += HandleObjectivePhaseChanged;
            }

            if (m_view != null)
            {
                m_view.OnLobbyRequested += HandleLobbyRequested;
            }

            if (m_gameManager != null && m_gameManager.Object != null && m_gameManager.Object.IsValid)
            {
                HandleObjectivePhaseChanged(m_gameManager.ObjectivePhase);
            }
        }

        public void Dispose()
        {
            if (m_gameManager != null)
            {
                m_gameManager.OnObjectivePhaseChanged -= HandleObjectivePhaseChanged;
            }

            if (m_view != null)
            {
                m_view.OnLobbyRequested -= HandleLobbyRequested;
            }
        }
        #endregion

        #region 이벤트 핸들러
        private void HandleObjectivePhaseChanged(RoundObjectivePhase phase)
        {
            if (m_hasStartedResult || !RoundObjectiveTransition.IsTerminal(phase))
            {
                return;
            }

            m_hasStartedResult = true;

            var playerResults = new List<PlayerRoundResultDTO>();
            NetworkRunner runner = m_gameManager != null ? m_gameManager.Runner : (m_networkManager != null ? m_networkManager.Runner : null);
            if (runner != null && runner.IsRunning)
            {
                foreach (PlayerRef player in runner.ActivePlayers)
                {
                    NetworkObject playerObj = runner.GetPlayerObject(player);
                    int currency = 0;
                    if (playerObj != null)
                    {
                        PlayerInventory inv = playerObj.GetComponentInChildren<PlayerInventory>();
                        if (inv != null)
                        {
                            currency = inv.StageCurrency;
                        }
                    }

                    playerResults.Add(new PlayerRoundResultDTO
                    {
                        PlayerId = player.RawEncoded,
                        StageCurrency = currency,
                        IsEscaped = (phase == RoundObjectivePhase.Cleared)
                    });
                }
            }

            CurrentResultDTO = new RoundResultDTO
            {
                ObjectivePhase = phase,
                TotalParticipants = playerResults.Count,
                PlayerResults = playerResults
            };

            if (m_view != null)
            {
                m_view.Play(CurrentResultDTO);
            }
        }

        private void HandleLobbyRequested()
        {
            if (m_gameManager != null)
            {
                m_gameManager.RequestReturnToLobby();
            }
        }
        #endregion
    }
}

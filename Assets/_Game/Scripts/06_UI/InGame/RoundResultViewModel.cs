using System;
using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Managers;
using GW_Devpirot.Network;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;
using VContainer.Unity;
using VContainer;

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
        private bool m_hasRequestedLobby;
        private readonly PauseMenuLogic m_pauseMenuLogic;
        #endregion

        public RoundResultDTO CurrentResultDTO { get; private set; }
        public bool IsDetailVisible { get; private set; }

        #region 초기화
        /// <summary>
        /// [기능]: GameManager, NetworkManager와 RoundResultView 의존성을 주입받아 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public RoundResultViewModel(GameManager gameManager, NetworkManager networkManager, RoundResultView view, PauseMenuLogic pauseMenuLogic = null)
        {
            m_gameManager = gameManager;
            m_networkManager = networkManager;
            m_view = view;
            m_pauseMenuLogic = pauseMenuLogic;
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
                m_view.OnDetailsRequested += HandleDetailsRequested;
                m_view.OnSummaryRequested += HandleSummaryRequested;
                m_view.OnPresentationClosed += HandlePresentationClosed;
            }

            if (m_gameManager != null && m_gameManager.Object != null && m_gameManager.Object.IsValid)
            {
                HandleObjectivePhaseChanged(m_gameManager.ObjectivePhase);
            }
        }

        public void Dispose()
        {
            HandlePresentationClosed();
            if (m_gameManager != null)
            {
                m_gameManager.OnObjectivePhaseChanged -= HandleObjectivePhaseChanged;
            }

            if (m_view != null)
            {
                m_view.OnLobbyRequested -= HandleLobbyRequested;
                m_view.OnDetailsRequested -= HandleDetailsRequested;
                m_view.OnSummaryRequested -= HandleSummaryRequested;
                m_view.OnPresentationClosed -= HandlePresentationClosed;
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

            var playerResults = new List<PlayerRoundResultDTO>();
            NetworkRunner runner = m_gameManager != null ? m_gameManager.Runner : (m_networkManager != null ? m_networkManager.Runner : null);
            if (runner != null && runner.IsRunning)
            {
                foreach (PlayerRef player in runner.ActivePlayers)
                {
                    NetworkObject playerObj = runner.GetPlayerObject(player);
                    int currency = 0;
                    int characterId = -1;
                    if (playerObj != null && playerObj.IsValid)
                    {
                        NetworkCharacterBridge bridge = playerObj.GetComponentInChildren<NetworkCharacterBridge>();
                        characterId = bridge != null ? bridge.CharacterId : -1;
                        PlayerInventory inv = playerObj.GetComponentInChildren<PlayerInventory>();
                        if (inv != null)
                        {
                            currency = inv.StageCurrency;
                        }
                    }

                    playerResults.Add(new PlayerRoundResultDTO
                    {
                        PlayerId = player.RawEncoded,
                        CharacterId = characterId,
                        StageCurrency = currency,
                        IsEscaped = (phase == RoundObjectivePhase.Cleared)
                    });
                }
            }

            playerResults.Sort((left, right) => left.PlayerId.CompareTo(right.PlayerId));
            PresentResult(new RoundResultDTO
            {
                ObjectivePhase = phase,
                TotalParticipants = playerResults.Count,
                PlayerResults = playerResults
            });
        }

        /// <summary>
        /// [기능]: 수집한 결과를 한 번 저장하고 입력을 차단한 뒤 기존 연출을 시작합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void PresentResult(RoundResultDTO result)
        {
            if (m_hasStartedResult || !RoundObjectiveTransition.IsTerminal(result.ObjectivePhase))
            {
                return;
            }
            m_hasStartedResult = true;
            CurrentResultDTO = result;
            IsDetailVisible = result.ObjectivePhase == RoundObjectivePhase.Cleared;
            m_pauseMenuLogic?.SetResultInputBlocked(true);

            if (m_view != null)
            {
                m_view.Play(CurrentResultDTO);
            }
        }

        private void HandleLobbyRequested()
        {
            if (!m_hasStartedResult || m_hasRequestedLobby)
            {
                return;
            }
            m_hasRequestedLobby = true;
            if (m_gameManager != null)
            {
                m_gameManager.RequestReturnToLobby();
            }
        }
        /// <summary>
        /// [기능]: 실패 결과의 상세 표시를 명시적으로 요청합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleDetailsRequested() => SetDetailVisible(true);

        /// <summary>
        /// [기능]: 실패 결과의 요약 표시를 명시적으로 요청합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleSummaryRequested() => SetDetailVisible(false);

        /// <summary>
        /// [기능]: 동일 DTO를 유지하며 중복 목적 상태와 로비 이동 후 요청을 무시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void SetDetailVisible(bool visible)
        {
            if (!m_hasStartedResult || m_hasRequestedLobby || CurrentResultDTO.ObjectivePhase == RoundObjectivePhase.Cleared
                || IsDetailVisible == visible)
            {
                return;
            }
            IsDetailVisible = visible;
            if (m_view != null)
            {
                m_view.SetDetailVisible(visible);
            }
        }

        /// <summary>
        /// [기능]: 결과 UI 종료 또는 로비 씬 전환 시 커서를 잠그지 않고 입력 차단 소유권을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandlePresentationClosed() => m_pauseMenuLogic?.SetResultInputBlocked(false);
        #endregion
    }
}

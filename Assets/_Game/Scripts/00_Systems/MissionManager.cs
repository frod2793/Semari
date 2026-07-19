using Fusion;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GW_Devpirot.Data;
using GW_Devpirot.Player;
using GW_Devpirot.Managers;
using VContainer;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 서버 권위로 미션을 생성, 분배 및 성공 여부를 판별하는 핵심 시스템 클래스입니다.
    /// [설명]: 각 구역(게이트)마다 새로운 조건들을 무작위로 선정하고 플레이어에게 분배합니다.
    /// </summary>
    public class MissionManager : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("참조")]
        [Tooltip("[설명]: 게이트 개방을 관리하는 스테이지 매니저입니다.")]
        [SerializeField] private StageManager m_stageManager;
        #endregion

        #region 내부 필드
        /// <summary>
        /// [설명]: 현재 구역에서 활성화된 전체 미션 조각들입니다. (서버 전용 데이터)
        /// </summary>
        private List<MissionComponentDTO> m_activeMissionPieces = new List<MissionComponentDTO>();
        private readonly MissionProgressLogic m_progressLogic = new MissionProgressLogic();
        /// <summary>
        /// [설명]: 현재 틱에 미션을 받을 준비가 완료된 플레이어 핸들러 재사용 버퍼입니다.
        /// </summary>
        private readonly List<PlayerMissionHandler> m_readyPlayerHandlers = new List<PlayerMissionHandler>();
        /// <summary>
        /// [설명]: 현재 활성 플레이어 식별자 재사용 버퍼입니다.
        /// </summary>
        private readonly List<int> m_activePlayerIds = new List<int>();
        /// <summary>
        /// [설명]: 유효한 미션 핸들러를 가진 플레이어 식별자 재사용 버퍼입니다.
        /// </summary>
        private readonly List<int> m_readyPlayerIds = new List<int>();
        /// <summary>
        /// [설명]: 준비 판정 시 활성 플레이어 식별자를 중복 없이 비교하는 재사용 집합입니다.
        /// </summary>
        private readonly HashSet<int> m_activePlayerIdSet = new HashSet<int>();
        /// <summary>
        /// [설명]: 준비 판정 시 유효한 핸들러 식별자를 중복 없이 비교하는 재사용 집합입니다.
        /// </summary>
        private readonly HashSet<int> m_readyPlayerIdSet = new HashSet<int>();
        private bool m_hasGeneratedCurrentMission;
        private bool m_isMissionCompleted;
        private float m_missionStartSimulationTime;

        [Inject]
        public GameManager GameManagerInjected { get; set; }
        #endregion

        #region 네트워크 생명주기
        public override void Spawned()
        {
            if (Runner.IsServer)
            {
                Debug.Log("[미션] MissionManager 스폰됨 (서버)");
            }
        }

        /// <summary>
        /// [기능]: 게임 시작 후 플레이어 스폰이 완료되는 즉시 현재 구역의 미션을 자동 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비활성 디버그 버튼에 의존하던 미션 시작 경로를 서버 틱에 연결했습니다.
        /// </summary>
        public override void FixedUpdateNetwork()
        {
            if (!Object.HasStateAuthority || m_hasGeneratedCurrentMission || GameManagerInjected == null || GameManagerInjected.CurrentState != GameState.Playing)
            {
                return;
            }

            TryGenerateAndDistributeMissions();
        }
        #endregion

        #region 퍼블릭 메서드 (API)
        /// <summary>
        /// [기능]: 새로운 미션을 생성하고 플레이어들에게 파편화하여 분배합니다.
        /// </summary>
        public void func_GenerateAndDistributeMissions()
        {
            TryGenerateAndDistributeMissions();
        }

        /// <summary>
        /// [기능]: 서버 권위와 전원 준비 상태를 재검증한 뒤 새로운 미션을 생성하고 분배합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 활성 플레이어 전원의 유효한 미션 핸들러가 준비된 경우에만 분배하도록 장벽을 추가했습니다.
        /// </summary>
        /// <returns>모든 플레이어에게 미션 분배를 완료했으면 true입니다.</returns>
        private bool TryGenerateAndDistributeMissions()
        {
            if (!Object.HasStateAuthority)
            {
                return false;
            }

            if (!TryGetReadyPlayerHandlers(m_readyPlayerHandlers))
            {
                return false;
            }

            m_activeMissionPieces.Clear();
            m_isMissionCompleted = false;

            // 2. MissionGenerator를 통한 생성 및 분배 계산
            var distribution = MissionGenerator.GenerateAndDistribute(m_readyPlayerHandlers.Count, m_readyPlayerIds);
            if (distribution == null)
            {
                return false;
            }

            // 3. 전체 활성 미션 조각 수집 (나중에 전체 공개용)
            foreach (var pieceList in distribution.Values)
            {
                foreach (var piece in pieceList)
                {
                    if (!m_activeMissionPieces.Contains(piece)) // 실제로는 IsSameCondition 체크가 필요할 수 있음
                    {
                        m_activeMissionPieces.Add(piece);
                    }

                }
            }

            m_progressLogic.Configure(m_activeMissionPieces);

            // 4. 각 플레이어에게 정보 전송
            foreach (var handler in m_readyPlayerHandlers)
            {
                handler.ClearConditions();
                handler.RPC_ClearConditions();
                int pId = handler.Object.InputAuthority.RawEncoded;
                
                if (distribution.ContainsKey(pId))
                {
                    foreach (var piece in distribution[pId])
                    {
                        handler.RPC_ReceiveCondition(piece);
                    }
                }
            }

            Debug.Log($"[미션] 새로운 구역 미션 생성 및 분배 완료. (총 {m_activeMissionPieces.Count}개 조각)");
            m_missionStartSimulationTime = Runner.SimulationTime;
            m_hasGeneratedCurrentMission = true;
            return true;
        }

        /// <summary>
        /// [기능]: 서버가 확정한 플레이어 행동을 현재 미션과 대조하고 충족 시 완료 처리합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실제 입력 경로가 미션 완료 판정으로 이어지도록 서버 권위 행동 보고 API를 추가했습니다.
        /// </summary>
        /// <param name="actor">행동을 수행한 플레이어입니다.</param>
        /// <param name="behavior">서버가 검증한 행동 유형입니다.</param>
        public void ReportBehavior(PlayerRef actor, EMissionBehavior behavior)
        {
            if (!Object.HasStateAuthority || !m_hasGeneratedCurrentMission || m_isMissionCompleted)
            {
                return;
            }

            float elapsedSeconds = Runner.SimulationTime - m_missionStartSimulationTime;
            if (!m_progressLogic.CanComplete(behavior, elapsedSeconds))
            {
                Debug.Log($"[MissionManager] 미션 조건과 일치하지 않는 행동을 무시합니다: 플레이어={actor}, 행동={behavior}, 경과={elapsedSeconds:F1}초, 요구시간={m_progressLogic.TimeConstraintSeconds:F1}초");
                return;
            }

            Debug.Log($"[MissionManager] 미션 행동을 확인했습니다: 플레이어={actor}, 행동={behavior}");
            func_CompleteCurrentMission();
        }

        /// <summary>
        /// [기능]: 미션 완수 시 게이트를 열고 모든 정보를 공개합니다.
        /// </summary>
        public void func_CompleteCurrentMission()
        {
            if (!Object.HasStateAuthority)
            {
                return;
            }

            if (m_isMissionCompleted)
            {
                return;
            }

            m_isMissionCompleted = true;

            if (m_stageManager != null)
            {
                m_stageManager.func_OpenCurrentGate();
            }

            var allPiecesArray = m_activeMissionPieces.ToArray();
            foreach (var handler in GetActivePlayerHandlers())
            {
                handler.RPC_ReceiveAllConditions(allPiecesArray);
            }

            if (m_stageManager != null && m_stageManager.HasRemainingGate)
            {
                m_hasGeneratedCurrentMission = false;
            }
        }

        /// <summary>
        /// [기능]: 특정 플레이어에게 랜덤 정보를 추가 공개합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 프리팹 분할 아키텍처에 맞추어 GetComponentInChildren으로 PlayerMissionHandler 탐색
        /// </summary>
        public void func_RevealRandomConditionToPlayer(PlayerRef targetPlayer)
        {
            if (!Object.HasStateAuthority)
            {
                return;
            }

            var playerObj = Runner.GetPlayerObject(targetPlayer);
            if (playerObj == null)
            {
                return;
            }

            var handler = playerObj.GetComponentInChildren<PlayerMissionHandler>();
            if (handler != null)
            {
                var unknownPieces = m_activeMissionPieces.FindAll(p => !handler.HasCondition(p));
                if (unknownPieces.Count > 0)
                {
                    handler.RPC_ReceiveCondition(unknownPieces[Random.Range(0, unknownPieces.Count)]);
                }
            }
        }
        #endregion

        #region 헬퍼 메서드
        /// <summary>
        /// [기능]: 활성 플레이어와 유효한 미션 핸들러를 재사용 버퍼에 수집하고 전원 준비 여부를 판정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 네트워크 스폰 중간 상태와 중복 핸들러를 미션 분배 준비 완료로 오인하지 않도록 검증합니다.
        /// </summary>
        /// <param name="handlers">준비 완료된 플레이어 핸들러를 받을 재사용 목록입니다.</param>
        /// <returns>활성 플레이어 전원이 서로 다른 유효한 핸들러를 가지면 true입니다.</returns>
        private bool TryGetReadyPlayerHandlers(List<PlayerMissionHandler> handlers)
        {
            handlers.Clear();
            m_activePlayerIds.Clear();
            m_readyPlayerIds.Clear();

            foreach (var playerRef in Runner.ActivePlayers)
            {
                int activePlayerId = playerRef.RawEncoded;
                m_activePlayerIds.Add(activePlayerId);

                var playerObject = Runner.GetPlayerObject(playerRef);
                if (playerObject == null || !playerObject.IsValid)
                {
                    continue;
                }

                var handler = playerObject.GetComponentInChildren<PlayerMissionHandler>();
                if (handler == null || handler.Object == null || !handler.Object.IsValid)
                {
                    continue;
                }

                int readyPlayerId = handler.Object.InputAuthority.RawEncoded;
                if (handlers.Contains(handler) || m_readyPlayerIds.Contains(readyPlayerId))
                {
                    return false;
                }

                handlers.Add(handler);
                m_readyPlayerIds.Add(readyPlayerId);
            }

            return MissionDistributionReadiness.AreAllPlayersReady(
                m_activePlayerIds,
                m_readyPlayerIds,
                m_activePlayerIdSet,
                m_readyPlayerIdSet);
        }

        /// <summary>
        /// [기능]: 현재 활동 중인 플레이어들의 미션 핸들러 목록을 수집합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 프리팹 분할 아키텍처에 맞추어 GetComponentInChildren으로 탐색
        /// </summary>
        private List<PlayerMissionHandler> GetActivePlayerHandlers()
        {
            var handlers = new List<PlayerMissionHandler>();
            foreach (var playerRef in Runner.ActivePlayers)
            {
                var playerObj = Runner.GetPlayerObject(playerRef);
                if (playerObj != null)
                {
                    var handler = playerObj.GetComponentInChildren<PlayerMissionHandler>();
                    if (handler != null)
                    {
                        handlers.Add(handler);
                    }
                }
            }
            return handlers;
        }
        #endregion
    }
}

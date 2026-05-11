using Fusion;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using GW_Devpirot.Data;
using GW_Devpirot.Player;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 서버 권위로 미션을 생성, 분배 및 성공 여부를 판별하는 핵심 시스템 클래스입니다.
    /// [설명]: 각 구역(게이트)마다 새로운 조건들을 무작위로 선정하고 플레이어에게 분배합니다.
    /// </summary>
    public class MissionManager : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("미션 설정")]
        [Tooltip("[설명]: 미션에 사용될 가능한 모든 조건들입니다.")]
        [SerializeField] private List<MissionConditionType> m_possibleConditions = new List<MissionConditionType>();

        [Tooltip("[설명]: 한 구역당 생성될 최소 조건 개수입니다.")]
        [SerializeField, Range(1, 10)] private int m_minConditions = 3;

        [Tooltip("[설명]: 한 구역당 생성될 최대 조건 개수입니다.")]
        [SerializeField, Range(1, 10)] private int m_maxConditions = 4;

        [Header("참조")]
        [Tooltip("[설명]: 게이트 개방을 관리하는 스테이지 매니저입니다.")]
        [SerializeField] private StageManager m_stageManager;
        #endregion

        #region 내부 필드
        /// <summary>
        /// [설명]: 현재 구역에서 활성화된 미션 조건들입니다. (서버만 보유)
        /// </summary>
        private List<MissionConditionType> m_activeMissions = new List<MissionConditionType>();
        #endregion

        #region 네트워크 생명주기
        public override void Spawned()
        {
            if (Runner.IsServer)
            {
                Debug.Log("[미션] MissionManager 스폰됨 (서버)");
            }
        }
        #endregion

        #region 퍼블릭 메서드 (API)
        /// <summary>
        /// [기능]: 현재 구역(게이트)에 대한 새로운 미션을 생성하고 플레이어들에게 파편화하여 분배합니다.
        /// </summary>
        public void func_GenerateAndDistributeMissions()
        {
            if (!Object.HasStateAuthority)
            {
                return;
            }

            m_activeMissions.Clear();

            int count = Random.Range(m_minConditions, m_maxConditions + 1);
            var shuffledPossible = m_possibleConditions.OrderBy(x => Random.value).ToList();
            
            for (int i = 0; i < Mathf.Min(count, shuffledPossible.Count); i++)
            {
                m_activeMissions.Add(shuffledPossible[i]);
            }

            Debug.Log($"[미션] 새로운 구역 진입: {m_activeMissions.Count}개의 미션 조건 생성됨.");

            var players = GetActivePlayerHandlers();
            if (players.Count == 0)
            {
                Debug.LogWarning("[미션] 정보를 분배할 플레이어가 없습니다.");
                return;
            }

            foreach (var handler in players)
            {
                handler.ClearConditions();
            }

            var conditionPool = new List<MissionConditionType>(m_activeMissions);
            while (conditionPool.Count > 0)
            {
                int condIdx = Random.Range(0, conditionPool.Count);
                int playerIdx = Random.Range(0, players.Count);

                players[playerIdx].RPC_ReceiveCondition(conditionPool[condIdx]);
                conditionPool.RemoveAt(condIdx);
            }

            foreach (var handler in players)
            {
                if (handler.RevealedConditions.Count == 0)
                {
                    int randMissionIdx = Random.Range(0, m_activeMissions.Count);
                    handler.RPC_ReceiveCondition(m_activeMissions[randMissionIdx]);
                }
            }
        }

        /// <summary>
        /// [기능]: 플레이어 중 누군가가 미션 조건을 완수했을 때 호출되어 게이트를 열고 모든 정보를 공개합니다.
        /// </summary>
        public void func_CompleteCurrentMission()
        {
            if (!Object.HasStateAuthority)
            {
                return;
            }

            Debug.Log("[미션] 현재 구역 미션 완수! 게이트 개방 및 정보 전체 공개 시작.");

            // 1. 게이트 개방
            if (m_stageManager != null)
            {
                m_stageManager.func_OpenCurrentGate();
            }

            // 2. 모든 플레이어에게 현재 구역의 모든 조건 공개
            MissionConditionType[] allConditionsArray = m_activeMissions.ToArray();
            var players = GetActivePlayerHandlers();
            
            foreach (var handler in players)
            {
                handler.RPC_ReceiveAllConditions(allConditionsArray);
            }
        }

        /// <summary>
        /// [기능]: 특정 플레이어에게 아직 모르는 미션 정보를 하나 더 공개합니다. (아이템 효과용)
        /// </summary>
        public void func_RevealRandomConditionToPlayer(PlayerRef targetPlayer)
        {
            if (!Object.HasStateAuthority)
            {
                return;
            }

            var playerObj = Runner.GetPlayerObject(targetPlayer);
            if (playerObj == null) return;

            if (playerObj.TryGetComponent(out PlayerMissionHandler handler))
            {
                var unknownMissions = m_activeMissions.Where(m => !handler.HasCondition(m)).ToList();
                if (unknownMissions.Count > 0)
                {
                    int randIdx = Random.Range(0, unknownMissions.Count);
                    handler.RPC_ReceiveCondition(unknownMissions[randIdx]);
                }
            }
        }
        #endregion

        #region 헬퍼 메서드
        private List<PlayerMissionHandler> GetActivePlayerHandlers()
        {
            return Runner.ActivePlayers
                .Select(p => Runner.GetPlayerObject(p))
                .Where(o => o != null)
                .Select(o => o.GetComponent<PlayerMissionHandler>())
                .Where(h => h != null)
                .ToList();
        }
        #endregion
    }
}

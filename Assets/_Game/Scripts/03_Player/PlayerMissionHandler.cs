using Fusion;
using System;
using System.Collections.Generic;
using UnityEngine;
using GW_Devpirot.Data;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어별로 할당된 미션 정보를 관리하고 동기화하는 컴포넌트입니다.
    /// [설명]: 서버로부터 자신만 볼 수 있는 미션 정보를 Target RPC를 통해 수신합니다.
    /// </summary>
    public class PlayerMissionHandler : NetworkBehaviour
    {
        #region 이벤트
        public event Action<MissionConditionType> OnConditionRevealed;
        public event Action<MissionConditionType[]> OnAllConditionsRevealed;
        public event Action OnConditionsCleared;
        #endregion

        #region 내부 필드
        /// <summary>
        /// [설명]: 현재 플레이어에게 공개된 미션 조건 리스트입니다.
        /// </summary>
        private List<MissionConditionType> m_revealedConditions = new List<MissionConditionType>();
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 공개된 조건 리스트의 읽기 전용 복사본을 반환합니다.
        /// </summary>
        public IReadOnlyList<MissionConditionType> RevealedConditions => m_revealedConditions;
        #endregion

        #region 네트워크 RPC
        /// <summary>
        /// [기능]: 서버가 특정 플레이어에게 미션 정보를 비밀리에 전달할 때 사용합니다.
        /// [설명]: RpcTargets.InputAuthority를 사용하여 해당 객체의 입력을 소유한 클라이언트에게만 전달됩니다.
        /// </summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
        public void RPC_ReceiveCondition(MissionConditionType condition)
        {
            if (condition == MissionConditionType.None)
            {
                return;
            }

            if (!m_revealedConditions.Contains(condition))
            {
                m_revealedConditions.Add(condition);
                Debug.Log($"[미션] 새로운 정보 공개됨: {condition}");
                OnConditionRevealed?.Invoke(condition);
            }
        }

        /// <summary>
        /// [기능]: 게이트 개방 등 미션 달성 시 모든 조건을 한 번에 공개할 때 사용합니다.
        /// </summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
        public void RPC_ReceiveAllConditions(MissionConditionType[] allConditions)
        {
            m_revealedConditions.Clear();
            m_revealedConditions.AddRange(allConditions);
            Debug.Log("[미션] 게이트 개방! 해당 구역의 모든 미션 조건이 공개되었습니다.");
            OnAllConditionsRevealed?.Invoke(allConditions);
        }
        #endregion

        #region 퍼블릭 메서드
        /// <summary>
        /// [설명]: 특정 조건이 이 플레이어에게 이미 공개되었는지 확인합니다.
        /// </summary>
        public bool HasCondition(MissionConditionType condition)
        {
            return m_revealedConditions.Contains(condition);
        }

        /// <summary>
        /// [설명]: 모든 공개된 정보를 초기화합니다. (새 게이트/구역 진입 시 호출)
        /// </summary>
        public void ClearConditions()
        {
            m_revealedConditions.Clear();
            OnConditionsCleared?.Invoke();
        }
        #endregion
    }
}

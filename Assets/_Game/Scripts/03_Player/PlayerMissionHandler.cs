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
        public event Action<MissionComponentDTO> OnConditionRevealed;
        public event Action<MissionComponentDTO[]> OnAllConditionsRevealed;
        public event Action OnConditionsCleared;
        #endregion

        #region 내부 필드
        /// <summary>
        /// [설명]: 현재 플레이어에게 공개된 미션 조건 리스트입니다.
        /// </summary>
        private List<MissionComponentDTO> m_revealedConditions = new List<MissionComponentDTO>();
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 공개된 조건 리스트의 읽기 전용 복사본을 반환합니다.
        /// </summary>
        public IReadOnlyList<MissionComponentDTO> RevealedConditions => m_revealedConditions;
        #endregion

        #region 생명주기
        public override void Spawned()
        {
            // [기능]: 내 캐릭터가 스폰되었을 때 UI와 바인딩
            if (Object.HasInputAuthority)
            {
                var missionHUD = FindObjectOfType<GW_Devpirot.UI.MissionUIView>();
                if (missionHUD != null)
                {
                    missionHUD.BindPlayerHandler(this);
                    Debug.Log("[미션] 로컬 플레이어 미션 HUD 바인딩 완료.");
                }
                else
                {
                    Debug.LogWarning("[미션] 씬에 MissionUIView가 존재하지 않습니다. HUD 바인딩 실패.");
                }
            }
        }
        #endregion

        #region 네트워크 RPC
        /// <summary>
        /// [기능]: 서버가 특정 플레이어에게 미션 정보를 비밀리에 전달할 때 사용합니다.
        /// [설명]: RpcTargets.InputAuthority를 사용하여 해당 객체의 입력을 소유한 클라이언트에게만 전달됩니다.
        /// </summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
        public void RPC_ReceiveCondition(MissionComponentDTO condition)
        {
            if (!condition.IsValid)
            {
                return;
            }

            // 중복 체크 (DTO의 내용이 같은지 확인)
            if (!m_revealedConditions.Exists(c => IsSameCondition(c, condition)))
            {
                m_revealedConditions.Add(condition);
                Debug.Log($"[미션] 새로운 정보 수신됨: {condition.Place}/{condition.Target}/{condition.Behavior}/{condition.Constraint}");
                OnConditionRevealed?.Invoke(condition);
            }
        }

        /// <summary>
        /// [기능]: 게이트 개방 등 미션 달성 시 모든 조건을 한 번에 공개할 때 사용합니다.
        /// </summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.InputAuthority)]
        public void RPC_ReceiveAllConditions(MissionComponentDTO[] allConditions)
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
        public bool HasCondition(MissionComponentDTO condition)
        {
            return m_revealedConditions.Exists(c => IsSameCondition(c, condition));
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

        #region 프라이빗 헬퍼
        private bool IsSameCondition(MissionComponentDTO a, MissionComponentDTO b)
        {
            return a.Place == b.Place && 
                   a.Target == b.Target && 
                   a.Behavior == b.Behavior && 
                   a.Constraint == b.Constraint && 
                   a.DetailData == b.DetailData;
        }
        #endregion
    }
}

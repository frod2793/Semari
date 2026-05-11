using Fusion;
using UnityEngine;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 스테이지 내 구역(Zone)과 게이트(Gate) 개방을 관리하는 매니저입니다.
    /// [설명]: 미션 매니저에서 미션 완수 신호를 받으면 다음 구역으로 가는 게이트를 엽니다.
    /// </summary>
    public class StageManager : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("스테이지 설정")]
        [Tooltip("[설명]: 각 구역을 막고 있는 게이트 오브젝트 배열입니다.")]
        [SerializeField] private GameObject[] m_gates;
        #endregion

        #region 네트워크 속성
        /// <summary>
        /// [설명]: 현재 활성화된(플레이어들이 위치한) 구역의 인덱스입니다.
        /// </summary>
        [Networked] public int CurrentZoneIndex { get; set; }
        #endregion

        #region 퍼블릭 메서드
        /// <summary>
        /// [기능]: 현재 구역의 게이트를 열고 다음 구역으로 진행합니다. (서버만 호출)
        /// </summary>
        public void func_OpenCurrentGate()
        {
            if (!Object.HasStateAuthority)
            {
                return;
            }

            if (m_gates != null && CurrentZoneIndex < m_gates.Length)
            {
                RPC_OpenGateOnClients(CurrentZoneIndex);
                CurrentZoneIndex++;
                Debug.Log($"[스테이지] {CurrentZoneIndex}번째 구역으로 진입합니다.");
            }
            else
            {
                Debug.LogWarning("[스테이지] 더 이상 열 수 있는 게이트가 없습니다.");
            }
        }
        #endregion

        #region 네트워크 RPC
        /// <summary>
        /// [기능]: 모든 클라이언트에서 게이트를 비활성화(개방) 처리합니다.
        /// </summary>
        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_OpenGateOnClients(int gateIndex)
        {
            if (m_gates != null && gateIndex < m_gates.Length && m_gates[gateIndex] != null)
            {
                m_gates[gateIndex].SetActive(false);
                Debug.Log($"[스테이지] {gateIndex + 1}번 게이트 개방 완료!");
                
                // TODO: 게이트 열림 파티클/사운드 재생
            }
        }
        #endregion
    }
}

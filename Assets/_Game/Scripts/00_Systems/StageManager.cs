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
        [Networked, OnChangedRender(nameof(OnCurrentZoneChanged))]
        public int CurrentZoneIndex { get; set; }

        public bool HasRemainingGate => m_gates != null && CurrentZoneIndex < m_gates.Length;
        #endregion

        #region 네트워크 생명주기
        /// <summary>
        /// [기능]: 스폰 시 동기화된 구역 인덱스를 기준으로 게이트 상태를 복원합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 늦은 참가자도 기존 게이트 개방 상태를 재구성하도록 추가했습니다.
        /// </summary>
        public override void Spawned()
        {
            ApplyGateState();
        }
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
                CurrentZoneIndex++;
                ApplyGateState();
                Debug.Log($"[스테이지] {CurrentZoneIndex}번째 구역으로 진입합니다.");
            }
            else
            {
                Debug.LogWarning("[스테이지] 더 이상 열 수 있는 게이트가 없습니다.");
            }
        }
        #endregion

        /// <summary>
        /// [기능]: 구역 인덱스 변경 시 각 클라이언트의 게이트 활성 상태를 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 일회성 RPC 대신 네트워크 상태 기반 복원 방식으로 변경했습니다.
        /// </summary>
        private void OnCurrentZoneChanged()
        {
            ApplyGateState();
        }

        /// <summary>
        /// [기능]: 현재 구역보다 앞선 게이트를 개방하고 이후 게이트를 닫힌 상태로 맞춥니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 스폰 및 상태 변경이 동일한 멱등 로직을 사용하도록 통합했습니다.
        /// </summary>
        private void ApplyGateState()
        {
            if (m_gates == null)
            {
                return;
            }

            for (int i = 0; i < m_gates.Length; i++)
            {
                GameObject gate = m_gates[i];
                if (gate != null)
                {
                    gate.SetActive(i >= CurrentZoneIndex);
                }
            }
        }
    }
}

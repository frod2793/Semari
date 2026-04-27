using UnityEngine;
using Fusion;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 게임의 물리 시스템을 관리하고 중력과 글로벌 속도 등을 동기화합니다.
    /// [설명]: 게임 전체에 적용되는 물리 상호작용의 기본 설정 및 동기화를 담당합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class GlobalPhysicsManager : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("기본 설정")]
        [Tooltip("현실 중력 (1G)")]
        [SerializeField] private float m_baseGravity = -9.81f;

        [Tooltip("기본 0.8G (20% 약하게)")]
        [SerializeField] private float m_defaultGravityScale = 0.8f;

        [Tooltip("기본 점프 높이")]
        [SerializeField] private float m_defaultJumpHeight = 1.0f;

        [Tooltip("기본 이동 속도 배율")]
        [SerializeField] private float m_defaultSpeedMultiplier = 1.0f;
        #endregion

        #region 네트워크 프로퍼티
        /// <summary>
        /// [설명]: 동기화된 중력 계수입니다.
        /// </summary>
        [Networked, OnChangedRender(nameof(OnGravityChanged))] public float GravityScale { get; set; }

        /// <summary>
        /// [설명]: 동기화된 점프 높이 설정값입니다.
        /// </summary>
        [Networked] public float JumpHeight { get; set; }

        /// <summary>
        /// [설명]: 동기화된 글로벌 속도 배율입니다.
        /// </summary>
        [Networked, OnChangedRender(nameof(OnSpeedMultiplierChanged))] public float GlobalSpeedMultiplier { get; set; }
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 현재 적용 중인 최종 중력 가속도입니다.
        /// </summary>
        public float CurrentGravity => m_baseGravity * GravityScale;
        #endregion

        #region 유니티 생명주기
        /// <summary>
        /// [설명]: 오브젝트가 네트워크 상에 생성될 때 호출되는 콜백입니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-03-10
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 싱글톤 제거 및 VContainer 구조 전환을 위한 초기화 로직 수정
        /// </summary>
        public override void Spawned()
        {
            if (HasStateAuthority)
            {
                GravityScale = m_defaultGravityScale;
                JumpHeight = m_defaultJumpHeight;
                GlobalSpeedMultiplier = m_defaultSpeedMultiplier;
                
                Debug.Log($"[GlobalPhysicsManager] 물리 시스템 초기화됨. 기본중력: {m_baseGravity}, 계수: {GravityScale} -> 현재중력: {CurrentGravity}");
                
                UpdateUnityPhysicsGravity();
            }
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [설명]: 호스트 권한으로 중력 계수를 변경합니다. (예: 0 = 무중력, 1 = 1G, 0.8 = 0.8G)
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-03-10
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 문서화 표준 적용 및 로직 유지
        /// </summary>
        /// <param name="newScale">설정할 중력 배수</param>
        public void SetGravityScale(float newScale)
        {
            if (HasStateAuthority)
            {
                GravityScale = newScale;
                UpdateUnityPhysicsGravity();
                Debug.Log($"[GlobalPhysicsManager] 중력 계수 변경됨: {GravityScale} (현재 중력: {CurrentGravity})");
            }
        }

        /// <summary>
        /// [설명]: 호스트 권한으로 글로벌 속도 배율을 변경합니다. (예: 슬로우 모션 아이템)
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-03-10
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 문서화 표준 적용 및 로직 유지
        /// </summary>
        /// <param name="multiplier">설정할 속도 배율</param>
        public void SetGlobalSpeedMultiplier(float multiplier)
        {
            if (HasStateAuthority)
            {
                GlobalSpeedMultiplier = multiplier;
                Debug.Log($"[GlobalPhysicsManager] 글로벌 속도 배율 변경됨: {GlobalSpeedMultiplier}");
            }
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [설명]: 중력 계수 변경 시 호출되는 네트워크 콜백입니다. (클라이언트 동기화)
        /// </summary>
        public void OnGravityChanged()
        {
            UpdateUnityPhysicsGravity();
            Debug.Log($"[GlobalPhysicsManager] Network GravitySync: {GravityScale} (Unity Physics Updated)");
        }

        /// <summary>
        /// [설명]: 글로벌 속도 배율 변경 시 호출되는 네트워크 콜백입니다.
        /// </summary>
        public void OnSpeedMultiplierChanged()
        {
            Debug.Log($"[GlobalPhysicsManager] Network SpeedSync: {GlobalSpeedMultiplier}");
        }

        /// <summary>
        /// [설명]: 유니티 빌트인 물리 엔진의 중력을 현재 설정값에 맞춰 동기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-03-10
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 주석 표준 적용
        /// </summary>
        private void UpdateUnityPhysicsGravity()
        {
            Physics.gravity = new Vector3(0, CurrentGravity, 0);
        }
        #endregion
    }
}

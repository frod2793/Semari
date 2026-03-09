using UnityEngine;
using Fusion;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 게임 내 모든 플레이어에게 공통으로 적용되는 물리/이동 상상을 관리하는 네트워크 매니저입니다.
    /// 중력, 글로벌 속도 배율 등을 네트워크 변수로 동기화하여 실시간으로 조정할 수 있습니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class GlobalPhysicsManager : NetworkBehaviour
    {
        #region 싱글톤
        private static GlobalPhysicsManager s_instance;
        public static GlobalPhysicsManager Instance => s_instance;
        #endregion

        #region 설정 변수 (Inspector)
        [Header("기본 설정")]
        [SerializeField] private float m_baseGravity = -9.81f; // 현실 중력 (1G)
        [SerializeField] private float m_defaultGravityScale = 0.8f; // 기본 0.8G (20% 약하게)
        [SerializeField] private float m_defaultJumpHeight = 1.0f;
        [SerializeField] private float m_defaultSpeedMultiplier = 1.0f;
        #endregion

        #region 네트워크 프로퍼티
        [Networked] public float GravityScale { get; set; }
        [Networked] public float JumpHeight { get; set; }
        [Networked] public float GlobalSpeedMultiplier { get; set; }
        #endregion

        #region 공개 프로퍼티
        public float CurrentGravity => m_baseGravity * GravityScale;
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            if (s_instance == null) s_instance = this;
        }

        /// <summary>
        /// [기능]: 오브젝트가 네트워크 상에 생성될 때 호출되는 콜백입니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 주석 한글화 및 로직 구조 정리
        /// </summary>
        public override void Spawned()
        {
            if (s_instance == null)
            {
                s_instance = this;
            }
            else if (s_instance != this)
            {
                Runner.Despawn(Object);
                return;
            }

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
        /// [기능]: 호스트 권한으로 중력 계수를 변경합니다. (예: 0 = 무중력, 1 = 1G, 0.8 = 0.8G)
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 주석 한글화 및 문서화 표준 적용
        /// </summary>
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
        /// [기능]: 호스트 권한으로 글로벌 속도 배율을 변경합니다. (예: 슬로우 모션 아이템)
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 주석 한글화 및 문서화 표준 적용
        /// </summary>
        public void SetGlobalSpeedMultiplier(float multiplier)
        {
            if (HasStateAuthority)
            {
                GlobalSpeedMultiplier = multiplier;
                Debug.Log($"[GlobalPhysicsManager] 글로벌 속도 배율 변경됨: {GlobalSpeedMultiplier}");
            }
        }
        #endregion

        #region 내부 메서드
        /// <summary>
        /// [기능]: 유니티 빌트인 물리 엔진의 중력을 현재 설정값에 맞춰 동기화합니다.
        /// [작성자]: DevPirot Team
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: DevPirot Team
        /// [수정 내용]: 초기 구현
        /// </summary>
        private void UpdateUnityPhysicsGravity()
        {
            Physics.gravity = new Vector3(0, CurrentGravity, 0);
        }
        #endregion
    }
}

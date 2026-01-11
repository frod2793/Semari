using UnityEngine;
using Fusion;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 게임 내 모든 플레이어에게 공통으로 적용되는 물리/이동 상수를 관리하는 네트워크 매니저입니다.
    /// 중력, 글로벌 속도 배율 등을 네트워크 변수로 동기화하여 실시간으로 조정할 수 있습니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class GlobalPhysicsManager : NetworkBehaviour
    {
        // Singleton Instance
        private static GlobalPhysicsManager s_instance;
        public static GlobalPhysicsManager Instance => s_instance;

        [Header("Default Configuration")]
        [SerializeField] private float m_baseGravity = -9.81f; // 현실 중력 (1G)
        [SerializeField] private float m_defaultGravityScale = 0.8f; // 기본 0.8G (20% 약하게)
        [SerializeField] private float m_defaultJumpHeight = 1.0f;
        [SerializeField] private float m_defaultSpeedMultiplier = 1.0f;

        // Networked Settings (런타임 제어용 계수)
        [Networked] public float GravityScale { get; set; }
        [Networked] public float JumpHeight { get; set; }
        [Networked] public float GlobalSpeedMultiplier { get; set; }

        // 계산된 현재 중력 (Read-Only)
        public float CurrentGravity => m_baseGravity * GravityScale;

        private void Awake()
        {
            // 싱글톤 초기화 (로컬 접근용)
            if (s_instance == null) s_instance = this;
        }

        public override void Spawned()
        {
            if (s_instance == null)
            {
                s_instance = this;
            }
            else if (s_instance != this)
            {
                // 중복 생성 방지
                Runner.Despawn(Object);
                return;
            }

            // [Server/Host Only] 초기값 설정
            if (HasStateAuthority)
            {
                GravityScale = m_defaultGravityScale;
                JumpHeight = m_defaultJumpHeight;
                GlobalSpeedMultiplier = m_defaultSpeedMultiplier;
                
                Debug.Log($"[GlobalPhysicsManager] Physics Initialized. BaseGravity: {m_baseGravity}, Scale: {GravityScale} -> Current: {CurrentGravity}");
                
                // [Sync] 유니티 물리 엔진 중력 동기화
                UpdateUnityPhysicsGravity();
            }
        }
        
        /// <summary>
        /// [기능]: 호스트 권한으로 중력 계수를 변경합니다. (예: 0 = 무중력, 1 = 1G, 0.8 = 0.8G)
        /// </summary>
        public void SetGravityScale(float newScale)
        {
            if (HasStateAuthority)
            {
                GravityScale = newScale;
                UpdateUnityPhysicsGravity(); // 변경 즉시 물리 엔진 반영
                Debug.Log($"[GlobalPhysicsManager] Gravity Scale Changed to {GravityScale} (Current: {CurrentGravity})");
            }
        }

        private void UpdateUnityPhysicsGravity()
        {
            // Y축 중력만 변경 (X, Z는 0 가정)
            Physics.gravity = new Vector3(0, CurrentGravity, 0);
        }

        /// <summary>
        /// [기능]: 호스트 권한으로 글로벌 속도 배율을 변경합니다. (예: 슬로우 모션 아이템)
        /// </summary>
        public void SetGlobalSpeedMultiplier(float multiplier)
        {
            if (HasStateAuthority)
            {
                GlobalSpeedMultiplier = multiplier;
                Debug.Log($"[GlobalPhysicsManager] Global Speed Multiplier Changed to {GlobalSpeedMultiplier}");
            }
        }
    }
}

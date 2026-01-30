using UnityEngine;
using Fusion;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 중력 계수(LocalGravityScale)를 개별적으로 적용받아야 하는 물리 오브젝트용 스크립트입니다.
    /// 기본 Rigidbody의 useGravity를 끄고, GlobalPhysicsManager의 중력에 개별 계수를 곱하여 힘을 가합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class NetworkObjectGravity : NetworkBehaviour, IGravityObject
    {
        [Header("Gravity Settings")]
        [Tooltip("중력 계수 (1.0 = 100%, 2.5 = 250%, 0 = 0%)")]
        [Range(0f, 5f)]
        [SerializeField] private float m_initialGravityScale = 1.0f;

        [Networked] public float GravityScale { get; set; }

        [Header("Fixed Gravity")]
        [SerializeField] private bool m_useFixedGravity = false;
        [SerializeField] private float m_fixedGravityValue = -9.81f;

        // IGravityObject Implementation
        // GravityScale is Networked Property declaration above
        public bool UseFixedGravity => m_useFixedGravity;
        public float FixedGravityValue => m_fixedGravityValue;
        public float CurrentGravity { get; private set; }

        private Rigidbody m_rigidbody;

        private void Awake()
        {
            m_rigidbody = GetComponent<Rigidbody>();
        }

        public override void Spawned()
        {
            // 개별 중력을 적용하기 위해 유니티 기본 중력 비활성화
            if (m_rigidbody != null)
            {
                m_rigidbody.useGravity = false;
            }

            if (HasStateAuthority)
            {
                GravityScale = m_initialGravityScale;
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (m_rigidbody == null) return;
            if (GlobalPhysicsManager.Instance == null) return;

            // 중력 계산
            float finalGravityY;

            if (m_useFixedGravity)
            {
                finalGravityY = m_fixedGravityValue;
            }
            else
            {
                // GlobalPhysicsManager의 CurrentGravity는 이미 (Base * GlobalScale)이 적용된 값입니다.
                float globalGravityY = GlobalPhysicsManager.Instance.CurrentGravity;
                finalGravityY = globalGravityY * GravityScale;
            }
            
            CurrentGravity = finalGravityY;
            
            // 힘 적용
            Vector3 gravityForce = new Vector3(0, finalGravityY, 0);

            // ForceMode.Acceleration: 질량 무시하고 가속도 적용 (F=ma에서 m 나눔)
            // 하지만 Rigidbody.AddForce는 기본적으로 Force(질량 포함)이므로
            // Acceleration 모드를 쓰거나, 질량을 곱해서 Force 모드를 써야 함.
            // 물리적으로 정확하게 '중력 가속도'를 구현하려면 Acceleration이 적합.
            
            m_rigidbody.AddForce(gravityForce, ForceMode.Acceleration);
        }

        /// <summary>
        /// [기능]: 런타임에 개별 중력 계수를 변경합니다. (StateAuthority 전용)
        /// </summary>
        public void SetGravityScale(float scale)
        {
            if (HasStateAuthority)
            {
                GravityScale = scale;
            }
        }

        // Legacy local setter (Deprecated or kept for local only override if needed, but removing to enforce interface usage)
        // public void SetLocalGravityScale(float scale) ...

        /// <summary>
        /// [기능]: 런타임에 고정 중력 사용 여부와 값을 설정합니다.
        /// </summary>
        public void SetFixedGravity(bool useFixed, float value)
        {
            m_useFixedGravity = useFixed;
            m_fixedGravityValue = value;
        }
    }
}

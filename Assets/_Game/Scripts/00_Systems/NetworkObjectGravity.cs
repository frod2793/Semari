using UnityEngine;
using Fusion;
using VContainer;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [설명]: 중력 계수(LocalGravityScale)를 개별적으로 적용받아야 하는 물리 오브젝트용 스크립트입니다.
    /// 기본 Rigidbody의 useGravity를 끄고, GlobalPhysicsManager의 중력에 개별 계수를 곱하여 힘을 가합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class NetworkObjectGravity : NetworkBehaviour, IGravityObject
    {
        #region 에디터 설정
        [Header("중력 설정")]
        [Tooltip("중력 계수 (1.0 = 100%, 2.5 = 250%, 0 = 0%)")]
        [Range(0f, 5f)]
        [SerializeField] private float m_initialGravityScale = 1.0f;

        [Header("고정 중력")]
        [SerializeField] private bool m_useFixedGravity = false;
        [SerializeField] private float m_fixedGravityValue = -9.81f;
        #endregion

        #region 네트워크 프로퍼티
        /// <summary>
        /// [설명]: 오브젝트별로 적용되는 개별 중력 계수입니다.
        /// </summary>
        [Networked] public float GravityScale { get; set; }
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [설명]: 현재 적용 중인 고정 중력 사용 여부입니다.
        /// </summary>
        public bool UseFixedGravity => m_useFixedGravity;

        /// <summary>
        /// [설명]: 설정된 고정 중력 값입니다.
        /// </summary>
        public float FixedGravityValue => m_fixedGravityValue;

        /// <summary>
        /// [설명]: 계산된 현재 중력 값입니다.
        /// </summary>
        public float CurrentGravity { get; private set; }
        #endregion

        #region 내부 필드
        private Rigidbody m_rigidbody;
        private GlobalPhysicsManager m_physicsManager;
        #endregion

        #region 초기화 및 바인딩 로직
        /// <summary>
        /// [설명]: VContainer를 통한 의존성 주입 메서드입니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="physicsManager">물리 매니저</param>
        [Inject]
        public void Construct(GlobalPhysicsManager physicsManager)
        {
            m_physicsManager = physicsManager;
        }
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            m_rigidbody = GetComponent<Rigidbody>();
        }

        /// <summary>
        /// [설명]: 오브젝트가 네트워크 상에 생성될 때 호출되는 콜백입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public override void Spawned()
        {
            if (m_rigidbody != null)
            {
                m_rigidbody.useGravity = false;
            }

            if (HasStateAuthority)
            {
                GravityScale = m_initialGravityScale;
            }
        }
        #endregion

        #region 네트워크 시뮬레이션
        /// <summary>
        /// [설명]: 고정 시간 간격으로 실행되는 네트워크 시뮬레이션 콜백입니다. 
        /// 중력 가속도를 계산하여 리지드바디에 적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || m_rigidbody == null)
            {
                return;
            }
            
            // [Safety]: 의존성 주입이 누락되었을 경우 폴백으로 직접 찾아냅니다.
            if (m_physicsManager == null)
            {
                m_physicsManager = FindFirstObjectByType<GlobalPhysicsManager>();
                if (m_physicsManager == null)
                {
                    return;
                }
            }

            float finalGravityY;

            if (m_useFixedGravity)
            {
                finalGravityY = m_fixedGravityValue;
            }
            else
            {
                float globalGravityY = m_physicsManager.CurrentGravity;
                finalGravityY = globalGravityY * GravityScale;
            }
            
            CurrentGravity = finalGravityY;
            
            Vector3 gravityForce = new Vector3(0, finalGravityY, 0);

            // ForceMode.Acceleration: 질량을 무시하고 가속도를 직접 적용합니다.
            // 물리적으로 정확한 '중력 가속도' 구현을 위해 사용합니다.
            m_rigidbody.AddForce(gravityForce, ForceMode.Acceleration);
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [설명]: 런타임에 개별 중력 계수를 변경합니다. (StateAuthority 전용)
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="scale">설정할 중력 배수</param>
        public void SetGravityScale(float scale)
        {
            if (HasStateAuthority)
            {
                GravityScale = scale;
            }
        }

        /// <summary>
        /// [설명]: 런타임에 고정 중력 사용 여부와 값을 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="useFixed">고정 중력 사용 여부</param>
        /// <param name="value">고정 중력 값</param>
        public void SetFixedGravity(bool useFixed, float value)
        {
            if (!HasStateAuthority)
            {
                return;
            }

            m_useFixedGravity = useFixed;
            m_fixedGravityValue = value;
        }
        #endregion
    }
}

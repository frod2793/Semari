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
        #region 설정 변수 (Inspector)
        [Header("중력 설정")]
        [Tooltip("중력 계수 (1.0 = 100%, 2.5 = 250%, 0 = 0%)")]
        [Range(0f, 5f)]
        [SerializeField] private float m_initialGravityScale = 1.0f;

        [Header("고정 중력")]
        [SerializeField] private bool m_useFixedGravity = false;
        [SerializeField] private float m_fixedGravityValue = -9.81f;
        #endregion

        #region 네트워크 프로퍼티
        [Networked] public float GravityScale { get; set; }
        #endregion

        #region 내부 필드
        private Rigidbody m_rigidbody;
        #endregion

        #region IGravityObject 인터페이스 구현
        public bool UseFixedGravity => m_useFixedGravity;
        public float FixedGravityValue => m_fixedGravityValue;
        public float CurrentGravity { get; private set; }
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            m_rigidbody = GetComponent<Rigidbody>();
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
        /// [기능]: 고정 시간 간격으로 실행되는 네트워크 시뮬레이션 콜백입니다. 중력 가속도를 계산하여 리지드바디에 적용합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중력 계산 로직 가독성 개선 및 한글 주석 보강
        /// </summary>
        public override void FixedUpdateNetwork()
        {
            if (m_rigidbody == null) return;
            if (GlobalPhysicsManager.Instance == null) return;

            float finalGravityY;

            if (m_useFixedGravity)
            {
                finalGravityY = m_fixedGravityValue;
            }
            else
            {
                float globalGravityY = GlobalPhysicsManager.Instance.CurrentGravity;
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
        /// [기능]: 런타임에 개별 중력 계수를 변경합니다. (StateAuthority 전용)
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 문서화 표준 적용
        /// </summary>
        public void SetGravityScale(float scale)
        {
            if (HasStateAuthority)
            {
                GravityScale = scale;
            }
        }

        /// <summary>
        /// [기능]: 런타임에 고정 중력 사용 여부와 값을 설정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-02-06
        /// [마지막 수정 작성자]: DevPirot Team
        /// [수정 내용]: 문서화 표준 적용
        /// </summary>
        public void SetFixedGravity(bool useFixed, float value)
        {
            m_useFixedGravity = useFixed;
            m_fixedGravityValue = value;
        }
        #endregion
    }
}

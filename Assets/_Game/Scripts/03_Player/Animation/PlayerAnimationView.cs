using UnityEngine;
using Fusion;
using GW_Devpirot.Systems.Audio;
using VContainer;
using VContainer.Unity;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어 애니메이션의 시각적 표현(Animator 제어 및 비주얼 회전)을 담당하는 View 클래스입니다.
    /// [작성자]: Gemini CLI
    /// </summary>
    public class PlayerAnimationView : MonoBehaviour, IPlayerAnimationController
    {
        #region 에디터 설정
        [Header("참조")]
        [SerializeField] private Animator m_animator;
        [SerializeField] private Transform m_visualChild;

        [Header("설정")]
        [SerializeField] private float m_rotationSpeed = 10f;
        #endregion

        #region 내부 필드
        private int m_animIDSpeed;
        private int m_animIDGrounded;
        private int m_animIDJump;
        private int m_animIDFreeFall;
        private int m_animIDMotionSpeed;
        private int m_animIDCrouch;
        private int m_animIDKick;
        private int m_animIDStrongKick;
        private int m_animIDPickUp;
        private int m_animIDVelocityX;
        private int m_animIDVelocityZ;
        private int m_animIDAnimSpeed;

        private const float k_AnimDampingTime = 0.15f;
        #endregion

        #region 초기화
        private void Awake()
        {
            if (m_animator == null) m_animator = GetComponentInChildren<Animator>();
            if (m_animator != null && m_visualChild == null) m_visualChild = m_animator.transform;

            AssignAnimationIDs();
        }

        private void AssignAnimationIDs()
        {
            m_animIDSpeed = Animator.StringToHash("Speed");
            m_animIDGrounded = Animator.StringToHash("Grounded");
            m_animIDJump = Animator.StringToHash("Jump");
            m_animIDFreeFall = Animator.StringToHash("FreeFall");
            m_animIDMotionSpeed = Animator.StringToHash("MotionSpeed");
            m_animIDCrouch = Animator.StringToHash("Crouch");
            m_animIDKick = Animator.StringToHash("Kick");
            m_animIDStrongKick = Animator.StringToHash("StrongKick");
            m_animIDPickUp = Animator.StringToHash("PickUp");
            m_animIDVelocityX = Animator.StringToHash("VelocityX");
            m_animIDVelocityZ = Animator.StringToHash("VelocityZ");
            m_animIDAnimSpeed = Animator.StringToHash("AnimSpeed");
        }
        #endregion

        #region IPlayerAnimationController 구현
        public void UpdateMoveState(float speed, float moveSpeed, bool isGrounded, bool isCrouching, bool isJumping, Vector3 velocity)
        {
            if (m_animator == null) return;

            // 1. Animator 파라미터 업데이트
            float effectiveSpeed = (speed < 0.1f) ? 0f : speed;
            float deltaTime = Time.deltaTime; // Render에서 호출됨을 가정

            m_animator.SetFloat(m_animIDSpeed, effectiveSpeed, k_AnimDampingTime, deltaTime);
            m_animator.SetFloat(m_animIDMotionSpeed, 1.0f);
            m_animator.SetBool(m_animIDGrounded, isGrounded);
            m_animator.SetBool(m_animIDJump, isJumping);
            m_animator.SetBool(m_animIDFreeFall, !isGrounded && velocity.y <= 0);
            m_animator.SetBool(m_animIDCrouch, isCrouching);

            // 2. 비주얼 회전 및 애니메이션 배속 결정
            Vector3 flatVel = velocity;
            flatVel.y = 0;
            float animSpeed = 1.0f;

            if (effectiveSpeed > 0.1f)
            {
                Vector3 moveDir = flatVel.normalized;
                float dot = Vector3.Dot(moveDir, transform.forward);

                if (dot < -0.5f)
                {
                    animSpeed = -1.0f; // 역재생
                }
                else
                {
                    animSpeed = 1.0f;
                    Quaternion targetRot = Quaternion.LookRotation(moveDir);
                    if (m_visualChild != null)
                    {
                        m_visualChild.rotation = Quaternion.Slerp(m_visualChild.rotation, targetRot, deltaTime * m_rotationSpeed);
                    }
                }
            }
            else
            {
                if (m_visualChild != null)
                {
                    m_visualChild.localRotation = Quaternion.Slerp(m_visualChild.localRotation, Quaternion.identity, deltaTime * m_rotationSpeed);
                }
            }

            float speedRatio = (moveSpeed > 0.01f) ? (effectiveSpeed / moveSpeed) : 0f;
            m_animator.SetFloat(m_animIDVelocityZ, speedRatio, k_AnimDampingTime, deltaTime);
            m_animator.SetFloat(m_animIDAnimSpeed, animSpeed * (speedRatio > 0.1f ? speedRatio : 1.0f));
            m_animator.SetFloat(m_animIDVelocityX, 0f);
        }

        public void PlayPickUp()
        {
            if (m_animator != null) m_animator.SetTrigger(m_animIDPickUp);
        }

        public void PlayKick()
        {
            if (m_animator != null) m_animator.SetTrigger(m_animIDKick);
        }

        public void PlayStrongKick()
        {
            if (m_animator != null) m_animator.SetTrigger(m_animIDStrongKick);
        }

        [Inject]
        public IGameAudioService AudioService { get; set; }

        /// <summary>
        /// [기능]: 애니메이션 이벤트에서 호출되는 발소리 SFX 콜백입니다.
        /// </summary>
        public void OnFootstep()
        {
            if (m_animator != null && m_animator.GetBool(m_animIDGrounded))
            {
                if (AudioService == null)
                {
                    TryRecoverAudioService();
                }
                if (AudioService != null)
                {
                    AudioService.PlayFootstep(transform.position);
                }
            }
        }

        private void TryRecoverAudioService()
        {
            var scope = LifetimeScope.Find<LifetimeScope>(gameObject.scene);
            if (scope != null && scope.Container != null)
            {
                if (scope.Container.TryResolve(out IGameAudioService service))
                {
                    AudioService = service;
                }
            }
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: AnimatorOverrideController를 사용하여 애니메이션 세트를 교체합니다.
        /// </summary>
        public void SetOverrideController(AnimatorOverrideController overrideController)
        {
            if (m_animator != null)
            {
                m_animator.runtimeAnimatorController = overrideController;
            }
        }
        #endregion
    }
}

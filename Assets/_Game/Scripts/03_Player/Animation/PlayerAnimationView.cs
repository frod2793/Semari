using UnityEngine;
using Fusion;
using GW_Devpirot.Systems.Audio;
using VContainer;
using VContainer.Unity;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어 애니메이션의 시각적 표현(Animator 제어 및 비주얼 회전) 및 체형 포즈 보정을 담당하는 View 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerAnimationView : MonoBehaviour, IPlayerAnimationController
    {
        #region 에디터 설정
        [Header("참조")]
        [SerializeField] private Animator m_animator;
        [SerializeField] private Transform m_visualChild;

        [Header("설정")]
        [SerializeField] private float m_rotationSpeed = 10f;

        [Header("Measured gait: cycle distance (m), duration (s)")]
        [SerializeField] private Vector2 m_walkGait = new Vector2(0.4f, 1f);
        [SerializeField] private Vector2 m_sprintGait = new Vector2(0.7f, 0.67f);
        [SerializeField] private Vector2 m_crouchGait = new Vector2(0.4f, 1f);
        [SerializeField] private Vector2 m_seatedGait = new Vector2(0.2f, 1f);
        [SerializeField] private Vector2 m_proneGait = new Vector2(0.3f, 1.2f);

        [Header("포즈 보정 설정")]
        [Tooltip("[설명]: 어깨/팔 몸통 관통 완화를 위한 외측 포즈 보정 및 손 IK 활성화 플래그입니다.")]
        [SerializeField] private bool m_enablePoseCorrection = true;

        [Tooltip("[설명]: 어깨/팔의 최대 외측 보정 각도(도)입니다. 바인드 포즈 및 애니메이션 평가 프레임의 실제 팔 방향을 기준으로 외측으로 회전합니다.")]
        [SerializeField] private float m_maxCorrectionAngle = 25f;

        [Tooltip("[설명]: 컴포넌트 초기화(활성화) 시 포즈 보정 가중치 증가 속도입니다.")]
        [SerializeField] private float m_correctionFadeSpeed = 5f;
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

        private int m_animStatePickUpHash;

        private Transform m_characterRootTransform;
        private SimpleNetworkPlayerController m_playerController;
        private Transform m_leftUpperArm;
        private Transform m_rightUpperArm;
        private Transform m_leftLowerArm;
        private Transform m_rightLowerArm;
        private Transform m_leftHand;
        private Transform m_rightHand;
        private Transform m_spine;
        private float m_currentCorrectionWeight = 0.0f;
        private bool m_handIKActive = false;

        private const float k_AnimDampingTime = 0.15f;
        private const float k_MinMoveVelocitySqr = 0.0001f;
        private const float k_TargetOutwardAngle = 40.0f;
        #endregion

        #region 초기화
        /// <summary>
        /// [기능]: 컴포넌트 참조 및 본 트랜스폼 캐싱을 수행합니다.
        /// </summary>
        private void Awake()
        {
            if (m_animator == null) m_animator = GetComponentInChildren<Animator>();
            if (m_animator != null && m_visualChild == null) m_visualChild = m_animator.transform;

            // [Fix]: PlayerAnimationView는 Animator 자식에 위치하므로 본체(캐릭터 컨트롤러 루트)를 탐색하여 캐싱합니다.
            var controller = GetComponentInParent<SimpleNetworkPlayerController>();
            m_playerController = controller;
            if (controller != null)
            {
                m_characterRootTransform = controller.transform;
            }
            else
            {
                m_characterRootTransform = transform.root;
            }

            CacheBoneTransforms();
            AssignAnimationIDs();
        }

        /// <summary>
        /// [기능]: 휴머노이드 아바타의 팔, 손 및 척추 본 트랜스폼을 캐싱합니다.
        /// </summary>
        private void CacheBoneTransforms()
        {
            if (m_animator != null && m_animator.isHuman)
            {
                m_leftUpperArm = m_animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                m_rightUpperArm = m_animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                m_leftLowerArm = m_animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                m_rightLowerArm = m_animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                m_leftHand = m_animator.GetBoneTransform(HumanBodyBones.LeftHand);
                m_rightHand = m_animator.GetBoneTransform(HumanBodyBones.RightHand);
                m_spine = m_animator.GetBoneTransform(HumanBodyBones.Chest);
                if (m_spine == null)
                {
                    m_spine = m_animator.GetBoneTransform(HumanBodyBones.Spine);
                }
            }
        }

        /// <summary>
        /// [기능]: 애니메이터 파라미터 및 주요 상태 해시값을 캐싱합니다.
        /// </summary>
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

            m_animStatePickUpHash = Animator.StringToHash("PickUp");
        }
        #endregion

        #region 유니티 생명주기 및 IK
        /// <summary>
        /// [기능]: 본 컴포넌트가 활성화했던 휴머노이드 손 IK 및 팔꿈치 힌트 가중치를 0으로 초기화하고 상태를 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ResetOwnedHandIK()
        {
            if (!m_handIKActive || m_animator == null)
            {
                return;
            }

            m_animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
            m_animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            m_animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
            m_animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
            m_animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, 0f);
            m_animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);

            m_handIKActive = false;
        }

        /// <summary>
        /// [기능]: 애니메이터의 클립 평가 직후(IK Pass) 호출되어 실제 팔 방향 기반 외측 회전 보정 및 줍기 손 IK(손 위치 보존 및 엔진 FK 회전 사용)를 적용합니다.
        /// </summary>
        private void OnAnimatorIK(int layerIndex)
        {
            // Base Layer(0)이 아니거나 Animator가 null이면 안전하게 반환
            if (layerIndex != 0 || m_animator == null)
            {
                return;
            }

            // 비활성화 상태에서는 이전에 설정된 손 IK 가중치를 완전히 복원 후 반환 (잔류 방지)
            if (!m_enablePoseCorrection || (m_playerController != null
                && m_playerController.Object != null && m_playerController.Object.IsValid
                && (m_playerController.Posture == PlayerPosture.Sitting || m_playerController.Posture == PlayerPosture.Prone)))
            {
                ResetOwnedHandIK();
                return;
            }

            if (m_leftUpperArm == null || m_rightUpperArm == null || m_leftLowerArm == null || m_rightLowerArm == null || m_leftHand == null || m_rightHand == null)
            {
                CacheBoneTransforms();
                if (m_leftUpperArm == null && m_rightUpperArm == null)
                {
                    ResetOwnedHandIK();
                    return;
                }
            }

            // 스타트업 페이드 가중치 갱신 (항상 1.0f 목표로 안정적 페이드 유지)
            m_currentCorrectionWeight = Mathf.MoveTowards(
                m_currentCorrectionWeight,
                1.0f,
                Time.deltaTime * m_correctionFadeSpeed
            );

            // 줍기 애니메이션 평가 중 및 진입 전이(next state) 감지
            AnimatorStateInfo stateInfo = m_animator.GetCurrentAnimatorStateInfo(0);
            bool isPickUpState = (stateInfo.shortNameHash == m_animStatePickUpHash);
            if (!isPickUpState && m_animator.IsInTransition(0))
            {
                AnimatorStateInfo nextInfo = m_animator.GetNextAnimatorStateInfo(0);
                if (nextInfo.shortNameHash == m_animStatePickUpHash)
                {
                    isPickUpState = true;
                }
            }

            if (isPickUpState)
            {
                // [PickUp]: 손 위치 보존 + 엔진 FK 회전 사용 + 엔진 2-Bone IK 팔꿈치 외측 힌트 적용
                // ponytail: 초반 손 world 회전은 팔꿈치 외측 보정 회전에 따라 달라질 수 있으며, 향후 정밀한 world 회전 제약이 필요할 경우 Avatar IKGoal 축 변환을 실측하여 승격
                if (m_leftHand != null && m_rightHand != null && m_leftUpperArm != null && m_rightUpperArm != null && m_leftLowerArm != null && m_rightLowerArm != null)
                {
                    // 1. 원본 손의 월드 위치 스냅샷 (손 회전은 엔진 FK 원본 애니메이션을 온전히 사용)
                    Vector3 lHandPos = m_leftHand.position;
                    Vector3 rHandPos = m_rightHand.position;

                    // 2. 외측 보정 팔꿈치 힌트 좌표 계산
                    CalculateArmPoseCorrection(HumanBodyBones.LeftUpperArm, m_leftUpperArm, m_leftLowerArm, m_currentCorrectionWeight, out Vector3 leftElbowHint, out _);
                    CalculateArmPoseCorrection(HumanBodyBones.RightUpperArm, m_rightUpperArm, m_rightLowerArm, m_currentCorrectionWeight, out Vector3 rightElbowHint, out _);

                    // 3. 엔진 휴머노이드 손 IK 목표 설정 (손 위치 weight 1.0, 손 회전 weight 0.0 고정하여 FK 원본 보존)
                    m_animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 1.0f);
                    m_animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0.0f);
                    m_animator.SetIKPosition(AvatarIKGoal.LeftHand, lHandPos);

                    m_animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 1.0f);
                    m_animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0.0f);
                    m_animator.SetIKPosition(AvatarIKGoal.RightHand, rHandPos);

                    // 4. 팔꿈치 외측 힌트 설정 (가중치는 현재 페이드 가중치)
                    m_animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, m_currentCorrectionWeight);
                    m_animator.SetIKHintPosition(AvatarIKHint.LeftElbow, leftElbowHint);

                    m_animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, m_currentCorrectionWeight);
                    m_animator.SetIKHintPosition(AvatarIKHint.RightElbow, rightElbowHint);

                    m_handIKActive = true;
                }
                else
                {
                    ResetOwnedHandIK();
                }
            }
            else
            {
                // [Non-PickUp]: 손 IK 및 팔꿈치 힌트 가중치 복원 (PickUp에서 벗어났을 때 1회만 해제)
                ResetOwnedHandIK();

                // 일반 상태의 상완 외측 회전 보정 적용
                if (m_currentCorrectionWeight > 0.001f)
                {
                    ApplyArmPoseCorrection(HumanBodyBones.LeftUpperArm, m_leftUpperArm, m_leftLowerArm, m_currentCorrectionWeight);
                    ApplyArmPoseCorrection(HumanBodyBones.RightUpperArm, m_rightUpperArm, m_rightLowerArm, m_currentCorrectionWeight);
                }
            }
        }

        /// <summary>
        /// [기능]: 실제 팔의 월드 방향과 모델 외측 방향을 기반으로 외측 회전 보정 로컬 쿼터니언 및 예측 팔꿈치 위치를 산출합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private bool CalculateArmPoseCorrection(
            HumanBodyBones boneType,
            Transform upperArm,
            Transform lowerArm,
            float weight,
            out Vector3 predictedElbowPos,
            out Quaternion newLocalRot)
        {
            predictedElbowPos = (lowerArm != null) ? lowerArm.position : Vector3.zero;
            newLocalRot = (upperArm != null) ? upperArm.localRotation : Quaternion.identity;

            if (upperArm == null || lowerArm == null || upperArm.parent == null || m_animator == null)
            {
                return false;
            }

            Vector3 armVector = lowerArm.position - upperArm.position;
            float armLength = armVector.magnitude;
            if (armLength < 0.001f)
            {
                return false; // 영벡터 방어
            }

            Vector3 currentArmDir = armVector / armLength;

            // 비주얼 애니메이터 모델의 로컬 방향(실제 animated orientation)을 기준으로 외측 결정
            Transform modelTransform = m_animator.transform;
            Vector3 modelRight = modelTransform.right;

            Vector3 spinePos = (m_spine != null) ? m_spine.position : modelTransform.position;
            Vector3 spineToShoulder = upperArm.position - spinePos;
            float sideDot = Vector3.Dot(spineToShoulder, modelRight);

            // 척추 대비 어깨의 상대 위치 부호로 외측 방향 결정
            float sideSign = (Mathf.Abs(sideDot) > 0.001f)
                ? Mathf.Sign(sideDot)
                : (boneType == HumanBodyBones.RightUpperArm ? 1f : -1f);
            Vector3 outwardDir = modelRight * sideSign;

            float currentOutwardDot = Vector3.Dot(currentArmDir, outwardDir);

            // [과도한 외측 회전 제한]: 이미 충분히 외측(40도 이상)으로 벌어진 포즈(Jump, Fall 등)는 skip하고 부족분만 회전 (최대 m_maxCorrectionAngle=25도 cap)
            float targetDot = Mathf.Sin(k_TargetOutwardAngle * Mathf.Deg2Rad);
            if (currentOutwardDot >= targetDot)
            {
                return false;
            }

            float currentAngleRad = Mathf.Acos(Mathf.Clamp(currentOutwardDot, -1.0f, 1.0f));
            float targetAngleRad = Mathf.Acos(targetDot);
            float neededRadians = currentAngleRad - targetAngleRad;
            if (neededRadians <= 0.0001f)
            {
                return false;
            }

            float maxRadians = m_maxCorrectionAngle * Mathf.Deg2Rad;
            float appliedRadians = Mathf.Min(maxRadians, neededRadians) * weight;
            if (appliedRadians <= 0.0001f)
            {
                return false;
            }

            Vector3 targetDir = outwardDir;
            // 180도 반대 벡터 특이점 방어
            if (Vector3.Dot(currentArmDir, targetDir) <= -0.9999f)
            {
                targetDir = (outwardDir + modelTransform.forward * 0.01f).normalized;
            }

            Vector3 newArmDir = Vector3.RotateTowards(currentArmDir, targetDir, appliedRadians, 0f);

            // 이미 충분히 외측을 향하거나 회전이 외측 간격을 증가시키지 않으면 스킵
            float newOutwardDot = Vector3.Dot(newArmDir, outwardDir);
            if (newOutwardDot <= currentOutwardDot + 0.0001f)
            {
                return false;
            }

            // 예측 팔꿈치 위치 산출 (상완 위치 + 회전된 외측 방향 * 팔 길이)
            predictedElbowPos = upperArm.position + newArmDir * armLength;

            Quaternion worldDelta = Quaternion.FromToRotation(currentArmDir, newArmDir);
            Quaternion newWorldRot = worldDelta * upperArm.rotation;
            newLocalRot = Quaternion.Inverse(upperArm.parent.rotation) * newWorldRot;

            return true;
        }

        /// <summary>
        /// [기능]: 실제 팔의 월드 방향과 모델의 외측 방향을 기반으로 어깨를 외측으로 회전 보정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="boneType">보정할 휴머노이드 상완 본 타입</param>
        /// <param name="upperArm">상완 본 Transform</param>
        /// <param name="lowerArm">하완(팔꿈치) 본 Transform</param>
        /// <param name="weight">보정 가중치 (0.0 ~ 1.0)</param>
        private void ApplyArmPoseCorrection(HumanBodyBones boneType, Transform upperArm, Transform lowerArm, float weight)
        {
            if (CalculateArmPoseCorrection(boneType, upperArm, lowerArm, weight, out _, out Quaternion newLocalRot))
            {
                m_animator.SetBoneLocalRotation(boneType, newLocalRot);
            }
        }
        #endregion

        #region IPlayerAnimationController 구현
        /// <summary>
        /// [기능]: 이동 상태, 공중 상태, 본체 기준 이동 방향 및 비주얼 회전을 안정적으로 갱신합니다.
        /// </summary>
        public void UpdateMoveState(float speed, float moveSpeed, bool isGrounded, bool isCrouching, bool isJumping, Vector3 velocity)
        {
            if (m_animator == null) return;

            // 1. Animator 파라미터 업데이트
            float effectiveSpeed = (speed < 0.1f) ? 0f : speed;
            float deltaTime = Time.deltaTime;

            float speedRatio = moveSpeed > 0.01f ? effectiveSpeed / moveSpeed : 0f;
            m_animator.SetFloat(m_animIDSpeed, speedRatio, 0.08f, deltaTime);
            if (m_playerController != null && m_playerController.Object != null && m_playerController.Object.IsValid)
                m_animator.SetInteger("Posture", (int)m_playerController.Posture);
            m_animator.SetFloat(m_animIDMotionSpeed, 1.0f);
            m_animator.SetBool(m_animIDGrounded, isGrounded);
            m_animator.SetBool(m_animIDJump, isJumping);
            m_animator.SetBool(m_animIDFreeFall, !isGrounded && velocity.y <= 0);
            m_animator.SetBool(m_animIDCrouch, isCrouching);

            // 2. 비주얼 회전 및 애니메이션 배속 결정 (0 수평속도 LookRotation 방어 및 본체 방향 기준 후진 판단)
            Vector3 flatVel = velocity;
            flatVel.y = 0;
            float flatSqrMag = flatVel.sqrMagnitude;
            float animSpeed = 1.0f;

            if (effectiveSpeed > 0.1f && flatSqrMag > k_MinMoveVelocitySqr)
            {
                Vector3 moveDir = flatVel.normalized;
                // [Fix]: m_visualChild가 아닌 캐싱된 본체(SimpleNetworkPlayerController 루트)의 정면 벡터 기준으로 내적을 계산합니다.
                Vector3 forwardVector = (m_characterRootTransform != null) ? m_characterRootTransform.forward : transform.forward;
                float dot = Vector3.Dot(moveDir, forwardVector);

                if (dot < -0.5f)
                {
                    // 후진: 비주얼 차일드를 뒤집지 않고 본체 정면 정렬 상태로 역재생 (기존 임계값 -0.5f 유지)
                    animSpeed = -1.0f;
                    if (m_visualChild != null)
                    {
                        m_visualChild.localRotation = Quaternion.Slerp(m_visualChild.localRotation, Quaternion.identity, deltaTime * m_rotationSpeed);
                    }
                }
                else
                {
                    // 전진 및 횡방향: 유효한 moveDir에 한해서만 LookRotation 호출 (0 벡터 방어)
                    animSpeed = 1.0f;
                    if (moveDir.sqrMagnitude > k_MinMoveVelocitySqr)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                        if (m_visualChild != null)
                        {
                            m_visualChild.rotation = Quaternion.Slerp(m_visualChild.rotation, targetRot, deltaTime * m_rotationSpeed);
                        }
                    }
                }
            }
            else
            {
                // 정지 상태: 비주얼 차일드를 본체 정면으로 복귀
                if (m_visualChild != null)
                {
                    m_visualChild.localRotation = Quaternion.Slerp(m_visualChild.localRotation, Quaternion.identity, deltaTime * m_rotationSpeed);
                }
            }

            m_animator.SetFloat(m_animIDVelocityZ, speedRatio, k_AnimDampingTime, deltaTime);
            var posture = m_playerController != null && m_playerController.Object != null && m_playerController.Object.IsValid
                ? m_playerController.Posture : isCrouching ? PlayerPosture.Crouching : PlayerPosture.Standing;
            Vector2 gait = posture == PlayerPosture.Prone ? m_proneGait
                : posture == PlayerPosture.Sitting ? m_seatedGait
                : posture == PlayerPosture.Crouching ? m_crouchGait
                : Vector2.Lerp(m_walkGait, m_sprintGait, Mathf.Clamp01((speedRatio - 1f) / 0.75f));
            gait.x *= Mathf.Clamp01(speedRatio);
            float playback = effectiveSpeed > 0f && isGrounded
                ? PlayerGaitLogic.CalculatePlayback(effectiveSpeed, gait.x, gait.y) : 1f;
            m_animator.SetFloat(m_animIDAnimSpeed, animSpeed * playback);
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

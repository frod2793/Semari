using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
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
        [SerializeField] private Vector2 m_walkBackwardGait = new Vector2(0.4f, 1f);
        [SerializeField] private Vector2 m_walkLateralGait = new Vector2(0.4f, 1f);
        [SerializeField] private Vector2 m_crouchBackwardGait = new Vector2(0.4f, 1f);
        [SerializeField] private Vector2 m_crouchLateralGait = new Vector2(0.4f, 1f);
        [SerializeField] private Vector2 m_crouchLeftGait;
        [SerializeField] private Vector2 m_crouchRightGait;
        [SerializeField] private Vector2 m_seatedGait = new Vector2(0.2f, 1f);
        [SerializeField] private Vector2 m_proneGait = new Vector2(0.3f, 1.2f);

        [Header("Terrain feet IK")]
        [SerializeField] private bool m_enableTerrainFootIK = true;
        [SerializeField] private LayerMask m_footGroundLayers = ~0;
        [SerializeField, Min(0.01f)] private float m_maxFootAdjustment = 0.15f;
        [SerializeField, Range(0f, 80f)] private float m_maxFootSlope = 55f;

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
        private int m_animIDWalkSprintBlend;
        private bool m_hasWalkSprintBlend;

        private int m_animStatePickUpHash;
        private int m_throwLayer = -1;
        private int m_throwStateHash;
        private int m_proneThrowStateHash;
        private bool m_throwSeenState;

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
        private PlayerInteractionController m_carryInteraction;
        private Avatar m_carryAvatar;
        private Transform m_carryVisualItem;
        private int m_carryPendingHandMask, m_carryNativeFrame = -1;
        private Transform m_carryHead;
        private Quaternion m_carryHeadOriginalRotation, m_carryHeadWrittenRotation;
        private Vector3 m_carryGeometryOrigin;
        private Transform m_carryPresentation;
        private Fusion.NetworkObject m_carryPresentationOwner;
        private Vector3 m_carryPresentationLocalPosition;
        private Quaternion m_carryPresentationLocalRotation;
        private Vector3 m_carryPresentationWrittenPosition;
        private Quaternion m_carryPresentationWrittenRotation;
        private readonly Vector3[] m_carrySkinAngles = new Vector3[2];
        private readonly bool[] m_carrySkinAnglesValid = new bool[2];
        [SerializeField, HideInInspector] private Avatar m_carryCalibrationAvatar;
        [SerializeField, HideInInspector] private RuntimeAnimatorController m_carryCalibrationController;
        [SerializeField, HideInInspector] private Transform m_carryCalibrationNeck;
        [SerializeField, HideInInspector] private Quaternion m_carryIdleNeckModelRotation = Quaternion.identity;
        private readonly List<CarryBodySkin> m_carryBodySkins = new List<CarryBodySkin>();
        private readonly List<SkinnedMeshRenderer> m_carryBodyRenderers = new List<SkinnedMeshRenderer>();

        /// <summary>[기능]: 몸통 스킨의 원본·베이크 메시와 재사용 정점·삼각형 버퍼를 보관합니다. [작성자]: 윤승종</summary>
        private sealed class CarryBodySkin
        {
            public SkinnedMeshRenderer m_renderer;
            public Mesh m_source, m_baked;
            public int[] m_triangles, m_headTriangles;
            public Transform[] m_bones;
            public Matrix4x4[] m_bindPoses, m_currentSkinMatrices, m_candidateSkinMatrices;
            public BoneWeight1[] m_weights;
            public int[] m_offsets;
            public Vector3[] m_rest, m_candidate, m_baseline;
            public int[][] m_changedVertices, m_changedTriangles;
            public bool[][] m_armVertices, m_distalVertices;
            public bool[] m_evaluatedVertices;
            public int[][] m_armEdges;
            public Bounds[] m_candidateTriangleBounds, m_candidateGroupBounds;
            public readonly List<Vector3> m_world = new List<Vector3>();
            public readonly List<Vector3> m_reference = new List<Vector3>();
        }
        // Cat/Dog 실제 Native 176표본: inverse(goal)*handBone, 최대 편차 .000066도.
        // /tmp/gw-carry-ik/20261002T065537928Z/diagnostic.json. 다른 Avatar로 확대 시 재교정합니다.
        private const float k_CarryContactClearance = .0005f; // 50um Native 접촉 잔차보다 큰 0.5mm 제작 여유; 검사 문턱은 변경하지 않습니다.
        private static readonly Quaternion k_CarryGoalToBone = new Quaternion(.70710678f, 0f, -.70710678f, 0f);
        private readonly List<Renderer> m_carryRenderers = new List<Renderer>();
        private readonly float[] m_carryUpperSkinRadius = new float[2];
        private readonly List<Vector3>[] m_carryHandSkin = { new List<Vector3>(), new List<Vector3>() };
#if UNITY_EDITOR
        // 비저장 Native 검사에서만 사용합니다. 실행 중에는 네트워크 resolve 경로만 사용합니다.
        public System.Func<Transform> CarryIKDiagnosticItem { get; set; }
        /// <summary>[기능]: 제품 후처리 전후와 순수 함수 실행 시간을 Editor 검증기에 전달합니다. [작성자]: 윤승종</summary>
        public System.Action<int, bool, Vector4, double> CarryIKPostNativeDiagnostic { get; set; }
        public bool CarryIKDiagnosticHorizontalAnchor { get; set; }
        public bool CarryIKDiagnosticCurrentSurface { get; set; }
        public bool CarryIKDiagnosticReachableRight { get; set; }
        public float CarryIKDiagnosticClavicleDrop { get; set; }
        public System.Action<int, float, Vector3, Vector3, Vector3> CarryIKClearanceDiagnostic { get; set; }
        public int CarryIKDiagnosticSurfaceSide { get; private set; }
        public bool CarryIKDiagnosticSurfaceFallback { get; private set; }
        public System.Action<Vector3, Vector3, Vector3> CarryIKAnchorDiagnostic { get; set; }
        /// <summary>[기능]: 검색 전 실제 주손 목표와 예정/물리 도달거리를 관측합니다. [작성자]: 윤승종</summary>
        public (Vector3 requested, float distance, float poseReach, float reach) CarryIKPrimaryReachDiagnostic { get; private set; }
        public bool CarryIKDiagnosticFinalBendGuard { get; set; }
        public float? CarryIKDiagnosticContactClearance { get; set; }
        public System.Action<int, Vector3, Vector3, float, float> CarryIKBendGuardDiagnostic { get; set; }
        public System.Func<Quaternion> CarryIKDiagnosticFrame { get; set; } // 비저장: 현재 FK 몸축과 Native Idle 기준의 차이만 적용
        public System.Action<string> CarryIKDiagnosticTrace { get; set; }
        public System.Action<int, Vector3, Vector3> CarryIKArmDiagnostic { get; set; }
        public System.Func<int, Vector3, Vector3, Vector3?> CarryIKDiagnosticBend { get; set; }
        public int? CarryIKDiagnosticLeftOrientation { get; set; } // EditMode: actual skin support for four in-plane hand directions
        public int? CarryIKDiagnosticGeometry { get; set; } // 0: default, 1: skin-radius bend reserve, 2: clavicle forward/outside, 3: item top below shoulder
        public Quaternion? CarryIKDiagnosticItemRotationOffset { get; set; } // fixture 회전 stress만; 실제 제품은 anchor 회전 사용
        public Quaternion CarryIKPlannedItemRotation { get; private set; }
        public System.Action<int, int, Vector3, float, float, float> CarryIKCandidateDiagnostic { get; set; }
        public Vector2? CarryIKDiagnosticGrip { get; set; } // x: 최소 앞깊이/어깨폭, y: 앞쪽 우선 비용
        public Vector2? CarryIKDiagnosticPose { get; set; } // x: elbow outside, y: Chest forward; EditMode 검사만 허용
        public System.Action<int, Vector3, Vector3, Quaternion, float, Vector3, Vector3> CarryIKDiagnostics { get; set; }
#endif

        private NetworkCharacterBridge m_footCharacter;
        private Avatar m_footAvatar;
        [SerializeField, HideInInspector] private Avatar m_footCalibrationAvatar;
        [SerializeField, HideInInspector] private Transform m_leftFootCalibrationBone;
        [SerializeField, HideInInspector] private Transform m_rightFootCalibrationBone;
        [SerializeField, HideInInspector] private Quaternion m_leftFootGoalToBone = Quaternion.identity;
        [SerializeField, HideInInspector] private Quaternion m_rightFootGoalToBone = Quaternion.identity;
        private readonly Vector3[][] m_footSkinPoints = new Vector3[2][];
        private readonly bool[][] m_footSolePoints = new bool[2][];
        private readonly Vector3[][] m_footProbePoints = new Vector3[2][];
        private readonly Transform[] m_cachedFeet = new Transform[2];
        private SkinnedMeshRenderer[] m_footRenderers;
        private Mesh[] m_footMeshes;
        private readonly RaycastHit[] m_footHits = new RaycastHit[32];
        private readonly float[] m_terrainFootWeights = new float[2];
        private bool m_footIKDisabled;
#if UNITY_EDITOR
        // Native setter 직전의 계산값만 전달합니다. 미구독 시 관측·포즈 변경이 없습니다.
        public struct TerrainFootObservation
        {
            public Vector3 FootPosition, GroundPoint, GroundNormal, TargetFoot, SupportSkin, SupportPoint, SupportNormal;
            public int SupportCount;
            public bool SupportIsSole;
            public float RequiredClearance;
            public Quaternion FootRotation, NormalRotation, AppliedRotation, TargetGoalRotation;
            public float Sole, Lift, RotationWeight, NativeRotationWeight, RotatedBottom, PredictedClearance;
        }
        public System.Action<int, TerrainFootObservation> TerrainFootDiagnostics { get; set; }
        public int TerrainFootRaycastCount { get; private set; }
        public double TerrainFootRaycastMilliseconds { get; private set; }
#endif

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

            m_carryInteraction = ResolveCarryInteraction();
            m_footCharacter = GetComponentInParent<NetworkCharacterBridge>();
            m_footAvatar = null; m_footSkinPoints[0] = null; m_footSkinPoints[1] = null;
            m_footIKDisabled = false;
            CacheBoneTransforms();
            AssignAnimationIDs();
        }

        /// <summary>
        /// [기능]: 휴머노이드 아바타의 팔, 손 및 척추 본 트랜스폼을 캐싱합니다.
        /// </summary>
        private void CacheBoneTransforms()
        {
            ResetCarryPresentation();
            m_carryPendingHandMask = 0; m_carryNativeFrame = -1;
            m_carryVisualItem = null; m_carrySkinAnglesValid[0] = m_carrySkinAnglesValid[1] = false;
            ClearCarryBodyCache();
            m_carryHandSkin[0].Clear(); m_carryHandSkin[1].Clear();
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
            m_animIDWalkSprintBlend = Animator.StringToHash("WalkSprintBlend");
            // 제작 entry 적용 전 구 컨트롤러도 사용할 수 있도록 초기화 시에만 조회합니다.
            m_hasWalkSprintBlend = false;
            if (m_animator != null)
            {
                foreach (var parameter in m_animator.parameters)
                {
                    if (parameter.nameHash == m_animIDWalkSprintBlend && parameter.type == AnimatorControllerParameterType.Float)
                    { m_hasWalkSprintBlend = true; break; }
                }
            }

            m_animStatePickUpHash = Animator.StringToHash("PickUp");
            m_throwLayer = m_animator != null ? m_animator.GetLayerIndex("Card Upper Body") : -1;
            m_throwStateHash = Animator.StringToHash("ThrowCard");
            m_proneThrowStateHash = Animator.StringToHash("ThrowCardProne");
        }
        #endregion

        #region 유니티 생명주기 및 IK
        /// <summary>[기능]: 활성화 시 발 IK를 재개하고 손·발 스킨 캐시를 초기화합니다. [작성자]: 윤승종</summary>
        private void OnEnable()
        {
            m_carryPendingHandMask = 0; m_carryNativeFrame = -1;
            m_carryVisualItem = null; m_carrySkinAnglesValid[0] = m_carrySkinAnglesValid[1] = false;
            m_footIKDisabled = false;
            m_carryHandSkin[0].Clear(); m_carryHandSkin[1].Clear();
            m_footSkinPoints[0] = null; m_footSkinPoints[1] = null;
        }

        /// <summary>[기능]: 발 IK 가중치를 해제하고 소지 메시 캐시·그립 오프셋 및 예약된 카드 투척 모션을 정리합니다. [작성자]: 윤승종</summary>
        private void OnDisable()
        {
            ResetCarryPresentation();
            m_carryPendingHandMask = 0; m_carryNativeFrame = -1;
            m_carryVisualItem = null; m_carrySkinAnglesValid[0] = m_carrySkinAnglesValid[1] = false;
            m_footIKDisabled = true;
            m_terrainFootWeights[0] = 0f; m_terrainFootWeights[1] = 0f;
            m_carryRenderers.Clear();
            ClearCarryBodyCache();
            if (m_carryInteraction != null) { m_carryInteraction.ResetCarryGripOffset(); }
            CancelThrowCard();
        }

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

        /// <summary>[기능]: 평가된 발 들기를 유지하며 지형의 높이·법선 차이만 Native 발 IK에 적용합니다.</summary>
        private void ApplyTerrainFootIK()
        {
#if UNITY_EDITOR
            TerrainFootRaycastCount = 0; TerrainFootRaycastMilliseconds = 0;
#endif
            // 모든 해제 경로에서 같은 Native 패스 안에 가중치를 반환합니다.
            for (int side = 0; side < 2; side++)
            {
                var goal = side == 0 ? AvatarIKGoal.LeftFoot : AvatarIKGoal.RightFoot;
                m_animator.SetIKPositionWeight(goal, 0f); m_animator.SetIKRotationWeight(goal, 0f);
                m_animator.SetIKHintPositionWeight(side == 0 ? AvatarIKHint.LeftKnee : AvatarIKHint.RightKnee, 0f);
                m_terrainFootWeights[side] = 0f;
            }
            if (!m_enableTerrainFootIK || m_footIKDisabled || !m_animator.isHuman || m_footCharacter == null
                || (m_footCharacter.CharacterId != 1 && m_footCharacter.CharacterId != 2)
                || m_footCalibrationAvatar == null || m_footCalibrationAvatar != m_animator.avatar
                || m_leftFootCalibrationBone == null || m_leftFootCalibrationBone != m_animator.GetBoneTransform(HumanBodyBones.LeftFoot)
                || m_rightFootCalibrationBone == null || m_rightFootCalibrationBone != m_animator.GetBoneTransform(HumanBodyBones.RightFoot)
                || !m_animator.GetBool(m_animIDGrounded) || m_animator.GetBool(m_animIDJump) || m_animator.GetBool(m_animIDFreeFall)) { return; }
            int state = m_animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
            int posture = m_animator.GetInteger("Posture");
            if (posture > 1 || (state != Animator.StringToHash("Locomotion") && state != Animator.StringToHash("CrouchLocomotion"))) { return; }
            bool changed = m_footAvatar != m_animator.avatar
                || m_cachedFeet[0] != m_animator.GetBoneTransform(HumanBodyBones.LeftFoot)
                || m_cachedFeet[1] != m_animator.GetBoneTransform(HumanBodyBones.RightFoot);
            if (m_footRenderers != null)
            {
                for (int i = 0; i < m_footRenderers.Length; i++)
                { changed |= m_footRenderers[i] == null || m_footRenderers[i].sharedMesh != m_footMeshes[i]; }
            }
            if (changed)
            {
                m_footSkinPoints[0] = null; m_footSkinPoints[1] = null;
                m_footAvatar = m_animator.avatar;
            }
            if (m_footSkinPoints[0] == null) { CacheFootSkinPoints(); }
            var up = m_characterRootTransform.up;
            var physics = m_characterRootTransform.gameObject.scene.GetPhysicsScene();
            for (int side = 0; side < 2; side++)
            {
                var points = m_footSkinPoints[side];
                if (points == null || points.Length == 0) { continue; }
                var foot = m_animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                var upper = m_animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                var knee = m_animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                float sole = float.PositiveInfinity;
                foreach (var point in points) { sole = Mathf.Min(sole, Vector3.Dot(foot.TransformPoint(point) - m_characterRootTransform.position, up)); }
                float probe = m_maxFootAdjustment + 0.1f;
                float highestPlane = float.NegativeInfinity; RaycastHit ground = default; bool complete = true;
                foreach (var localProbe in m_footProbePoints[side])
                {
                    Vector3 origin = foot.TransformPoint(localProbe) + up * probe;
                    if (!TryFootSupport(physics, origin, up, probe * 2f + Vector3.Distance(foot.position, m_characterRootTransform.position), out var hit, out bool overflow))
                    { if (overflow) { complete = false; break; } continue; }
                    float cosine = Vector3.Dot(hit.normal, up);
                    float plane = Vector3.Dot(hit.point - foot.position, hit.normal) / cosine;
                    if (plane > highestPlane) { highestPlane = plane; ground = hit; }
                }
                if (!complete || float.IsNegativeInfinity(highestPlane)) { continue; }
                float lift = Mathf.Max(0f, sole - 0.005f);
                float rotationWeight = 1f - Mathf.SmoothStep(0f, 1f, lift / 0.04f);
                var normalRotation = Quaternion.FromToRotation(up, ground.normal);
                var appliedRotation = Quaternion.Slerp(Quaternion.identity, normalRotation, rotationWeight);
                float rotatedBottom = float.PositiveInfinity;
                foreach (var point in points)
                { rotatedBottom = Mathf.Min(rotatedBottom, Vector3.Dot(appliedRotation * (foot.TransformPoint(point) - foot.position), ground.normal)); }
                // 단차의 높은 평면을 발 전체에 무한 확장하지 않습니다. 회전한 각 스킨 점 아래의
                // 실제 표면만 제약하므로 경계 밖 최저점 때문에 뒤꿈치가 뜨거나 3-probe 사이가 관통하지 않습니다.
                float supportShift = float.NegativeInfinity;
                Vector3 supportSkin = default; RaycastHit supportHit = default; int supportCount = 0;
                bool supportIsSole = false; float requiredClearance = 0f;
                // ponytail: 캐시 점 수에 비례한 Raycast입니다. 실측 비용이 크면 경계 보존 표면 표본으로 축소합니다.
                for (int pointIndex = 0; pointIndex < points.Length; pointIndex++)
                {
                    Vector3 world = foot.position + appliedRotation * (foot.TransformPoint(points[pointIndex]) - foot.position);
                    if (!TryFootSupport(physics, world + up * probe, up,
                        probe * 2f + Vector3.Distance(world, m_characterRootTransform.position), out var hit, out bool overflow))
                    { if (overflow) { complete = false; break; } continue; }
                    supportCount++;
                    float cosine = Vector3.Dot(hit.normal, up);
                    // 접촉 sole은 5mm 목표, 그 밖의 발 스킨은 표면 비관통 제약입니다.
                    // 측면 스킨에도 sole 여유를 더하면 낮은 지면의 sole이 불필요하게 뜹니다.
                    bool isSole = m_footSolePoints[side][pointIndex];
                    float clearance = (isSole ? .005f : 0f) + lift * cosine;
                    float shift = (clearance - Vector3.Dot(world - hit.point, hit.normal)) / cosine;
                    if (shift > supportShift)
                    { supportShift = shift; supportSkin = world; supportHit = hit; supportIsSole = isSole; requiredClearance = clearance; }
                }
                if (!complete || supportCount == 0) { continue; }
                // 평지의 기존 포즈/스윙은 그대로 보존합니다.
                if (Mathf.Abs(supportShift) < .001f && Vector3.Dot(ground.normal, up) > .9999f) { continue; }
                var targetFoot = foot.position + up * supportShift;
                float length = Vector3.Distance(upper.position, knee.position) + Vector3.Distance(knee.position, foot.position);
                if (Vector3.Distance(upper.position, targetFoot) > length || Vector3.Distance(foot.position, targetFoot) > m_maxFootAdjustment) { continue; }
                var goal = side == 0 ? AvatarIKGoal.LeftFoot : AvatarIKGoal.RightFoot;
                // Native identity 실측: 위치 setter는 foot pivot 좌표를 받습니다.
                // GetIKPosition 값은 FK pivot 오프셋으로 사용할 수 없습니다.
                // Editor Native identity 검사로 측정한 Avatar별 goal→bone 회전을 역변환합니다.
                Quaternion goalToBone = side == 0 ? m_leftFootGoalToBone : m_rightFootGoalToBone;
                Quaternion goalRotation = foot.rotation * Quaternion.Inverse(goalToBone);
#if UNITY_EDITOR
                TerrainFootDiagnostics?.Invoke(side, new TerrainFootObservation {
                    FootPosition = foot.position, FootRotation = foot.rotation,
                    GroundPoint = ground.point, GroundNormal = ground.normal, TargetFoot = targetFoot,
                    NormalRotation = normalRotation, AppliedRotation = appliedRotation,
                    TargetGoalRotation = appliedRotation * goalRotation,
                    Sole = sole, Lift = lift, RotationWeight = rotationWeight, NativeRotationWeight = 1f, RotatedBottom = rotatedBottom,
                    SupportSkin = supportSkin, SupportPoint = supportHit.point, SupportNormal = supportHit.normal, SupportCount = supportCount,
                    SupportIsSole = supportIsSole, RequiredClearance = requiredClearance,
                    PredictedClearance = Vector3.Dot(supportSkin + up * supportShift - supportHit.point, supportHit.normal)
                });
#endif
                m_animator.SetIKPositionWeight(goal, 1f);
                m_animator.SetIKPosition(goal, targetFoot);
                // 감쇠는 목표 경사에만 적용합니다. weight 0은 위치 IK가 바꾼 발 회전을 방치합니다.
                m_animator.SetIKRotationWeight(goal, 1f);
                m_animator.SetIKRotation(goal, appliedRotation * goalRotation);
                // 원래 FK 무릎 위치를 강제하면 일부 위상에서 endpoint가 최대 8.8cm 이동합니다.
                // 기본 Native 굽힘 평면을 사용하며 힌트 가중치는 공통 초기화의 0을 유지합니다.
                m_terrainFootWeights[side] = 1f;
            }
        }

        /// <summary>[기능]: 자기 콜라이더·트리거와 허용 경사·높이 밖의 지면을 제외해 가장 가까운 발 지지점을 찾고 버퍼 포화를 알립니다. [작성자]: 윤승종</summary>
        private bool TryFootSupport(PhysicsScene physics, Vector3 origin, Vector3 up, float distance, out RaycastHit support, out bool overflow)
        {
#if UNITY_EDITOR
            long queryStart = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            int count = physics.Raycast(origin, -up, m_footHits, distance, m_footGroundLayers, QueryTriggerInteraction.Ignore);
#if UNITY_EDITOR
            TerrainFootRaycastCount++;
            TerrainFootRaycastMilliseconds += (System.Diagnostics.Stopwatch.GetTimestamp() - queryStart) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
#endif
            support = default; overflow = count == m_footHits.Length;
            if (overflow) { return false; }
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = m_footHits[i];
                if (hit.collider == null || hit.collider.transform.IsChildOf(m_characterRootTransform)
                    || Vector3.Dot(hit.normal, up) < Mathf.Cos(m_maxFootSlope * Mathf.Deg2Rad)
                    || Mathf.Abs(Vector3.Dot(hit.point - m_characterRootTransform.position, up)) > m_maxFootAdjustment
                    || hit.distance >= nearest) { continue; }
                nearest = hit.distance; support = hit;
            }
            return !float.IsPositiveInfinity(nearest);
        }

        /// <summary>[기능]: 첫 유효 포즈의 발/발가락 스킨을 발 본 좌표로 캐시하여 체형별 pivot-sole 간격을 보존합니다.</summary>
        private void CacheFootSkinPoints()
        {
            var feet = new[] { m_animator.GetBoneTransform(HumanBodyBones.LeftFoot), m_animator.GetBoneTransform(HumanBodyBones.RightFoot) };
            var points = new[] { new List<Vector3>(), new List<Vector3>() };
            var mesh = new Mesh();
            try
            {
                m_footRenderers = m_animator.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                m_footMeshes = new Mesh[m_footRenderers.Length];
                for (int i = 0; i < m_footRenderers.Length; i++) { m_footMeshes[i] = m_footRenderers[i].sharedMesh; }
                foreach (var skin in m_footRenderers)
                {
                    if (skin.sharedMesh == null || !skin.gameObject.activeInHierarchy) { continue; }
                    skin.BakeMesh(mesh); var vertices = mesh.vertices; var bones = skin.bones;
                    var counts = skin.sharedMesh.GetBonesPerVertex(); var weights = skin.sharedMesh.GetAllBoneWeights();
                    if (counts.Length != vertices.Length) { continue; }
                    int offset = 0;
                    for (int vertex = 0; vertex < vertices.Length; vertex++)
                    {
                        for (int side = 0; side < 2; side++)
                        {
                            float weight = 0f;
                            for (int influence = 0; influence < counts[vertex]; influence++)
                            {
                                var item = weights[offset + influence]; var bone = bones[item.boneIndex];
                                if (bone != null && bone.IsChildOf(feet[side])) { weight += item.weight; }
                            }
                            if (weight >= 0.5f) { points[side].Add(feet[side].InverseTransformPoint(skin.transform.TransformPoint(vertices[vertex]))); }
                        }
                        offset += counts[vertex];
                    }
                }
                for (int side = 0; side < 2; side++)
                {
                    m_cachedFeet[side] = feet[side]; m_footSkinPoints[side] = points[side].ToArray();
                    float low = float.PositiveInfinity, high = float.NegativeInfinity;
                    foreach (var point in points[side])
                    {
                        float y = Vector3.Dot(feet[side].TransformPoint(point), m_characterRootTransform.up);
                        low = Mathf.Min(low, y); high = Mathf.Max(high, y);
                    }
                    m_footSolePoints[side] = new bool[points[side].Count];
                    for (int i = 0; i < points[side].Count; i++)
                    { m_footSolePoints[side][i] = Vector3.Dot(feet[side].TransformPoint(points[side][i]), m_characterRootTransform.up) <= low + (high - low) * .15f; }
                    float back = float.PositiveInfinity, front = float.NegativeInfinity; Vector3 heel = Vector3.zero, toe = Vector3.zero;
                    foreach (var point in points[side])
                    {
                        var world = feet[side].TransformPoint(point);
                        if (Vector3.Dot(world, m_characterRootTransform.up) > low + (high - low) * .15f) { continue; }
                        float z = Vector3.Dot(world, m_animator.transform.forward);
                        if (z < back) { back = z; heel = point; }
                        if (z > front) { front = z; toe = point; }
                    }
                    m_footProbePoints[side] = new[] { Vector3.zero, heel, toe };
                }
                // ponytail: foot-local 강체 근사입니다. 발가락/다중 가중치 변형은 실제 BakeMesh 검증으로 잔차를 기록합니다.
                // 걷기 외 발가락 모션까지 확대할 때 본별 가중 변형 캐시로 승격합니다.
            }
            finally { if (Application.isPlaying) { Destroy(mesh); } else { DestroyImmediate(mesh); } }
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

            m_carryPendingHandMask = 0; m_carryNativeFrame = Time.frameCount;
            TraceCarryIK("ik.begin");
            ResetCarryPresentation();
            m_carryInteraction?.ResetCarryGripOffset();
            ApplyTerrainFootIK();

            ResetOwnedHandIK();
            if (m_footIKDisabled) { return; }
            if (m_carryAvatar != m_animator.avatar)
            { m_carryAvatar = m_animator.avatar; CacheBoneTransforms(); }
            ReleaseFinishedThrow();

            // 투척 팔 커브가 외측 보정 및 이전 줍기 IK에 덮이지 않도록 소유 가중치를 해제합니다.
            if (IsThrowingCard())
            {
                m_carryPendingHandMask = 0; m_carryNativeFrame = -1;
            m_carryVisualItem = null; m_carrySkinAnglesValid[0] = m_carrySkinAnglesValid[1] = false;
                ResetOwnedHandIK();
                return;
            }

            // 비활성화 상태에서는 이전에 설정된 손 IK 가중치를 완전히 복원 후 반환 (잔류 방지)
            if (!m_enablePoseCorrection || (m_playerController != null
                && m_playerController.Object != null && m_playerController.Object.IsValid
                && (m_playerController.Posture == PlayerPosture.Sitting || m_playerController.Posture == PlayerPosture.Prone)))
            {
                m_carryPendingHandMask = 0; m_carryNativeFrame = -1;
            m_carryVisualItem = null; m_carrySkinAnglesValid[0] = m_carrySkinAnglesValid[1] = false;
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
                m_carryPendingHandMask = 0; m_carryNativeFrame = -1;
            m_carryVisualItem = null; m_carrySkinAnglesValid[0] = m_carrySkinAnglesValid[1] = false;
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

                if (ApplyCarryHandIK()) { return; }

                // 일반 상태의 상완 외측 회전 보정 적용
                if (m_currentCorrectionWeight > 0.001f)
                {
                    ApplyArmPoseCorrection(HumanBodyBones.LeftUpperArm, m_leftUpperArm, m_leftLowerArm, m_currentCorrectionWeight);
                    ApplyArmPoseCorrection(HumanBodyBones.RightUpperArm, m_rightUpperArm, m_rightLowerArm, m_currentCorrectionWeight);
                }
            }
        }

        /// <summary>[기능]: 동일 NetworkCharacterBridge 소유 범위에서 소지 상호작용 컴포넌트를 해석합니다. [작성자]: 윤승종</summary>
        private PlayerInteractionController ResolveCarryInteraction()
        {
            // Visual과 Interaction은 Player 루트의 형제입니다. 다른 플레이어/씬 루트로 탐색을 넓히지 않습니다.
            var owner = GetComponentInParent<SimpleNetworkPlayerController>();
            return owner != null ? owner.GetComponentInChildren<PlayerInteractionController>(true)
                : GetComponentInParent<PlayerInteractionController>();
        }

        /// <summary>[기능]: 에디터 진단 구독자에게 소지 IK 처리 단계를 전달합니다. [작성자]: 윤승종</summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void TraceCarryIK(string stage)
        {
#if UNITY_EDITOR
            CarryIKDiagnosticTrace?.Invoke(stage);
#endif
        }

        /// <summary>[기능]: 유효한 실제 소지 상태와 저장된 Native Idle 기준으로 손 표면 접촉·쇄골·팔꿈치의 시각 IK를 적용합니다. [작성자]: 윤승종</summary>
        private bool ApplyCarryHandIK()
        {
            TraceCarryIK("carry.enter");
            if (m_footCharacter == null || (m_footCharacter.CharacterId != 1 && m_footCharacter.CharacterId != 2))
            { m_carryPendingHandMask = 0; m_carryNativeFrame = -1;
            m_carryVisualItem = null; m_carrySkinAnglesValid[0] = m_carrySkinAnglesValid[1] = false; TraceCarryIK("carry.character_missing_or_unsupported"); return false; }
            if (m_carryInteraction == null) { m_carryInteraction = ResolveCarryInteraction(); }
            Transform held = null;
#if UNITY_EDITOR
            if (!Application.isPlaying && CarryIKDiagnosticItem != null) { held = CarryIKDiagnosticItem(); }
            else
#endif
            {
                if (m_carryInteraction != null && m_carryInteraction.TryGetHeldVisualObject(out var item)) { held = item.transform; }
            }
            if (held == null || !held.gameObject.activeInHierarchy) { m_carryPendingHandMask = 0; m_carryNativeFrame = -1;
            m_carryVisualItem = null; m_carrySkinAnglesValid[0] = m_carrySkinAnglesValid[1] = false; TraceCarryIK("carry.item_missing_or_inactive"); return false; }
            var carryState = held.GetComponentInChildren<GW_Devpirot.Items.CooperativeCarryState>(true);
            if (carryState == null) { carryState = held.GetComponentInParent<GW_Devpirot.Items.CooperativeCarryState>(); }
            if (carryState != null && carryState.RequiredCarrierCount > 1 && !carryState.IsCarryActive)
            { m_carryPendingHandMask = 0; m_carryNativeFrame = -1;
            m_carryVisualItem = null; m_carrySkinAnglesValid[0] = m_carrySkinAnglesValid[1] = false; TraceCarryIK("carry.waiting_for_carriers"); return false; }
            if (m_leftHand == null || m_rightHand == null || m_leftUpperArm == null || m_rightUpperArm == null || m_leftLowerArm == null || m_rightLowerArm == null)
            { TraceCarryIK("carry.arm_mapping_missing"); return false; }
            held.GetComponentsInChildren<Renderer>(false, m_carryRenderers);
            var bounds = new Bounds(); var localBounds = new Bounds(); bool found = false;
            foreach (var renderer in m_carryRenderers)
            {
                if (!renderer.enabled || renderer is ParticleSystemRenderer || renderer is TrailRenderer) { continue; }
                if (!found) { bounds = renderer.bounds; } else { bounds.Encapsulate(renderer.bounds); }
                var local = renderer.localBounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = local.center + Vector3.Scale(local.extents, new Vector3((corner & 1) == 0 ? -1 : 1,
                        (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                    point = held.InverseTransformPoint(renderer.transform.TransformPoint(point));
                    if (!found) { localBounds = new Bounds(point, Vector3.zero); found = true; } else { localBounds.Encapsulate(point); }
                }
            }
            if (!found || !float.IsFinite(bounds.size.sqrMagnitude) || bounds.size.sqrMagnitude < .000001f)
            { TraceCarryIK("carry.item_bounds_invalid"); return false; }
            var pickup = held.GetComponentInChildren<GW_Devpirot.Items.ItemPickup>();
            bool twoHands = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z))
                > Vector3.Distance(m_leftUpperArm.position, m_rightUpperArm.position)
                || (pickup != null && pickup.ItemData != null && pickup.ItemData.RequiredCarrierCount > 1);
            float elbowOutside = .9f, gripFront = .75f;
#if UNITY_EDITOR
            if (!Application.isPlaying && CarryIKDiagnosticPose.HasValue)
            { elbowOutside = CarryIKDiagnosticPose.Value.x; }
            if (!Application.isPlaying && CarryIKDiagnosticGrip.HasValue)
            { gripFront = CarryIKDiagnosticGrip.Value.x; }
#endif
            CacheCarryHandSkin();
            if (m_carryHandSkin[0].Count == 0 || m_carryHandSkin[1].Count == 0) { TraceCarryIK("carry.hand_skin_empty"); return false; }
            if (m_carryInteraction == null) { TraceCarryIK("carry.interaction_missing"); return false; }
            float contactClearance = k_CarryContactClearance;
            bool calibrated = m_carryCalibrationAvatar == m_animator.avatar && m_carryCalibrationAvatar != null
                && m_carryCalibrationController == m_animator.runtimeAnimatorController
                && m_carryCalibrationNeck != null && m_carryCalibrationNeck == m_animator.GetBoneTransform(HumanBodyBones.Neck);
            // 최초 획득은 검증된 예정 anchor를 먼저 구성합니다. 이전 FK anchor가 새 소지 표면인 것처럼
            // 추종하면 도달불가→FK 보상→높은 anchor의 순환에 갇힙니다. 이후 동일 물체는 현재 표면을 추종합니다.
            bool finalBendGuard = false, horizontalAnchor = true, currentSurface = m_carryVisualItem == held, reachableRight = true;
            float clavicleDrop = 0f;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                finalBendGuard = CarryIKDiagnosticFinalBendGuard;
                if (CarryIKDiagnosticFrame != null)
                {
                    horizontalAnchor = CarryIKDiagnosticHorizontalAnchor;
                    currentSurface = CarryIKDiagnosticCurrentSurface;
                    reachableRight = CarryIKDiagnosticReachableRight;
                    calibrated = true; // 비저장 후보만 명시적으로 측정한 Native Idle reference를 전달합니다.
                }
                clavicleDrop = CarryIKDiagnosticClavicleDrop;
                if (CarryIKDiagnosticContactClearance.HasValue) { contactClearance = Mathf.Clamp(CarryIKDiagnosticContactClearance.Value, 0f, .009f); }
            }
#endif
            Quaternion carryFrame = m_animator.transform.rotation;
            if (m_carryCalibrationNeck != null && calibrated)
            {
                Quaternion currentLocal = Quaternion.Inverse(carryFrame) * m_carryCalibrationNeck.rotation;
                Vector3 tiltedUp = currentLocal * Quaternion.Inverse(m_carryIdleNeckModelRotation) * Vector3.up;
                Vector3 sagittalUp = new Vector3(0f, tiltedUp.y, tiltedUp.z);
                if (sagittalUp.sqrMagnitude > .000001f)
                { carryFrame *= Quaternion.FromToRotation(Vector3.up, sagittalUp.normalized); }
            }
#if UNITY_EDITOR
            if (!Application.isPlaying && CarryIKDiagnosticFrame != null) { carryFrame = CarryIKDiagnosticFrame(); }
#endif
            if (!calibrated) { TraceCarryIK("carry.native_idle_calibration_missing"); return false; }
            if (m_carryVisualItem != held) { m_carrySkinAnglesValid[0] = m_carrySkinAnglesValid[1] = false; }
            m_carryVisualItem = held;
            Vector3 carryForward = carryFrame * Vector3.forward, carryUp = carryFrame * Vector3.up, carryRight = carryFrame * Vector3.right;
            Vector3 leftShoulder = m_leftUpperArm.position, rightShoulder = m_rightUpperArm.position;
            if (twoHands)
            {
                // 고정된 FK 쇄골에서 손목만 넓히면 팔꿈치가 뒤로 돌아 상완 스킨이 몸통에 들어갑니다.
                // 스킨 반경만큼 전방으로 향하게 쇄골을 회전하되 본 길이/높이는 보존합니다.
                leftShoulder = ProtractCarryShoulder(HumanBodyBones.LeftShoulder, m_leftUpperArm, m_carryUpperSkinRadius[0], carryFrame, clavicleDrop);
            }
            if (twoHands || reachableRight)
            { rightShoulder = ProtractCarryShoulder(HumanBodyBones.RightShoulder, m_rightUpperArm, m_carryUpperSkinRadius[1], carryFrame, clavicleDrop); }
            // Native 예정 anchor 회전으로 면/법선/offset을 모두 계산합니다. 현재 FK 물체 회전을 섞지 않습니다.
            // 손가락은 전방, 손등은 외측. 물체 수평을 손 본 identity로 강제하면 손가락 길이만큼 물체가 왼쪽으로 밀립니다.
            Quaternion gripFrame = horizontalAnchor ? m_animator.transform.rotation : carryFrame;
            Quaternion primaryBoneRotation = Quaternion.LookRotation(gripFrame * Vector3.forward, gripFrame * Vector3.right) * k_CarryGoalToBone;
            Quaternion primaryDelta = primaryBoneRotation * Quaternion.Inverse(m_rightHand.rotation);
            Quaternion plannedAnchorRotation = gripFrame;
            Quaternion plannedItemRotation = plannedAnchorRotation;
#if UNITY_EDITOR
            if (!Application.isPlaying && CarryIKDiagnosticItemRotationOffset.HasValue)
            { plannedItemRotation *= CarryIKDiagnosticItemRotationOffset.Value; }
            CarryIKPlannedItemRotation = plannedItemRotation;
#endif
            Quaternion itemDelta = plannedItemRotation * Quaternion.Inverse(held.rotation);
            int primaryAxis = 0;
            Vector3 primaryNormal = Vector3.zero, primaryFace = localBounds.center; float bestFacing = float.NegativeInfinity;
            for (int axis = 0; axis < 3; axis++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 localNormal = Vector3.zero; localNormal[axis] = sign;
                var normal = itemDelta * held.localToWorldMatrix.inverse.transpose.MultiplyVector(localNormal).normalized;
                float facing = Vector3.Dot(normal, carryRight);
                if (facing <= bestFacing + .00001f) { continue; } // 동일한 대각 면 사이의 부동소수점 왕복 선택 방지
                bestFacing = facing; primaryAxis = axis; primaryNormal = normal; primaryFace = localBounds.center;
                primaryFace[axis] += sign * localBounds.extents[axis];
            }
            Vector3 primarySupport = CarrySkinSupport(1, primaryBoneRotation, primaryNormal);
            if (twoHands)
            {
                // 대각 면은 손 스킨의 지지 정점도 바뀝니다. 면 중앙을 고정하면 그 접선 이동이
                // 물체 전체의 전방 이동으로 누적되어 반대손 도달 구면을 벗어납니다.
                // 기준 오른쪽 면 대비 지지점 차이를 같은 면 위 grip으로 흡수합니다. 법선 접촉식과 물리 이동 경로는 그대로입니다.
                Vector3 referenceSupport = CarrySkinSupport(1, primaryBoneRotation, carryRight);
                Vector3 tangent = Vector3.ProjectOnPlane(primarySupport - referenceSupport, primaryNormal);
                Vector3 adjustedFace = localBounds.ClosestPoint(primaryFace
                    + held.InverseTransformVector(Quaternion.Inverse(itemDelta) * tangent));
                adjustedFace[primaryAxis] = primaryFace[primaryAxis];
                primaryFace = adjustedFace;
            }
            Vector3 originalAnchorFromHand = m_carryInteraction.CarryAnchorPosition - m_rightHand.position;
            Vector3 baseAnchorOffset = primaryDelta * originalAnchorFromHand;
            if (!currentSurface) { m_carryInteraction.SetCarryGripOffset(Quaternion.Inverse(primaryDelta) *
                (primarySupport - primaryNormal * contactClearance - itemDelta * held.TransformVector(primaryFace) - baseAnchorOffset),
                Quaternion.Inverse(primaryBoneRotation) * plannedAnchorRotation); }
            // 회전된 물체의 표면은 item-local Renderer bounds에서 구합니다. world AABB는 크기 판정에만 사용합니다.
            // ponytail: 불규칙/오목/분리 메시의 정확한 손잡이는 별도 authored grip이 필요합니다.
            // 주손의 현재 계획으로 표시 표면을 먼저 확정한 뒤 보조손도 같은 표면을 사용합니다.
            for (int order = 0; order < (twoHands ? 2 : 1); order++)
            {
                int side = 1 - order;
                var upper = side == 0 ? m_leftUpperArm : m_rightUpperArm;
                Vector3 shoulder = side == 0 ? leftShoulder : rightShoulder;
                var lower = side == 0 ? m_leftLowerArm : m_rightLowerArm;
                var hand = side == 0 ? m_leftHand : m_rightHand;
                if (upper == null || lower == null) { continue; }
                var goal = side == 0 ? AvatarIKGoal.LeftHand : AvatarIKGoal.RightHand;
                var hint = side == 0 ? AvatarIKHint.LeftElbow : AvatarIKHint.RightElbow;
                float reach = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
                Vector3 requested = hand.position, outward = carryRight * (side == 0 ? -1f : 1f);
                Quaternion rotation = hand.rotation * Quaternion.Inverse(k_CarryGoalToBone);
                Vector3 contact = hand.position + primarySupport;
                float leftSwivel = 120f;
                if (side == 1)
                {
                    // 자기 어깨 기준 전방/외측 목표: Chest 중앙으로 손을 당겨 전완이 몸통에 들어가는 경로를 제거합니다.
                    float outside = Mathf.Max(reach * .15f, m_carryUpperSkinRadius[1]);
                    float drop = m_carryUpperSkinRadius[1];
                    float poseReach = reach * .98f;
                    if (twoHands)
                    {
                        // 실제 상완 두께만큼 굽힘 원의 반경을 남겨 반대손 면을 최대 신전 밖으로 밀지 않습니다.
                        float upperLength = Vector3.Distance(upper.position, lower.position), lowerLength = Vector3.Distance(lower.position, hand.position);
                        float radius = Mathf.Min(m_carryUpperSkinRadius[1], Mathf.Min(upperLength, lowerLength));
                        poseReach = Mathf.Min(poseReach, Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - radius * radius))
                            + Mathf.Sqrt(Mathf.Max(0f, lowerLength * lowerLength - radius * radius)));
                    }
#if UNITY_EDITOR
                    if (!Application.isPlaying && twoHands)
                    {
                        if (CarryIKDiagnosticGeometry == 3)
                        {
                            float halfHeight = 0f;
                            for (int dimension = 0; dimension < 3; dimension++)
                            {
                                Vector3 extent = Vector3.zero; extent[dimension] = localBounds.extents[dimension];
                                halfHeight += Mathf.Abs(Vector3.Dot(itemDelta * held.TransformVector(extent), carryUp));
                            }
                            drop = Mathf.Max(drop, halfHeight + Vector3.Dot(primarySupport - primaryNormal * contactClearance
                                - itemDelta * held.TransformVector(primaryFace - localBounds.center), carryUp));
                        }
                    }
#endif
                    if (twoHands)
                    {
                        // 물체 중심을 흉부에 맞추는 손목 X = 흉부 X + 예정 면 반폭 - 실제 손 스킨 지지벡터.
                        // 현재 item 위치를 더하지 않아 HoldPoint의 이전 프레임을 다시 추종하는 feedback을 만들지 않습니다.
                        Vector3 faceFromCenter = itemDelta * held.TransformVector(primaryFace - localBounds.center);
                        Vector3 chest = m_spine != null ? m_spine.position : m_animator.transform.position;
                        outside = Vector3.Dot(chest - shoulder + faceFromCenter - primarySupport
                            + primaryNormal * contactClearance, carryRight);
                        // ponytail: 팔보다 넓은 물체는 중심 정렬이 불가능합니다. 도달 범위를 보존하며 authored/co-op grip으로 승격합니다.
                        float lateralReach = Mathf.Sqrt(Mathf.Max(0f, poseReach * poseReach - drop * drop));
                        outside = Mathf.Clamp(outside, -lateralReach, lateralReach);
                    }
                    // 폭에 사용한 도달거리를 제외한 나머지만 전방 깊이에 사용합니다.
                    float forwardReach = Mathf.Sqrt(Mathf.Max(0f, poseReach * poseReach - outside * outside - drop * drop));
#if UNITY_EDITOR
                    if (!Application.isPlaying && CarryIKDiagnosticPose.HasValue)
                    { forwardReach = Mathf.Min(forwardReach, reach * CarryIKDiagnosticPose.Value.y); }
#endif
                    requested = shoulder + carryForward * forwardReach
                        - carryUp * drop + carryRight * outside;
                    rotation = primaryBoneRotation * Quaternion.Inverse(k_CarryGoalToBone);
                    requested = shoulder + Vector3.ClampMagnitude(requested - shoulder, poseReach);
                    Vector3 plannedAnchor = requested + primarySupport - primaryNormal * contactClearance
                        - itemDelta * held.TransformVector(primaryFace);
                    // 현재 복제 ID의 render-only target만 같은 프레임 계획에 맞춥니다. 물리 root/공동운반 평균 경로는 변경하지 않습니다.
                    if (carryState == null && SyncCarryPresentation(ref held, ref localBounds, ref primaryFace, plannedAnchor, plannedItemRotation))
                    { itemDelta = Quaternion.identity; currentSurface = true; }
                    if (currentSurface)
                    {
                        // 실제 표시된 면에 손을 맞추고 기존 HoldPoint는 다음 물리 tick의 계획을 계속 전달합니다.
                        Quaternion currentBoneRotation = Quaternion.Inverse(itemDelta) * primaryBoneRotation;
                        Vector3 actualNormal = Quaternion.Inverse(itemDelta) * primaryNormal;
                        Vector3 actualSupport = CarrySkinSupport(1, currentBoneRotation, actualNormal);
                        Vector3 actualSurface = held.TransformPoint(primaryFace);
                        requested = actualSurface + actualNormal * contactClearance - actualSupport;
                        float actualDistance = Vector3.Distance(requested, shoulder);
#if UNITY_EDITOR
                        CarryIKPrimaryReachDiagnostic = (requested, actualDistance, poseReach, reach);
#endif
                        // 예정 포즈의 2% 여유는 유지하되 실제 표면은 두 팔뼈의 전체 길이로 판별합니다.
                        // tick 사이의 anchor 차이 때문에 도달 가능한 접촉면을 다른 면으로 바꾸지 않습니다.
                        bool reachable = actualDistance <= reach;
                        // 실제 주손 면과 스킨 지지점으로 만든 목표가 도달 가능하면 유지합니다.
                        // 공유 면 탐색은 도달 불가할 때만 사용해 유효 접촉을 다른 손목/회전으로 덮지 않습니다.
                        if (reachableRight && !reachable)
                        {
                            reachable = TryReachableCarrySurface(held, localBounds, shoulder, hand.position, poseReach,
                                carryFrame, (leftShoulder + rightShoulder) * .5f,
                                Vector3.Distance(m_leftUpperArm.position, m_rightUpperArm.position) * gripFront, contactClearance,
                                out requested, out actualNormal, out rotation, out actualSurface, out _, 1);
                            currentBoneRotation = rotation * k_CarryGoalToBone;
                            actualSupport = CarrySkinSupport(1, currentBoneRotation, actualNormal);
                        }
                        if (!reachable)
                        {
                            // IK 미적용 팔에는 예정 IK 회전 offset을 남기지 않습니다. 쇄골 이후 FK 손 pose로 같은 anchor 목표를 보상합니다.
                            var clavicle = m_animator.GetBoneTransform(HumanBodyBones.RightShoulder);
                            Quaternion fkDelta = clavicle != null ? Quaternion.FromToRotation(m_rightUpperArm.position - clavicle.position,
                                rightShoulder - clavicle.position) : Quaternion.identity;
                            Vector3 fkHand = clavicle != null ? clavicle.position + fkDelta * (hand.position - clavicle.position) : hand.position;
                            m_carryInteraction.SetCarryGripOffset(Quaternion.Inverse(fkDelta) *
                                (plannedAnchor - fkHand - fkDelta * originalAnchorFromHand),
                                Quaternion.Inverse(fkDelta * hand.rotation) * plannedAnchorRotation);
#if UNITY_EDITOR
                            CarryIKAnchorDiagnostic?.Invoke(plannedAnchor, fkHand, held.position);
#endif
                            continue; // 목표 누락 계약은 유지하며 허공 clamp를 하지 않습니다.
                        }
                        Quaternion currentDelta = currentBoneRotation * Quaternion.Inverse(hand.rotation);
                        m_carryInteraction.SetCarryGripOffset(Quaternion.Inverse(currentDelta) *
                            (plannedAnchor - requested - currentDelta * originalAnchorFromHand),
                            Quaternion.Inverse(currentBoneRotation) * plannedAnchorRotation);
                        rotation = currentBoneRotation * Quaternion.Inverse(k_CarryGoalToBone);
                        primarySupport = actualSupport; primaryNormal = actualNormal;
#if UNITY_EDITOR
                        CarryIKAnchorDiagnostic?.Invoke(plannedAnchor, requested, actualSurface);
#endif
                    }
                }
                if (side == 0)
                {
                    // 오른손의 전방 포즈를 기존 HoldPoint 흐름이 따라온 뒤 실제 물체 표면을 보조손으로 지지합니다.
                    if (!TryReachableCarrySurface(held, localBounds, shoulder, hand.position, reach * .98f,
                        carryFrame, (leftShoulder + rightShoulder) * .5f,
                        Vector3.Distance(m_leftUpperArm.position, m_rightUpperArm.position) * gripFront, contactClearance,
                        out requested, out outward, out rotation, out contact, out leftSwivel)) { continue; }
                }
                if (side == 1) { outward = primaryNormal; contact = requested + primarySupport - primaryNormal * contactClearance; }
                Vector3 target = requested; // 도달불가 목표를 clamp하여 허공의 접촉점으로 바꾸지 않습니다.
                m_animator.SetIKPositionWeight(goal, 1f); m_animator.SetIKPosition(goal, target);
                m_animator.SetIKRotationWeight(goal, 1f); m_animator.SetIKRotation(goal, rotation);
                Vector3 elbowHint;
                {
                    // 실제 두 팔뼈 길이의 굽힘 원에서 앞/외측 평면을 선택합니다. FK와 섞여 몸통 안쪽으로 남지 않도록 Native hint는 1입니다.
                    float upperLength = Vector3.Distance(upper.position, lower.position), lowerLength = Vector3.Distance(lower.position, hand.position);
                    Vector3 axis = (target - shoulder).normalized;
                    float distance = Mathf.Clamp(Vector3.Distance(target, shoulder), .0001f, reach - .0001f);
                    float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
                    Vector3 bend = Vector3.ProjectOnPlane(carryForward + carryRight * (side == 0 ? -elbowOutside : elbowOutside), axis).normalized;
                    float circleRadius = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
                    Vector3 center = shoulder + axis * along;
                    // Native 실측으로 몸통 관통이 해소된 척추 radial 평면. 손목/접촉점은 유지합니다.
                    if (side == 1 && m_spine != null)
                    {
                        var radial = Vector3.ProjectOnPlane(center - m_spine.position, carryUp);
                        var projected = Vector3.ProjectOnPlane(radial, axis);
                        if (projected.sqrMagnitude > .000001f) { bend = projected.normalized; }
                    }
                    // 동일 손목/접촉을 유지한 256 Native 통과 정책. 속도/자세별 예외 없이 현재 기하로 선택합니다.
                    if (side == 1)
                    {
                        Vector3 direction = twoHands ? carryForward : Vector3.ProjectOnPlane(center - (m_spine != null ? m_spine.position : m_animator.transform.position), carryUp);
                        Vector3 projected = Vector3.ProjectOnPlane(direction, axis);
                        if (projected.sqrMagnitude > .000001f) { bend = projected.normalized; }
                    }
                    else { bend = SelectCarryClearanceBend(shoulder, target, center, axis, circleRadius, carryForward, carryUp); }
#if UNITY_EDITOR
                    if (!Application.isPlaying && CarryIKDiagnosticBend != null)
                    {
                        var measuredDirection = CarryIKDiagnosticBend(side, center, axis);
                        if (measuredDirection.HasValue)
                        {
                            var projected = Vector3.ProjectOnPlane(measuredDirection.Value, axis);
                            if (projected.sqrMagnitude > .000001f) { bend = projected.normalized; }
                        }
                    }
#endif
                    if (finalBendGuard)
                    {
                        Vector3 beforeGuard = bend;
                        bend = ConstrainCarryBend(bend, axis, shoulder, center, carryUp, circleRadius, m_carryUpperSkinRadius[side]);
#if UNITY_EDITOR
                        float allowedHeight = Vector3.Dot(shoulder - center, carryUp) - m_carryUpperSkinRadius[side];
                        CarryIKBendGuardDiagnostic?.Invoke(side, beforeGuard, bend, allowedHeight,
                            Vector3.Dot(bend * circleRadius, carryUp) - allowedHeight);
#endif
                    }
                    elbowHint = center + bend * circleRadius;
                }
#if UNITY_EDITOR
                CarryIKArmDiagnostic?.Invoke(side, elbowHint, shoulder);
#endif
                m_animator.SetIKHintPositionWeight(hint, 1f);
                m_animator.SetIKHintPosition(hint, elbowHint);
                m_handIKActive = true;
                m_carryPendingHandMask |= 1 << side; m_carryNativeFrame = Time.frameCount;
#if UNITY_EDITOR
                CarryIKDiagnostics?.Invoke(side, requested, target, rotation, reach, contact, outward);
#endif
            }
            TraceCarryIK(m_handIKActive ? "carry.applied" : "carry.no_reachable_goal");
            return m_handIKActive;
        }

        /// <summary>[기능]: 현재 복제 소지 물체의 기존 비물리 보간 자식만 현재 계획에 배치하고 두 손의 실제 표면 좌표를 그 자식 기준으로 변환합니다. [작성자]: 윤승종</summary>
        private bool SyncCarryPresentation(ref Transform held, ref Bounds bounds, ref Vector3 primaryFace, Vector3 plannedPosition, Quaternion plannedRotation)
        {
            var owner = held.GetComponent<Fusion.NetworkObject>();
            var networkBody = held.GetComponent<Fusion.Addons.Physics.NetworkRigidbody3D>();
            if (owner == null || !owner.IsValid || m_carryInteraction == null
                || !m_carryInteraction.TryGetHeldVisualObject(out var resolved) || resolved != owner
                || networkBody == null || networkBody.InterpolationTarget == null) { return false; }
            var visual = networkBody.InterpolationTarget;
            if (visual == held || !visual.IsChildOf(held)) { return false; }
            // 패키지가 지정한 render-only target만 사용하며 임의 자식 생성/물리 root 이동은 하지 않습니다.
            Vector3 visualFace = visual.InverseTransformPoint(held.TransformPoint(primaryFace));
            Bounds visualBounds = default; bool found = false;
            foreach (var renderer in m_carryRenderers)
            {
                if (!renderer.enabled || renderer is ParticleSystemRenderer || renderer is TrailRenderer) { continue; }
                if (!renderer.transform.IsChildOf(visual)) { return false; }
                var localBounds = renderer.localBounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 local = localBounds.center + Vector3.Scale(localBounds.extents,
                        new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                    Vector3 point = visual.InverseTransformPoint(renderer.transform.TransformPoint(local));
                    if (!found) { visualBounds = new Bounds(point, Vector3.zero); found = true; } else { visualBounds.Encapsulate(point); }
                }
            }
            if (!found) { return false; }
            m_carryPresentation = visual; m_carryPresentationOwner = owner;
            m_carryPresentationLocalPosition = visual.localPosition; m_carryPresentationLocalRotation = visual.localRotation;
            Quaternion delta = plannedRotation * Quaternion.Inverse(held.rotation);
            visual.SetPositionAndRotation(plannedPosition + delta * (visual.position - held.position), delta * visual.rotation);
            m_carryPresentationWrittenPosition = visual.localPosition;
            m_carryPresentationWrittenRotation = visual.localRotation;
            held = visual; bounds = visualBounds; primaryFace = visualFace;
            return true;
        }

        /// <summary>[기능]: 시각 계층이 소유한 보간 자식의 원래 로컬 포즈만 복원하고 해제·교체·despawn 잔류를 제거합니다. [작성자]: 윤승종</summary>
        private void ResetCarryPresentation()
        {
            RestoreCarryHeadPose();
            if (m_carryPresentation != null && m_carryPresentationOwner != null
                && m_carryPresentation != m_carryPresentationOwner.transform && m_carryPresentation.IsChildOf(m_carryPresentationOwner.transform)
                && m_carryPresentation.localPosition.Equals(m_carryPresentationWrittenPosition)
                && m_carryPresentation.localRotation.Equals(m_carryPresentationWrittenRotation))
            { m_carryPresentation.SetLocalPositionAndRotation(m_carryPresentationLocalPosition, m_carryPresentationLocalRotation); }
            // Fusion Render/Copy 등 다른 소유자가 갱신했다면 그 값을 유지하고 View의 복원 권한만 해제합니다.
            m_carryPresentation = null; m_carryPresentationOwner = null;
        }

        /// <summary>[기능]: 다음 Animator 평가 전에 View가 쓴 머리 포즈만 복원합니다. [작성자]: 윤승종</summary>
        private void Update() { RestoreCarryHeadPose(); }

        /// <summary>[기능]: 다른 포즈 소유자의 갱신을 보존하며 소지 머리 회전 소유권을 해제합니다. [작성자]: 윤승종</summary>
        private void RestoreCarryHeadPose()
        {
            if (m_carryHead != null && m_carryHead.localRotation.Equals(m_carryHeadWrittenRotation))
            { m_carryHead.localRotation = m_carryHeadOriginalRotation; }
            m_carryHead = null;
        }

        /// <summary>[기능]: 실제 팔 edge와 머리 면의 교차에서 필요한 들기 회전을 해석적으로 구합니다. [작성자]: 윤승종</summary>
        private void CorrectCarryHeadPose(int mask)
        {
            var head = m_animator.GetBoneTransform(HumanBodyBones.Head);
            if (mask == 0 || head == null) { return; }
            PrepareCarrySkinGeometry();
            Vector3 pivot = head.position - m_carryGeometryOrigin;
            Vector3 axis = -m_animator.transform.right;
            float angle = 0f;
            foreach (var arm in m_carryBodySkins)
            {
                if (arm.m_armEdges == null) { continue; }
                for (int side = 0; side < 2; side++)
                {
                    if ((mask & (1 << side)) == 0) { continue; }
                    var edges = arm.m_armEdges[side];
                    for (int edge = 0; edge < edges.Length; edge += 2)
                    {
                        Vector3 start = arm.m_reference[edges[edge]], end = arm.m_reference[edges[edge + 1]];
                        foreach (var body in m_carryBodySkins)
                        for (int t = 0; t < body.m_headTriangles.Length; t += 3)
                        {
                            var ids = body.m_headTriangles;
                            Vector3 a = body.m_reference[ids[t]], b = body.m_reference[ids[t + 1]], c = body.m_reference[ids[t + 2]];
                            if (!CarrySegmentTriangle(start, end, a, b, c, out _, out _)) { continue; }
                            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
                            IncludeEndpoint(start, a, normal);
                            IncludeEndpoint(end, a, normal);
                        }
                    }
                }
            }
            // ponytail: 한 번의 실제 교차면 보정입니다. 새 교차/혼합 가중치의 잔차는 기존 전체 스킨 검사로 판정합니다.
            // 90도 밖의 해를 뒤집힌 머리 포즈로 적용하지 않으며 실패를 면제하지 않습니다.
            if (angle <= 0f || angle > Mathf.PI * .5f) { return; }
            m_carryHead = head; m_carryHeadOriginalRotation = head.localRotation;
            head.rotation = Quaternion.AngleAxis(angle * Mathf.Rad2Deg, axis) * head.rotation;
            m_carryHeadWrittenRotation = head.localRotation;

            /// <summary>[기능]: 교차 끝점이 머리 면 밖으로 나오는 최초 회전각을 누적합니다. [작성자]: 윤승종</summary>
            void IncludeEndpoint(Vector3 point, Vector3 surface, Vector3 normal)
            {
                Vector3 offset = point - pivot;
                float parallel = Vector3.Dot(normal, axis) * Vector3.Dot(offset, axis);
                float cosine = Vector3.Dot(normal, offset) - parallel;
                float sine = Vector3.Dot(Vector3.Cross(axis, normal), offset);
                float constant = parallel - Vector3.Dot(normal, surface - pivot) - k_CarryContactClearance;
                if (cosine + constant >= 0f) { return; }
                float radius = Mathf.Sqrt(cosine * cosine + sine * sine);
                if (radius < .000001f || Mathf.Abs(constant) > radius) { angle = float.PositiveInfinity; return; }
                float entry = Mathf.Atan2(sine, cosine) - Mathf.Acos(-constant / radius);
                if (entry < 0f) { entry += Mathf.PI * 2f; }
                angle = Mathf.Max(angle, entry);
            }
        }

        /// <summary>[기능]: 이번 Native 평가가 소유한 소지 손만 후처리하고 평가당 한 번 소비합니다. 손 IK API는 호출하지 않습니다. [작성자]: 윤승종</summary>
        private void LateUpdate()
        {
            if (m_carryPresentation != null && (m_carryInteraction == null
                || !m_carryInteraction.TryGetHeldVisualObject(out var currentHeld) || currentHeld != m_carryPresentationOwner))
            { ResetCarryPresentation(); }
            int mask = m_carryPendingHandMask;
            m_carryPendingHandMask = 0;
            if (m_carryNativeFrame != Time.frameCount || m_footIKDisabled || m_animator == null
                || m_carryVisualItem == null || !m_carryVisualItem.gameObject.activeInHierarchy)
            { m_carrySkinAnglesValid[0] = m_carrySkinAnglesValid[1] = false; return; }
            CorrectCarryHeadPose(mask);
            for (int side = 0; side < 2; side++)
            {
                if ((mask & (1 << side)) == 0) { m_carrySkinAnglesValid[side] = false; continue; }
#if UNITY_EDITOR
                CarryIKPostNativeDiagnostic?.Invoke(side, true, Vector4.zero, 0d);
                long started = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
                Vector4 result = CorrectCarrySkinGeometry(side);
#if UNITY_EDITOR
                double elapsed = (System.Diagnostics.Stopwatch.GetTimestamp() - started) * 1000d / System.Diagnostics.Stopwatch.Frequency;
                CarryIKPostNativeDiagnostic?.Invoke(side, false, result, elapsed);
#endif
            }
        }

        /// <summary>[기능]: Avatar 교체·비활성화 시 View 소유의 몸통 메시 버퍼를 해제합니다.</summary>
        private void ClearCarryBodyCache()
        {
            m_carrySkinAnglesValid[0] = m_carrySkinAnglesValid[1] = false;
            foreach (var skin in m_carryBodySkins)
            {
                if (skin.m_baked == null) { continue; }
                if (Application.isPlaying) { Destroy(skin.m_baked); } else { DestroyImmediate(skin.m_baked); }
            }
            m_carryBodySkins.Clear(); m_carryBodyRenderers.Clear();
        }

        /// <summary>[기능]: 몸통/머리 가중치 삼각형을 캐시하고 현재 FK 정점을 재사용 버퍼에 평가합니다.</summary>
        private void UpdateCarryBodyGeometry()
        {
            m_animator.GetComponentsInChildren<SkinnedMeshRenderer>(false, m_carryBodyRenderers);
            bool changed = m_carryBodyRenderers.Count != m_carryBodySkins.Count;
            for (int i = 0; !changed && i < m_carryBodySkins.Count; i++)
            {
                var skin = m_carryBodySkins[i];
                changed = skin.m_renderer == null || skin.m_renderer != m_carryBodyRenderers[i]
                    || skin.m_source != skin.m_renderer.sharedMesh;
            }
            if (changed)
            {
                ClearCarryBodyCache();
                m_animator.GetComponentsInChildren<SkinnedMeshRenderer>(false, m_carryBodyRenderers);
                var torso = new[] { m_animator.GetBoneTransform(HumanBodyBones.Hips), m_animator.GetBoneTransform(HumanBodyBones.Spine),
                    m_animator.GetBoneTransform(HumanBodyBones.Chest), m_animator.GetBoneTransform(HumanBodyBones.UpperChest),
                    m_animator.GetBoneTransform(HumanBodyBones.Neck) };
                var head = m_animator.GetBoneTransform(HumanBodyBones.Head);
                foreach (var renderer in m_carryBodyRenderers)
                {
                    var cache = new CarryBodySkin { m_renderer = renderer, m_source = renderer.sharedMesh,
                        m_baked = new Mesh { name = "Carry FK body cache", hideFlags = HideFlags.HideAndDontSave },
                        m_triangles = System.Array.Empty<int>(), m_headTriangles = System.Array.Empty<int>() };
                    m_carryBodySkins.Add(cache);
                    if (cache.m_source == null) { continue; }
                    var bones = renderer.bones;
                    var counts = cache.m_source.GetBonesPerVertex(); var weights = cache.m_source.GetAllBoneWeights();
                    var body = new bool[cache.m_source.vertexCount]; var headVertices = new List<int>(); int offset = 0;
                    for (int vertex = 0; vertex < body.Length; vertex++)
                    {
                        float weight = 0f, headWeight = 0f;
                        for (int influence = 0; influence < counts[vertex]; influence++)
                        {
                            var entry = weights[offset + influence]; var bone = bones[entry.boneIndex];
                            if (bone == null) { continue; }
                            bool isBody = head != null && bone.IsChildOf(head);
                            if (isBody) { headWeight += entry.weight; }
                            for (int t = 0; !isBody && t < torso.Length; t++) { isBody = bone == torso[t]; }
                            if (isBody) { weight += entry.weight; }
                        }
                        body[vertex] = weight >= .5f; offset += counts[vertex];
                        if (headWeight >= .5f) { headVertices.Add(vertex); }
                    }
                    // 원본 importer의 Read/Write가 꺼져 있어도 View 소유 BakeMesh는 CPU에서 읽을 수 있습니다.
                    renderer.BakeMesh(cache.m_baked);
                    var triangles = cache.m_baked.triangles; var selected = new List<int>(); var headTriangles = new List<int>();
                    for (int t = 0; t < triangles.Length; t += 3)
                    {
                        if (!body[triangles[t]] || !body[triangles[t + 1]] || !body[triangles[t + 2]]) { continue; }
                        selected.Add(triangles[t]); selected.Add(triangles[t + 1]); selected.Add(triangles[t + 2]);
                        if (headVertices.Contains(triangles[t]) && headVertices.Contains(triangles[t + 1]) && headVertices.Contains(triangles[t + 2]))
                        { headTriangles.Add(triangles[t]); headTriangles.Add(triangles[t + 1]); headTriangles.Add(triangles[t + 2]); }
                    }
                    cache.m_headTriangles = headTriangles.ToArray();
                    cache.m_triangles = selected.ToArray(); cache.m_world.Capacity = body.Length;
                }
            }
            foreach (var skin in m_carryBodySkins)
            {
                if (skin.m_source == null || skin.m_triangles.Length == 0) { continue; }
                skin.m_renderer.BakeMesh(skin.m_baked); skin.m_baked.GetVertices(skin.m_world);
                var matrix = skin.m_renderer.localToWorldMatrix;
                for (int v = 0; v < skin.m_world.Count; v++) { skin.m_world[v] = matrix.MultiplyPoint3x4(skin.m_world[v]); }
            }
        }

        /// <summary>[기능]: 실제 BakeMesh와 가중 본 행렬의 역행렬로 혼합 정점 기준을 복원하고 대조군 오차를 반환합니다. [작성자]: 윤승종</summary>
        private float PrepareCarrySkinGeometry()
        {
            UpdateCarryBodyGeometry();
            m_carryGeometryOrigin = m_animator.transform.position;
            float error = 0f;
            foreach (var skin in m_carryBodySkins)
            {
                if (skin.m_source == null || skin.m_world.Count == 0) { continue; }
                if (skin.m_weights == null)
                {
                    skin.m_bones = skin.m_renderer.bones; skin.m_bindPoses = skin.m_source.bindposes;
                    skin.m_currentSkinMatrices = new Matrix4x4[skin.m_bones.Length];
                    skin.m_candidateSkinMatrices = new Matrix4x4[skin.m_bones.Length];
                    var counts = skin.m_source.GetBonesPerVertex(); var weights = skin.m_source.GetAllBoneWeights();
                    skin.m_weights = weights.ToArray(); skin.m_offsets = new int[counts.Length + 1];
                    skin.m_rest = new Vector3[counts.Length]; skin.m_candidate = new Vector3[counts.Length];
                    skin.m_baseline = new Vector3[counts.Length];
                    skin.m_changedVertices = new int[2][]; skin.m_changedTriangles = new int[2][];
                    var changed = new[] { new bool[counts.Length], new bool[counts.Length] };
                    skin.m_armVertices = new[] { new bool[counts.Length], new bool[counts.Length] };
                    skin.m_armEdges = new int[2][];
                    skin.m_candidateTriangleBounds = new Bounds[skin.m_triangles.Length / 3];
                    skin.m_candidateGroupBounds = new Bounds[(skin.m_triangles.Length + 47) / 48];
                    skin.m_distalVertices = new[] { new bool[counts.Length], new bool[counts.Length] };
                    skin.m_evaluatedVertices = new bool[counts.Length];
                    for (int v = 0; v < counts.Length; v++)
                    {
                        skin.m_offsets[v + 1] = skin.m_offsets[v] + counts[v];
                        for (int side = 0; side < 2; side++)
                        {
                            var upper = side == 0 ? m_leftUpperArm : m_rightUpperArm;
                            var lower = side == 0 ? m_leftLowerArm : m_rightLowerArm;
                            float total = 0f, distal = 0f;
                            for (int w = skin.m_offsets[v]; w < skin.m_offsets[v + 1]; w++)
                            {
                                var influence = skin.m_weights[w]; var bone = skin.m_bones[influence.boneIndex];
                                if (bone != null && bone.IsChildOf(upper)) { total += influence.weight; }
                                if (bone != null && bone.IsChildOf(lower)) { distal += influence.weight; }
                                if (influence.weight > 0f && (bone == upper || bone == lower)) { changed[side][v] = true; }
                            }
                            skin.m_armVertices[side][v] = total >= .5f;
                            skin.m_distalVertices[side][v] = distal >= .5f;
                        }
                    }
                    var triangles = skin.m_baked.triangles;
                    for (int side = 0; side < 2; side++)
                    {
                        var vertices = new List<int>(); var bodyTriangles = new List<int>();
                        for (int v = 0; v < changed[side].Length; v++) { if (changed[side][v]) { vertices.Add(v); } }
                        for (int t = 0; t < skin.m_triangles.Length; t += 3)
                        {
                            var ids = skin.m_triangles;
                            if (changed[side][ids[t]] || changed[side][ids[t + 1]] || changed[side][ids[t + 2]]) { bodyTriangles.Add(t); }
                        }
                        skin.m_changedVertices[side] = vertices.ToArray(); skin.m_changedTriangles[side] = bodyTriangles.ToArray();
                        var edges = new List<int>(); var visited = new HashSet<ulong>();
                        for (int t = 0; t < triangles.Length; t += 3)
                        for (int edge = 0; edge < 3; edge++)
                        {
                            int a = triangles[t + edge], b = triangles[t + (edge + 1) % 3];
                            if (!skin.m_armVertices[side][a] || !skin.m_armVertices[side][b]) { continue; }
                            ulong key = ((ulong)(uint)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
                            if (!visited.Add(key)) { continue; }
                            edges.Add(a); edges.Add(b);
                        }
                        skin.m_armEdges[side] = edges.ToArray();
                    }
                }
                for (int b = 0; b < skin.m_bones.Length; b++)
                { skin.m_currentSkinMatrices[b] = CarryRelativeMatrix(skin.m_bones[b].localToWorldMatrix) * skin.m_bindPoses[b]; }
                // 이미 세계 정점으로 반올림된 값에서 원점을 빼지 않고 BakeMesh 로컬 정점에 상대 행렬을 적용합니다.
                skin.m_baked.GetVertices(skin.m_reference);
                Matrix4x4 rendererMatrix = CarryRelativeMatrix(skin.m_renderer.localToWorldMatrix);
                for (int v = 0; v < skin.m_reference.Count; v++)
                { skin.m_reference[v] = rendererMatrix.MultiplyPoint3x4(skin.m_reference[v]); }
                for (int v = 0; v < skin.m_world.Count; v++)
                {
                    Matrix4x4 matrix = Matrix4x4.zero;
                    for (int w = skin.m_offsets[v]; w < skin.m_offsets[v + 1]; w++)
                    {
                        var influence = skin.m_weights[w]; var boneMatrix = skin.m_currentSkinMatrices[influence.boneIndex];
                        for (int element = 0; element < 16; element++) { matrix[element] += boneMatrix[element] * influence.weight; }
                    }
                    if (Mathf.Abs(matrix.determinant) < 1e-12f)
                    { throw new System.InvalidOperationException("소지 혼합 스킨의 가중 본 행렬을 역변환할 수 없습니다."); }
                    skin.m_rest[v] = matrix.inverse.MultiplyPoint3x4(skin.m_reference[v]);
                    skin.m_candidate[v] = matrix.MultiplyPoint3x4(skin.m_rest[v]);
                    skin.m_baseline[v] = skin.m_candidate[v];
                    error = Mathf.Max(error, Vector3.Distance(skin.m_candidate[v], skin.m_reference[v]));
                }
                for (int t = 0; t < skin.m_triangles.Length; t += 3)
                {
                    var ids = skin.m_triangles;
                    Bounds bounds = new Bounds(skin.m_candidate[ids[t]], Vector3.zero);
                    bounds.Encapsulate(skin.m_candidate[ids[t + 1]]); bounds.Encapsulate(skin.m_candidate[ids[t + 2]]);
                    skin.m_candidateTriangleBounds[t / 3] = bounds;
                }
                UpdateCarryTriangleGroups(skin, -1);
            }
            return error;
        }

        /// <summary>[기능]: 기존 순서의 연속 16개 삼각형 경계를 보수적으로 묶고 변경 정점에 연결된 그룹만 갱신합니다. [작성자]: 윤승종</summary>
        private static void UpdateCarryTriangleGroups(CarryBodySkin skin, int side)
        {
            int count = side < 0 ? skin.m_candidateGroupBounds.Length : skin.m_changedTriangles[side].Length;
            int previous = -1;
            for (int index = 0; index < count; index++)
            {
                int group = side < 0 ? index : skin.m_changedTriangles[side][index] / 48;
                if (group == previous) { continue; }
                previous = group;
                int start = group * 16, end = Mathf.Min(start + 16, skin.m_candidateTriangleBounds.Length);
                Bounds bounds = skin.m_candidateTriangleBounds[start];
                for (int triangle = start + 1; triangle < end; triangle++) { bounds.Encapsulate(skin.m_candidateTriangleBounds[triangle]); }
                // 그룹 합성 반올림은 더 적게 배제하는 방향으로만 보수화합니다. 개별 삼각형의 기존 판정은 그대로입니다.
                bounds.Expand(.00002f + bounds.size.magnitude * .000001f);
                skin.m_candidateGroupBounds[group] = bounds;
            }
        }

        /// <summary>[기능]: 큰 세계 이동 성분을 스키닝 합산 전에 제거하여 모델 근처에서 동일한 기하를 계산합니다. [작성자]: 윤승종</summary>
        private Matrix4x4 CarryRelativeMatrix(Matrix4x4 matrix)
        {
            matrix.m03 -= m_carryGeometryOrigin.x; matrix.m13 -= m_carryGeometryOrigin.y; matrix.m23 -= m_carryGeometryOrigin.z;
            return matrix;
        }

        /// <summary>[기능]: 후보 상완·전완 행렬의 혼합 스킨을 재사용 버퍼에 평가하고 실제 정점 거리와 모서리 교차를 반환합니다. [작성자]: 윤승종</summary>
        private Vector2 EvaluateCarrySkinGeometry(int side, Matrix4x4 upperMatrix, Matrix4x4 lowerMatrix)
        {
            upperMatrix = CarryRelativeMatrix(upperMatrix); lowerMatrix = CarryRelativeMatrix(lowerMatrix);
            var upper = side == 0 ? m_leftUpperArm : m_rightUpperArm;
            var lower = side == 0 ? m_leftLowerArm : m_rightLowerArm;
            foreach (var skin in m_carryBodySkins)
            {
                if (skin.m_weights == null) { continue; }
                for (int bone = 0; bone < skin.m_bones.Length; bone++)
                {
                    if (skin.m_bones[bone] != upper && skin.m_bones[bone] != lower) { continue; }
                    Matrix4x4 delta = (skin.m_bones[bone] == upper ? upperMatrix : lowerMatrix) * skin.m_bindPoses[bone];
                    var baseline = skin.m_currentSkinMatrices[bone];
                    for (int element = 0; element < 16; element++) { delta[element] -= baseline[element]; }
                    skin.m_candidateSkinMatrices[bone] = delta;
                }
                // 같은 Prepare의 나머지 본 기여는 불변입니다. 상완/전완 영향 정점에 두 행렬의 차이만 합산합니다.
                foreach (int v in skin.m_changedVertices[side])
                {
                    Vector3 point = skin.m_baseline[v];
                    for (int w = skin.m_offsets[v]; w < skin.m_offsets[v + 1]; w++)
                    {
                        var influence = skin.m_weights[w]; int bone = influence.boneIndex;
                        if (skin.m_bones[bone] != upper && skin.m_bones[bone] != lower) { continue; }
                        point += skin.m_candidateSkinMatrices[bone].MultiplyPoint3x4(skin.m_rest[v]) * influence.weight;
                    }
                    skin.m_candidate[v] = point;
                }
                foreach (int t in skin.m_changedTriangles[side])
                {
                    var ids = skin.m_triangles;
                    Bounds bounds = new Bounds(skin.m_candidate[ids[t]], Vector3.zero);
                    bounds.Encapsulate(skin.m_candidate[ids[t + 1]]); bounds.Encapsulate(skin.m_candidate[ids[t + 2]]);
                    skin.m_candidateTriangleBounds[t / 3] = bounds;
                }
                UpdateCarryTriangleGroups(skin, side);
            }
            Vector3 shoulder = upperMatrix.GetColumn(3), elbow = lowerMatrix.GetColumn(3);
            Vector3 upperAxis = elbow - shoulder;
            float upperAxisSquared = upperAxis.sqrMagnitude;
            Bounds upperBounds = new Bounds(shoulder, Vector3.zero); upperBounds.Encapsulate(elbow);
            bool hasEntry = false, multipleExits = false, hasExit = false; int firstExit = 0; float exitT = 0f;
            foreach (var body in m_carryBodySkins)
            {
                var ids = body.m_triangles; var world = body.m_candidate;
                for (int t = 0; t < ids.Length; t += 3)
                {
                    if (t % 48 == 0 && !body.m_candidateGroupBounds[t / 48].Intersects(upperBounds)) { t += 45; continue; }
                    if (!body.m_candidateTriangleBounds[t / 3].Intersects(upperBounds)) { continue; }
                    if (!CarrySegmentTriangle(shoulder, elbow, world[ids[t]], world[ids[t + 1]], world[ids[t + 2]], out float hit, out float facing)) { continue; }
                    if (facing <= 0f) { hasEntry = true; continue; }
                    int rounded = Mathf.RoundToInt(hit * 100000f);
                    if (hasExit && rounded != firstExit) { multipleExits = true; }
                    firstExit = rounded; hasExit = true; exitT = Mathf.Max(exitT, hit);
                }
            }
            bool proximalExitOnly = !hasEntry && !multipleExits;
            float minimum = float.PositiveInfinity; int crossings = proximalExitOnly ? 0 : 1;
            Vector3 wrist = (side == 0 ? m_animator.GetBoneTransform(HumanBodyBones.LeftHand) : m_animator.GetBoneTransform(HumanBodyBones.RightHand)).position - m_carryGeometryOrigin;
            Bounds lowerBounds = new Bounds(elbow, Vector3.zero); lowerBounds.Encapsulate(wrist);
            foreach (var body in m_carryBodySkins)
            {
                var ids = body.m_triangles; var world = body.m_candidate;
                for (int t = 0; t < ids.Length; t += 3)
                {
                    if (t % 48 == 0 && !body.m_candidateGroupBounds[t / 48].Intersects(lowerBounds)) { t += 45; continue; }
                    if (body.m_candidateTriangleBounds[t / 3].Intersects(lowerBounds) && CarrySegmentTriangle(elbow, wrist, world[ids[t]], world[ids[t + 1]], world[ids[t + 2]], out _, out _)) { crossings++; }
                }
            }
            foreach (var skin in m_carryBodySkins)
            {
                if (skin.m_weights == null) { continue; }
                for (int v = 0; v < skin.m_candidate.Length; v++)
                {
                    skin.m_evaluatedVertices[v] = false;
                    if (!skin.m_armVertices[side][v]) { continue; }
                    float along = upperAxisSquared > 0f ? Vector3.Dot(skin.m_candidate[v] - shoulder, upperAxis) / upperAxisSquared : 0f;
                    // 기존 검증기와 동일한 단일 관절 출구만 제외하며 전완/손은 절대 제외하지 않습니다.
                    skin.m_evaluatedVertices[v] = skin.m_distalVertices[side][v] || !proximalExitOnly || along >= exitT;
                    if (skin.m_evaluatedVertices[v]) { minimum = Mathf.Min(minimum, CarrySkinBodySignedDistance(skin.m_candidate[v], true)); }
                }
                var edges = skin.m_armEdges[side];
                for (int edge = 0; edge < edges.Length; edge += 2)
                {
                    if (!skin.m_evaluatedVertices[edges[edge]] || !skin.m_evaluatedVertices[edges[edge + 1]]) { continue; }
                    Vector3 start = skin.m_candidate[edges[edge]], end = skin.m_candidate[edges[edge + 1]];
                    Bounds edgeBounds = new Bounds(start, Vector3.zero); edgeBounds.Encapsulate(end);
                    foreach (var body in m_carryBodySkins)
                    {
                        var ids = body.m_triangles; var world = body.m_candidate;
                        for (int t = 0; t < ids.Length; t += 3)
                        {
                            if (t % 48 == 0 && !body.m_candidateGroupBounds[t / 48].Intersects(edgeBounds)) { t += 45; continue; }
                            if (!body.m_candidateTriangleBounds[t / 3].Intersects(edgeBounds)) { continue; }
                            Vector3 a = world[ids[t]], b = world[ids[t + 1]], c = world[ids[t + 2]];
                            if (CarrySegmentTriangle(start, end, a, b, c, out _, out _)) { crossings++; }
                        }
                    }
                }
            }
            return new Vector2(minimum, crossings);
        }

        /// <summary>[기능]: Native 이후 같은 손목·팔 길이의 굽힘 원과 본축 회전을 정확한 혼합 스킨으로 선택합니다. 자동 프레임 연결 전 공통 검증 진입점입니다. [작성자]: 윤승종</summary>
        private Vector4 CorrectCarrySkinGeometry(int side)
        {
            float reconstructionError = PrepareCarrySkinGeometry();
            var upper = side == 0 ? m_leftUpperArm : m_rightUpperArm;
            var lower = side == 0 ? m_leftLowerArm : m_rightLowerArm;
            var hand = m_animator.GetBoneTransform(side == 0 ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Vector3 shoulder = upper.position, originalElbow = lower.position, wrist = hand.position;
            Quaternion originalUpper = upper.rotation, originalLower = lower.rotation, handRotation = hand.rotation;
            Vector3 upperScale = upper.lossyScale, lowerScale = lower.lossyScale;
            Vector3 circleAxis = (wrist - shoulder).normalized;
            Vector3 originalUpperAxis = originalElbow - shoulder, originalLowerAxis = wrist - originalElbow;
            Vector3 bestElbow = originalElbow; Quaternion bestUpper = originalUpper, bestLower = originalLower;
            Vector3 bestAngles = Vector3.zero;
            Vector2 best = EvaluateCarrySkinGeometry(side, upper.localToWorldMatrix, lower.localToWorldMatrix);
            int evaluated = 1;
            if (best.x >= 0f && best.y == 0f)
            { m_carrySkinAnglesValid[side] = false; return new Vector4(best.x, best.y, evaluated, reconstructionError); }
            if ((best.x < 0f || best.y > 0f) && m_carrySkinAnglesValid[side])
            {
                Vector3 angles = m_carrySkinAngles[side];
                Candidate(angles, out Vector3 elbow, out Quaternion upperRotation, out Quaternion lowerRotation);
                Vector2 score = EvaluateCarrySkinGeometry(side, Matrix4x4.TRS(shoulder, upperRotation, upperScale), Matrix4x4.TRS(elbow, lowerRotation, lowerScale));
                evaluated++;
                if (score.y < best.y || (score.y == best.y && score.x > best.x))
                { best = score; bestAngles = angles; bestElbow = elbow; bestUpper = upperRotation; bestLower = lowerRotation; }
            }
            // ponytail: 고정 손목·어깨의 제한된 roll/굽힘 보정입니다. 교차가 남으면 어깨/표면 계획을 고치며 격자를 늘리지 않습니다.
            // 매 후보 BakeMesh/배열 생성 없이 기존 정점·토폴로지 버퍼만 재사용합니다.
            for (int pass = 0; pass < 2 && (best.x < 0f || best.y > 0f); pass++)
            for (int coordinate = 0; coordinate < 3; coordinate++)
            {
                Vector3 origin = bestAngles;
                for (int step = 1; step < 24; step++)
                {
                    Vector3 angles = origin;
                    angles[coordinate] += ((step + 1) / 2) * 15f * (step % 2 == 1 ? 1f : -1f);
                    // x/y는 상완/전완 roll, z는 실제 팔꿈치를 손목-어깨 축 주위로 회전하는 공통 굽힘 자유도입니다.
                    Candidate(angles, out Vector3 elbow, out Quaternion upperRotation, out Quaternion lowerRotation);
                    Vector2 score = EvaluateCarrySkinGeometry(side, Matrix4x4.TRS(shoulder, upperRotation, upperScale),
                        Matrix4x4.TRS(elbow, lowerRotation, lowerScale));
                    evaluated++;
                    if (score.y > best.y || (score.y == best.y && score.x <= best.x)) { continue; }
                    best = score; bestAngles = angles; bestElbow = elbow; bestUpper = upperRotation; bestLower = lowerRotation;
                    if (best.x >= 0f && best.y == 0f) { break; }
                }
                if (best.x >= 0f && best.y == 0f) { break; }
            }
            // 마지막 탐색 후보가 아니라 선택 후보 버퍼를 실제 재베이크 대조에 남깁니다.
            EvaluateCarrySkinGeometry(side, Matrix4x4.TRS(shoulder, bestUpper, upperScale), Matrix4x4.TRS(bestElbow, bestLower, lowerScale));
            upper.rotation = bestUpper;
            lower.SetPositionAndRotation(bestElbow, bestLower);
            hand.SetPositionAndRotation(wrist, handRotation);
            m_carrySkinAngles[side] = bestAngles; m_carrySkinAnglesValid[side] = best.x >= 0f && best.y == 0f;
            return new Vector4(best.x, best.y, evaluated, reconstructionError);

            /// <summary>[기능]: 현재 Native 팔 기하에서 저장 각도를 재구성하며 손목과 본 길이를 보존합니다. [작성자]: 윤승종</summary>
            void Candidate(Vector3 angles, out Vector3 elbow, out Quaternion upperRotation, out Quaternion lowerRotation)
            {
                elbow = shoulder + Quaternion.AngleAxis(angles.z, circleAxis) * originalUpperAxis;
                Vector3 upperAxis = elbow - shoulder, lowerAxis = wrist - elbow;
                upperRotation = Quaternion.AngleAxis(angles.x, upperAxis.normalized)
                    * Quaternion.FromToRotation(originalUpperAxis, upperAxis) * originalUpper;
                lowerRotation = Quaternion.AngleAxis(angles.y, lowerAxis.normalized)
                    * Quaternion.FromToRotation(originalLowerAxis, lowerAxis) * originalLower;
            }
        }

        /// <summary>[기능]: 선택 후보의 예측 정점과 실제 재베이크 정점의 전체/순수/혼합 최대 오차를 반환합니다. [작성자]: 윤승종</summary>
        private Vector3 MeasureCarrySkinGeometryError()
        {
            Vector3 maximum = Vector3.zero;
            foreach (var skin in m_carryBodySkins)
            {
                if (skin.m_weights == null) { continue; }
                // 기존 96조건 대조 시 그룹이 모든 개별 경계를 포함하는지도 엄격하게 확인합니다.
                for (int triangle = 0; triangle < skin.m_candidateTriangleBounds.Length; triangle++)
                {
                    Bounds group = skin.m_candidateGroupBounds[triangle / 16], bounds = skin.m_candidateTriangleBounds[triangle];
                    if (!group.Contains(bounds.min) || !group.Contains(bounds.max))
                    { return new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity); }
                }
                skin.m_renderer.BakeMesh(skin.m_baked); skin.m_baked.GetVertices(skin.m_reference);
                Matrix4x4 rendererMatrix = CarryRelativeMatrix(skin.m_renderer.localToWorldMatrix);
                for (int v = 0; v < skin.m_reference.Count; v++)
                {
                    skin.m_reference[v] = rendererMatrix.MultiplyPoint3x4(skin.m_reference[v]);
                    float error = Vector3.Distance(skin.m_candidate[v], skin.m_reference[v]);
                    maximum.x = Mathf.Max(maximum.x, error);
                    if (skin.m_offsets[v + 1] - skin.m_offsets[v] > 1) { maximum.z = Mathf.Max(maximum.z, error); }
                    else { maximum.y = Mathf.Max(maximum.y, error); }
                }
            }
            return maximum;
        }

        /// <summary>[기능]: 통과한 24개 굽힘 후보를 실제 유한 몸통/머리 거리로 평가합니다. 손목/접촉은 변경하지 않습니다.</summary>
        private Vector3 SelectCarryClearanceBend(Vector3 shoulder, Vector3 wrist, Vector3 center, Vector3 axis,
            float radius, Vector3 forward, Vector3 up)
        {
            UpdateCarryBodyGeometry();
            Vector3 zero = Vector3.ProjectOnPlane(forward, axis).normalized;
            if (zero.sqrMagnitude < .000001f) { zero = Vector3.ProjectOnPlane(up, axis).normalized; }
            Vector3 bestBend = zero; float bestScore = float.NegativeInfinity;
            // ponytail: Cat/Dog 저폴리 몸통에서 24*5 삼각형 검색. 고밀도 Avatar 추가 시 동일 거리식의 BVH로 승격합니다.
            for (int angle = 0; angle < 360; angle += 15)
            {
                Vector3 bend = Quaternion.AngleAxis(angle, axis) * zero;
                bend = ConstrainCarryBend(bend, axis, shoulder, center, m_animator.transform.up, radius, m_carryUpperSkinRadius[0] * .1f);
                Vector3 elbow = center + bend * radius;
                float score = float.PositiveInfinity; Vector3 worstPoint = elbow;
                for (int sample = 0; sample < 5; sample++)
                {
                    Vector3 point = sample < 2 ? Vector3.Lerp(shoulder, elbow, sample == 0 ? .4f : .7f)
                        : sample == 2 ? elbow : Vector3.Lerp(elbow, wrist, sample == 3 ? .35f : .7f);
                    float clearance = CarryBodySignedDistance(point) - m_carryUpperSkinRadius[0];
                    if (clearance < score) { worstPoint = point; }
                    score = Mathf.Min(score, clearance);
                }
#if UNITY_EDITOR
                CarryIKClearanceDiagnostic?.Invoke(angle, score, elbow, wrist, worstPoint);
#endif
                if (score > bestScore) { bestScore = score; bestBend = bend; }
            }
            return bestBend;
        }

        /// <summary>[기능]: 유한 삼각형 최근접 거리와 실제 첫 진입/출구로 몸통 바깥 평면의 음수 오판을 제거합니다.</summary>
        private float CarryBodySignedDistance(Vector3 point) => CarrySkinBodySignedDistance(point, false);

        /// <summary>[기능]: 현재 또는 후보 혼합 스킨의 유한 삼각형 거리를 계산합니다. [작성자]: 윤승종</summary>
        private float CarrySkinBodySignedDistance(Vector3 point, bool candidate)
        {
            float nearest = float.PositiveInfinity, signed = 0f; Vector3 centroid = Vector3.zero;
            foreach (var skin in m_carryBodySkins)
            {
                var ids = skin.m_triangles; IList<Vector3> world = candidate ? skin.m_candidate : skin.m_world;
                for (int tri = 0; tri < ids.Length; tri += 3)
                {
                    if (candidate && tri % 48 == 0 && skin.m_candidateGroupBounds[tri / 48].SqrDistance(point) >= nearest) { tri += 45; continue; }
                    if (candidate && skin.m_candidateTriangleBounds[tri / 3].SqrDistance(point) >= nearest) { continue; }
                    Vector3 a = world[ids[tri]], b = world[ids[tri + 1]], c = world[ids[tri + 2]];
                    float squared = CarryPointTriangleDistanceSquared(point, a, b, c);
                    if (squared >= nearest) { continue; }
                    nearest = squared; signed = Vector3.Dot(point - a, Vector3.Cross(b - a, c - a).normalized); centroid = (a + b + c) / 3f;
                }
            }
            float distance = Mathf.Sqrt(nearest);
            if (signed >= 0f) { return distance; }
            if (Mathf.Sqrt(Mathf.Max(0f, nearest - signed * signed)) <= .00001f) { return -distance; }
            float length = Mathf.Max(3f, Vector3.Distance(centroid, point) + .01f);
            Vector3 end = point + (centroid - point).normalized * length;
            Bounds rayBounds = new Bounds(point, Vector3.zero); rayBounds.Encapsulate(end);
            float firstDistance = float.PositiveInfinity, firstFacing = 0f; bool observed = false;
            foreach (var skin in m_carryBodySkins)
            {
                var ids = skin.m_triangles; IList<Vector3> world = candidate ? skin.m_candidate : skin.m_world;
                for (int tri = 0; tri < ids.Length; tri += 3)
                {
                    if (candidate && tri % 48 == 0 && !skin.m_candidateGroupBounds[tri / 48].Intersects(rayBounds)) { tri += 45; continue; }
                    if (candidate && !skin.m_candidateTriangleBounds[tri / 3].Intersects(rayBounds)) { continue; }
                    if (!CarrySegmentTriangle(point, end, world[ids[tri]], world[ids[tri + 1]], world[ids[tri + 2]], out float t, out float facing)) { continue; }
                    float hitDistance = t * length;
                    if (hitDistance > firstDistance + .00001f) { continue; }
                    firstFacing = observed && Mathf.Abs(hitDistance - firstDistance) <= .00001f ? Mathf.Max(firstFacing, facing) : facing;
                    firstDistance = Mathf.Min(firstDistance, hitDistance); observed = true;
                }
            }
            return observed && firstFacing < -.00001f ? distance : -distance;
        }

        /// <summary>[기능]: 유한 선분과 양면 삼각형의 첫 교차 및 표면 방향을 계산합니다.</summary>
        private static bool CarrySegmentTriangle(Vector3 start, Vector3 end, Vector3 a, Vector3 b, Vector3 c, out float t, out float normalDot)
        {
            t = 0f; normalDot = 0f;
            var delta = end - start; var ab = b - a; var ac = c - a; var p = Vector3.Cross(delta, ac);
            float determinant = Vector3.Dot(ab, p);
            if (Mathf.Abs(determinant) < 1e-10f) { return false; }
            var offset = start - a; float u = Vector3.Dot(offset, p) / determinant;
            if (u < 0f || u > 1f) { return false; }
            var q = Vector3.Cross(offset, ab); float v = Vector3.Dot(delta, q) / determinant;
            if (v < 0f || u + v > 1f) { return false; }
            t = Vector3.Dot(ac, q) / determinant;
            normalDot = Vector3.Dot(delta.normalized, Vector3.Cross(ab, ac).normalized);
            return t > .000001f && t <= 1f;
        }
        /// <summary>[기능]: 삼각형 내부 투영 또는 세 모서리의 실제 최근접 제곱 거리를 계산합니다.</summary>
        private static float CarryPointTriangleDistanceSquared(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            var normal = Vector3.Cross(b - a, c - a); float area = normal.sqrMagnitude;
            if (area > .000000000001f)
            {
                var projected = p - normal * (Vector3.Dot(p - a, normal) / area);
                if (Vector3.Dot(Vector3.Cross(b - a, projected - a), normal) >= 0f
                    && Vector3.Dot(Vector3.Cross(c - b, projected - b), normal) >= 0f
                    && Vector3.Dot(Vector3.Cross(a - c, projected - c), normal) >= 0f)
                { return (p - projected).sqrMagnitude; }
            }
            return Mathf.Min(Edge(a, b), Mathf.Min(Edge(b, c), Edge(c, a)));
            float Edge(Vector3 start, Vector3 end)
            { var delta = end - start; float t = delta.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(p - start, delta) / delta.sqrMagnitude) : 0f; return (p - start - delta * t).sqrMagnitude; }
        }

        /// <summary>[기능]: 팔 굽힘 원을 보존하며 주어진 수직 스킨 여유를 제한합니다.</summary>
        private static Vector3 ConstrainCarryBend(Vector3 bend, Vector3 axis, Vector3 shoulder, Vector3 center,
            Vector3 up, float circleRadius, float skinRadius)
        {
            Vector3 upInPlane = Vector3.ProjectOnPlane(up, axis);
            if (circleRadius <= .00001f || upInPlane.sqrMagnitude <= .00001f) { return bend; }
            float limit = (Vector3.Dot(shoulder - center, up) - skinRadius) / (circleRadius * upInPlane.magnitude);
            upInPlane.Normalize();
            if (Vector3.Dot(bend, upInPlane) <= limit) { return bend; }
            float height = Mathf.Clamp(limit, -1f, 1f);
            Vector3 across = Vector3.Cross(axis, upInPlane).normalized;
            if (Vector3.Dot(across, bend) < 0f) { across = -across; }
            return upInPlane * height + across * Mathf.Sqrt(Mathf.Max(0f, 1f - height * height));
        }

        /// <summary>[기능]: 쇄골 길이를 보존하며 소지 몸축의 전방·외측 방향으로 예정 어깨 위치와 Native 본 회전을 계산합니다. [작성자]: 윤승종</summary>
        private Vector3 ProtractCarryShoulder(HumanBodyBones bone, Transform upper, float skinRadius, Quaternion carryFrame, float dropScale)
        {
            Vector3 carryForward = carryFrame * Vector3.forward, carryUp = carryFrame * Vector3.up, carryRight = carryFrame * Vector3.right;
            var clavicle = m_animator.GetBoneTransform(bone);
            if (clavicle == null || clavicle.parent == null) { return upper.position; }
            Vector3 vector = upper.position - clavicle.position;
            Vector3 vertical = Vector3.Project(vector, carryUp);
            Vector3 horizontal = vector - vertical;
            if (horizontal.sqrMagnitude < .000001f) { return upper.position; }
            float verticalLength = Vector3.Dot(vector, carryUp), horizontalLength = horizontal.magnitude;
            if (dropScale > 0f)
            {
                float boneLength = vector.magnitude;
                verticalLength = Mathf.Clamp(verticalLength - skinRadius * dropScale, -boneLength + .00001f, boneLength - .00001f);
                vertical = carryUp * verticalLength;
                horizontalLength = Mathf.Sqrt(Mathf.Max(0f, boneLength * boneLength - verticalLength * verticalLength));
            }
            // 45도 균등 회전은 쇄골의 외측 길이를 줄여 두꺼운 상완을 머리/몸통 사이로 당깁니다.
            // 실제 FK 외측 거리와 BakeMesh 상완 반경을 먼저 확보하고 남은 길이만 전방에 배분합니다.
            float originalOutside = Vector3.Dot(vector, carryRight);
            float outside = Mathf.Min(horizontalLength, Mathf.Max(Mathf.Abs(originalOutside), skinRadius));
            float forward = Mathf.Sqrt(Mathf.Max(0f, horizontalLength * horizontalLength - outside * outside));
            Vector3 direction = carryRight * ((bone == HumanBodyBones.LeftShoulder ? -1f : 1f) * outside) + carryForward * forward;
#if UNITY_EDITOR
            if (!Application.isPlaying && CarryIKDiagnosticGeometry.HasValue && CarryIKDiagnosticGeometry != 2)
            { direction = horizontal + carryForward * skinRadius; }
#endif
            // ponytail: 반경보다 짧은 쇄골은 최대 외측까지만 확보합니다. 실제 스킨 교차 계약은 면제하지 않습니다.
            Vector3 planned = vertical + direction.normalized * horizontalLength;
            Quaternion delta = Quaternion.FromToRotation(vector, planned);
            // Native 한 평가에만 적용합니다. Transform/serialized pose를 쓰지 않아 다음 Animator 평가에서 FK로 복귀합니다.
            m_animator.SetBoneLocalRotation(bone, Quaternion.Inverse(clavicle.parent.rotation) * delta * clavicle.rotation);
            return clavicle.position + planned;
        }

        // ponytail: 최초 Avatar 스킨을 손 로컬로 캐시합니다. 별도 손가락 변형 grip은 authored pose와 재교정이 필요합니다.
        /// <summary>[기능]: 현재 Avatar의 손 스킨 로컬 표본과 순수 상완 가중치 정점의 축 반경을 캐시합니다. [작성자]: 윤승종</summary>
        private void CacheCarryHandSkin()
        {
            if (m_carryHandSkin[0].Count != 0 && m_carryHandSkin[1].Count != 0) { return; }
            m_carryHandSkin[0].Clear(); m_carryHandSkin[1].Clear();
            m_carryUpperSkinRadius[0] = 0f; m_carryUpperSkinRadius[1] = 0f;
            var baked = new Mesh();
            try
            {
                foreach (var skin in m_animator.GetComponentsInChildren<SkinnedMeshRenderer>(false))
                {
                    if (skin.sharedMesh == null) { continue; }
                    skin.BakeMesh(baked); var vertices = baked.vertices;
                    var counts = skin.sharedMesh.GetBonesPerVertex(); var weights = skin.sharedMesh.GetAllBoneWeights(); int offset = 0;
                    for (int vertex = 0; vertex < vertices.Length; vertex++)
                    {
                        for (int side = 0; side < 2; side++)
                        {
                            var hand = side == 0 ? m_leftHand : m_rightHand; float weight = 0f, upperWeight = 0f;
                            var upper = side == 0 ? m_leftUpperArm : m_rightUpperArm;
                            var lower = side == 0 ? m_leftLowerArm : m_rightLowerArm;
                            for (int influence = 0; influence < counts[vertex]; influence++)
                            {
                                var entry = weights[offset + influence]; var bone = skin.bones[entry.boneIndex];
                                if (bone != null && bone.IsChildOf(hand)) { weight += entry.weight; }
                                if (bone == upper) { upperWeight += entry.weight; }
                            }
                            if (upperWeight >= .999f)
                            {
                                var point = skin.transform.TransformPoint(vertices[vertex]); var axis = lower.position - upper.position;
                                float along = Vector3.Dot(point - upper.position, axis) / axis.sqrMagnitude;
                                if (along >= 0f && along <= 1f)
                                { m_carryUpperSkinRadius[side] = Mathf.Max(m_carryUpperSkinRadius[side], (point - upper.position - axis * along).magnitude); }
                            }
                            if (weight >= .5f) { m_carryHandSkin[side].Add(hand.InverseTransformPoint(skin.transform.TransformPoint(vertices[vertex]))); }
                        }
                        offset += counts[vertex];
                    }
                }
            }
            finally { if (Application.isPlaying) { Destroy(baked); } else { DestroyImmediate(baked); } }
        }

        /// <summary>[기능]: 예정 손 본 회전에서 지정한 표면 법선 방향의 최저 손 스킨 지지 벡터를 계산합니다. [작성자]: 윤승종</summary>
        private Vector3 CarrySkinSupport(int side, Quaternion boneRotation, Vector3 normal)
        {
            var hand = side == 0 ? m_leftHand : m_rightHand;
            var delta = boneRotation * Quaternion.Inverse(hand.rotation);
            float minimum = float.PositiveInfinity; Vector3 support = Vector3.zero;
            foreach (var local in m_carryHandSkin[side])
            {
                var vector = delta * hand.TransformVector(local); float distance = Vector3.Dot(vector, normal);
                if (distance < minimum) { minimum = distance; support = vector; }
            }
            return support;
        }

        /// <summary>[기능]: 현재 물체의 실제 면에서 도달거리·스킨 높이·몸통 앞 여유를 만족하는 손목과 접촉 방향을 선택합니다. [작성자]: 윤승종</summary>
        private bool TryReachableCarrySurface(Transform item, Bounds bounds, Vector3 shoulder, Vector3 hand,
            float reach, Quaternion carryFrame, Vector3 shoulderCenter, float frontClearance, float contactClearance, out Vector3 point, out Vector3 normal, out Quaternion rotation, out Vector3 contact, out float swivel, int side = 0, bool requireHandBelowShoulder = true)
        {
            Vector3 forward = carryFrame * Vector3.forward, carryUp = carryFrame * Vector3.up, carryRight = carryFrame * Vector3.right;
            point = default; normal = default; rotation = Quaternion.identity; contact = default; swivel = 120f; float best = float.PositiveInfinity;
            float bestApproach = float.NegativeInfinity;
            float halfWidth = 0f, halfDepth = 0f, narrow = float.PositiveInfinity, wide = 0f;
            for (int dimension = 0; dimension < 3; dimension++)
            {
                Vector3 extent = Vector3.zero; extent[dimension] = bounds.extents[dimension];
                var world = item.TransformVector(extent);
                halfWidth += Mathf.Abs(Vector3.Dot(world, carryRight));
                halfDepth += Mathf.Abs(Vector3.Dot(world, forward));
                float horizontal = Vector3.ProjectOnPlane(world, carryUp).magnitude;
                if (horizontal > .00001f) { narrow = Mathf.Min(narrow, horizontal); wide = Mathf.Max(wide, horizontal); }
            }
            float aspect = wide > .00001f ? narrow / wide : 1f;
            int orientationCount = 2;
#if UNITY_EDITOR
            if (!Application.isPlaying && CarryIKDiagnosticLeftOrientation.HasValue) { orientationCount = 4; }
#endif
            // 각 면의 최근접점과 3x3 표본 중 몸통 앞·팔 도달 구면 안의 점만 비교합니다. 실제 몸통 교차는 Native 스킨 검사로 판정합니다.
            for (int axis = 0; axis < 3; axis++)
            for (int sign = -1; sign <= 1; sign += 2)
            for (int orientation = 0; orientation < orientationCount; orientation++)
            {
#if UNITY_EDITOR
                if (!Application.isPlaying && CarryIKDiagnosticLeftOrientation.HasValue && orientation != CarryIKDiagnosticLeftOrientation.Value) { continue; }
#endif
                var localNormal = Vector3.zero; localNormal[axis] = sign;
                var candidateNormal = item.localToWorldMatrix.inverse.transpose.MultiplyVector(localNormal).normalized;
                Vector3 fingers = Vector3.ProjectOnPlane(orientation % 2 == 0 ? forward : carryUp, candidateNormal);
                if (fingers.sqrMagnitude < .0001f) { continue; }
                if (orientation >= 2) { fingers = -fingers; }
                var candidateRotation = Quaternion.LookRotation(fingers.normalized, candidateNormal);
                // 접근 면이 축 정렬이면 기존 forward/up 두 grip을 유지합니다. 대각 면에서는
                // 실측 통과한 reverse-forward grip으로 연속 회전합니다. 중간 면은 Native 회귀 검증 대상입니다.
                float approachBlend = Mathf.Clamp01(2f * Mathf.Abs(Vector3.Dot(candidateNormal, carryRight)
                    * Vector3.Dot(candidateNormal, forward)));
                Vector3 reverseForward = Vector3.ProjectOnPlane(-forward, candidateNormal);
                bool useApproachGrip = side == 0;
#if UNITY_EDITOR
                useApproachGrip = side == 0 && (Application.isPlaying || !CarryIKDiagnosticLeftOrientation.HasValue);
#endif
                if (useApproachGrip && reverseForward.sqrMagnitude > .0001f)
                {
                    // forward→reverse 180도에서 Quaternion 최단 경로의 부호가 불안정합니다.
                    // 같은 면에서 아래쪽으로 도는 방향을 명시해 중간 각도에서 위/아래가 반전되지 않게 합니다.
                    float turn = orientation == 0 ? -180f : Vector3.SignedAngle(fingers, reverseForward, candidateNormal);
                    Vector3 gripForward = Quaternion.AngleAxis(turn * approachBlend, candidateNormal) * fingers.normalized;
                    candidateRotation = Quaternion.LookRotation(gripForward, candidateNormal);
                }
                float candidateSwivel = Mathf.Lerp(Mathf.Lerp(120f, 90f,
                    Mathf.Abs(Vector3.Dot(candidateRotation * Vector3.forward, carryUp))), 150f, approachBlend);
                if (useApproachGrip)
                {
                    float lateral = Mathf.Abs(Vector3.Dot(candidateNormal, carryRight));
                    float rear = -Vector3.Dot(candidateNormal, forward);
                    // 후방 접근은 reverse-up으로 손목/상완을 함께 배치합니다. 회전각별 예외가 아닌 실제 면 분류입니다.
                    if (rear > lateral + .00001f)
                    {
                        Vector3 gripForward = Vector3.ProjectOnPlane(-carryUp, candidateNormal);
                        if (gripForward.sqrMagnitude > .0001f)
                        { candidateRotation = Quaternion.LookRotation(gripForward, candidateNormal); candidateSwivel = 85f; }
                    }
                    // 깊이가 긴 물체의 좁은 측면은 forward grip. 대각 구간은 기존 실측 경로를 유지합니다.
                    else if (halfDepth > halfWidth && Mathf.Abs(rear) <= lateral * aspect)
                    {
                        Vector3 gripForward = Vector3.ProjectOnPlane(forward, candidateNormal);
                        if (gripForward.sqrMagnitude > .0001f)
                        { candidateRotation = Quaternion.LookRotation(gripForward, candidateNormal); candidateSwivel = 120f; }
                    }
                }
                Vector3 skinSupport = CarrySkinSupport(side, candidateRotation * k_CarryGoalToBone, candidateNormal);
                float skinBack = Vector3.Dot(CarrySkinSupport(side, candidateRotation * k_CarryGoalToBone, forward), forward);
                float skinTop = Vector3.Dot(CarrySkinSupport(side, candidateRotation * k_CarryGoalToBone, -carryUp), carryUp);
                // Native 통과 정지 포즈는 손 스킨이 어깨 위에 있어도 body/edge가 0입니다.
                // 엄격 탐색 실패 시 예정 손목의 하강량을 사용하며 실제 스킨 검증 기준은 바꾸지 않습니다.
                if (!requireHandBelowShoulder) { skinTop = Mathf.Min(skinTop, m_carryUpperSkinRadius[side]); }
                for (int seed = 0; seed < 12; seed++)
                {
                    // 손목 최근접점에 skinSupport를 더한 면 위 점을 구합니다. 표면점을 손목으로 착각하지 않습니다.
                    Vector3 desiredWrist = seed == 0 ? hand : seed == 1 ? shoulder : shoulder + forward * reach;
                    desiredWrist -= carryUp * Mathf.Max(0f, Vector3.Dot(desiredWrist - shoulder, carryUp) + skinTop + contactClearance);
                    Vector3 local = bounds.ClosestPoint(item.InverseTransformPoint(desiredWrist + skinSupport - candidateNormal * contactClearance));
                    if (seed >= 3)
                    {
                        local = bounds.center;
                        local[(axis + 1) % 3] += bounds.extents[(axis + 1) % 3] * ((seed - 3) / 3 - 1);
                        local[(axis + 2) % 3] += bounds.extents[(axis + 2) % 3] * ((seed - 3) % 3 - 1);
                    }
                    local[axis] = bounds.center[axis] + sign * bounds.extents[axis];
                    Vector3 surface = item.TransformPoint(local);
                    Vector3 candidate = surface + candidateNormal * contactClearance - skinSupport;
                    // 격자 표본도 면 위의 허용 높이로 투영합니다. 높은 표본을 버리기만 하면
                    // 바로 아래에 존재하는 reachable grip을 놓칩니다(90도 회전 물체에서 실측 재현).
                    Vector3 faceUp = Vector3.ProjectOnPlane(carryUp, candidateNormal);
                    float excess = Vector3.Dot(candidate - shoulder, carryUp) + skinTop + contactClearance;
                    if (excess > 0f && faceUp.sqrMagnitude > .000001f)
                    {
                        surface -= faceUp * (excess / faceUp.sqrMagnitude);
                        local = bounds.ClosestPoint(item.InverseTransformPoint(surface));
                        local[axis] = bounds.center[axis] + sign * bounds.extents[axis];
                        surface = item.TransformPoint(local);
                        candidate = surface + candidateNormal * contactClearance - skinSupport;
                    }
                    float frontDeficit = frontClearance - Vector3.Dot(candidate - shoulderCenter, forward) - Mathf.Min(0f, skinBack);
                    if (frontDeficit > 0f)
                    {
                        // 면 위에서 앞쪽으로 옮기되 이미 맞춘 높이는 유지합니다. 허공 clamp가 아닌 실제 면의 다른 접촉점입니다.
                        Vector3 faceForward = Vector3.ProjectOnPlane(forward, candidateNormal);
                        if (faceUp.sqrMagnitude > .000001f) { faceForward = Vector3.ProjectOnPlane(faceForward, faceUp); }
                        float gain = Vector3.Dot(faceForward, forward);
                        if (gain > .000001f)
                        {
                            surface += faceForward * ((frontDeficit + contactClearance) / gain);
                            local = bounds.ClosestPoint(item.InverseTransformPoint(surface));
                            local[axis] = bounds.center[axis] + sign * bounds.extents[axis];
                            surface = item.TransformPoint(local);
                            candidate = surface + candidateNormal * contactClearance - skinSupport;
                        }
                    }
                    float heightExcess = Vector3.Dot(candidate - shoulder, carryUp) + skinTop;
                    float reachExcess = Vector3.Distance(candidate, shoulder) - reach;
                    frontDeficit = frontClearance - Vector3.Dot(candidate - shoulderCenter, forward) - Mathf.Min(0f, skinBack);
#if UNITY_EDITOR
                    CarryIKDiagnosticSurfaceSide = side;
                    CarryIKDiagnosticSurfaceFallback = !requireHandBelowShoulder;
                    CarryIKCandidateDiagnostic?.Invoke(axis * 2 + (sign > 0 ? 1 : 0), orientation, candidate, heightExcess, reachExcess, frontDeficit);
#endif
                    if (heightExcess > 0f || reachExcess > 0f || frontDeficit > 0f) { continue; }
                    // FK 손 근접/전방 깊이 우선은 신전 한계의 낮은 grip을 선택했습니다.
                    // 기존 높이·전방·접촉 제약 안에서 가장 짧은 reach를 골라 팔꿈치 굽힘 여유를 확보합니다.
                    float distance = (candidate - shoulder).sqrMagnitude;
                    // 짧은 reach만 우선하면 뒤쪽 면을 골라 왼손을 몸통 반대편으로 당깁니다.
                    // 기존 도달/높이/접촉 제약을 통과한 면 중 왼쪽 접근 면을 우선하고, 같은 면에서는 짧은 reach를 고릅니다.
                    float approach = Vector3.Dot(candidateNormal, carryRight * (side == 0 ? -1f : 1f));
                    if (approach < bestApproach - .00001f || (Mathf.Abs(approach - bestApproach) <= .00001f && distance >= best)) { continue; }
                    bestApproach = approach;
                    best = distance; point = candidate; normal = candidateNormal; rotation = candidateRotation; contact = surface; swivel = candidateSwivel;
                }
            }
            if (float.IsPositiveInfinity(best) && side == 1 && requireHandBelowShoulder)
            {
                // 이미 선택 가능한 현재 grip은 유지합니다. 실패한 오른손만 같은 면/도달 구면에서 다시 찾습니다.
                return TryReachableCarrySurface(item, bounds, shoulder, hand, reach, carryFrame, shoulderCenter,
                    frontClearance, contactClearance, out point, out normal, out rotation, out contact, out swivel, side, false);
            }
            return !float.IsPositiveInfinity(best);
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

            ReleaseFinishedThrow();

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

            Vector3 flatVel = velocity;
            flatVel.y = 0f;
            var posture = m_playerController != null && m_playerController.Object != null && m_playerController.Object.IsValid
                ? m_playerController.Posture : isCrouching ? PlayerPosture.Crouching : PlayerPosture.Standing;
            bool legacyLowPose = posture == PlayerPosture.Sitting || posture == PlayerPosture.Prone;
            Vector3 direction = effectiveSpeed > 0f && flatVel.sqrMagnitude > k_MinMoveVelocitySqr
                ? flatVel.normalized : Vector3.zero;
            Transform body = m_characterRootTransform != null ? m_characterRootTransform : transform;
            Vector3 forward = Vector3.ProjectOnPlane(body.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            float x = Vector3.Dot(direction, right);
            float z = Vector3.Dot(direction, forward);
            float animSign = legacyLowPose && z < -0.5f ? -1f : 1f;
            if (m_visualChild != null)
            {
                // 앉기/기어가기의 기존 방향 정책만 유지하고 보행은 몸체 기준 방향 블렌드를 사용합니다.
                if (legacyLowPose && direction.sqrMagnitude > k_MinMoveVelocitySqr && animSign > 0f)
                {
                    m_visualChild.rotation = Quaternion.Slerp(m_visualChild.rotation, Quaternion.LookRotation(direction), deltaTime * m_rotationSpeed);
                }
                else
                {
                    m_visualChild.localRotation = Quaternion.Slerp(m_visualChild.localRotation, Quaternion.identity, deltaTime * m_rotationSpeed);
                }
            }
            float forwardSprint = z > 0f ? Mathf.Clamp01((speedRatio - 1f) / 0.75f) : 0f;
            // 방향 반경과 달리기 비율을 분리하며 걷기로 감속할 때 Sprint 잔류를 즉시 제거합니다.
            if (m_hasWalkSprintBlend)
            { m_animator.SetFloat(m_animIDWalkSprintBlend, posture == PlayerPosture.Standing ? forwardSprint : 0f); }
            Vector2 forwardGait = posture == PlayerPosture.Crouching ? m_crouchGait
                : Vector2.Lerp(m_walkGait, m_sprintGait, forwardSprint);
            Vector2 backwardGait = posture == PlayerPosture.Crouching ? m_crouchBackwardGait : m_walkBackwardGait;
            Vector2 crouchLateralGait = x < 0f ? m_crouchLeftGait : m_crouchRightGait;
            // 방향별 보폭을 아직 저장하지 않은 기존 프리팹은 이전 공통 측정값을 유지합니다.
            if (crouchLateralGait.x <= 0f || crouchLateralGait.y <= 0f) { crouchLateralGait = m_crouchLateralGait; }
            Vector2 lateralGait = posture == PlayerPosture.Crouching ? crouchLateralGait : m_walkLateralGait;
            float lateralWeight = Mathf.Abs(x) / Mathf.Max(0.001f, Mathf.Abs(x) + Mathf.Abs(z));
            Vector2 gait = posture == PlayerPosture.Prone ? m_proneGait
                : posture == PlayerPosture.Sitting ? m_seatedGait
                : Vector2.Lerp(z < 0f ? backwardGait : forwardGait, lateralGait, lateralWeight);
            gait.x *= Mathf.Clamp01(speedRatio);
            float playback = effectiveSpeed > 0f && isGrounded
                ? PlayerGaitLogic.CalculatePlayback(effectiveSpeed, gait.x, gait.y) : 1f;
            if (!legacyLowPose && effectiveSpeed > 0f && isGrounded)
            {
                // ponytail: 작은 다리의 접지 배속은 과도한 발걸음을 만듭니다. 시각 cadence를 우선하며
                // 남는 물리 slip은 Verify에 기록합니다. 체격/이동 속도를 바꾸면 실측 후 재조정합니다.
                float visualCycles = posture == PlayerPosture.Crouching ? 1.5f : Mathf.Lerp(2f, 3f, forwardSprint);
                playback = Mathf.Min(playback, visualCycles * gait.y);
            }
            m_animator.SetFloat(m_animIDAnimSpeed, animSign * playback);
            float blendRadius = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            float blendScale = blendRadius > 0.001f ? speedRatio / blendRadius : 0f;
            m_animator.SetFloat(m_animIDVelocityX, legacyLowPose ? 0f : x * blendScale, k_AnimDampingTime, deltaTime);
            m_animator.SetFloat(m_animIDVelocityZ, legacyLowPose ? speedRatio : z * blendScale, k_AnimDampingTime, deltaTime);
        }

        /// <summary>[기능]: 상체 투척 상태 또는 진입 전이를 확인합니다. [작성자]: 윤승종</summary>
        private bool IsThrowingCard()
        {
            if (m_animator == null || m_throwLayer < 0 || m_throwLayer >= m_animator.layerCount
                || m_animator.GetLayerWeight(m_throwLayer) <= 0f)
            {
                return false;
            }
            int current = m_animator.GetCurrentAnimatorStateInfo(m_throwLayer).shortNameHash;
            int next = m_animator.IsInTransition(m_throwLayer)
                ? m_animator.GetNextAnimatorStateInfo(m_throwLayer).shortNameHash : 0;
            return current == m_throwStateHash || current == m_proneThrowStateHash
                || next == m_throwStateHash || next == m_proneThrowStateHash;
        }

        /// <summary>[기능]: 투척과 종료 전이가 끝난 Empty 레이어의 소유 가중치를 해제합니다. [작성자]: 윤승종</summary>
        private void ReleaseFinishedThrow()
        {
            if (IsThrowingCard())
            {
                m_throwSeenState = true;
            }
            else if (m_throwSeenState && m_animator != null && m_throwLayer >= 0
                && m_throwLayer < m_animator.layerCount && !m_animator.IsInTransition(m_throwLayer))
            {
                CancelThrowCard();
            }
        }

        /// <summary>[기능]: 팔 전용 레이어를 처음부터 재시작하여 연속 카드 발사를 표현합니다. [작성자]: 윤승종</summary>
        public void PlayThrowCard()
        {
            if (m_animator == null)
            {
                return;
            }
            m_throwLayer = m_animator.GetLayerIndex("Card Upper Body");
            if (m_throwLayer < 0)
            {
                return;
            }
            m_throwSeenState = false;
            m_animator.SetLayerWeight(m_throwLayer, 1f);
            bool prone = m_playerController != null && m_playerController.Object != null && m_playerController.Object.IsValid
                ? m_playerController.Posture == PlayerPosture.Prone : m_animator.GetInteger("Posture") == (int)PlayerPosture.Prone;
            if (prone)
            {
                // Empty의 이전 팔 값과 섞이는 첫 평가 프레임을 제거합니다.
                m_animator.Play("Card Upper Body.ThrowCardProne", m_throwLayer, 0f);
            }
            else
            {
                m_animator.CrossFadeInFixedTime("Card Upper Body.ThrowCard", 0.04f, m_throwLayer, 0f);
            }
        }

        /// <summary>[기능]: 기존 전신 액션이 시작되면 상체 투척의 잔류 가중치를 제거합니다. [작성자]: 윤승종</summary>
        private void CancelThrowCard()
        {
            m_throwSeenState = false;
            if (m_animator != null && m_throwLayer >= 0 && m_throwLayer < m_animator.layerCount)
            {
                m_animator.SetLayerWeight(m_throwLayer, 0f);
            }
        }

        public void PlayPickUp()
        {
            CancelThrowCard();
            if (m_animator != null) m_animator.SetTrigger(m_animIDPickUp);
        }

        public void PlayKick()
        {
            CancelThrowCard();
            if (m_animator != null) m_animator.SetTrigger(m_animIDKick);
        }

        public void PlayStrongKick()
        {
            CancelThrowCard();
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
                AssignAnimationIDs();
            }
        }
        #endregion
    }
}

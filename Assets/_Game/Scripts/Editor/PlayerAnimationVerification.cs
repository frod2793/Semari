#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using GW_Devpirot.Player;

namespace GW_Devpirot.Editor
{
    /// <summary>
    /// [기능]: EditMode 배치/에디터 환경에서 Unity Animator의 네이티브 OnAnimatorIK 패스 콜백을 수신하여
    ///         PlayerAnimationView의 OnAnimatorIK로 안전하게 릴레이하고, 네이티브 IK 목표와 본 위치를 정밀 계측하는 에디터 어댑터입니다.
    /// [주의]: Unity OnAnimatorIK 콜백 외부에서의 임의 직접 호출을 엄격히 배제하며,
    ///         Application.isPlaying 런타임 환경에서는 프로덕션 생명주기와의 간섭을 방지하기 위해 비활성화됩니다.
    /// [작성자]: 윤승종
    /// </summary>
    [ExecuteAlways]
    [AddComponentMenu("")]
    public class EditModeIKRelay : MonoBehaviour
    {
        public struct IKDiagnosticData
        {
            public Vector3 LeftHandPrePos;
            public Vector3 RightHandPrePos;
            public Vector3 NativeGoalPreL;
            public Vector3 NativeGoalPreR;
            public Quaternion NativeGoalRotPreL;
            public Quaternion NativeGoalRotPreR;
            public Vector3 BodyPosPre;
            public Quaternion BodyRotPre;
            public Vector3 HipsPrePos;
            public Quaternion HipsPreRot;

            public Vector3 PostGoalPosL;
            public Vector3 PostGoalPosR;
            public Vector3 PostHintPosL;
            public Vector3 PostHintPosR;
            public Vector3 BodyPosPostSetter;
            public Quaternion BodyRotPostSetter;

            public float LeftArmLength;
            public float RightArmLength;
            public float LeftUpperToGoalDist;
            public float RightUpperToGoalDist;
            public Vector3 RootPosition;
            public Vector3 TorsoPosition;
            public int CallbackCount;
        }

        public struct IKWeightsObservation
        {
            public float PosL;
            public float PosR;
            public float RotL;
            public float RotR;
            public float HintL;
            public float HintR;
        }

        private static MethodInfo s_onAnimatorIKMethod;
        private PlayerAnimationView m_targetView;
        private Animator m_animator;
        private int m_callbackCount;
        private string m_lastError;
        private IKDiagnosticData m_lastDiag;
        private IKWeightsObservation m_lastWeights;

        private static MethodInfo s_applyHeadLookPoseMethod;

        public int CallbackCount => m_callbackCount;
        public string LastError => m_lastError;
        public IKDiagnosticData LastDiag => m_lastDiag;
        public IKWeightsObservation LastWeights => m_lastWeights;

        // 진단 전용: 지정한 경우 Native IK 패스 안에서 기존 제품 릴레이 대신 실행합니다.
        public Action<Animator, int> DiagnosticIKOverride { get; set; }

        public bool EnableLookAt { get; set; } = false;
        public string LookMode { get; set; } = "head";
        public float LookYaw { get; set; } = 0f;
        public float LookPitch { get; set; } = 0f;

        public void ResetCallbackCount()
        {
            m_callbackCount = 0;
            m_lastError = null;
            m_lastDiag = default;
            m_lastWeights = default;
        }

        public void Bind(PlayerAnimationView targetView, Animator animator)
        {
            m_targetView = targetView;
            m_animator = animator;
            m_callbackCount = 0;
            m_lastError = null;
            m_lastDiag = default;
            if (s_onAnimatorIKMethod == null)
            {
                s_onAnimatorIKMethod = typeof(PlayerAnimationView).GetMethod("OnAnimatorIK", BindingFlags.Instance | BindingFlags.NonPublic);
            }
            if (s_applyHeadLookPoseMethod == null)
            {
                s_applyHeadLookPoseMethod = typeof(NetworkCharacterBridge).GetMethod("ApplyHeadLookPose", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            }
        }

        private void OnAnimatorIK(int layerIndex)
        {
            // Application.isPlaying 환경에서는 런타임 자체 콜백을 사용하므로 릴레이 동작을 중단
            if (Application.isPlaying)
            {
                return;
            }

            m_callbackCount++;
            if (DiagnosticIKOverride != null)
            {
                try { DiagnosticIKOverride(m_animator, layerIndex); }
                catch (Exception error) { m_lastError = error.ToString(); }
                return;
            }

            // [시선 IK 상호작용 관측]: -poseLookYaw / -poseLookPitch 옵션 활성화 시 실제 OnAnimatorIK 패스에서 LookAt 수행
            if (EnableLookAt && m_animator != null)
            {
                float targetYaw = m_animator.transform.eulerAngles.y + LookYaw;

                if (LookMode == "head")
                {
                    if (s_applyHeadLookPoseMethod == null)
                    {
                        m_lastError = "MissingMethod:ApplyHeadLookPose";
                        return; // silent original fallback 금지 및 INVALID 기록
                    }

                    // 최신 프로덕션 공유 메서드(NetworkCharacterBridge.ApplyHeadLookPose): 머리 본만 additive 회전하여 목/어깨 왜곡 방지
                    try
                    {
                        s_applyHeadLookPoseMethod.Invoke(null, new object[] { m_animator, LookPitch, targetYaw });
                    }
                    catch (Exception ex)
                    {
                        m_lastError = (ex.InnerException != null) ? ex.InnerException.Message : ex.Message;
                    }
                }
                else if (LookMode == "original")
                {
                    // "original" 모드: 기존 네이티브 SetLookAtWeight / SetLookAtPosition 비교 재현 경로
                    Transform headBone = m_animator.GetBoneTransform(HumanBodyBones.Head);
                    if (headBone != null)
                    {
                        Vector3 lookDirection = Quaternion.Euler(LookPitch, targetYaw, 0f) * Vector3.forward;
                        Vector3 lookTarget = headBone.position + lookDirection * 5f;
                        // NetworkCharacterBridge 원본 weights (1.0f, 0.05f, 1.0f, 1.0f, 0.0f) 적용
                        m_animator.SetLookAtWeight(1.0f, 0.05f, 1.0f, 1.0f, 0.0f);
                        m_animator.SetLookAtPosition(lookTarget);
                    }
                }
                else
                {
                    m_lastError = $"UnknownLookMode:{LookMode}";
                    return;
                }
            }
            else if (m_animator != null)
            {
                m_animator.SetLookAtWeight(0f, 0f, 0f, 0f, 0f);
            }

            Transform lHand = (m_animator != null) ? m_animator.GetBoneTransform(HumanBodyBones.LeftHand) : null;
            Transform rHand = (m_animator != null) ? m_animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            Vector3 preBoneL = (lHand != null) ? lHand.position : Vector3.zero;
            Vector3 preBoneR = (rHand != null) ? rHand.position : Vector3.zero;

            Transform hipsBone = (m_animator != null) ? m_animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            Vector3 hipsPrePos = (hipsBone != null) ? hipsBone.position : Vector3.zero;
            Quaternion hipsPreRot = (hipsBone != null) ? hipsBone.rotation : Quaternion.identity;

            Vector3 nativeGoalPreL = Vector3.zero;
            Vector3 nativeGoalPreR = Vector3.zero;
            Quaternion nativeGoalRotPreL = Quaternion.identity;
            Quaternion nativeGoalRotPreR = Quaternion.identity;
            Vector3 bodyPosPre = Vector3.zero;
            Quaternion bodyRotPre = Quaternion.identity;

            if (m_animator != null)
            {
                nativeGoalPreL = m_animator.GetIKPosition(AvatarIKGoal.LeftHand);
                nativeGoalPreR = m_animator.GetIKPosition(AvatarIKGoal.RightHand);
                nativeGoalRotPreL = m_animator.GetIKRotation(AvatarIKGoal.LeftHand);
                nativeGoalRotPreR = m_animator.GetIKRotation(AvatarIKGoal.RightHand);
                bodyPosPre = m_animator.bodyPosition;
                bodyRotPre = m_animator.bodyRotation;
            }

            if (m_targetView != null && s_onAnimatorIKMethod != null)
            {
                try
                {
                    // Unity 엔진의 네이티브 IK 패스(OnAnimatorIK) 내부에서만 공식 프레임워크 규칙에 따라 전달
                    s_onAnimatorIKMethod.Invoke(m_targetView, new object[] { layerIndex });
                }
                catch (Exception ex)
                {
                    m_lastError = (ex.InnerException != null) ? ex.InnerException.Message : ex.Message;
                }
            }

            if (m_animator != null)
            {
                Transform lUpper = m_animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                Transform rUpper = m_animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                Transform lLower = m_animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                Transform rLower = m_animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                Transform torso = m_animator.GetBoneTransform(HumanBodyBones.Chest) ?? m_animator.GetBoneTransform(HumanBodyBones.Spine);

                Vector3 postGoalL = m_animator.GetIKPosition(AvatarIKGoal.LeftHand);
                Vector3 postGoalR = m_animator.GetIKPosition(AvatarIKGoal.RightHand);
                Vector3 postHintL = m_animator.GetIKHintPosition(AvatarIKHint.LeftElbow);
                Vector3 postHintR = m_animator.GetIKHintPosition(AvatarIKHint.RightElbow);
                Vector3 bodyPosPostSetter = m_animator.bodyPosition;
                Quaternion bodyRotPostSetter = m_animator.bodyRotation;

                float lArmLen = (lUpper != null && lLower != null && lHand != null)
                    ? (Vector3.Distance(lUpper.position, lLower.position) + Vector3.Distance(lLower.position, lHand.position)) : 0f;
                float rArmLen = (rUpper != null && rLower != null && rHand != null)
                    ? (Vector3.Distance(rUpper.position, rLower.position) + Vector3.Distance(rLower.position, rHand.position)) : 0f;

                float lUpperToGoal = (lUpper != null && postGoalL != Vector3.zero) ? Vector3.Distance(lUpper.position, postGoalL) : 0f;
                float rUpperToGoal = (rUpper != null && postGoalR != Vector3.zero) ? Vector3.Distance(rUpper.position, postGoalR) : 0f;

                // [명시 마지막 콜백 관측]: 2회 이상 실행되는 OnAnimatorIK 패스 중 최종 정착된 마지막 콜백 상태로 갱신
                m_lastDiag.LeftHandPrePos = preBoneL;
                m_lastDiag.RightHandPrePos = preBoneR;
                m_lastDiag.NativeGoalPreL = nativeGoalPreL;
                m_lastDiag.NativeGoalPreR = nativeGoalPreR;
                m_lastDiag.NativeGoalRotPreL = nativeGoalRotPreL;
                m_lastDiag.NativeGoalRotPreR = nativeGoalRotPreR;
                m_lastDiag.BodyPosPre = bodyPosPre;
                m_lastDiag.BodyRotPre = bodyRotPre;
                m_lastDiag.HipsPrePos = hipsPrePos;
                m_lastDiag.HipsPreRot = hipsPreRot;

                m_lastDiag.PostGoalPosL = postGoalL;
                m_lastDiag.PostGoalPosR = postGoalR;
                m_lastDiag.PostHintPosL = postHintL;
                m_lastDiag.PostHintPosR = postHintR;
                m_lastDiag.BodyPosPostSetter = bodyPosPostSetter;
                m_lastDiag.BodyRotPostSetter = bodyRotPostSetter;

                m_lastDiag.LeftArmLength = lArmLen;
                m_lastDiag.RightArmLength = rArmLen;
                m_lastDiag.LeftUpperToGoalDist = lUpperToGoal;
                m_lastDiag.RightUpperToGoalDist = rUpperToGoal;
                m_lastDiag.RootPosition = m_animator.transform.position;
                m_lastDiag.TorsoPosition = (torso != null) ? torso.position : Vector3.zero;
                m_lastDiag.CallbackCount = m_callbackCount;

                // [네이티브 IK 6개 가중치 실측 캡처]: OnAnimatorIK 패스 내부에서 실제 설정된 목표 가중치를 직접 쿼리
                m_lastWeights = new IKWeightsObservation
                {
                    PosL = m_animator.GetIKPositionWeight(AvatarIKGoal.LeftHand),
                    PosR = m_animator.GetIKPositionWeight(AvatarIKGoal.RightHand),
                    RotL = m_animator.GetIKRotationWeight(AvatarIKGoal.LeftHand),
                    RotR = m_animator.GetIKRotationWeight(AvatarIKGoal.RightHand),
                    HintL = m_animator.GetIKHintPositionWeight(AvatarIKHint.LeftElbow),
                    HintR = m_animator.GetIKHintPositionWeight(AvatarIKHint.RightElbow)
                };
            }
        }
    }

    /// <summary>
    /// [기능]: 3종 캐릭터(원숭이·고양이·강아지) 프리팹의 애니메이션 상태별 포즈 관측,
    ///         기존 PlayerAnimationView 보정 경로의 baseline/corrected 비교 수치 및 시각 증거를 생성하는 에디터 헬퍼입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class PlayerAnimationVerification
    {
        /// <summary>
        /// [기능]: CLI 배치에서 설치된 Pipeline의 run_script를 호출하여 Assets 밖 모션 빌더를 실행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public static void RunMotionScript()
        {
            try
            {
                string entry = "ImprovePlayerMotions.Inspect";
                var commandLine = Environment.GetCommandLineArgs();
                int entryIndex = Array.IndexOf(commandLine, "-motionEntry");
                if (entryIndex >= 0)
                {
                    if (entryIndex + 1 >= commandLine.Length) throw new ArgumentException("-motionEntry 값이 없습니다.");
                    entry = commandLine[entryIndex + 1];
                }
                Type commandType = null;
                foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                {
                    commandType = assembly.GetType("Unity.Pipeline.Editor.Commands.Scripts.RunScriptCommand");
                    if (commandType != null) break;
                }
                if (commandType == null) throw new InvalidOperationException("설치된 Pipeline RunScriptCommand를 찾지 못했습니다.");
                var method = commandType.GetMethod("RunScript", BindingFlags.Static | BindingFlags.Public);
                if (method == null) throw new MissingMethodException(commandType.FullName, "RunScript");
                var parameters = method.GetParameters();
                var arguments = new object[parameters.Length];
                for (int i = 0; i < parameters.Length; i++) arguments[i] = parameters[i].HasDefaultValue ? parameters[i].DefaultValue : null;
                arguments[0] = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "AgentScripts/ImprovePlayerMotions.cs");
                arguments[1] = entry;
                var task = (System.Threading.Tasks.Task)method.Invoke(null, arguments);
                // ponytail: 동기 빌더만 지원합니다. 비동기 빌더가 필요하면 EditorApplication.update 완료 관측으로 승격합니다.
                if (!task.IsCompleted) throw new InvalidOperationException("모션 빌더가 비동기 완료를 요청했습니다. 동기 entry만 지원합니다.");
                task.GetAwaiter().GetResult();
                var response = task.GetType().GetProperty("Result").GetValue(task);
                string json = Newtonsoft.Json.JsonConvert.SerializeObject(response, Newtonsoft.Json.Formatting.Indented);
                Directory.CreateDirectory("/tmp/gw-motion-improvement");
                File.WriteAllText("/tmp/gw-motion-improvement/cli-result.json", json);
                var result = Newtonsoft.Json.Linq.JObject.Parse(json);
                var success = result.GetValue("success", StringComparison.OrdinalIgnoreCase);
                if (success == null || success.Type != Newtonsoft.Json.Linq.JTokenType.Boolean || !(bool)success)
                    throw new InvalidOperationException("Pipeline 모션 스크립트 실패: " + json);
                Debug.Log("[PlayerAnimationVerification] 모션 스크립트 실행 결과: " + json);
            }
            catch (Exception exception)
            {
                Debug.LogError("[PlayerAnimationVerification] 모션 스크립트 실행 실패: " + exception);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        #region 상수 및 설정
        private const string k_MonkeyPrefabPath = "Assets/_Game/Prefabs/Player.prefab";
        private const string k_CatPrefabPath = "Assets/_Game/Prefabs/Players/Player_Cat.prefab";
        private const string k_DogPrefabPath = "Assets/_Game/Prefabs/Players/Player_Dog.prefab";
        private const string k_ControllerPath = "Assets/_Game/Art_2D/Animations/Player/Controllers/PlayerAnimator.controller";
        private const string k_DefaultOutputDir = "/tmp/gw-animation-verification";
        private const string k_DefaultReportPath = "/tmp/gw-animation-verification-report.md";

        private struct TestStateConfig
        {
            public string Label;
            public string StateName;
            public float Speed;
            public bool Grounded;
            public bool Crouch;
            public bool Jump;
            public bool FreeFall;
        }

        private static readonly TestStateConfig[] s_TestConfigs = new TestStateConfig[]
        {
            new TestStateConfig { Label = "Locomotion_Idle", StateName = "Locomotion", Speed = 0f, Grounded = true, Crouch = false, Jump = false, FreeFall = false },
            new TestStateConfig { Label = "Locomotion_Walk", StateName = "Locomotion", Speed = 4f, Grounded = true, Crouch = false, Jump = false, FreeFall = false },
            new TestStateConfig { Label = "Crouch_Idle", StateName = "CrouchLocomotion", Speed = 0f, Grounded = true, Crouch = true, Jump = false, FreeFall = false },
            new TestStateConfig { Label = "Crouch_Walk", StateName = "CrouchLocomotion", Speed = 2f, Grounded = true, Crouch = true, Jump = false, FreeFall = false },
            new TestStateConfig { Label = "JumpStart", StateName = "JumpStart", Speed = 0f, Grounded = false, Crouch = false, Jump = true, FreeFall = false },
            new TestStateConfig { Label = "Falling", StateName = "Falling", Speed = 0f, Grounded = false, Crouch = false, Jump = false, FreeFall = true },
            new TestStateConfig { Label = "Land", StateName = "Land", Speed = 0f, Grounded = true, Crouch = false, Jump = false, FreeFall = false },
            new TestStateConfig { Label = "PickUp", StateName = "PickUp", Speed = 0f, Grounded = true, Crouch = false, Jump = false, FreeFall = false },
            new TestStateConfig { Label = "Kick", StateName = "Kick", Speed = 0f, Grounded = true, Crouch = false, Jump = false, FreeFall = false },
            new TestStateConfig { Label = "StrongKick", StateName = "StrongKick", Speed = 0f, Grounded = true, Crouch = false, Jump = false, FreeFall = false }
        };

        private static readonly float[] s_SampleNormalizedTimes = new float[] { 0.0f, 0.25f, 0.5f, 0.75f, 1.0f };
        #endregion

        #region 데이터 구조
        private struct SampleResult
        {
            public int ExpectedHash;
            public int ActualHash;
            public float ActualNormTime;
            public bool IsInitialized;
            public bool IsHashMatch;
            public int IKCallbackCount;
            public string IKError;
            public float LeftElbowDist;
            public float RightElbowDist;
            public float LeftElbowLateral;
            public float RightElbowLateral;
            public Quaternion LeftUpperRot;
            public Quaternion RightUpperRot;
            public Vector3 LeftHandPos;
            public Vector3 RightHandPos;
            public Quaternion LeftHandRot;
            public Quaternion RightHandRot;
            public Vector3 LeftPreBonePos;
            public Vector3 RightPreBonePos;
            public Vector3 LeftNativeGoalPre;
            public Vector3 RightNativeGoalPre;
            public Vector3 LeftPostGoalPos;
            public Vector3 RightPostGoalPos;
            public Vector3 BodyPosPre;
            public Vector3 BodyPosPostSetter;
            public Vector3 HipsPrePos;
            public Vector3 HipsPostSolvePos;
            public float LeftSolverResidual;
            public float RightSolverResidual;
            public float LeftStretchRatio;
            public float RightStretchRatio;
            public Vector3 TorsoPos;
            public Vector3 RootPos;
            public Quaternion RootRot;
            public string CaptureStatus;
        }

        private struct PickUpDiagnosticRecord
        {
            public string TargetName;
            public float NormTime;
            public float LeftHandDelta;
            public float RightHandDelta;
            public float LeftHandRotDelta;
            public float RightHandRotDelta;
            public float PreBoneVsNativeGoalL;
            public float PreBoneVsNativeGoalR;
            public float GoalVsPostSolveL;
            public float GoalVsPostSolveR;
            public float BodySetterDelta;
            public float PostSolveHipsDelta;
            public float RootPosDelta;
            public float RootRotDelta;
            public float LeftStretch;
            public float RightStretch;
            public float TorsoDisp;
            public int FinalCallbackCount;
        }
        #endregion

        #region 메뉴 및 진입점
        /// <summary>
        /// [기능]: 유니티 에디터 메뉴에서 포즈 검증 및 시각 증거 생성을 실행합니다.
        /// </summary>
        [MenuItem("Tools/GW/Verify Player Animation Poses")]
        public static void RunVerificationMenu()
        {
            RunVerification();
        }

        /// <summary>
        /// [기능]: 배치모드 및 에디터에서 호출 가능한 전체 포즈 검증 실행 루틴입니다.
        ///         -poseCorrectionAngle, -poseOutputTag 실행 인자를 지원합니다.
        /// </summary>
        public static void RunVerification()
        {
            // 실행 인자 파싱 (-poseCorrectionAngle, -poseOutputTag, -poseLookYaw, -poseLookPitch, -poseLookMode)
            string[] args = System.Environment.GetCommandLineArgs();
            float overrideAngle = -1f;
            string outputTag = "";
            float? lookYaw = null;
            float? lookPitch = null;
            string lookMode = "head"; // 기본값: head (최신 프로덕션 ApplyHeadLookPose 경로와 일치)

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-poseCorrectionAngle" && i + 1 < args.Length)
                {
                    if (float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float angleVal))
                    {
                        overrideAngle = angleVal;
                    }
                }
                else if (args[i] == "-poseOutputTag" && i + 1 < args.Length)
                {
                    outputTag = args[i + 1].Trim();
                }
                else if (args[i] == "-poseLookYaw" && i + 1 < args.Length)
                {
                    if (float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float yVal))
                    {
                        lookYaw = yVal;
                    }
                }
                else if (args[i] == "-poseLookPitch" && i + 1 < args.Length)
                {
                    if (float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float pVal))
                    {
                        lookPitch = pVal;
                    }
                }
                else if (args[i] == "-poseLookMode" && i + 1 < args.Length)
                {
                    string modeVal = args[i + 1].Trim().ToLowerInvariant();
                    if (modeVal == "original" || modeVal == "head")
                    {
                        lookMode = modeVal;
                    }
                }
            }

            bool enableLookAt = (lookYaw.HasValue || lookPitch.HasValue);
            float clampedLookYaw = Mathf.Clamp(lookYaw ?? 0f, -90f, 90f);
            float clampedLookPitch = Mathf.Clamp(lookPitch ?? 0f, -80f, 80f);

            string outputDir = string.IsNullOrEmpty(outputTag) ? k_DefaultOutputDir : $"{k_DefaultOutputDir}-{outputTag}";
            string reportPath = string.IsNullOrEmpty(outputTag) ? k_DefaultReportPath : $"/tmp/gw-animation-verification-report-{outputTag}.md";

            FieldInfo enableCorrectionField = typeof(PlayerAnimationView).GetField("m_enablePoseCorrection", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo correctionWeightField = typeof(PlayerAnimationView).GetField("m_currentCorrectionWeight", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo maxAngleField = typeof(PlayerAnimationView).GetField("m_maxCorrectionAngle", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo targetOutwardAngleField = typeof(PlayerAnimationView).GetField("k_TargetOutwardAngle", BindingFlags.Static | BindingFlags.NonPublic);

            // 시작 직전 리플렉션을 통해 실제 프로덕션 기본값 판독 (새 public 설정 없이 비침습적 임시 인스턴스 프로브)
            bool actualDefaultFlag = false;
            float actualDefaultMaxAngle = 0f;
            float actualTargetOutwardAngle = 40.0f;
            if (targetOutwardAngleField != null)
            {
                actualTargetOutwardAngle = (float)targetOutwardAngleField.GetRawConstantValue();
            }

            GameObject probeGo = new GameObject("Probe_PlayerAnimationViewDefaults");
            try
            {
                PlayerAnimationView probeView = probeGo.AddComponent<PlayerAnimationView>();
                if (enableCorrectionField != null)
                {
                    actualDefaultFlag = (bool)enableCorrectionField.GetValue(probeView);
                }
                if (maxAngleField != null)
                {
                    actualDefaultMaxAngle = (float)maxAngleField.GetValue(probeView);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(probeGo);
            }

            var reportBuilder = new StringBuilder();
            reportBuilder.AppendLine("# GW_Devpirot 플레이어 애니메이션 포즈 검증 리포트");
            reportBuilder.AppendLine($"\n- **실행 일시**: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            reportBuilder.AppendLine($"- **Graphics Device**: {SystemInfo.graphicsDeviceType}");
            reportBuilder.AppendLine($"- **Output Tag**: {(string.IsNullOrEmpty(outputTag) ? "default" : outputTag)}");
            reportBuilder.AppendLine($"- **Output Directory**: `{outputDir}`");
            reportBuilder.AppendLine($"- **프로덕션 기본 설정(시작 직전 실측)**: `m_enablePoseCorrection` = {actualDefaultFlag}, `m_maxCorrectionAngle` = {actualDefaultMaxAngle:F1}°, `k_TargetOutwardAngle` = {actualTargetOutwardAngle:F1}° (기준 40.0°)");
            reportBuilder.AppendLine($"- **실측 Capture Start 메타**: LookAt={(enableLookAt ? $"Enabled (Mode: {lookMode}, Yaw: {clampedLookYaw:F1}° [clamp ±90°], Pitch: {clampedLookPitch:F1}° [range ±80°], NativePass: {(lookMode == "head" ? "Head-Only Additive via NetworkCharacterBridge.ApplyHeadLookPose" : "Native SetLookAtWeight Original Solver")})" : "Disabled (noLookAt 기본)")}, OutputTag={outputTag ?? "default"}");

            bool canRender = (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null);
            if (!canRender)
            {
                reportBuilder.AppendLine("> [!WARNING] 현재 환경은 nographics (GraphicsDeviceType.Null) 상태이므로 오프스크린 텍스처 렌더링이 불가능합니다. 캡처는 생략되며 Bone 정량 수치 측정 데이터만을 기록합니다.");
            }
            else
            {
                if (!Directory.Exists(outputDir))
                {
                    Directory.CreateDirectory(outputDir);
                }
            }

            var targets = new (string Name, string Path)[]
            {
                ("Monkey", k_MonkeyPrefabPath),
                ("Cat", k_CatPrefabPath),
                ("Dog", k_DogPrefabPath)
            };

            Color originalAmbient = RenderSettings.ambientLight;
            AmbientMode originalAmbientMode = RenderSettings.ambientMode;
            SphericalHarmonicsL2 originalProbe = RenderSettings.ambientProbe;

            var pickUpDiags = new System.Collections.Generic.List<PickUpDiagnosticRecord>();

            try
            {
                if (canRender)
                {
                    // 캡처 시 모델 전면이 어둡게 렌더링되는 문제를 방지하기 위해 임시 앰비언트 및 SH Probe 설정 (finally에서 원본 복원)
                    RenderSettings.ambientMode = AmbientMode.Flat;
                    RenderSettings.ambientLight = new Color(0.65f, 0.65f, 0.65f, 1f);

                    SphericalHarmonicsL2 tempProbe = new SphericalHarmonicsL2();
                    tempProbe.AddAmbientLight(new Color(0.65f, 0.65f, 0.65f, 1f));
                    RenderSettings.ambientProbe = tempProbe;
                }

                foreach (var target in targets)
                {
                    Debug.Log($"[PlayerAnimationVerification] {target.Name} 포즈 샘플링 시작: {target.Path}");
                    reportBuilder.AppendLine($"\n## 1. 캐릭터: {target.Name} (`{target.Path}`)");

                    GameObject rootPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(target.Path);
                    if (rootPrefab == null)
                    {
                        reportBuilder.AppendLine($"- ❌ 프리팹 로드 실패: `{target.Path}`");
                        continue;
                    }

                    Animator prefabAnimator = rootPrefab.GetComponentInChildren<Animator>();
                    if (prefabAnimator == null)
                    {
                        reportBuilder.AppendLine($"- ❌ Animator 컴포넌트 탐색 실패: `{target.Path}`");
                        continue;
                    }

                    // 네트워크/물리 루트 컴포넌트를 배제하고 Animator visual subtree만 분리 복제
                    GameObject visualSubtree = UnityEngine.Object.Instantiate(prefabAnimator.gameObject);
                    visualSubtree.name = $"Verification_{target.Name}";
                    visualSubtree.transform.position = Vector3.zero;
                    visualSubtree.transform.rotation = Quaternion.identity;

                    // [루트 모션 오염 방지]: clone 초기 transform pos/rot/scale을 고정 저장하여 매 샘플마다 동일한 출발점으로 복원
                    Vector3 initialRootPos = visualSubtree.transform.position;
                    Quaternion initialRootRot = visualSubtree.transform.rotation;
                    Vector3 initialRootScale = visualSubtree.transform.localScale;

                    PreviewRenderUtility preview = null;
                    try
                    {
                        Animator animator = visualSubtree.GetComponent<Animator>();
                        if (animator == null)
                        {
                            reportBuilder.AppendLine($"- ❌ visualSubtree 내 Animator 부재: `{target.Name}`");
                            continue;
                        }

                        RuntimeAnimatorController controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(k_ControllerPath);
                        if (controller != null)
                        {
                            animator.runtimeAnimatorController = controller;
                        }

                        // 애니메이터 기본 설정 및 바인드 포즈 웜업
                        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        animator.Rebind();
                        animator.Update(0f);

                        // SkinnedMeshRenderer 스키닝 캐시 갱신 및 오프스크린 렌더링 보장 설정
                        SkinnedMeshRenderer[] smrs = visualSubtree.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                        foreach (var smr in smrs)
                        {
                            if (smr == null) continue;
                            smr.updateWhenOffscreen = true;
                            smr.forceMatrixRecalculationPerRender = true;
                        }

                        // 캐릭터 Bounds 계산 및 고정 프레이밍 설정
                        Renderer[] renderers = visualSubtree.GetComponentsInChildren<Renderer>();
                        Bounds bounds = new Bounds(visualSubtree.transform.position, Vector3.zero);
                        bool hasBounds = false;
                        foreach (var r in renderers)
                        {
                            if (r == null || !r.enabled) continue;
                            if (!hasBounds)
                            {
                                bounds = r.bounds;
                                hasBounds = true;
                            }
                            else
                            {
                                bounds.Encapsulate(r.bounds);
                            }
                        }
                        if (!hasBounds || bounds.size.magnitude < 0.01f)
                        {
                            bounds = new Bounds(visualSubtree.transform.position + Vector3.up * 0.8f, new Vector3(1f, 1.6f, 1f));
                        }

                        if (canRender)
                        {
                            try
                            {
                                preview = new PreviewRenderUtility();

                                // Orthographic 카메라 고정 프레이밍 (전신 및 좌우 팔 전체 포함, 3/4 Front 뷰)
                                preview.camera.orthographic = true;
                                float aspect = Mathf.Max(0.1f, preview.camera.aspect);
                                float halfHeight = bounds.extents.y;
                                float halfWidthAsHeight = bounds.extents.x / aspect;
                                float maxHalfDim = Mathf.Max(halfHeight, halfWidthAsHeight);
                                preview.camera.orthographicSize = Mathf.Max(0.5f, maxHalfDim * 1.2f);

                                // 모델 정면(+Z 방향)을 바라보는 3/4 Front 뷰 카메라 배치
                                Vector3 forward = visualSubtree.transform.forward;
                                Vector3 right = visualSubtree.transform.right;
                                Vector3 up = visualSubtree.transform.up;
                                Vector3 viewDir = (forward * 1.0f + right * 0.35f + up * 0.15f).normalized;

                                float camDist = Mathf.Max(2.5f, bounds.size.magnitude * 2.0f);
                                preview.camera.transform.position = bounds.center + viewDir * camDist;
                                preview.camera.transform.LookAt(bounds.center);
                                preview.camera.nearClipPlane = 0.01f;
                                preview.camera.farClipPlane = Mathf.Max(20.0f, bounds.size.magnitude * 10f);

                                // 카메라 시선 정방향 Key Light 설정 (카메라 -> 대상)
                                Vector3 camToTarget = (bounds.center - preview.camera.transform.position).normalized;
                                preview.lights[0].intensity = 1.6f;
                                preview.lights[0].transform.rotation = Quaternion.LookRotation(camToTarget);

                                if (preview.lights.Length > 1 && preview.lights[1] != null)
                                {
                                    // 대각 반대편 Fill Light 설정
                                    preview.lights[1].intensity = 0.9f;
                                    preview.lights[1].transform.rotation = Quaternion.LookRotation(-camToTarget + preview.camera.transform.up * 0.5f);
                                }

                                // visualSubtree를 캐릭터 1개당 단 1회 등록하고 전체 샘플링 동안 재사용
                                preview.AddSingleGO(visualSubtree);
                            }
                            catch (Exception ex)
                            {
                                reportBuilder.AppendLine($"> [!WARNING] PreviewRenderUtility 초기화 실패 ({target.Name}): {ex.Message}");
                                if (preview != null)
                                {
                                    preview.Cleanup();
                                    preview = null;
                                }
                            }
                        }

                        if (visualSubtree == null)
                        {
                            reportBuilder.AppendLine($"- ❌ Preview 초기화 실패 후 visualSubtree 소실: `{target.Name}`");
                            continue;
                        }

                        PlayerAnimationView animView = visualSubtree.GetComponent<PlayerAnimationView>();
                        if (animView == null)
                        {
                            animView = visualSubtree.AddComponent<PlayerAnimationView>();
                        }

                        // EditMode에서 중복 틱 방지를 위해 enabled = false 설정 후 Awake 명시 초기화
                        animView.enabled = false;

                        MethodInfo awakeMethod = typeof(PlayerAnimationView).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                        if (awakeMethod == null)
                        {
                            reportBuilder.AppendLine($"- ❌ PlayerAnimationView.Awake 메서드 reflection 탐색 실패 (초기화 불가): `{target.Name}`");
                            continue;
                        }

                        awakeMethod.Invoke(animView, null);

                        // 후속 캘리브레이션 옵션: -poseCorrectionAngle 명령줄 인자 반영
                        if (overrideAngle > 0f && maxAngleField != null)
                        {
                            maxAngleField.SetValue(animView, overrideAngle);
                        }
                        float activeMaxAngle = (maxAngleField != null) ? (float)maxAngleField.GetValue(animView) : 8.0f;
                        reportBuilder.AppendLine($"- **적용 최대 보정각 (MaxCorrectionAngle)**: {activeMaxAngle:F1}° {(overrideAngle > 0f ? "(명령줄 override)" : "(기본값)")}");

                        // 초기화 무결성 검증 (필드, 본 캐싱 및 손 본 유효성)
                        FieldInfo animatorField = typeof(PlayerAnimationView).GetField("m_animator", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo leftUpperField = typeof(PlayerAnimationView).GetField("m_leftUpperArm", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo rightUpperField = typeof(PlayerAnimationView).GetField("m_rightUpperArm", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo leftLowerField = typeof(PlayerAnimationView).GetField("m_leftLowerArm", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo rightLowerField = typeof(PlayerAnimationView).GetField("m_rightLowerArm", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo leftHandField = typeof(PlayerAnimationView).GetField("m_leftHand", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo rightHandField = typeof(PlayerAnimationView).GetField("m_rightHand", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo spineField = typeof(PlayerAnimationView).GetField("m_spine", BindingFlags.Instance | BindingFlags.NonPublic);
                        FieldInfo pickUpHashField = typeof(PlayerAnimationView).GetField("m_animStatePickUpHash", BindingFlags.Instance | BindingFlags.NonPublic);

                        if (animatorField == null || leftUpperField == null || rightUpperField == null ||
                            leftLowerField == null || rightLowerField == null || leftHandField == null || rightHandField == null ||
                            spineField == null || pickUpHashField == null)
                        {
                            reportBuilder.AppendLine($"- ❌ PlayerAnimationView 내부 필드 reflection 탐색 실패: `{target.Name}`");
                            continue;
                        }

                        Animator viewAnimator = animatorField.GetValue(animView) as Animator;
                        Transform leftUpper = leftUpperField.GetValue(animView) as Transform;
                        Transform rightUpper = rightUpperField.GetValue(animView) as Transform;
                        Transform leftLower = leftLowerField.GetValue(animView) as Transform;
                        Transform rightLower = rightLowerField.GetValue(animView) as Transform;
                        Transform leftHand = leftHandField.GetValue(animView) as Transform;
                        Transform rightHand = rightHandField.GetValue(animView) as Transform;
                        Transform spine = spineField.GetValue(animView) as Transform;
                        int pickUpHash = (int)(pickUpHashField.GetValue(animView) ?? 0);

                        if (viewAnimator == null || viewAnimator != animator ||
                            leftUpper == null || rightUpper == null ||
                            leftLower == null || rightLower == null ||
                            leftHand == null || rightHand == null ||
                            spine == null || pickUpHash == 0)
                        {
                            reportBuilder.AppendLine($"- ❌ PlayerAnimationView 초기화 상태 검증 실패 (`{target.Name}`): Animator={(viewAnimator != null)}, LUpper={(leftUpper != null)}, RUpper={(rightUpper != null)}, LHand={(leftHand != null)}, RHand={(rightHand != null)}, Spine={(spine != null)}, PickUpHash={pickUpHash}");
                            continue;
                        }

                        // EditMode Native IK Pass 전달 및 계측용 Relay 컴포넌트 부착 및 바인딩
                        EditModeIKRelay ikRelay = visualSubtree.GetComponent<EditModeIKRelay>();
                        if (ikRelay == null)
                        {
                            ikRelay = visualSubtree.AddComponent<EditModeIKRelay>();
                        }
                        ikRelay.Bind(animView, animator);
                        ikRelay.EnableLookAt = enableLookAt;
                        ikRelay.LookMode = lookMode;
                        ikRelay.LookYaw = clampedLookYaw;
                        ikRelay.LookPitch = clampedLookPitch;

                        reportBuilder.AppendLine("\n| Config | TargetTime | State | ActTime(B/C) | IK Pass | Base L-Dist | Corr L-Dist | Base R-Dist | Corr R-Dist | Base L-Lat | Corr L-Lat | Base R-Lat | Corr R-Lat | L-Rot Delta | R-Rot Delta | Hand Delta Pos/Rot (L/R) | Base Png | Corr Png |");
                        reportBuilder.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |");

                        foreach (var config in s_TestConfigs)
                        {
                            foreach (float normTime in s_SampleNormalizedTimes)
                            {
                                // 1. Baseline 샘플링 (Rebind + 웜업 + 파라미터 전체 세팅 + enable=false, weight=0.0)
                                string basePngName = $"{target.Name}_{config.Label}_{normTime:F2}_baseline.png";
                                SampleResult baseline = EvaluateSample(animator, animView, ikRelay, smrs, config, normTime, false, enableCorrectionField, correctionWeightField, preview, bounds, outputDir, basePngName, initialRootPos, initialRootRot, initialRootScale);

                                // 2. Corrected 샘플링 (Rebind + 웜업 + 파라미터 전체 세팅 + enable=true, weight=1.0 settled-offset 시험)
                                string corrPngName = $"{target.Name}_{config.Label}_{normTime:F2}_corrected.png";
                                SampleResult corrected = EvaluateSample(animator, animView, ikRelay, smrs, config, normTime, true, enableCorrectionField, correctionWeightField, preview, bounds, outputDir, corrPngName, initialRootPos, initialRootRot, initialRootScale);

                                float lRotDelta = Quaternion.Angle(baseline.LeftUpperRot, corrected.LeftUpperRot);
                                float rRotDelta = Quaternion.Angle(baseline.RightUpperRot, corrected.RightUpperRot);
                                float lHandDelta = Vector3.Distance(baseline.LeftHandPos, corrected.LeftHandPos);
                                float rHandDelta = Vector3.Distance(baseline.RightHandPos, corrected.RightHandPos);
                                float lHandRotDelta = Quaternion.Angle(baseline.LeftHandRot, corrected.LeftHandRot);
                                float rHandRotDelta = Quaternion.Angle(baseline.RightHandRot, corrected.RightHandRot);
                                string handDeltaStr = (config.StateName == "PickUp") ? $"L:{lHandDelta * 1000f:F1}mm({lHandRotDelta:F1}°) / R:{rHandDelta * 1000f:F1}mm({rHandRotDelta:F1}°)" : "-";

                                if (config.StateName == "PickUp")
                                {
                                    float torsoDisp = Vector3.Distance(baseline.TorsoPos, corrected.TorsoPos);
                                    float rootPosDelta = Vector3.Distance(baseline.RootPos, corrected.RootPos);
                                    float rootRotDelta = Quaternion.Angle(baseline.RootRot, corrected.RootRot);
                                    float preBoneVsGoalL = (corrected.LeftNativeGoalPre != Vector3.zero) ? Vector3.Distance(corrected.LeftPreBonePos, corrected.LeftNativeGoalPre) : 0f;
                                    float preBoneVsGoalR = (corrected.RightNativeGoalPre != Vector3.zero) ? Vector3.Distance(corrected.RightPreBonePos, corrected.RightNativeGoalPre) : 0f;
                                    float bodySetterDelta = Vector3.Distance(corrected.BodyPosPre, corrected.BodyPosPostSetter);
                                    float hipsDelta = (corrected.HipsPrePos != Vector3.zero && corrected.HipsPostSolvePos != Vector3.zero) ? Vector3.Distance(corrected.HipsPrePos, corrected.HipsPostSolvePos) : 0f;

                                    pickUpDiags.Add(new PickUpDiagnosticRecord
                                    {
                                        TargetName = target.Name,
                                        NormTime = normTime,
                                        LeftHandDelta = lHandDelta * 1000f,
                                        RightHandDelta = rHandDelta * 1000f,
                                        LeftHandRotDelta = lHandRotDelta,
                                        RightHandRotDelta = rHandRotDelta,
                                        PreBoneVsNativeGoalL = preBoneVsGoalL * 1000f,
                                        PreBoneVsNativeGoalR = preBoneVsGoalR * 1000f,
                                        GoalVsPostSolveL = corrected.LeftSolverResidual * 1000f,
                                        GoalVsPostSolveR = corrected.RightSolverResidual * 1000f,
                                        BodySetterDelta = bodySetterDelta * 1000f,
                                        PostSolveHipsDelta = hipsDelta * 1000f,
                                        RootPosDelta = rootPosDelta * 1000f,
                                        RootRotDelta = rootRotDelta,
                                        LeftStretch = corrected.LeftStretchRatio,
                                        RightStretch = corrected.RightStretchRatio,
                                        TorsoDisp = torsoDisp * 1000f,
                                        FinalCallbackCount = corrected.IKCallbackCount
                                    });
                                }

                                bool bothInit = baseline.IsInitialized && corrected.IsInitialized;
                                bool hashMatch = baseline.IsHashMatch && corrected.IsHashMatch;
                                bool timeMatch = Mathf.Abs(baseline.ActualNormTime - corrected.ActualNormTime) < 0.1f;

                                string stateStatus;
                                if (!bothInit)
                                {
                                    stateStatus = "NOT_INIT";
                                }
                                else if (!hashMatch)
                                {
                                    stateStatus = $"HASH_MISMATCH({baseline.ActualHash}/{corrected.ActualHash})";
                                }
                                else if (!timeMatch)
                                {
                                    stateStatus = $"TIME_MISMATCH({baseline.ActualNormTime:F2}/{corrected.ActualNormTime:F2})";
                                }
                                else
                                {
                                    stateStatus = "VALID";
                                }

                                string ikStatus;
                                if (baseline.IKCallbackCount > 0 && corrected.IKCallbackCount > 0)
                                {
                                    ikStatus = $"PASS({baseline.IKCallbackCount}/{corrected.IKCallbackCount})";
                                }
                                else
                                {
                                    ikStatus = $"FAIL({baseline.IKCallbackCount}/{corrected.IKCallbackCount})";
                                }

                                reportBuilder.AppendLine($"| {config.Label} | {normTime:F2} | {stateStatus} | {baseline.ActualNormTime:F2}/{corrected.ActualNormTime:F2} | {ikStatus} | {baseline.LeftElbowDist:F3}m | {corrected.LeftElbowDist:F3}m | {baseline.RightElbowDist:F3}m | {corrected.RightElbowDist:F3}m | {baseline.LeftElbowLateral:F3}m | {corrected.LeftElbowLateral:F3}m | {baseline.RightElbowLateral:F3}m | {corrected.RightElbowLateral:F3}m | {lRotDelta:F1}° | {rRotDelta:F1}° | {handDeltaStr} | {baseline.CaptureStatus} | {corrected.CaptureStatus} |");
                            }
                        }

                        // [실제 전이/방향/IK복원 관측]: 세 종(Monkey, Cat, Dog) 전체 캐릭터에 대해 상태 전이, 루트!=visual 방향 및 IK 6개 가중치 복원 실측 수행
                        ObserveTransitions(animator, target.Name, reportBuilder);
                        ObserveMovement(visualSubtree, animator, animView, target.Name, reportBuilder);
                        ObserveIKWeightsRestoration(animator, animView, ikRelay, enableCorrectionField, correctionWeightField, target.Name, reportBuilder);
                    }
                    finally
                    {
                        // 캐릭터 단위 finally에서만 단 1회 안전하게 preview cleanup 및 visualSubtree 소멸
                        if (preview != null)
                        {
                            preview.Cleanup();
                            preview = null;
                        }

                        if (visualSubtree != null)
                        {
                            UnityEngine.Object.DestroyImmediate(visualSubtree);
                        }
                    }
                }
            }
            finally
            {
                // 프로젝트 전역 RenderSettings ambient 및 Probe 영구 변경 방지 및 원상 복원
                if (canRender)
                {
                    RenderSettings.ambientLight = originalAmbient;
                    RenderSettings.ambientMode = originalAmbientMode;
                    RenderSettings.ambientProbe = originalProbe;
                }
            }

            // 줍기(PickUp) 상세 계측 분석 섹션
            reportBuilder.AppendLine("\n## 2. 줍기(PickUp) 상세 계측 데이터 (PreBone-vs-NativeGoal / Goal-vs-PostSolve / PostSolve Hips Delta / Root Delta)");
            reportBuilder.AppendLine("> [!NOTE] 본 계측은 visualSubtree를 초기 트랜스폼 기준점으로 엄격히 복원하여 B/C 동일 출발점을 확보하였으며, IK 패스 밖 bodyPosition getter 대신 Hips Transform으로 실제 PostSolve 몸체 변위를 측정했습니다. 손 보존 근거로 손 위치 변위(mm)와 회전 변위(°)를 함께 raw 기록합니다.");
            reportBuilder.AppendLine("| Character | NormTime | Hand Delta Pos/Rot (Base vs Corr) | PreBone vs NativeGoal (Pre-Invoke) | Goal vs PostSolve (Solver Residual) | PostSolve Hips Delta | Body Setter Delta | Root Pos/Rot Delta | Stretch Ratio (L/R) | 판정 요약 (최종 콜백 기준) |");
            reportBuilder.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |");
            foreach (var diag in pickUpDiags)
            {
                string summary = (diag.LeftHandDelta <= 1.0f && diag.RightHandDelta <= 1.0f)
                    ? "✅ 보존 충족 (<=1mm)"
                    : $"⚠️ 보존 미충족 (Max:{Mathf.Max(diag.LeftHandDelta, diag.RightHandDelta):F1}mm)";

                reportBuilder.AppendLine($"| {diag.TargetName} | {diag.NormTime:F2} | L:{diag.LeftHandDelta:F1}mm({diag.LeftHandRotDelta:F1}°) / R:{diag.RightHandDelta:F1}mm({diag.RightHandRotDelta:F1}°) | L:{diag.PreBoneVsNativeGoalL:F1}mm / R:{diag.PreBoneVsNativeGoalR:F1}mm | L:{diag.GoalVsPostSolveL:F1}mm / R:{diag.GoalVsPostSolveR:F1}mm | {diag.PostSolveHipsDelta:F1}mm | {diag.BodySetterDelta:F1}mm | {diag.RootPosDelta:F1}mm / {diag.RootRotDelta:F1}° | L:{diag.LeftStretch:F2} / R:{diag.RightStretch:F2} | {summary} (cb:{diag.FinalCallbackCount}) |");
            }

            reportBuilder.AppendLine("\n## 3. 관측 결과 분석 및 목표 달성 상태");
            reportBuilder.AppendLine("- **동일 루트 출발점 복원**: 샘플 간 루트 모션 누적 오염을 방지하기 위해, clone 초기 트랜스폼(pos/rot/scale)을 저장하고 매 샘플 Rebind 전 및 웜업 후 평가 전에 엄격히 복원하여 Baseline과 Corrected가 완벽히 동일한 출발점에서 평가되도록 조치함.");
            reportBuilder.AppendLine("- **Hips Transform 기반 Post-Solve 몸체 계측**: IK 패스 밖에서 Unity 경고를 유발하는 `animator.bodyPosition` getter를 완전히 배제하고, `OnAnimatorIK` 내부에서는 pre/post setter bodyPosition을 수집하며, 실제 solver 완료 후에는 `Hips Transform`을 직접 쿼리하여 순수 몸체 변위를 분리 계측함.");
            reportBuilder.AppendLine("- **EditMode Native IK Pass 릴레이 적용**: Unity 에디트 모드에서 `[ExecuteAlways]` 컴포넌트(`EditModeIKRelay`)를 통해 Animator의 네이티브 `OnAnimatorIK` 콜백 내부에서만 `PlayerAnimationView.OnAnimatorIK`를 위임 호출함. OnAnimatorIK 패스 외부에서의 직접 호출이나 프로덕션 로직 복제를 배제함.");
            reportBuilder.AppendLine("- **명시 마지막 콜백 관측 및 웜업 분리**: 웜업(Rebind + Update0) 시점의 콜백 카운트 누적을 배제하기 위해, 실제 Play/Update 직전에 `ResetCallbackCount()`를 호출함. 또한 2-step Update 중 최종 정착된 마지막 OnAnimatorIK 콜백 시점의 계측 데이터로 제한하여 일관성을 확보함.");
            reportBuilder.AppendLine("- **스키닝 캐시 갱신 및 3/4 Front & Side 듀얼 프레이밍 (Per-Pose Framing)**: `SkinnedMeshRenderer.forceMatrixRecalculationPerRender = true` 및 `updateWhenOffscreen = true`를 적용함. 카메라는 StrongKick 등 큰 사지 확장을 수반하는 포즈의 메쉬 잘림을 방지하기 위해 BakeMesh 월드 Bounds 기반 동적 프레이밍(Per-Pose Framing)을 적용하여 3/4 Front 뷰(`_baseline.png`, `_corrected.png`) 및 측면 뷰(`_side.png`)를 듀얼 생성함 (카메라 설정 변경은 본 위치/각도 정량 메트릭에 영향 없음).");
            reportBuilder.AppendLine("- **줍기(PickUp) 손 위치 보존 및 계측 데이터**: PickUp 상태의 각 시점별 손 위치 변화량(Hand Delta), Pre-Invoke 시점 본-네이티브목표 편차(PreBone vs NativeGoal), 보정 목표 대비 Solver 도달 잔차(Goal vs PostSolve), PostSolve Hips 변위, 루트 변화량(Root Pos/Rot Delta), 팔 스트레치 비율(Stretch Ratio)을 raw 측정 표로 기록함. 특정 원인을 단정하지 않고 실측 데이터 자체를 평가 근거로 제공함.");
            reportBuilder.AppendLine("- **외측 투영 간격(L-Lat/R-Lat) 관측**: 몸통(Chest 우선/Spine fallback) 및 모델 외측 방향(Model Right 및 shoulder-body sideDot) 기준으로 측정한 팔꿈치의 외측 투영 거리(Lateral Projected Clearance)를 기록하여, 보정 적용 시 실제 몸통 바깥으로의 이격 변화를 정량 관측함 (팔꿈치/상완의 외측 간격 수치만으로 완전한 관통 해결(Collision-Free)이나 회전 목표 완결(PASS)로 단정하지 않으며, 실측 비교 데이터 자체를 제공함).");
            reportBuilder.AppendLine("- **보정 가중치(weight=1.0) 강제 전제**: 본 시험의 corrected 상태는 fade 과도기 검증이 아니며, settled-offset 적용 시점의 본 배치 효과를 관측하기 위한 독립 시험임.");
            reportBuilder.AppendLine("- **실측 데이터 기반 판정**: 각 캐릭터별 실제 상태 전이, 방향 판정 및 AnimSpeed 관측값, OnAnimatorIK 콜백 가중치와 손 변위는 상기 raw 테이블에 실측된 값만을 근거로 함.");
            reportBuilder.AppendLine("- **런타임 수명주기 및 실제 메쉬 시각 한계 분리**: 본 결과는 에디트모드 오프스크린 환경의 정적/IK 패스 실측치이며, 실제 메쉬(SkinnedMeshRenderer) 표면 간의 정밀 충돌/시각적 상완-몸통 경계 품질, 이동 방향 보간 수렴, 점진적 fade 과도기 수명주기, 실제 네트워크 동기화 및 물리 연동 수명주기는 미실행(`not_run`) 상태임. 따라서 외측 이격 수치만으로 회전 목표 완결(PASS)이나 완전한 관통 해소(Collision-Free)로 단정하지 않고, 독립적인 런타임 플레이 및 실제 메쉬 시각 검증 전까지 검증 후보 상태로 유지함.");

            File.WriteAllText(reportPath, reportBuilder.ToString());
            Debug.Log($"[PlayerAnimationVerification] 검증 리포트 작성 완료: {reportPath}");
        }
        #endregion

        #region 내부 샘플링 및 캡처 로직
        /// <summary>
        /// [기능]: Rebind 및 웜업 시 보정 필드를 안전하게 초기화하고, 실제 Play 직전에 IK 카운터를 리셋하여 순수 샘플 구간의 포즈와 캡처를 생성합니다.
        ///         정면 3/4 뷰와 측면 Side 뷰 캡처를 듀얼 생성하고, EditModeIKRelay를 통해 PickUp 상세 계측 데이터를 수집합니다.
        /// </summary>
        private static SampleResult EvaluateSample(
            Animator animator,
            PlayerAnimationView animView,
            EditModeIKRelay ikRelay,
            SkinnedMeshRenderer[] smrs,
            TestStateConfig config,
            float normTime,
            bool isCorrected,
            FieldInfo enableField,
            FieldInfo weightField,
            PreviewRenderUtility preview,
            Bounds bounds,
            string outputDir,
            string pngName,
            Vector3 initialRootPos,
            Quaternion initialRootRot,
            Vector3 initialRootScale)
        {
            // 0. 매 샘플 시작 전 visualSubtree transform을 초기 기준점으로 엄격히 복원 (B/C 동일 출발점 보장, 루트 모션 누적 방지)
            animator.transform.position = initialRootPos;
            animator.transform.rotation = initialRootRot;
            animator.transform.localScale = initialRootScale;

            // 1. 웜업 이전에는 보정 비활성화 및 가중치 0으로 안전하게 리셋
            if (enableField != null) enableField.SetValue(animView, false);
            if (weightField != null) weightField.SetValue(animView, 0.0f);

            // 2. Animator 초기화 및 바인드 포즈 웜업
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            animator.Update(0f);

            // 웜업 후 실제 샘플 평가 전에도 루트 출발점을 다시 복원하여 동일 조건 보장
            animator.transform.position = initialRootPos;
            animator.transform.rotation = initialRootRot;
            animator.transform.localScale = initialRootScale;

            bool isInitialized = animator.isInitialized;

            // 3. 실제 샘플 평가 직전에 IK 카운터 리셋 (웜업 중 발생한 콜백 배제)
            if (ikRelay != null)
            {
                ikRelay.ResetCallbackCount();
            }

            // 4. 컨트롤러 파라미터 전체 설정
            animator.SetFloat("Speed", config.Speed);
            animator.SetFloat("MotionSpeed", 1.0f);
            animator.SetFloat("AnimSpeed", 1.0f);
            animator.SetFloat("VelocityZ", config.Speed > 0.01f ? (config.Speed / 4.0f) : 0f);
            animator.SetFloat("VelocityX", 0f);
            animator.SetBool("Grounded", config.Grounded);
            animator.SetBool("Crouch", config.Crouch);
            animator.SetBool("Jump", config.Jump);
            animator.SetBool("FreeFall", config.FreeFall);

            // 5. 실제 샘플 대상 보정 필드 설정 (corrected: weight=1.0 settled-offset 시험)
            if (enableField != null) enableField.SetValue(animView, isCorrected);
            if (weightField != null) weightField.SetValue(animView, isCorrected ? 1.0f : 0.0f);

            // 6. 상태 재생 및 2스텝 Update (실제 애니메이션 포즈 평가 및 Native IK Pass 유도)
            animator.Play(config.StateName, 0, normTime);
            animator.Update(0.016f);
            animator.Update(0.016f);

            // [Post-Solve 몸체 계측]: IK 패스 밖 animator.bodyPosition getter를 완전히 배제하고,
            // Hips Transform을 직접 쿼리하여 실제 solver 완료 후의 postsolve 몸체 위치를 측정 (bodyPosition과 혼용 금지)
            Transform hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
            Vector3 postSolveHipsPos = (hipsBone != null) ? hipsBone.position : Vector3.zero;

            // 7. SkinnedMeshRenderer 스키닝 매트릭스 강제 재계산 플래그 재보장
            if (smrs != null)
            {
                foreach (var smr in smrs)
                {
                    if (smr == null) continue;
                    smr.forceMatrixRecalculationPerRender = true;
                    smr.updateWhenOffscreen = true;
                }
            }

            // 8. 상태 해시, normalizedTime 및 IK 콜백 수신 검증
            int expectedHash = Animator.StringToHash(config.StateName);
            AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);
            int actualHash = stateInfo.shortNameHash;
            float actualNormTime = stateInfo.normalizedTime;
            bool isHashMatch = (actualHash == expectedHash);
            int ikCount = (ikRelay != null) ? ikRelay.CallbackCount : 0;
            string ikError = (ikRelay != null) ? ikRelay.LastError : null;

            // 9. Bone 위치 및 회전 측정
            Transform leftLower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            Transform rightLower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform leftUpper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Transform rightUpper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            Transform torso = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (torso == null)
            {
                torso = animator.GetBoneTransform(HumanBodyBones.Spine);
            }
            Transform rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);

            Transform modelTransform = animator.transform;
            Vector3 modelRight = modelTransform.right;
            Vector3 torsoPos = (torso != null) ? torso.position : modelTransform.position;
            float lDist = (leftLower != null) ? Vector3.Distance(leftLower.position, torsoPos) : 0f;
            float rDist = (rightLower != null) ? Vector3.Distance(rightLower.position, torsoPos) : 0f;

            // PlayerAnimationView와 동일하게 Chest(Spine fallback) 및 shoulder-body sideDot 기준으로 외측 방향 산출
            Vector3 lShoulderToTorso = (leftUpper != null) ? (leftUpper.position - torsoPos) : Vector3.zero;
            float lSideDot = Vector3.Dot(lShoulderToTorso, modelRight);
            float lSideSign = (Mathf.Abs(lSideDot) > 0.001f) ? Mathf.Sign(lSideDot) : -1.0f;
            Vector3 lOutwardDir = modelRight * lSideSign;

            Vector3 rShoulderToTorso = (rightUpper != null) ? (rightUpper.position - torsoPos) : Vector3.zero;
            float rSideDot = Vector3.Dot(rShoulderToTorso, modelRight);
            float rSideSign = (Mathf.Abs(rSideDot) > 0.001f) ? Mathf.Sign(rSideDot) : 1.0f;
            Vector3 rOutwardDir = modelRight * rSideSign;

            float lLateral = (leftLower != null) ? Vector3.Dot(leftLower.position - torsoPos, lOutwardDir) : 0f;
            float rLateral = (rightLower != null) ? Vector3.Dot(rightLower.position - torsoPos, rOutwardDir) : 0f;

            Quaternion lRot = (leftUpper != null) ? leftUpper.localRotation : Quaternion.identity;
            Quaternion rRot = (rightUpper != null) ? rightUpper.localRotation : Quaternion.identity;

            Vector3 lHand = (leftHand != null) ? leftHand.position : Vector3.zero;
            Vector3 rHand = (rightHand != null) ? rightHand.position : Vector3.zero;
            Quaternion lHandRot = (leftHand != null) ? leftHand.rotation : Quaternion.identity;
            Quaternion rHandRot = (rightHand != null) ? rightHand.rotation : Quaternion.identity;

            // 10. 캡처 직전 현재 SkinnedMeshRenderer.BakeMesh로 변형된 월드 Bounds 산출 (StrongKick 등 사지 확장 잘림 방지)
            Bounds currentPoseBounds = bounds; // 부족 시 기본 bounds로 fallback
            if (smrs != null && smrs.Length > 0)
            {
                Bounds accumulated = new Bounds();
                bool first = true;
                foreach (var smr in smrs)
                {
                    if (smr == null || !smr.enabled || smr.sharedMesh == null) continue;
                    Mesh tempMesh = new Mesh();
                    try
                    {
                        smr.BakeMesh(tempMesh);
                        Vector3[] verts = tempMesh.vertices;
                        Transform smrTrans = smr.transform;
                        for (int vIdx = 0; vIdx < verts.Length; vIdx++)
                        {
                            Vector3 worldPt = smrTrans.TransformPoint(verts[vIdx]);
                            if (first)
                            {
                                accumulated = new Bounds(worldPt, Vector3.zero);
                                first = false;
                            }
                            else
                            {
                                accumulated.Encapsulate(worldPt);
                            }
                        }
                    }
                    catch
                    {
                        // 임시 메쉬 오류 시 안전 무시 후 fallback
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(tempMesh);
                    }
                }
                if (!first && accumulated.size.magnitude > 0.01f)
                {
                    currentPoseBounds = accumulated;
                }
            }

            string captureStatus = "Skipped";
            if (preview != null && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
            {
                Vector3 origCamPos = preview.camera.transform.position;
                Quaternion origCamRot = preview.camera.transform.rotation;
                float origOrthoSize = preview.camera.orthographicSize;
                try
                {
                    // 전방향 구(extents.magnitude) 및 aspect를 반영한 보수적 orthoSize 산출 (+ 여유 마진)
                    float aspect = Mathf.Max(0.1f, preview.camera.aspect);
                    float sphereRadius = currentPoseBounds.extents.magnitude;
                    float fitDim = Mathf.Max(sphereRadius, sphereRadius / aspect);
                    float poseOrthoSize = Mathf.Max(origOrthoSize, fitDim * 1.25f);
                    preview.camera.orthographicSize = poseOrthoSize;

                    // 10-A. 정면 3/4 Front 뷰 카메라 배치 및 캡처 (실제 view 방향 유지, dynamic bounds 중심 지향)
                    Vector3 forward = animator.transform.forward;
                    Vector3 right = animator.transform.right;
                    Vector3 up = animator.transform.up;
                    Vector3 frontViewDir = (forward * 1.0f + right * 0.35f + up * 0.15f).normalized;
                    float frontCamDist = Mathf.Max(3.0f, currentPoseBounds.size.magnitude * 2.2f);
                    preview.camera.transform.position = currentPoseBounds.center + frontViewDir * frontCamDist;
                    preview.camera.transform.LookAt(currentPoseBounds.center);

                    captureStatus = CaptureFrame(preview, outputDir, pngName);

                    // 10-B. 측면 Side 뷰 카메라 배치 및 캡처 (허리 숙임 및 손/발 접점 관측)
                    Vector3 sideDir = (right * 0.9f + forward * 0.3f + up * 0.15f).normalized;
                    float sideCamDist = Mathf.Max(3.0f, currentPoseBounds.size.magnitude * 2.2f);
                    preview.camera.transform.position = currentPoseBounds.center + sideDir * sideCamDist;
                    preview.camera.transform.LookAt(currentPoseBounds.center);

                    string sidePngName = pngName.Replace(".png", "_side.png");
                    CaptureFrame(preview, outputDir, sidePngName);
                }
                finally
                {
                    // 카메라 설정 원복
                    preview.camera.transform.position = origCamPos;
                    preview.camera.transform.rotation = origCamRot;
                    preview.camera.orthographicSize = origOrthoSize;
                }
            }

            // 12. EditModeIKRelay를 통한 PickUp 상세 진단 계측값 산출 (프로덕션 노출 없이 helper relay에서 직접 획득)
            Vector3 goalL = Vector3.zero;
            Vector3 goalR = Vector3.zero;
            Vector3 preBoneL = Vector3.zero;
            Vector3 preBoneR = Vector3.zero;
            Vector3 nativeGoalPreL = Vector3.zero;
            Vector3 nativeGoalPreR = Vector3.zero;
            Vector3 bodyPosPre = Vector3.zero;
            Vector3 bodyPosPostSetter = Vector3.zero;
            Vector3 hipsPrePos = Vector3.zero;
            float lResidual = 0f;
            float rResidual = 0f;
            float lStretch = 0f;
            float rStretch = 0f;

            if (ikRelay != null)
            {
                var diag = ikRelay.LastDiag;
                preBoneL = diag.LeftHandPrePos;
                preBoneR = diag.RightHandPrePos;
                nativeGoalPreL = diag.NativeGoalPreL;
                nativeGoalPreR = diag.NativeGoalPreR;
                goalL = diag.PostGoalPosL;
                goalR = diag.PostGoalPosR;
                bodyPosPre = diag.BodyPosPre;
                bodyPosPostSetter = diag.BodyPosPostSetter;
                hipsPrePos = diag.HipsPrePos;

                if (leftHand != null && goalL != Vector3.zero)
                {
                    lResidual = Vector3.Distance(goalL, leftHand.position);
                }
                if (rightHand != null && goalR != Vector3.zero)
                {
                    rResidual = Vector3.Distance(goalR, rightHand.position);
                }
                if (diag.LeftArmLength > 0.001f)
                {
                    lStretch = diag.LeftUpperToGoalDist / diag.LeftArmLength;
                }
                if (diag.RightArmLength > 0.001f)
                {
                    rStretch = diag.RightUpperToGoalDist / diag.RightArmLength;
                }
            }

            return new SampleResult
            {
                ExpectedHash = expectedHash,
                ActualHash = actualHash,
                ActualNormTime = actualNormTime,
                IsInitialized = isInitialized,
                IsHashMatch = isHashMatch,
                IKCallbackCount = ikCount,
                IKError = ikError,
                LeftElbowDist = lDist,
                RightElbowDist = rDist,
                LeftElbowLateral = lLateral,
                RightElbowLateral = rLateral,
                LeftUpperRot = lRot,
                RightUpperRot = rRot,
                LeftHandPos = lHand,
                RightHandPos = rHand,
                LeftHandRot = lHandRot,
                RightHandRot = rHandRot,
                LeftPreBonePos = preBoneL,
                RightPreBonePos = preBoneR,
                LeftNativeGoalPre = nativeGoalPreL,
                RightNativeGoalPre = nativeGoalPreR,
                LeftPostGoalPos = goalL,
                RightPostGoalPos = goalR,
                BodyPosPre = bodyPosPre,
                BodyPosPostSetter = bodyPosPostSetter,
                HipsPrePos = hipsPrePos,
                HipsPostSolvePos = postSolveHipsPos,
                LeftSolverResidual = lResidual,
                RightSolverResidual = rResidual,
                LeftStretchRatio = lStretch,
                RightStretchRatio = rStretch,
                TorsoPos = torsoPos,
                RootPos = modelTransform.position,
                RootRot = modelTransform.rotation,
                CaptureStatus = captureStatus
            };
        }

        /// <summary>
        /// [기능]: 재사용되는 PreviewRenderUtility 인스턴스를 통해 프레임을 렌더링하고 RenderTexture 복구 및 파일 저장을 수행합니다.
        ///         URP 스크립터블 렌더 파이프라인(allowScriptableRenderPipeline: true) 경로를 명시 지원합니다.
        /// </summary>
        private static string CaptureFrame(PreviewRenderUtility preview, string outputDir, string pngName)
        {
            if (preview == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                return "NullGraphics";
            }

            RenderTexture prevActive = RenderTexture.active;
            Texture2D tex2d = null;

            try
            {
                preview.BeginPreview(new Rect(0, 0, 512, 512), GUIStyle.none);
                preview.Render(true); // allowScriptableRenderPipeline: true 적용 (URP 렌더 경로 보완)
                Texture renderedTex = preview.EndPreview();

                if (renderedTex is RenderTexture rt)
                {
                    RenderTexture.active = rt;
                    tex2d = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex2d.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                    tex2d.Apply();

                    byte[] pngBytes = tex2d.EncodeToPNG();
                    string savePath = Path.Combine(outputDir, pngName);
                    File.WriteAllBytes(savePath, pngBytes);
                    return "Saved";
                }
                else
                {
                    return "Fail:NotRenderTexture";
                }
            }
            catch (Exception ex)
            {
                return $"Fail:{ex.GetType().Name}";
            }
            finally
            {
                RenderTexture.active = prevActive;
                if (tex2d != null)
                {
                    UnityEngine.Object.DestroyImmediate(tex2d);
                }
            }
        }
        #endregion

        #region 상태 전이, 방향 및 IK 가중치 복원 실측
        private struct TransitionTestCase
        {
            public string SourceState;
            public string ConditionName;
            public string ExpectedDestination;
            public float Speed;
            public bool Grounded;
            public bool Crouch;
            public bool Jump;
            public bool FreeFall;
        }

        /// <summary>
        /// [기능]: 실제 Animator Controller와 프레임 Update를 사용하여, 액션 이탈 및 공중/착지 전이를 관측합니다.
        ///         Play로 목적 상태를 강제하지 않고, 출발 상태 지정 후 실제 파라미터 조건 주입으로 polling하여 전이 완료를 실측합니다.
        ///         클립 길이 및 재생 속도에 맞춰 polling 상한을 동적으로 계산(유한 상한 600프레임 = 9.6초)합니다.
        /// </summary>
        private static void ObserveTransitions(Animator animator, string targetName, StringBuilder reportBuilder)
        {
            reportBuilder.AppendLine($"\n## 4. Animator 상태 전이 및 복귀 실측 관측 ({targetName})");
            reportBuilder.AppendLine("> [!NOTE] Animator.Play로 목적 상태에 강제 진입하지 않고, 출발 상태 유지값 사전 설정 후 실제 파라미터 조건 주입 및 프레임 polling(클립 길이 + 1초 여유 기반 동적 상한, 최대 600프레임)으로 실제 전이를 실측합니다.");
            reportBuilder.AppendLine("| Source State (Hash) | Condition | Expected Dest | Actual Settled State (Hash) | First Dest | ClipLen / Speed | Final NormTime | Transition Time | Status |");
            reportBuilder.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |");

            var testCases = new TransitionTestCase[]
            {
                // 공중/착지 체계
                new TransitionTestCase { SourceState = "JumpStart", ConditionName = "Airborne FreeFall", ExpectedDestination = "Falling", Speed = 0f, Grounded = false, Crouch = false, Jump = false, FreeFall = true },
                new TransitionTestCase { SourceState = "JumpStart", ConditionName = "Early Landing", ExpectedDestination = "Land", Speed = 0f, Grounded = true, Crouch = false, Jump = false, FreeFall = false },
                new TransitionTestCase { SourceState = "CrouchLocomotion", ConditionName = "Jump Input", ExpectedDestination = "JumpStart", Speed = 0f, Grounded = false, Crouch = false, Jump = true, FreeFall = false },
                new TransitionTestCase { SourceState = "CrouchLocomotion", ConditionName = "Crouch-Held Jump Input", ExpectedDestination = "JumpStart", Speed = 0f, Grounded = false, Crouch = true, Jump = true, FreeFall = false },
                new TransitionTestCase { SourceState = "CrouchLocomotion", ConditionName = "Drop to FreeFall", ExpectedDestination = "Falling", Speed = 0f, Grounded = false, Crouch = false, Jump = false, FreeFall = true },
                new TransitionTestCase { SourceState = "CrouchLocomotion", ConditionName = "Crouch-Held FreeFall", ExpectedDestination = "Falling", Speed = 0f, Grounded = false, Crouch = true, Jump = false, FreeFall = true },
                new TransitionTestCase { SourceState = "Falling", ConditionName = "Touch Ground", ExpectedDestination = "Land", Speed = 0f, Grounded = true, Crouch = false, Jump = false, FreeFall = false },
                new TransitionTestCase { SourceState = "Land", ConditionName = "Land to Crouch", ExpectedDestination = "CrouchLocomotion", Speed = 0f, Grounded = true, Crouch = true, Jump = false, FreeFall = false },
                new TransitionTestCase { SourceState = "Land", ConditionName = "Land to Move", ExpectedDestination = "Locomotion", Speed = 4f, Grounded = true, Crouch = false, Jump = false, FreeFall = false },

                // 액션 복귀 체계 (PickUp, Kick, StrongKick)
                new TransitionTestCase { SourceState = "PickUp", ConditionName = "Grounded Standing", ExpectedDestination = "Locomotion", Speed = 0f, Grounded = true, Crouch = false, Jump = false, FreeFall = false },
                new TransitionTestCase { SourceState = "PickUp", ConditionName = "Grounded Crouch", ExpectedDestination = "CrouchLocomotion", Speed = 0f, Grounded = true, Crouch = true, Jump = false, FreeFall = false },
                new TransitionTestCase { SourceState = "PickUp", ConditionName = "Airborne (Falling)", ExpectedDestination = "Falling", Speed = 0f, Grounded = false, Crouch = false, Jump = false, FreeFall = true },
                new TransitionTestCase { SourceState = "PickUp", ConditionName = "Airborne + Crouch", ExpectedDestination = "Falling", Speed = 0f, Grounded = false, Crouch = true, Jump = false, FreeFall = true },

                new TransitionTestCase { SourceState = "Kick", ConditionName = "Grounded Standing", ExpectedDestination = "Locomotion", Speed = 0f, Grounded = true, Crouch = false, Jump = false, FreeFall = false },
                new TransitionTestCase { SourceState = "Kick", ConditionName = "Grounded Crouch", ExpectedDestination = "CrouchLocomotion", Speed = 0f, Grounded = true, Crouch = true, Jump = false, FreeFall = false },
                new TransitionTestCase { SourceState = "Kick", ConditionName = "Airborne", ExpectedDestination = "Falling", Speed = 0f, Grounded = false, Crouch = false, Jump = false, FreeFall = true },
                new TransitionTestCase { SourceState = "Kick", ConditionName = "Airborne + Crouch", ExpectedDestination = "Falling", Speed = 0f, Grounded = false, Crouch = true, Jump = false, FreeFall = true },

                new TransitionTestCase { SourceState = "StrongKick", ConditionName = "Grounded Standing", ExpectedDestination = "Locomotion", Speed = 0f, Grounded = true, Crouch = false, Jump = false, FreeFall = false },
                new TransitionTestCase { SourceState = "StrongKick", ConditionName = "Grounded Crouch", ExpectedDestination = "CrouchLocomotion", Speed = 0f, Grounded = true, Crouch = true, Jump = false, FreeFall = false },
                new TransitionTestCase { SourceState = "StrongKick", ConditionName = "Airborne", ExpectedDestination = "Falling", Speed = 0f, Grounded = false, Crouch = false, Jump = false, FreeFall = true },
                new TransitionTestCase { SourceState = "StrongKick", ConditionName = "Airborne + Crouch", ExpectedDestination = "Falling", Speed = 0f, Grounded = false, Crouch = true, Jump = false, FreeFall = true },
            };

            foreach (var tc in testCases)
            {
                // 1. Rebind 전 trigger 초기화
                animator.ResetTrigger("Jump");
                animator.ResetTrigger("Land");
                animator.Rebind();

                // 2. Play 전 출발 상태(source) 유지값 설정
                if (tc.SourceState == "CrouchLocomotion")
                {
                    animator.SetBool("Grounded", true);
                    animator.SetBool("Crouch", true);
                    animator.SetBool("Jump", false);
                    animator.SetBool("FreeFall", false);
                }
                else if (tc.SourceState == "JumpStart")
                {
                    animator.SetBool("Grounded", false);
                    animator.SetBool("Jump", true);
                    animator.SetBool("FreeFall", false);
                    animator.SetBool("Crouch", false);
                }
                else if (tc.SourceState == "Falling")
                {
                    animator.SetBool("Grounded", false);
                    animator.SetBool("FreeFall", true);
                    animator.SetBool("Jump", false);
                    animator.SetBool("Crouch", false);
                }
                else // Land, PickUp, Kick, StrongKick 등
                {
                    animator.SetBool("Grounded", true);
                    animator.SetBool("Crouch", false);
                    animator.SetBool("Jump", false);
                    animator.SetBool("FreeFall", false);
                }
                animator.SetFloat("AnimSpeed", 1.0f);
                animator.SetFloat("MotionSpeed", 1.0f);
                animator.SetFloat("Speed", 0.0f);

                // 출발 상태 지정 (Play 1회만 사용하여 출발점에 진입)
                animator.Play(tc.SourceState, 0, 0f);
                animator.Update(0.016f);

                // 3. source Update 후 actual shortHash가 SourceState인지 확인 및 assert
                AnimatorStateInfo sourceInfo = animator.GetCurrentAnimatorStateInfo(0);
                int sourceShortHash = sourceInfo.shortNameHash;
                bool isSourceValid = sourceInfo.IsName(tc.SourceState);

                if (!isSourceValid)
                {
                    reportBuilder.AppendLine($"| {tc.SourceState} (Hash:{sourceShortHash}) | {tc.ConditionName} | {tc.ExpectedDestination} | INVALID_SOURCE_STATE | N/A | {sourceInfo.length:F2}s / N/A | {sourceInfo.normalizedTime:F2} | 0.000s | INVALID |");
                    continue;
                }

                // 4. 이후 목표 조건 주입
                animator.SetFloat("Speed", tc.Speed);
                animator.SetBool("Grounded", tc.Grounded);
                animator.SetBool("Crouch", tc.Crouch);
                animator.SetBool("Jump", tc.Jump);
                animator.SetBool("FreeFall", tc.FreeFall);

                // 5. Polling 루프로 실제 첫 destination 및 최종 settled hash 기록
                // sourceInfo.length / Mathf.Abs(speed * speedMultiplier) + exit/blend 여유 1.0초 기준으로 maxFrames 계산 (상한 600프레임 = 9.6초)
                float clipLen = sourceInfo.length;
                float animSpeedVal = animator.GetFloat("AnimSpeed");
                float motionSpeedVal = animator.GetFloat("MotionSpeed");
                float effectiveSpeed = Mathf.Max(0.1f, Mathf.Abs(animSpeedVal * motionSpeedVal));
                float estimatedSec = (clipLen / effectiveSpeed) + 1.0f;
                int maxFrames = Mathf.Clamp(Mathf.CeilToInt(estimatedSec / 0.016f), 90, 600);

                float dt = 0.016f;
                float elapsedTime = 0f;
                string firstDest = null;
                string actualSettled = "TIMEOUT";
                int finalHash = 0;
                float finalNormTime = 0f;
                bool settled = false;

                for (int frame = 0; frame < maxFrames; frame++)
                {
                    animator.Update(dt);
                    elapsedTime += dt;

                    bool inTransition = animator.IsInTransition(0);
                    if (inTransition && firstDest == null)
                    {
                        AnimatorStateInfo nextInfo = animator.GetNextAnimatorStateInfo(0);
                        firstDest = $"NextHash:{nextInfo.shortNameHash}";
                    }

                    AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                    finalHash = info.shortNameHash;
                    finalNormTime = info.normalizedTime;

                    if (!inTransition)
                    {
                        if (info.IsName(tc.ExpectedDestination))
                        {
                            actualSettled = tc.ExpectedDestination;
                            settled = true;
                            break;
                        }
                    }
                }

                if (!settled)
                {
                    actualSettled = $"Unsettled(Hash:{finalHash}, Trans:{animator.IsInTransition(0)})";
                }

                if (string.IsNullOrEmpty(firstDest))
                {
                    firstDest = settled ? tc.ExpectedDestination : $"Final:{finalHash}";
                }

                string status = (actualSettled == tc.ExpectedDestination) ? "PASS" : "FAIL";
                reportBuilder.AppendLine($"| {tc.SourceState} (Hash:{sourceShortHash}) | {tc.ConditionName} | {tc.ExpectedDestination} | {actualSettled} (Hash:{finalHash}) | {firstDest} | {clipLen:F2}s / {effectiveSpeed:F1}x | {finalNormTime:F2} | {elapsedTime:F3}s (max:{maxFrames}) | {status} |");
            }
        }

        /// <summary>
        /// [기능]: 임시 neutral parent body root(root != visual)를 생성하여,
        ///         부모 yaw 및 visual yaw 상태별 실제 UpdateMoveState 계산값과 방향 정렬을 raw 기록합니다.
        ///         모든 기대 AnimSpeed는 독립 root dot rule로 비교하여 PASS/FAIL을 판별합니다.
        /// </summary>
        private static void ObserveMovement(GameObject visualSubtree, Animator animator, PlayerAnimationView animView, string targetName, StringBuilder reportBuilder)
        {
            reportBuilder.AppendLine($"\n## 5. Movement UpdateMoveState 실제 컨트롤러/방향 관측 ({targetName})");
            reportBuilder.AppendLine("> [!NOTE] 임시 neutral parent body root(root != visual)를 생성하여, 부모 yaw 및 visual yaw 상태별 실제 AnimSpeed 계산값과 회전 정렬 방향을 raw 기록합니다. (독립 root dot rule 비교, EditMode Time.deltaTime 회전보간 수렴은 검증으로 주장하지 않음)");
            reportBuilder.AppendLine("| Parent Yaw | Visual Yaw | Scenario Description | Speed | Expected / Actual AnimSpeed | Visual Child LocalRot | Status |");
            reportBuilder.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | :--- |");

            GameObject tempRoot = new GameObject("TempNeutralRoot");
            try
            {
                // visualSubtree를 tempRoot의 자식으로 계층화 (root != visual 구조 형성)
                visualSubtree.transform.SetParent(tempRoot.transform, false);

                // PlayerAnimationView의 m_characterRootTransform에 tempRoot.transform을 명시 바인딩하기 위해 Awake 재호출
                MethodInfo awakeMethod = typeof(PlayerAnimationView).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (awakeMethod != null)
                {
                    awakeMethod.Invoke(animView, null);
                }

                var moveScenarios = new (float ParentYaw, float VisualLocalYaw, Vector3 Velocity, float Speed, string Desc)[]
                {
                    // Case 1: 부모 yaw 0도, visual yaw 0도 (정면)
                    (0f, 0f, Vector3.forward * 4f, 4f, "Forward (dot > 0)"),
                    (0f, 0f, Vector3.back * 4f, 4f, "Backward (dot < -0.5)"),
                    (0f, 0f, Vector3.up * 5f, 0f, "Vertical only Speed=0 (horizontal sqr < min)"),
                    (0f, 0f, Vector3.up * 5f, 4f, "Vertical only Speed=4 (horizontal sqr < min)"), // [회귀 방어]: Speed > 0.1f이나 flatVel sqr < min 인 경우 0-Vector LookRotation 방어

                    // Case 2: 부모 yaw 90도 (루트가 +X를 향함)
                    (90f, 0f, Vector3.right * 4f, 4f, "Forward (+X) along Root Forward"),
                    (90f, 0f, Vector3.left * 4f, 4f, "Backward (-X) against Root Forward"),

                    // Case 3: 부모 yaw 0도, visual yaw 180도 (비주얼 차일드가 반대를 향하고 있을 때)
                    (0f, 180f, Vector3.forward * 4f, 4f, "Root Forward with inverted visual"),
                    (0f, 180f, Vector3.back * 4f, 4f, "Root Backward with inverted visual")
                };

                foreach (var sc in moveScenarios)
                {
                    tempRoot.transform.rotation = Quaternion.Euler(0f, sc.ParentYaw, 0f);
                    visualSubtree.transform.localRotation = Quaternion.Euler(0f, sc.VisualLocalYaw, 0f);

                    animView.UpdateMoveState(sc.Speed, 4f, true, false, false, sc.Velocity);

                    float actualAnimSpeed = animator.GetFloat("AnimSpeed");
                    Vector3 visualEuler = visualSubtree.transform.localEulerAngles;

                    // 독립 root dot rule 계산 (검증 기준)
                    Vector3 flatVel = sc.Velocity;
                    flatVel.y = 0f;
                    float flatSqr = flatVel.sqrMagnitude;
                    float expectedAnimSpeed = 1.0f;
                    if (sc.Speed > 0.1f && flatSqr > 0.0001f)
                    {
                        Vector3 moveDir = flatVel.normalized;
                        Vector3 rootForward = tempRoot.transform.forward;
                        float dot = Vector3.Dot(moveDir, rootForward);
                        expectedAnimSpeed = (dot < -0.5f) ? -1.0f : 1.0f;
                    }
                    else
                    {
                        expectedAnimSpeed = 1.0f;
                    }

                    bool pass = Mathf.Approximately(actualAnimSpeed, expectedAnimSpeed);
                    string status = pass ? "PASS" : "FAIL";

                    reportBuilder.AppendLine($"| {sc.ParentYaw:F0}° | {sc.VisualLocalYaw:F0}° | {sc.Desc} ({sc.Velocity}) | {sc.Speed:F1} | Exp:{expectedAnimSpeed:F1} / Act:{actualAnimSpeed:F1} | ({visualEuler.x:F1}, {visualEuler.y:F1}, {visualEuler.z:F1}) | {status} |");
                }
            }
            finally
            {
                visualSubtree.transform.SetParent(null, false);
                UnityEngine.Object.DestroyImmediate(tempRoot);

                // 원상 복구 후 Awake 재초기화
                MethodInfo awakeMethod = typeof(PlayerAnimationView).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (awakeMethod != null)
                {
                    awakeMethod.Invoke(animView, null);
                }
            }
        }

        /// <summary>
        /// [기능]: PickUp 상태 진입, Idle 복귀 및 SAME PickUp 내 flag=false 전환 시 네이티브 OnAnimatorIK 패스 내부에서
        ///         6개 가중치(Hand Pos/Rot, Elbow Hint)가 실제 복원되는지 getter로 실측합니다.
        ///         각 단계는 CallbackCount > 0, LastError == null, 기대 상태 hash 일치 여부를 검증하여 default struct 0으로 인한 가짜 통과를 차단합니다.
        /// </summary>
        private static void ObserveIKWeightsRestoration(
            Animator animator,
            PlayerAnimationView animView,
            EditModeIKRelay ikRelay,
            FieldInfo enableField,
            FieldInfo weightField,
            string targetName,
            StringBuilder reportBuilder)
        {
            reportBuilder.AppendLine($"\n## 6. PickUp -> Idle 네이티브 IK 6개 가중치 복원 실측 관측 ({targetName})");
            reportBuilder.AppendLine("> [!NOTE] PickUp 상태 진입, Idle 복귀 및 동일 PickUp 내 flag=false 전환 시 실제 OnAnimatorIK 패스 내부에서 GetIKPositionWeight, GetIKRotationWeight, GetIKHintPositionWeight 6개 가중치를 직접 조회한 실측값입니다. (콜백 횟수/에러/상태 검증 포함)");
            reportBuilder.AppendLine("| Scenario | PoseCorrection | Target State | HandPos (L/R) | HandRot (L/R) | ElbowHint (L/R) | Callback/Error | Status |");
            reportBuilder.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |");

            // 0. Idle 복원 전 Gtrue Cfalse Jumpfalse FFfalse Speed0 설정으로 이름대로 실제 Locomotion/Idle 확보
            animator.SetBool("Grounded", true);
            animator.SetBool("Crouch", false);
            animator.SetBool("Jump", false);
            animator.SetBool("FreeFall", false);
            animator.SetFloat("Speed", 0.0f);
            animator.SetFloat("AnimSpeed", 1.0f);
            animator.SetFloat("MotionSpeed", 1.0f);
            animator.Play("Locomotion", 0, 0f);
            animator.Update(0.016f);

            // Step 1: enable=true, PickUp 진입
            if (enableField != null) enableField.SetValue(animView, true);
            if (weightField != null) weightField.SetValue(animView, 1.0f);
            if (ikRelay != null) ikRelay.ResetCallbackCount();

            animator.Play("PickUp", 0, 0.5f);
            animator.Update(0.016f);
            animator.Update(0.016f);

            AnimatorStateInfo infoStep1 = animator.GetCurrentAnimatorStateInfo(0);
            int callback1 = (ikRelay != null) ? ikRelay.CallbackCount : 0;
            string err1 = (ikRelay != null) ? ikRelay.LastError : "RelayNull";
            bool validStep1 = (callback1 > 0 && err1 == null && infoStep1.IsName("PickUp"));

            var weights1 = (ikRelay != null) ? ikRelay.LastWeights : default;
            bool isEngaged1 = (weights1.PosL > 0.99f && weights1.PosR > 0.99f &&
                               weights1.RotL == 0f && weights1.RotR == 0f &&
                               weights1.HintL > 0.99f && weights1.HintR > 0.99f);

            string status1;
            if (!validStep1) status1 = "INVALID (NoCallback/Error/StateMismatch)";
            else if (isEngaged1) status1 = "PASS (ACTIVE_ENGAGED)";
            else status1 = "FAIL (WeightsMismatch:Pos1/Rot0/Hint1)";

            reportBuilder.AppendLine($"| 1. PickUp Active | true | PickUp (0.50) | L:{weights1.PosL:F2} / R:{weights1.PosR:F2} | L:{weights1.RotL:F2} / R:{weights1.RotR:F2} | L:{weights1.HintL:F2} / R:{weights1.HintR:F2} | Cb:{callback1}, Err:{err1 ?? "none"} | {status1} |");

            // Step 2: enable=true, PickUp -> Locomotion (Idle) 복귀
            animator.SetBool("Grounded", true);
            animator.SetBool("Crouch", false);
            animator.SetBool("Jump", false);
            animator.SetBool("FreeFall", false);
            animator.SetFloat("Speed", 0.0f);

            if (ikRelay != null) ikRelay.ResetCallbackCount();

            animator.Play("Locomotion", 0, 0.0f);
            animator.Update(0.016f);
            animator.Update(0.016f);

            AnimatorStateInfo infoStep2 = animator.GetCurrentAnimatorStateInfo(0);
            int callback2 = (ikRelay != null) ? ikRelay.CallbackCount : 0;
            string err2 = (ikRelay != null) ? ikRelay.LastError : "RelayNull";
            bool validStep2 = (callback2 > 0 && err2 == null && infoStep2.IsName("Locomotion"));

            var weights2 = (ikRelay != null) ? ikRelay.LastWeights : default;
            bool isAllZero2 = (weights2.PosL == 0f && weights2.PosR == 0f &&
                               weights2.RotL == 0f && weights2.RotR == 0f &&
                               weights2.HintL == 0f && weights2.HintR == 0f);

            string status2;
            if (!validStep2) status2 = "INVALID (NoCallback/Error/StateMismatch)";
            else if (isAllZero2) status2 = "PASS (ALL_ZERO_RESTORED)";
            else status2 = "FAIL (LEAK_DETECTED)";

            reportBuilder.AppendLine($"| 2. PickUp -> Idle Exit | true | Locomotion (0.00) | L:{weights2.PosL:F2} / R:{weights2.PosR:F2} | L:{weights2.RotL:F2} / R:{weights2.RotR:F2} | L:{weights2.HintL:F2} / R:{weights2.HintR:F2} | Cb:{callback2}, Err:{err2 ?? "none"} | {status2} |");

            // Step 3-A: 반드시 다시 true로 PickUp 진입하여 weights 확인 (Pos1/Hint1/Rot0)
            if (enableField != null) enableField.SetValue(animView, true);
            if (weightField != null) weightField.SetValue(animView, 1.0f);
            if (ikRelay != null) ikRelay.ResetCallbackCount();

            animator.Play("PickUp", 0, 0.5f);
            animator.Update(0.016f);
            animator.Update(0.016f);

            AnimatorStateInfo infoStep3A = animator.GetCurrentAnimatorStateInfo(0);
            int callback3A = (ikRelay != null) ? ikRelay.CallbackCount : 0;
            string err3A = (ikRelay != null) ? ikRelay.LastError : "RelayNull";
            bool validStep3A = (callback3A > 0 && err3A == null && infoStep3A.IsName("PickUp"));

            var weights3A = (ikRelay != null) ? ikRelay.LastWeights : default;
            bool isEngaged3A = (weights3A.PosL > 0.99f && weights3A.PosR > 0.99f &&
                                weights3A.RotL == 0f && weights3A.RotR == 0f &&
                                weights3A.HintL > 0.99f && weights3A.HintR > 0.99f);

            string status3A;
            if (!validStep3A) status3A = "INVALID (NoCallback/Error/StateMismatch)";
            else if (isEngaged3A) status3A = "PASS (RE_ENGAGED)";
            else status3A = "FAIL (WeightsMismatch:Pos1/Rot0/Hint1)";

            reportBuilder.AppendLine($"| 3-A. PickUp Re-engage | true | PickUp (0.50) | L:{weights3A.PosL:F2} / R:{weights3A.PosR:F2} | L:{weights3A.RotL:F2} / R:{weights3A.RotR:F2} | L:{weights3A.HintL:F2} / R:{weights3A.HintR:F2} | Cb:{callback3A}, Err:{err3A ?? "none"} | {status3A} |");

            // Step 3-B: SAME PickUp 상태 유지 중에 flag=false 전환하여 zero 확인
            if (enableField != null) enableField.SetValue(animView, false);
            if (weightField != null) weightField.SetValue(animView, 0.0f);
            if (ikRelay != null) ikRelay.ResetCallbackCount();

            // 같은 상태에서 프레임 갱신 (flag=false 전환 후 네이티브 콜백 관측)
            animator.Update(0.016f);

            AnimatorStateInfo infoStep3B = animator.GetCurrentAnimatorStateInfo(0);
            int callback3B = (ikRelay != null) ? ikRelay.CallbackCount : 0;
            string err3B = (ikRelay != null) ? ikRelay.LastError : "RelayNull";
            bool validStep3B = (callback3B > 0 && err3B == null && infoStep3B.IsName("PickUp"));

            var weights3B = (ikRelay != null) ? ikRelay.LastWeights : default;
            bool isZero3B = (weights3B.PosL == 0f && weights3B.PosR == 0f &&
                             weights3B.RotL == 0f && weights3B.RotR == 0f &&
                             weights3B.HintL == 0f && weights3B.HintR == 0f);

            string status3B;
            if (!validStep3B) status3B = "INVALID (NoCallback/Error/StateMismatch)";
            else if (isZero3B) status3B = "PASS (ACTIVE_TO_FALSE_ZERO_RESTORED)";
            else status3B = "FAIL (LEAK_ON_FLAG_FALSE)";

            reportBuilder.AppendLine($"| 3-B. SAME PickUp (Active->False) | false | PickUp (0.50) | L:{weights3B.PosL:F2} / R:{weights3B.PosR:F2} | L:{weights3B.RotL:F2} / R:{weights3B.RotR:F2} | L:{weights3B.HintL:F2} / R:{weights3B.HintR:F2} | Cb:{callback3B}, Err:{err3B ?? "none"} | {status3B} |");
        }
        #endregion
    }
}
#endif

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Semari.Adapters.Level;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: 햄스터 전용 애니메이션 import·override와 세 동물의 공용 Animator 계약을 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class HamsterAnimationContractTests
    {
        #region 계약 경로

        private const string SourceRoot = "Assets/Asset/Game/DesignSource/Character/";
        private const string HamsterRoot = SourceRoot + "Anim/Hamster/";
        private const string ControllerRoot = "Assets/_Game/Art/Characters/Controllers/";
        private const string TunedRoot = "Assets/_Game/Art_2D/Animations/Player/Clips/Tuned/";
        private const string AvatarGuid = "83f9a3652cc2d2b49b0fce09288cc6fb";
        private const string ControllerGuid = "21c94cf03176e4c41b8c9d824d85ec8f";

        #endregion

        private static AnimationClip ActionClip(string animal, string motion) => AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art_2D/Animations/Player/Sources/" + animal + "/Cha_" + animal + "@" + motion + ".fbx").OfType<AnimationClip>().Single(c => !c.name.StartsWith("__preview"));

        #region 계약 테스트

        /// <summary>
        /// [기능]: 아홉 FBX의 Humanoid·복사 Avatar·클립 이름·루프와 애니메이션 전용 import 설정을 검사한다.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase("Idle", "Idle_Hamster", true, true)]
        [TestCase("Walking", "Walking_Hamster", true, false)]
        [TestCase("Running", "Running_Hamster", true, false)]
        [TestCase("Jumping", "Jumping_Hamster", false, true)]
        [TestCase("Running Jump", "RunningJump_Hamster", false, false)]
        [TestCase("Crawling", "Crawling_Hamster", true, false)]
        [TestCase("Punching", "Punching_Hamster", false, false)]
        [TestCase("Kick", "Kick_Hamster", false, true)]
        [TestCase("Throw", "Throw_Hamster", false, false)]
        public void HamsterFbx_ImporterMatchesContract(string motion, string clipName, bool isLooping, bool lockRootPositionXZ)
        {
            string path = HamsterRoot + "Cha_Hamster@" + motion + ".fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            Assert.IsNotNull(importer, "자산 없음 또는 ModelImporter 아님: " + path);
            Assert.AreEqual(ModelImporterAnimationType.Human, importer.animationType, path);
            Assert.AreEqual(ModelImporterAvatarSetup.CopyFromOther, importer.avatarSetup, path);
            Avatar avatar = LoadAsset<Avatar>(SourceRoot + "Mesh/Cha_Hamster.fbx");
            Assert.AreEqual(AvatarGuid, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(avatar)));
            Assert.AreEqual(avatar, importer.sourceAvatar, path);
            Assert.AreEqual(ModelImporterMaterialImportMode.None, importer.materialImportMode, path);
            Assert.IsFalse(importer.importCameras, path);
            Assert.IsFalse(importer.importLights, path);
            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            Assert.AreEqual(1, clips.Length, path + " 명시적 클립 수");
            Assert.AreEqual(clipName, clips[0].name, path);
            Assert.AreEqual(isLooping, clips[0].loopTime, path);
            Assert.IsTrue(clips[0].lockRootRotation, path);
            Assert.AreEqual(lockRootPositionXZ, clips[0].lockRootPositionXZ, path);
            Assert.IsTrue(clips[0].keepOriginalPositionY, path);
            AnimationClip clip = LoadHamsterClip(motion, clipName);
            Assert.AreEqual(isLooping, clip.isLooping, path + " import된 클립 루프");
        }

        /// <summary>
        /// [기능]: Root Motion을 적용하지 않는 햄스터 보행의 9점 Hips 수평 이동이 2cm 미만인지 검사한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void HamsterWalking_HipsHorizontalTravelStaysBelowTwoCentimetres()
        {
            GameObject root = PrefabUtility.LoadPrefabContents("Assets/_Game/Prefabs/Animals/Semari_Hamster.prefab");
            PlayableGraph graph = PlayableGraph.Create("HamsterWalkingContract");
            try
            {
                Animator animator = root.transform.Find("HamsterVisual/Model").GetComponent<Animator>();
                Assert.IsFalse(animator.applyRootMotion);
                AnimationClip clip = LoadHamsterClip("Walking", "Walking_Hamster");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var playable = AnimationClipPlayable.Create(graph, clip);
                AnimationPlayableOutput.Create(graph, "Hamster", animator).SetSourcePlayable(playable);
                graph.Play();
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                Assert.IsNotNull(hips);
                Vector3 start = Vector3.zero;
                float maximum = 0f;
                for (int sample = 0; sample < 9; sample++)
                {
                    playable.SetTime(clip.length * sample / 8.0);
                    graph.Evaluate(0f);
                    if (sample == 0)
                    {
                        start = hips.position;
                    }
                    Vector3 offset = hips.position - start;
                    maximum = Mathf.Max(maximum, new Vector2(offset.x, offset.z).magnitude);
                }
                Assert.Less(maximum, 0.02f, "보행 중 Hips 전진 후 순간 복귀: " + maximum + "m");
            }
            finally
            {
                graph.Destroy();
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        /// <summary>
        /// [기능]: 공용 원본 다섯 클립 중 대기·보행·점프 세 쌍만 교체하고 낙하·착지는 유지하는지 검사한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void HamsterOverride_ReplacesLocomotionAndActionClips()
        {
            AnimatorController common = LoadCommonController();
            var controller = LoadAsset<AnimatorOverrideController>(ControllerRoot + "Semari_Hamster.overrideController");
            Assert.AreEqual(common, controller.runtimeAnimatorController);
            var expected = new Dictionary<AnimationClip, AnimationClip>
            {
                { LoadAsset<AnimationClip>(TunedRoot + "Idle.anim"), LoadHamsterClip("Idle", "Idle_Hamster") },
                { LoadAsset<AnimationClip>(SourceRoot + "Anim/Walking.anim"), LoadHamsterClip("Walking", "Walking_Hamster") },
                { LoadAsset<AnimationClip>(TunedRoot + "JumpStart.anim"), LoadHamsterClip("Jumping", "Jumping_Hamster") },
                { LoadAsset<AnimationClip>(TunedRoot + "Falling.anim"), null },
                { LoadAsset<AnimationClip>(TunedRoot + "Land.anim"), null },
                { ActionClip("Dog", "Kick"), LoadHamsterClip("Kick", "Kick_Hamster") },
                { ActionClip("Dog", "Punch"), LoadHamsterClip("Punching", "Punching_Hamster") },
                { ActionClip("Dog", "Crawling"), LoadHamsterClip("Crawling", "Crawling_Hamster") }
            };
            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            controller.GetOverrides(overrides);
            CollectionAssert.AreEquivalent(expected.Keys, overrides.Select(pair => pair.Key));
            Assert.AreEqual(6, overrides.Count(pair => pair.Value != null));
            foreach (var pair in overrides)
            {
                Assert.AreEqual(expected[pair.Key], pair.Value, pair.Key.name);
            }
        }

        /// <summary>
        /// [기능]: 세 프리팹의 Model Animator가 공용 계보와 Presenter의 네 파라미터 이름·타입을 유지하는지 검사한다.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase("Dog")]
        [TestCase("Cat")]
        [TestCase("Hamster")]
        public void AnimalPrefab_AnimatorPreservesCommonParameters(string animal)
        {
            var prefab = LoadAsset<GameObject>("Assets/_Game/Prefabs/Animals/Semari_" + animal + ".prefab");
            Transform model = prefab.transform.Find(animal + "Visual/Model");
            Assert.IsNotNull(model, animal + " Model 없음");
            Animator animator = model.GetComponent<Animator>();
            Assert.IsNotNull(animator, animal + " Animator 없음");
            RuntimeAnimatorController controller = animator.runtimeAnimatorController;
            Assert.IsNotNull(controller, animal + " Controller 없음");
            AnimatorController common = LoadCommonController();
            if (controller is AnimatorOverrideController overrides)
            {
                Assert.AreEqual(common, overrides.runtimeAnimatorController, animal);
            }
            else
            {
                Assert.AreEqual(common, controller, animal);
            }

            if (animal == "Hamster")
            {
                Assert.AreEqual(LoadAsset<AnimatorOverrideController>(ControllerRoot + "Semari_Hamster.overrideController"), controller);
            }

            CollectionAssert.AreEquivalent(new[]
            {
                "Speed:Float", "VerticalSpeed:Float", "Grounded:Bool", "IsRiding:Bool", "Crawl:Bool"
            }, common.parameters.Select(parameter => parameter.name + ":" + parameter.type));
        }

        /// <summary>
        /// [기능]: Presenter가 실제 사용하는 캐시 해시와 계약의 파라미터 문자열이 일치하는지 검사한다.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase("m_speedHash", "Speed")]
        [TestCase("m_verticalSpeedHash", "VerticalSpeed")]
        [TestCase("m_groundedHash", "Grounded")]
        [TestCase("m_ridingHash", "IsRiding")]
        public void Presenter_ParameterHashMatchesContract(string fieldName, string parameterName)
        {
            FieldInfo field = typeof(AnimalAnimationPresenter).GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Static);
            Assert.IsNotNull(field, "Presenter 해시 필드 없음: " + fieldName);
            Assert.AreEqual(Animator.StringToHash(parameterName), field.GetValue(null), parameterName);
        }

        #endregion

        #region 자산 조회

        /// <summary>
        /// [기능]: 자산 누락을 명시적으로 실패시키며 지정 타입의 자산을 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        private static T LoadAsset<T>(string path) where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, "자산 없음: " + path);
            return asset;
        }

        /// <summary>
        /// [기능]: 공용 Controller의 경로와 GUID를 함께 고정한다.
        /// [작성자]: 윤승종
        /// </summary>
        private static AnimatorController LoadCommonController()
        {
            const string path = ControllerRoot + "Semari_Animal.controller";
            Assert.AreEqual(ControllerGuid, AssetDatabase.AssetPathToGUID(path));
            return LoadAsset<AnimatorController>(path);
        }

        /// <summary>
        /// [기능]: FBX의 미리보기 클립을 제외하고 계약 이름의 실제 애니메이션 클립 하나를 읽는다.
        /// [작성자]: 윤승종
        /// </summary>
        private static AnimationClip LoadHamsterClip(string motion, string clipName)
        {
            string path = HamsterRoot + "Cha_Hamster@" + motion + ".fbx";
            AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .Where(clip => !clip.name.StartsWith("__preview__")).ToArray();
            Assert.AreEqual(1, clips.Length, "자산 없음 또는 클립 수 불일치: " + path);
            Assert.AreEqual(clipName, clips[0].name, path);
            return clips[0];
        }

        #endregion
    }
}

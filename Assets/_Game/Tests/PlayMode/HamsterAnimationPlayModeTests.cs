#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Semari.Adapters.Level;
using Semari.Adapters.P2P.Protocol;
using Semari.Core.Domain;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Semari.Tests.PlayMode
{
    /// <summary>[기능]: 실제 프레임의 세 동물 Motor·Presenter·Animator 경로와 보행 루프 연속성을 검사한다. [작성자]: 윤승종</summary>
    public sealed class HamsterAnimationPlayModeTests
    {
        #region 테스트 수명
        private Scene m_scene;
        private static readonly string[] Animals = { "Dog", "Cat", "Hamster" };

        /// <summary>[기능]: 테스트가 생성한 메모리 씬만 제거하며 원래 씬과 자산은 보존한다. [작성자]: 윤승종</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (m_scene.IsValid() && m_scene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(m_scene);
            }
        }
        #endregion

        #region 런타임 계약
        /// <summary>[기능]: 세 동물의 정지 1초·입력 전진 2초·점프 1회의 클립과 Hips 로컬 수평 연속성을 검사한다. [작성자]: 윤승종</summary>
        [UnityTest]
        public IEnumerator AnimalMotor_IdleWalkAndJumpPreserveAnimationContinuity([ValueSource(nameof(Animals))] string animalName)
        {
            Animal animal = (Animal)System.Enum.Parse(typeof(Animal), animalName);
            bool isHamster = animal == Animal.Hamster;
            string expectedIdle = isHamster ? "Idle_Hamster" : "Idle";
            string expectedWalking = isHamster ? "Walking_Hamster" : "Walking";
            string expectedJump = isHamster ? "Jumping_Hamster" : "JumpStart";
            m_scene = SceneManager.CreateScene("HamsterAnimationPlayModeTest");
            var floor = new GameObject("TestFloor", typeof(BoxCollider));
            SceneManager.MoveGameObjectToScene(floor, m_scene);
            floor.transform.position = new Vector3(0, -0.5f, 0);
            floor.GetComponent<BoxCollider>().size = new Vector3(100, 1, 100);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Animals/Semari_" + animalName + ".prefab");
            Assert.IsNotNull(prefab);
            GameObject hamster = Object.Instantiate(prefab, Vector3.up * 0.01f, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(hamster, m_scene);
            AnimalMotor motor = hamster.GetComponent<AnimalMotor>();
            Assert.IsNotNull(motor);
            Assert.IsTrue(motor.Initialize(1, (int)animal - 1, animal));
            Assert.IsTrue(motor.Entity.Initialize(102, true));
            motor.Entity.SetSimulation(true);
            // LevelNetSync가 호출하는 internal 단계 전환만 재사용하며 제품 가시성을 넓히지 않는다.
            MethodInfo setPlaying = typeof(AnimalMotor).GetMethod("SetPlaying", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(setPlaying);
            setPlaying.Invoke(motor, new object[] { true });
            Assert.IsTrue(motor.CanAct && motor.Entity.CanSimulate);
            Assert.IsNotNull(hamster.GetComponent<AnimalAnimationPresenter>());
            var driver = hamster.AddComponent<HamsterMotorTestInput>();
            driver.Motor = motor;
            Animator animator = hamster.transform.Find(animalName + "Visual/Model").GetComponent<Animator>();
            Assert.IsFalse(animator.applyRootMotion);
            Assert.AreEqual(AnimatorCullingMode.AlwaysAnimate, animator.cullingMode);
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Assert.IsNotNull(hips);

            float until = Time.time + 1f;
            while (Time.time < until)
            {
                yield return null;
            }
            float idleSpeed = animator.GetFloat("Speed");
            string idleClip = CurrentClip(animator);
            Debug.Log($"[AnimalPlayMode] animal={animalName} Idle Speed={idleSpeed:F6}, clip={idleClip}");
            Assert.That(idleSpeed, Is.EqualTo(0f).Within(0.01f));
            Assert.AreEqual(expectedIdle, idleClip);

            driver.Move = Vector2.up;
            Vector3 startPosition = hamster.transform.position;
            Vector2 minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            Vector2 previous = Vector2.zero;
            float maximumFrameJump = 0f;
            int frames = 0;
            int walkingFrames = 0;
            until = Time.time + 2f;
            while (Time.time < until)
            {
                yield return null;
                Vector3 local = hamster.transform.InverseTransformPoint(hips.position);
                Vector2 horizontal = new Vector2(local.x, local.z);
                minimum = Vector2.Min(minimum, horizontal);
                maximum = Vector2.Max(maximum, horizontal);
                if (frames > 0)
                {
                    maximumFrameJump = Mathf.Max(maximumFrameJump, Vector2.Distance(previous, horizontal));
                }
                previous = horizontal;
                frames++;
                if (CurrentClip(animator) == expectedWalking)
                {
                    walkingFrames++;
                }
            }
            float walkingSpeed = animator.GetFloat("Speed");
            string walkingClip = CurrentClip(animator);
            float horizontalRange = (maximum - minimum).magnitude;
            float distance = Vector3.Distance(startPosition, hamster.transform.position);
            Debug.Log($"[AnimalPlayMode] animal={animalName} input=AnimalMotor.Apply, Speed={walkingSpeed:F6}, clip={walkingClip}, " +
                $"HipsRange={horizontalRange:F6}m, maxFrameJump={maximumFrameJump:F6}m, frames={frames}, " +
                $"walkingFrames={walkingFrames}, rootDistance={distance:F6}m");
            Assert.Greater(frames, 9, "실제 프레임 표본 부족");
            Assert.Greater(walkingFrames, 9, "Walking 실제 재생 표본 부족");
            Assert.Greater(distance, 1f, "입력으로 캐릭터가 전진하지 않음");
            Assert.Greater(walkingSpeed, 0.5f);
            Assert.AreEqual(expectedWalking, walkingClip);
            Assert.Less(horizontalRange, 0.03f, "보행 중 Hips 로컬 수평 범위");
            Assert.Less(maximumFrameJump, 0.02f, "보행 중 Hips 프레임 간 순간이동");

            driver.Move = Vector2.zero;
            driver.Jump = true;
            bool sawJumping = false;
            until = Time.time + 1f;
            while (Time.time < until)
            {
                yield return null;
                if (CurrentClip(animator) == expectedJump)
                {
                    sawJumping = true;
                }
            }
            Debug.Log($"[AnimalPlayMode] animal={animalName} jumpClip={expectedJump} entered={sawJumping}");
            Assert.IsTrue(sawJumping, "점프 입력 후 " + expectedJump + " 미진입");
        }

        /// <summary>[기능]: 현재 레이어의 실제 재생 클립 이름을 읽는다. [작성자]: 윤승종</summary>
        private static string CurrentClip(Animator animator)
        {
            AnimatorClipInfo[] clips = animator.GetCurrentAnimatorClipInfo(0);
            return clips.Length == 0 ? string.Empty : clips[0].clip.name;
        }
        #endregion
    }

    /// <summary>[기능]: LevelNetSync와 같은 FixedUpdate에서 공개 Motor 입력 경로를 호출한다. [작성자]: 윤승종</summary>
    public sealed class HamsterMotorTestInput : MonoBehaviour
    {
        #region 테스트 입력
        public AnimalMotor Motor;
        public Vector2 Move;
        public bool Jump;

        /// <summary>[기능]: 물리 틱마다 연속 이동과 한 번의 점프 입력을 전달한다. [작성자]: 윤승종</summary>
        private void FixedUpdate()
        {
            Motor.Apply(new ProcessedInputStep(0, Move.x, Move.y, 0, 0, Jump, false, false));
            Jump = false;
        }
        #endregion
    }
}
#endif

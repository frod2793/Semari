#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Semari.Adapters.Level;
using Semari.Adapters.P2P.Protocol;
using Semari.Adapters.P2P.Wire;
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

        private static EntityRecord RoundTrip(EntityRecord source)
        {
            var buffer = new byte[EntityRecord.ByteSize]; var writer = new WireWriter(buffer,0,buffer.Length);
            Assert.IsTrue(source.TryWrite(ref writer));
            var reader = new WireReader(buffer); Assert.IsTrue(EntityRecord.TryRead(ref reader,out var record));
            return record;
        }

        [UnityTest]
        public IEnumerator ActionSnapshot_ReplaysOnceOnRemoteAnimal([ValueSource(nameof(Animals))] string animalName)
        {
            m_scene = SceneManager.CreateScene("ActionSnapshotTest");
            var floor = new GameObject("Floor", typeof(BoxCollider));
            floor.transform.position = new Vector3(0, -.5f, 0);
            floor.GetComponent<BoxCollider>().size = new Vector3(100, 1, 100);
            SceneManager.MoveGameObjectToScene(floor, m_scene);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Animals/Semari_" + animalName + ".prefab");
            var host = Object.Instantiate(prefab, new Vector3(5,.01f,0), Quaternion.identity);
            var remote = Object.Instantiate(prefab, new Vector3(0,.01f,0), Quaternion.identity);
            SceneManager.MoveGameObjectToScene(host, m_scene); SceneManager.MoveGameObjectToScene(remote, m_scene);
            Animal animal = (Animal)System.Enum.Parse(typeof(Animal), animalName);
            var motor = host.GetComponent<AnimalMotor>(); var replica = remote.GetComponent<AnimalMotor>();
            Assert.IsTrue(motor.Initialize(1, (int)animal-1, animal)); Assert.IsTrue(replica.Initialize(1, (int)animal-1, animal));
            motor.Entity.Initialize(101,true); replica.Entity.Initialize(101,false); motor.Entity.SetSimulation(true);
            typeof(AnimalMotor).GetMethod("SetPlaying",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(motor,new object[]{true});
            typeof(AnimalMotor).GetMethod("SetPresentationPlaying",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(replica,new object[]{true});
            var animator = remote.GetComponentInChildren<Animator>();
            yield return null; yield return null;
            foreach (var action in new[]{AnimalActionKind.Kick, AnimalActionKind.Punch, AnimalActionKind.Crawl})
            {
                motor.Apply(new ProcessedInputStep(1,0,0,0,0,false,false,false));
                byte held = action == AnimalActionKind.Kick ? (byte)32 : action == AnimalActionKind.Punch ? (byte)64 : (byte)128;
                motor.Apply(new ProcessedInputStep(2,0,0,0,held,false,false,false));
                Assert.AreEqual(action, AnimalActionRules.Kind(motor.Entity.PresentationFlags));
                EntityRecord record = RoundTrip(motor.Entity.Capture());
                replica.Entity.Receive(record,Time.realtimeSinceStartupAsDouble);
                float deadline = Time.realtimeSinceStartup + .5f;
                while (!animator.GetCurrentAnimatorStateInfo(0).IsName(action.ToString()) && Time.realtimeSinceStartup < deadline) { yield return null; }
                Debug.Log($"[ActionSnapshot] animal={animalName} action={action} state={animator.GetCurrentAnimatorStateInfo(0).shortNameHash} crawl={animator.GetBool("Crawl")}");
                Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(action.ToString()), animalName+" "+action);
                float before = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                replica.Entity.Receive(record,Time.realtimeSinceStartupAsDouble);
                yield return null; yield return null;
                Assert.Greater(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, before,"Duplicate snapshot must not restart");
                // E 우선 취소로 다음 원샷까지 기다리지 않고 실제 호스트 종료 경로를 검사한다.
                motor.Apply(new ProcessedInputStep(3,0,0,0,0,false,true,false));
                Assert.AreEqual(AnimalActionKind.None,AnimalActionRules.Kind(motor.Entity.PresentationFlags));
                replica.Entity.Receive(motor.Entity.Capture(),Time.realtimeSinceStartupAsDouble);
                yield return null; yield return null;
            }
        }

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

        /// <summary>[기능]: 비포커스 클라이언트는 물리·입력 없이 보간된 원격 보행·점프를 계속 표시한다. [작성자]: 윤승종</summary>
        [UnityTest]
        public IEnumerator UnfocusedReplica_AnimatesWhileSimulationRemainsStopped([ValueSource(nameof(Animals))] string animalName)
        {
            m_scene = SceneManager.CreateScene("UnfocusedReplicaAnimationTest");
            var floor = new GameObject("TestFloor", typeof(BoxCollider));
            SceneManager.MoveGameObjectToScene(floor, m_scene);
            floor.transform.position = new Vector3(0, -0.5f, 0);
            floor.GetComponent<BoxCollider>().size = new Vector3(100, 1, 100);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Animals/Semari_" + animalName + ".prefab");
            GameObject replica = Object.Instantiate(prefab, Vector3.up * 0.01f, Quaternion.identity);
            SceneManager.MoveGameObjectToScene(replica, m_scene);
            var motor = replica.GetComponent<AnimalMotor>();
            Animal animal = (Animal)System.Enum.Parse(typeof(Animal), animalName);
            Assert.IsTrue(motor.Initialize(1, (int)animal - 1, animal));
            Assert.IsTrue(motor.Entity.Initialize(102, false));
            var syncObject = new GameObject("UnfocusedLevelNetSync");
            SceneManager.MoveGameObjectToScene(syncObject, m_scene);
            var sync = syncObject.AddComponent<LevelNetSync>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(LevelNetSync).GetMethod("OnApplicationFocus", flags).Invoke(sync, new object[] { false });
            typeof(LevelNetSync).GetField("m_isRegistered", flags).SetValue(sync, true);
            typeof(LevelNetSync).GetField("m_entityCount", flags).SetValue(sync, 1);
            ((NetEntity[])typeof(LevelNetSync).GetField("m_entities", flags).GetValue(sync))[0] = motor.Entity;
            ((AnimalMotor[])typeof(LevelNetSync).GetField("m_motors", flags).GetValue(sync))[0] = motor;
            MethodInfo setPlaying = typeof(LevelNetSync).GetMethod("SetPlaying", flags);
            setPlaying.Invoke(sync, new object[] { true });
            Animator animator = replica.transform.Find(animalName + "Visual/Model").GetComponent<Animator>();
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.IsTrue(motor.IsPlaying, "포커스와 무관한 레벨 재생 단계");
            Assert.IsFalse(motor.CanAct);
            Assert.IsFalse(motor.Entity.CanSimulate);
            Assert.AreEqual(1f, animator.speed, "비포커스 원격 표현은 정지하면 안 됨");

            string walking = animal == Animal.Hamster ? "Walking_Hamster" : "Walking";
            string jumping = animal == Animal.Hamster ? "Jumping_Hamster" : "JumpStart";
            float speed = ((AnimalProfile)typeof(AnimalMotor).GetField("m_profile", flags).GetValue(motor)).MoveSpeed;
            float started = Time.time;
            int walkingFrames = 0;
            float speedSum = 0; int speedSamples = 0;
            while (Time.time - started < 1.5f)
            {
                float z = (Time.time - started) * speed;
                EntityRecord record = EntityRecord.CreateFromFloats(102, 0, 0, 0.01f, z, 0, 0, 0, 1, 0, 0, speed);
                motor.Entity.Receive(record, Time.realtimeSinceStartupAsDouble);
                motor.Entity.Render(Time.realtimeSinceStartupAsDouble);
                yield return null;
                if (CurrentClip(animator) == walking) { walkingFrames++; }
                if (Time.time - started >= 1f) { speedSum += animator.GetFloat("Speed"); speedSamples++; }
            }
            Assert.Greater(walkingFrames, 9, "보간 복제본의 Walking 실제 재생 표본 부족");
            Debug.Log($"[ReplicaSpeed] animal={animalName} mean={speedSum / System.Math.Max(1, speedSamples)} final={animator.GetFloat("Speed")} samples={speedSamples}");
            // 보간 갱신 간격에 걸린 마지막 한 프레임 대신 정상 보행 구간을 검증한다.
            Assert.Greater(speedSamples, 9, "정상 보행 속도 표본 부족");
            Assert.Greater(speedSum / speedSamples, 0.5f, "마지막 0.5초 보행 속도 평균");
            float takeoff = Time.time;
            float endZ = replica.transform.position.z;
            bool sawJumping = false;
            while (Time.time - takeoff < 1.2f)
            {
                float progress = Mathf.Clamp01((Time.time - takeoff) / 0.7f);
                float y = 0.01f + Mathf.Sin(progress * Mathf.PI);
                EntityRecord record = EntityRecord.CreateFromFloats(102, 0, 0, y, endZ, 0, 0, 0, 1, 0, 0, 0);
                motor.Entity.Receive(record, Time.realtimeSinceStartupAsDouble);
                motor.Entity.Render(Time.realtimeSinceStartupAsDouble);
                yield return null;
                sawJumping |= CurrentClip(animator) == jumping;
            }
            Assert.IsTrue(sawJumping, "원격 점프 스냅샷의 점프 클립 미진입");
            Assert.IsTrue(animator.GetBool("Grounded"), "착지 스냅샷 뒤 접지 복귀");
            Assert.IsFalse(motor.CanAct);
            Assert.IsFalse(motor.Entity.CanSimulate);
            typeof(LevelNetSync).GetField("m_isHostPaused", flags).SetValue(sync, true);
            setPlaying.Invoke(sync, new object[] { true });
            yield return null;
            yield return null;
            Assert.AreEqual(0f, animator.speed, "호스트 일시정지는 표현도 정지");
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

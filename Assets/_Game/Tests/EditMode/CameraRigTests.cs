using NUnit.Framework;
using System.Reflection;
using Semari.Adapters.Level;
using UnityEngine;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: CameraRig의 동물별 눈높이·3인칭 거리, 시점별 FOV, 벽 충돌 거리 클램프를 사양서 v0.1 수치로 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class CameraRigTests
    {
        /// <summary>[기능]: 눈높이보다 낮은 실제 Level01 경계벽도 카메라를 안쪽으로 당기며 바닥은 무시한다. [작성자]: 윤승종</summary>
        [Test]
        public void LowRimOcclusion_ShrinksThirdPersonDistanceWithoutTreatingFloorAsWall()
        {
            var target = new GameObject("CameraTarget");
            var cameraObject = new GameObject("TestCamera", typeof(Camera), typeof(LocalFollowCamera));
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var rim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                floor.transform.position = new Vector3(100, -0.25f, 100);
                floor.transform.localScale = new Vector3(12, 0.5f, 18);
                target.transform.position = new Vector3(100, 0, 100);
                rim.transform.position = new Vector3(100, 0.25f, 98.5f);
                rim.transform.localScale = new Vector3(12, 0.5f, 0.3f);
                var follow = cameraObject.GetComponent<LocalFollowCamera>();
                follow.Bind(target.transform, null, Animal.Dog);
                follow.SetMode(Semari.Core.Ports.CameraMode.ThirdPerson);
                Physics.SyncTransforms();
                var late = typeof(LocalFollowCamera).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
                late.Invoke(follow, null);
                Assert.Greater(cameraObject.transform.position.z, 98.65f, "뒤 경계벽 앞에서 카메라 거리를 축소해야 함");
                rim.SetActive(false); Physics.SyncTransforms(); late.Invoke(follow, null);
                Assert.AreEqual(100 - CameraRig.ThirdPersonDistance(Animal.Dog), cameraObject.transform.position.z, 0.001f, "평평한 바닥은 자유 거리를 제한하지 않음");
            }
            finally
            {
                Object.DestroyImmediate(cameraObject); Object.DestroyImmediate(target);
                Object.DestroyImmediate(rim); Object.DestroyImmediate(floor);
            }
        }

        /// <summary>
        /// [기능]: 동물 3종의 1인칭 눈높이와 3인칭 거리가 사양 표와 같은지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(Animal.Dog, 0.84f, 3.20f)]
        [TestCase(Animal.Cat, 0.59f, 2.80f)]
        [TestCase(Animal.Hamster, 0.25f, 1.90f)]
        public void EyeHeightAndDistance_MatchSpec(Animal animal, float eye, float distance)
        {
            Assert.AreEqual(eye, CameraRig.EyeHeight(animal), 1e-5f);
            Assert.AreEqual(distance, CameraRig.ThirdPersonDistance(animal), 1e-5f);
        }

        /// <summary>
        /// [기능]: 1인칭 60°, 3인칭 55°인지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void VerticalFov_FirstAndThirdPerson()
        {
            Assert.AreEqual(60f, CameraRig.VerticalFov(true));
            Assert.AreEqual(55f, CameraRig.VerticalFov(false));
        }

        /// <summary>
        /// [기능]: 막힘 없음은 원거리, 1.0에서 막히면 1.0 − margin, 결과가 0 미만이 되지 않는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ClampDistance_NoHitHitAndNonNegative()
        {
            Assert.AreEqual(3.2f, CameraRig.ClampDistance(3.2f, -1f, 0.1f), 1e-5f);
            Assert.AreEqual(0.9f, CameraRig.ClampDistance(3.2f, 1.0f, 0.1f), 1e-5f);
            Assert.AreEqual(0f, CameraRig.ClampDistance(3.2f, 0.05f, 0.1f));
        }

        /// <summary>
        /// [기능]: 벽 검사 반지름이 강아지·고양이 0.2, 햄스터는 통로 반폭 0.20 미만(약 0.10)인지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CollisionRadius_HamsterFitsPassage()
        {
            Assert.AreEqual(0.2f, CameraRig.CollisionRadius(Animal.Dog), 1e-5f);
            Assert.AreEqual(0.2f, CameraRig.CollisionRadius(Animal.Cat), 1e-5f);
            Assert.Less(CameraRig.CollisionRadius(Animal.Hamster), 0.20f);
            Assert.AreEqual(0.1035f, CameraRig.CollisionRadius(Animal.Hamster), 1e-4f);
        }

        /// <summary>
        /// [기능]: 카메라 거리가 캡슐 반지름 + 0.1 미만이면 몸을 숨기고 그 이상이면 보이는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ShouldHideBody_Boundary()
        {
            Assert.IsTrue(CameraRig.ShouldHideBody(0.34f, 0.245f));
            Assert.IsFalse(CameraRig.ShouldHideBody(0.35f, 0.245f));
            Assert.IsTrue(CameraRig.ShouldHideBody(0f, 0.115f));
        }

        /// <summary>
        /// [기능]: near clip이 가장 얇은 햄스터 캡슐 반지름보다 작은지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void NearClip_SmallerThanHamsterRadius()
        {
            Assert.Less(CameraRig.NearClip, CameraRig.CapsuleRadius(Animal.Hamster));
        }
    }
}

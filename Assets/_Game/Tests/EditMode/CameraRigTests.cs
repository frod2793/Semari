using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: CameraRig의 동물별 눈높이·3인칭 거리, 시점별 FOV, 벽 충돌 거리 클램프를 사양서 v0.1 수치로 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class CameraRigTests
    {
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
    }
}

using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: LookRules의 yaw 감김·pitch 클램프·감도·커서 잠금 조건·1인칭 몸 방향을 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LookRulesTests
    {
        /// <summary>
        /// [기능]: yaw가 양·음 방향 모두 0 이상 360 미만으로 감기는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ApplyYaw_WrapsBothDirections()
        {
            Assert.AreEqual(10f, LookRules.ApplyYaw(350f, 200f, 0.1f), 1e-4f);
            Assert.AreEqual(350f, LookRules.ApplyYaw(10f, -200f, 0.1f), 1e-4f);
            Assert.AreEqual(0f, LookRules.ApplyYaw(0f, 3600f, 0.1f), 1e-4f);
        }

        /// <summary>
        /// [기능]: pitch가 ±80°로 클램프되고 마우스 위(+y)가 위쪽(음수 pitch)인지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ApplyPitch_ClampsAndInverts()
        {
            Assert.AreEqual(-80f, LookRules.ApplyPitch(0f, 10000f, 0.1f), 1e-4f);
            Assert.AreEqual(80f, LookRules.ApplyPitch(0f, -10000f, 0.1f), 1e-4f);
            Assert.AreEqual(-5f, LookRules.ApplyPitch(0f, 50f, 0.1f), 1e-4f);
        }

        /// <summary>
        /// [기능]: 감도가 이동량에 그대로 곱해지는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Sensitivity_ScalesDelta()
        {
            Assert.AreEqual(20f, LookRules.ApplyYaw(0f, 100f, 0.2f), 1e-4f);
            Assert.AreEqual(10f, LookRules.ApplyYaw(0f, 100f, LookRules.DefaultSensitivity), 1e-4f);
        }

        /// <summary>
        /// [기능]: 네 조건이 모두 맞을 때만 잠그고 하나라도 어긋나면 풀리는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(true, true, false, true, true)]
        [TestCase(false, true, false, true, false)]
        [TestCase(true, false, false, true, false)]
        [TestCase(true, true, true, true, false)]
        [TestCase(true, true, false, false, false)]
        public void ShouldCapture_AllConditions(bool requested, bool playing, bool suspended, bool focused, bool expected)
        {
            Assert.AreEqual(expected, LookRules.ShouldCapture(requested, playing, suspended, focused));
        }

        /// <summary>
        /// [기능]: FaceLook 비트면 정지 중에도 시선 yaw, 비트 없이 정지면 회전 없음, 비트 없이 이동이면 이동 yaw인지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryBodyYaw_FirstPersonFollowsLook()
        {
            Assert.IsTrue(LookRules.TryBodyYaw(LookRules.FaceLookBit, false, 90f, 0f, out float yaw)); Assert.AreEqual(90f, yaw);
            Assert.IsTrue(LookRules.TryBodyYaw(LookRules.FaceLookBit, true, 90f, 180f, out yaw)); Assert.AreEqual(90f, yaw);
            Assert.IsFalse(LookRules.TryBodyYaw(0, false, 90f, 0f, out _));
            Assert.IsTrue(LookRules.TryBodyYaw(0, true, 90f, 180f, out yaw)); Assert.AreEqual(180f, yaw);
        }
    }
}

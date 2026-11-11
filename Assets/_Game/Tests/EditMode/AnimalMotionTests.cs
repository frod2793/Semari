using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: AnimalMotion의 이륙 속도·가감속·버퍼/유예·경사·턱 경계값을 사양서 v0.1 수치로 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class AnimalMotionTests
    {
        private const float Gravity = AnimalMotion.Gravity;
        private const float Step = 0.02f;

        /// <summary>
        /// [기능]: 연속식(dt=0) 이륙 속도가 사양 표의 4개 값(강아지·고양이·햄스터·햄스터 태운 고양이)과 같은지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(0.52f, 4.33f)]
        [TestCase(1.35f, 6.97f)]
        [TestCase(0.65f, 4.84f)]
        [TestCase(1.15f, 6.43f)]
        public void JumpVelocity_Continuous_MatchesSpecTable(float height, float expected)
        {
            Assert.AreEqual(expected, AnimalMotion.JumpVelocity(Gravity, height, 0), 0.01f);
        }

        /// <summary>
        /// [기능]: 보정 이륙 속도로 0.02초 반암시적 적분을 돌리면 실제 최고점이 목표 높이 ±0.02 안인지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(0.52f)]
        [TestCase(1.35f)]
        [TestCase(0.65f)]
        [TestCase(1.15f)]
        public void JumpVelocity_FixedStep_ReachesTargetApex(float height)
        {
            float v = AnimalMotion.JumpVelocity(Gravity, height, Step), y = 0, apex = 0;
            for (int i = 0; i < 200 && v > -10; i++) { v -= Gravity * Step; y += v * Step; if (y > apex) { apex = y; } }
            Assert.AreEqual(height, apex, 0.02f);
        }

        /// <summary>
        /// [기능]: 강아지 기준 0에서 3.6까지 가속 15로 0.24초(12스텝)에 도달하고 목표를 넘지 않는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Approach_DogReachesMaxSpeedIn12Steps_WithoutOvershoot()
        {
            float v = 0;
            for (int i = 0; i < 11; i++) { v = AnimalMotion.Approach(v, 3.6f, 15 * Step); Assert.Less(v, 3.6f); }
            v = AnimalMotion.Approach(v, 3.6f, 15 * Step);
            Assert.AreEqual(3.6f, v, 1e-4f);
            for (int i = 0; i < 5; i++) { v = AnimalMotion.Approach(v, 3.6f, 15 * Step); Assert.LessOrEqual(v, 3.6f); }
        }

        /// <summary>
        /// [기능]: 감속도 같은 Approach로 0에 정확히 멈추고 음수로 넘어가지 않는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Approach_DecelStopsAtZero()
        {
            float v = 3.6f;
            for (int i = 0; i < 20; i++) { v = AnimalMotion.Approach(v, 0, 20 * Step); }
            Assert.AreEqual(0, v);
        }

        /// <summary>
        /// [기능]: 접지 0.11초 전 입력은 점프하고 0.13초 전 입력은 버려지는지 검증(0.01초 스텝).
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(11, true)]
        [TestCase(13, false)]
        public void JumpTimers_Buffer_Boundary(int stepsBeforeLanding, bool expected)
        {
            var timers = new AnimalMotion.JumpTimers();
            Assert.IsFalse(timers.Tick(true, false, 0.01f));
            for (int i = 1; i < stepsBeforeLanding; i++) { Assert.IsFalse(timers.Tick(false, false, 0.01f)); }
            Assert.AreEqual(expected, timers.Tick(false, true, 0.01f));
        }

        /// <summary>
        /// [기능]: 발판 이탈 0.09초 후 입력은 점프하고 0.11초 후 입력은 거절되는지 검증(0.01초 스텝).
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(9, true)]
        [TestCase(11, false)]
        public void JumpTimers_Coyote_Boundary(int stepsAfterLeaving, bool expected)
        {
            var timers = new AnimalMotion.JumpTimers();
            Assert.IsFalse(timers.Tick(false, true, 0.01f));
            for (int i = 1; i < stepsAfterLeaving; i++) { Assert.IsFalse(timers.Tick(false, false, 0.01f)); }
            Assert.AreEqual(expected, timers.Tick(true, false, 0.01f));
        }

        /// <summary>
        /// [기능]: 한 번 누름에 점프는 한 번이며 버퍼·유예가 소모되는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void JumpTimers_OnePressOneJump()
        {
            var timers = new AnimalMotion.JumpTimers();
            Assert.IsTrue(timers.Tick(true, true, Step));
            // 같은 누름이 버퍼에 남아 다시 점프하지 않아야 한다(접지·이탈·재접지 모두).
            Assert.IsFalse(timers.Tick(false, true, Step));
            Assert.IsFalse(timers.Tick(false, false, Step));
            Assert.IsFalse(timers.Tick(false, true, Step));
        }

        /// <summary>
        /// [기능]: 39°·40° 경사는 보행 가능, 41°는 불가인지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(39f, true)]
        [TestCase(40f, true)]
        [TestCase(41f, false)]
        public void IsWalkable_FortyDegreeBoundary(float slope, bool expected)
        {
            float normalY = (float)System.Math.Cos(slope * System.Math.PI / 180.0);
            Assert.AreEqual(expected, AnimalMotion.IsWalkable(normalY, AnimalMotion.MaxSlopeDegrees));
        }

        /// <summary>
        /// [기능]: 햄스터 턱 0.12 m는 오르고 0.13 m와 0은 오르지 않는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(0.12f, true)]
        [TestCase(0.13f, false)]
        [TestCase(0f, false)]
        public void CanStepUp_HamsterBoundary(float rise, bool expected)
        {
            Assert.AreEqual(expected, AnimalMotion.CanStepUp(rise, 0.12f));
        }
    }
}

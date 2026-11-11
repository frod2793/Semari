using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: PressureRules의 발판 임계값과 유리 파손 타이머를 사양서 v0.1 수치로 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class PressureRulesTests
    {
        private const float Step = 0.01f;

        /// <summary>
        /// [기능]: 일반 발판 2.49 미작동 / 2.5 작동, 무거운 발판 5.49 / 5.5 경계를 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void IsPlateActive_Boundaries()
        {
            Assert.IsFalse(PressureRules.IsPlateActive(2.49f, PressureRules.NormalPlateThreshold));
            Assert.IsTrue(PressureRules.IsPlateActive(2.5f, PressureRules.NormalPlateThreshold));
            Assert.IsFalse(PressureRules.IsPlateActive(5.49f, PressureRules.HeavyPlateThreshold));
            Assert.IsTrue(PressureRules.IsPlateActive(5.5f, PressureRules.HeavyPlateThreshold));
        }

        /// <summary>
        /// [기능]: 고양이 3.0은 일반만, 강아지 6.0은 둘 다, 고양이 + 햄스터 3.8은 무거운 발판·유리 미달인지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void AnimalLoads_AgainstThresholds()
        {
            AnimalTraits cat = AnimalCatalog.Get(Animal.Cat), dog = AnimalCatalog.Get(Animal.Dog), hamster = AnimalCatalog.Get(Animal.Hamster);
            float catLoad = LoadRules.CarriedLoad(cat, false, default);
            float dogLoad = LoadRules.CarriedLoad(dog, false, default);
            float loaded = LoadRules.CarriedLoad(cat, true, hamster);
            Assert.IsTrue(PressureRules.IsPlateActive(catLoad, PressureRules.NormalPlateThreshold));
            Assert.IsFalse(PressureRules.IsPlateActive(catLoad, PressureRules.HeavyPlateThreshold));
            Assert.IsTrue(PressureRules.IsPlateActive(dogLoad, PressureRules.NormalPlateThreshold));
            Assert.IsTrue(PressureRules.IsPlateActive(dogLoad, PressureRules.HeavyPlateThreshold));
            Assert.IsFalse(PressureRules.IsPlateActive(loaded, PressureRules.HeavyPlateThreshold));
            Assert.IsFalse(loaded >= PressureRules.GlassBreakThreshold);
        }

        /// <summary>
        /// [기능]: 파손 하중 0.14초는 미파손, 0.15초는 파손인지 검증(0.01초 스텝).
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(14, false)]
        [TestCase(15, true)]
        public void GlassTimer_BreakBoundary(int steps, bool expected)
        {
            var timer = new PressureRules.GlassTimer();
            bool broken = false;
            for (int i = 0; i < steps; i++) { broken = timer.Tick(6.0f, Step); }
            Assert.AreEqual(expected, broken);
        }

        /// <summary>
        /// [기능]: 0.10초 뒤 이탈하고 재진입하면 0부터 다시 재는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void GlassTimer_ResetsWhenLoadLeaves()
        {
            var timer = new PressureRules.GlassTimer();
            for (int i = 0; i < 10; i++) { timer.Tick(6.0f, Step); }
            Assert.IsFalse(timer.Tick(0, Step));
            for (int i = 0; i < 14; i++) { Assert.IsFalse(timer.Tick(6.0f, Step)); }
            Assert.IsTrue(timer.Tick(6.0f, Step));
        }

        /// <summary>
        /// [기능]: 파손 뒤 하중이 빠져도 파손이 유지되는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void GlassTimer_StaysBrokenAfterLoadLeaves()
        {
            var timer = new PressureRules.GlassTimer();
            for (int i = 0; i < 15; i++) { timer.Tick(6.0f, Step); }
            Assert.IsTrue(timer.Tick(0, Step));
            Assert.IsTrue(timer.IsBroken);
        }
    }
}

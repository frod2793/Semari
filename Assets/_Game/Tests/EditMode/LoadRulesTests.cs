using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: LoadRules의 MU 밀기 판정·운반 하중·볼 수납 폭을 사양서 v0.1 수치로 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LoadRulesTests
    {
        /// <summary>
        /// [기능]: 밀기 3 × 3 조합이 강아지 = 전부, 고양이 = 중·소, 햄스터 = 소인지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(Animal.Dog, BoxSize.Small, true)]
        [TestCase(Animal.Dog, BoxSize.Medium, true)]
        [TestCase(Animal.Dog, BoxSize.Large, true)]
        [TestCase(Animal.Cat, BoxSize.Small, true)]
        [TestCase(Animal.Cat, BoxSize.Medium, true)]
        [TestCase(Animal.Cat, BoxSize.Large, false)]
        [TestCase(Animal.Hamster, BoxSize.Small, true)]
        [TestCase(Animal.Hamster, BoxSize.Medium, false)]
        [TestCase(Animal.Hamster, BoxSize.Large, false)]
        public void CanPush_ThreeByThree(Animal animal, BoxSize size, bool expected)
        {
            Assert.AreEqual(expected, LoadRules.CanPush(AnimalCatalog.Get(animal).PushLimit, LoadRules.BoxMass(size)));
        }

        /// <summary>
        /// [기능]: 경계값 8.0 ≥ 8.0 참, 4.0 ≥ 3.5 참, 1.5 ≥ 3.5 거짓, 미정의 상자 크기 거짓인지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CanPush_Boundaries()
        {
            Assert.IsTrue(LoadRules.CanPush(8.0f, 8.0f));
            Assert.IsTrue(LoadRules.CanPush(4.0f, 3.5f));
            Assert.IsFalse(LoadRules.CanPush(1.5f, 3.5f));
            Assert.IsFalse(LoadRules.CanPush(8.0f, LoadRules.BoxMass((BoxSize)99)));
        }

        /// <summary>
        /// [기능]: 고양이 + 탑승 햄스터 = 3.8 MU, 강아지 단독 = 6.0 MU인지 검증(적용 기본값 Q8).
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void CarriedLoad_CatWithHamsterAndDogAlone()
        {
            AnimalTraits hamster = AnimalCatalog.Get(Animal.Hamster);
            Assert.AreEqual(3.8f, LoadRules.CarriedLoad(AnimalCatalog.Get(Animal.Cat), true, hamster), 1e-5f);
            Assert.AreEqual(6.0f, LoadRules.CarriedLoad(AnimalCatalog.Get(Animal.Dog), false, default), 1e-5f);
        }

        /// <summary>
        /// [기능]: 볼 수납 폭 0.22 m는 들어가고 0.23 m는 들어가지 않는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void FitsPouch_Boundary()
        {
            Assert.IsTrue(LoadRules.FitsPouch(0.22f));
            Assert.IsFalse(LoadRules.FitsPouch(0.23f));
        }
    }
}

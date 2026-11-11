using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: AnimalCatalog 동물별 상대 능력 등급(무게·밀기·좁은 통로·탑승) 조회 및 미정의 열거형 거절 단위 테스트.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class AnimalCatalogTests
    {
        /// <summary>
        /// [기능]: 햄스터가 상대 무게/밀기 1등급이고 좁은 통로 진입·탑승(CanRide)만 가능한지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Get_Hamster_ReturnsTier1_AndNarrowGapAndRideTrue()
        {
            bool found = AnimalCatalog.TryGet(Animal.Hamster, out AnimalTraits traits);

            Assert.IsTrue(found);
            Assert.AreEqual(Animal.Hamster, traits.Animal);
            Assert.AreEqual(1, traits.WeightTier);
            Assert.AreEqual(1, traits.PushTier);
            Assert.IsTrue(traits.CanEnterNarrowGap);
            Assert.IsFalse(traits.CanCarryRider);
            Assert.IsTrue(traits.CanRide);
            Assert.AreEqual(traits, AnimalCatalog.Get(Animal.Hamster));
        }

        /// <summary>
        /// [기능]: 고양이가 상대 무게/밀기 2등급이고 태우기(CanCarryRider)만 가능한지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Get_Cat_ReturnsTier2_AndCarryRiderTrue()
        {
            bool found = AnimalCatalog.TryGet(Animal.Cat, out AnimalTraits traits);

            Assert.IsTrue(found);
            Assert.AreEqual(Animal.Cat, traits.Animal);
            Assert.AreEqual(2, traits.WeightTier);
            Assert.AreEqual(2, traits.PushTier);
            Assert.IsFalse(traits.CanEnterNarrowGap);
            Assert.IsTrue(traits.CanCarryRider);
            Assert.IsFalse(traits.CanRide);
            Assert.AreEqual(traits, AnimalCatalog.Get(Animal.Cat));
        }

        /// <summary>
        /// [기능]: 강아지가 상대 무게/밀기 3등급이고 태우기(CanCarryRider)만 가능한지 검증(사양서 v0.1 7쪽).
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Get_Dog_ReturnsTier3_AndCarryRiderTrue()
        {
            bool found = AnimalCatalog.TryGet(Animal.Dog, out AnimalTraits traits);

            Assert.IsTrue(found);
            Assert.AreEqual(Animal.Dog, traits.Animal);
            Assert.AreEqual(3, traits.WeightTier);
            Assert.AreEqual(3, traits.PushTier);
            Assert.IsFalse(traits.CanEnterNarrowGap);
            Assert.IsTrue(traits.CanCarryRider);
            Assert.IsFalse(traits.CanRide);
            Assert.AreEqual(traits, AnimalCatalog.Get(Animal.Dog));
        }

        /// <summary>
        /// [기능]: 동물별 퍼즐 질량(MU)과 밀기 상한이 사양서 v0.1 값(6.0/3.0/0.8, 8.0/4.0/1.5)인지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(Animal.Dog, 6.0f, 8.0f)]
        [TestCase(Animal.Cat, 3.0f, 4.0f)]
        [TestCase(Animal.Hamster, 0.8f, 1.5f)]
        public void Get_PuzzleMassAndPushLimit_MatchSpec(Animal animal, float mass, float pushLimit)
        {
            AnimalTraits traits = AnimalCatalog.Get(animal);
            Assert.AreEqual(mass, traits.PuzzleMass, 1e-5f);
            Assert.AreEqual(pushLimit, traits.PushLimit, 1e-5f);
        }

        /// <summary>
        /// [기능]: 3종 동물의 상대 무게 및 밀기 등급 순서(Hamster < Cat < Dog) 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Get_RelativeTierOrdering_IsHamsterLessThanCatLessThanDog()
        {
            AnimalTraits hamster = AnimalCatalog.Get(Animal.Hamster);
            AnimalTraits cat = AnimalCatalog.Get(Animal.Cat);
            AnimalTraits dog = AnimalCatalog.Get(Animal.Dog);

            Assert.Less(hamster.WeightTier, cat.WeightTier);
            Assert.Less(cat.WeightTier, dog.WeightTier);
            Assert.Less(hamster.PushTier, cat.PushTier);
            Assert.Less(cat.PushTier, dog.PushTier);
        }

        /// <summary>
        /// [기능]: Animal.None 및 미정의 열거형 값 조회 시 TryGet=false 및 default(AnimalTraits) 반환 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void Get_NoneOrUnknownAnimal_ReturnsDefaultAndTryGetFalse()
        {
            Assert.IsFalse(AnimalCatalog.TryGet(Animal.None, out AnimalTraits noneTraits));
            Assert.AreEqual(Animal.None, noneTraits.Animal);
            Assert.AreEqual(0, noneTraits.WeightTier);
            Assert.AreEqual(0, noneTraits.PushTier);

            Assert.IsFalse(AnimalCatalog.TryGet((Animal)99, out AnimalTraits unknownTraits));
            Assert.AreEqual(default(AnimalTraits), unknownTraits);
            Assert.AreEqual(default(AnimalTraits), AnimalCatalog.Get((Animal)255));
        }
    }
}

using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: NightVisionRules의 12 m 판독 경계·관찰대·동물 조건과 안내판 도형 순환을 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class NightVisionRulesTests
    {
        /// <summary>
        /// [기능]: 12.0 m 참 / 12.1 m 거짓, 관찰대 밖 거짓, 강아지·햄스터 거짓인지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(Animal.Cat, true, 12.0f, true)]
        [TestCase(Animal.Cat, true, 12.1f, false)]
        [TestCase(Animal.Cat, false, 5f, false)]
        [TestCase(Animal.Dog, true, 5f, false)]
        [TestCase(Animal.Hamster, true, 5f, false)]
        public void CanReadMark_Conditions(Animal animal, bool onLookout, float distance, bool expected)
        {
            Assert.AreEqual(expected, NightVisionRules.CanReadMark(animal, onLookout, distance));
        }

        /// <summary>
        /// [기능]: 고양이만 안내판을 정하고 도형이 0 → 1 → 2 → 3 → 1로 순환하는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void SignShape_CatOnlyAndCycles()
        {
            Assert.IsTrue(NightVisionRules.CanSetSign(Animal.Cat));
            Assert.IsFalse(NightVisionRules.CanSetSign(Animal.Dog));
            Assert.IsFalse(NightVisionRules.CanSetSign(Animal.Hamster));
            Assert.AreEqual(1, NightVisionRules.NextSignShape(0));
            Assert.AreEqual(2, NightVisionRules.NextSignShape(1));
            Assert.AreEqual(3, NightVisionRules.NextSignShape(2));
            Assert.AreEqual(1, NightVisionRules.NextSignShape(3));
            Assert.IsTrue(NightVisionRules.SignShapeCount < (1 << NightVisionRules.SignBits));
        }
    }
}

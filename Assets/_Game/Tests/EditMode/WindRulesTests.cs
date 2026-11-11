using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: WindRules가 햄스터만 노출 6.20 / 차폐 0.80 m/s로 밀고 강아지·고양이는 밀지 않는지 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class WindRulesTests
    {
        /// <summary>
        /// [기능]: 동물·차폐 조합별 바람 속도를 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(Animal.Hamster, false, 6.20f)]
        [TestCase(Animal.Hamster, true, 0.80f)]
        [TestCase(Animal.Dog, false, 0f)]
        [TestCase(Animal.Cat, false, 0f)]
        public void PushSpeed_HamsterOnly(Animal animal, bool shielded, float expected)
        {
            Assert.AreEqual(expected, WindRules.PushSpeed(animal, shielded), 1e-5f);
        }
    }
}

using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: SeesawRules 발사 3조건과 5.5 MU 경계, 최고점 2.30 m를 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SeesawRulesTests
    {
        /// <summary>
        /// [기능]: 세 조건 중 하나라도 빠지면 거짓, 5.49 거짓 / 5.5 참인지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(true, true, 5.5f, true)]
        [TestCase(false, true, 6.0f, false)]
        [TestCase(true, false, 6.0f, false)]
        [TestCase(true, true, 5.49f, false)]
        public void CanLaunch_RequiresAllThree(bool pin, bool seat, float load, bool expected)
        {
            Assert.AreEqual(expected, SeesawRules.CanLaunch(pin, seat, load));
        }

        /// <summary>
        /// [기능]: 발사 최고점이 2.30 m인지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void LaunchApex_Is230() { Assert.AreEqual(2.30f, SeesawRules.LaunchApex, 1e-5f); }
    }
}

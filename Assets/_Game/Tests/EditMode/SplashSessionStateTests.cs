using GW_Devpirot.UI;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 실행 세션의 스플래시 최초 1회 재생 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class SplashSessionStateTests
    {
        /// <summary>
        /// [기능]: 첫 요청만 재생을 허용하고 이후 요청은 거부하는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void TryBeginSplash_AllowsOnlyFirstRequest()
        {
            SplashSessionState state = new();

            Assert.IsTrue(state.TryBeginSplash());
            Assert.IsFalse(state.TryBeginSplash());
            Assert.IsFalse(state.TryBeginSplash());
        }
    }
}

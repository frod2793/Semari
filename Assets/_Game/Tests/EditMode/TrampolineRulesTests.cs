using NUnit.Framework;
using Semari.Core.Domain;

namespace Semari.Tests.EditMode
{
    /// <summary>
    /// [기능]: TrampolineRules의 0.30초 보류 창, 팀/일반 반동 선택, 반동 높이를 사양서 v0.1 수치로 검증한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class TrampolineRulesTests
    {
        private const float Step = 0.01f;

        /// <summary>
        /// [기능]: 첫 착지 후 thirdAtSteps 스텝에 세 번째가 착지할 때 반동 시점과 종류를 돌려준다.
        /// [작성자]: 윤승종
        /// </summary>
        private static bool RunUntilFire(int thirdAtSteps, out int fireStep, out bool isTeam, out int mask)
        {
            var state = new TrampolineRules.TrampolineState();
            for (int i = 0; i <= 40; i++)
            {
                int landed = i == 0 ? 0b001 : i == 1 ? 0b010 : i == thirdAtSteps ? 0b100 : 0;
                if (state.Tick(landed, Step, out isTeam, out mask)) { fireStep = i; return true; }
            }
            fireStep = -1; isTeam = false; mask = 0; return false;
        }

        /// <summary>
        /// [기능]: 세 번째가 첫 착지 0.29초 후 착지하면 즉시 팀 반동인지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ThirdAt029_FiresTeamImmediately()
        {
            Assert.IsTrue(RunUntilFire(29, out int step, out bool isTeam, out int mask));
            Assert.AreEqual(29, step); Assert.IsTrue(isTeam); Assert.AreEqual(0b111, mask);
        }

        /// <summary>
        /// [기능]: 세 번째가 0.31초에 착지하면 0.30초에 먼저 일반 반동(두 명)이 나가는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void ThirdAt031_NormalBounceAt030ForFirstTwo()
        {
            Assert.IsTrue(RunUntilFire(31, out int step, out bool isTeam, out int mask));
            Assert.AreEqual(30, step); Assert.IsFalse(isTeam); Assert.AreEqual(0b011, mask);
        }

        /// <summary>
        /// [기능]: 한 명만 착지하면 0.30초에 일반 반동이 한 번 나가고 이후 착지 없이는 다시 발사하지 않는지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [Test]
        public void SingleLanding_NormalOnceThenQuiet()
        {
            var state = new TrampolineRules.TrampolineState();
            int fires = 0, fireStep = -1;
            for (int i = 0; i <= 80; i++)
            {
                if (state.Tick(i == 0 ? 0b100 : 0, Step, out bool isTeam, out int mask)) { fires++; fireStep = i; Assert.IsFalse(isTeam); Assert.AreEqual(0b100, mask); }
            }
            Assert.AreEqual(1, fires); Assert.AreEqual(30, fireStep);
        }

        /// <summary>
        /// [기능]: 팀·일반 반동 높이 6개가 사양 표와 같은지 검증.
        /// [작성자]: 윤승종
        /// </summary>
        [TestCase(Animal.Dog, 2.45f, 1.25f)]
        [TestCase(Animal.Cat, 3.10f, 1.65f)]
        [TestCase(Animal.Hamster, 2.35f, 1.30f)]
        public void BounceHeights_MatchSpec(Animal animal, float team, float normal)
        {
            Assert.AreEqual(team, TrampolineRules.TeamBounce(animal), 1e-5f);
            Assert.AreEqual(normal, TrampolineRules.NormalBounce(animal), 1e-5f);
        }
    }
}

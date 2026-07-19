using System;
using System.Linq;
using GW_Devpirot.Data;
using GW_Devpirot.Systems;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 라운드 핵심 단서의 결정적 분배 계약을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class RoundClueDistributorTests
    {
        [Test]
        public void Distribute_ThreePlayers_GivesOneUniqueCoreClueEach()
        {
            var result = RoundClueDistributor.Distribute(new[] { 9, 2, 5 }, CreateCoreClues());

            CollectionAssert.AreEquivalent(new[] { 2, 5, 9 }, result.Keys);
            Assert.That(result.Values.All(clues => clues.Count == 1), Is.True);
            Assert.That(result.Values.SelectMany(clues => clues).Select(clue => clue.Kind).Distinct().Count(), Is.EqualTo(3));
        }

        [Test]
        public void Distribute_TwoPlayers_AssignsTwoAndOneWithoutDroppingClues()
        {
            var result = RoundClueDistributor.Distribute(new[] { 8, 3 }, CreateCoreClues());

            CollectionAssert.AreEqual(new[] { 2, 1 }, result.OrderBy(pair => pair.Key).Select(pair => pair.Value.Count));
            Assert.That(result.Values.Sum(clues => clues.Count), Is.EqualTo(3));
        }

        [Test]
        public void Distribute_FourPlayers_RepeatsFirstClueForFourthSortedPlayer()
        {
            var result = RoundClueDistributor.Distribute(new[] { 8, 1, 5, 3 }, CreateCoreClues());

            Assert.That(result[8].Single().Kind, Is.EqualTo(RoundClueKind.ArrestTime));
        }

        [Test]
        public void Distribute_DuplicatePlayerIds_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => RoundClueDistributor.Distribute(new[] { 1, 1 }, CreateCoreClues()));
        }

        [Test]
        public void Distribute_EmptyPlayers_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => RoundClueDistributor.Distribute(Array.Empty<int>(), CreateCoreClues()));
        }

        [TestCase(2)]
        [TestCase(4)]
        public void Distribute_NonThreeCoreClues_ThrowsArgumentException(int clueCount)
        {
            RoundClueDTO[] clues = Enumerable.Range(0, clueCount)
                .Select(index => new RoundClueDTO { Kind = (RoundClueKind)((index % 3) + 1), IntegerValue = index })
                .ToArray();

            Assert.Throws<ArgumentException>(() => RoundClueDistributor.Distribute(new[] { 1, 2 }, clues));
        }

        private static RoundClueDTO[] CreateCoreClues()
        {
            return new[]
            {
                new RoundClueDTO { Kind = RoundClueKind.ArrestTime, IntegerValue = 30 },
                new RoundClueDTO { Kind = RoundClueKind.CorrectKey, IntegerValue = 2 },
                new RoundClueDTO { Kind = RoundClueKind.TrapKey, IntegerValue = 4 }
            };
        }
    }

}

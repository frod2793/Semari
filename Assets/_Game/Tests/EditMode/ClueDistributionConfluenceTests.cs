using NUnit.Framework;
using System.Collections.Generic;
using GW_Devpirot.Data;
using GW_Devpirot.Systems;
using GW_Devpirot.UI;

namespace GW_Devpirot.Tests.EditMode
{
    [TestFixture]
    public class ClueDistributionConfluenceTests
    {
        [Test]
        public void Format_Player1_CorrectItemKind_ReturnsExpectedText()
        {
            var clue = new RoundClueDTO
            {
                Kind = RoundClueKind.CorrectItemKind,
                IntegerValue = (int)VaultKeyType.Disk
            };

            string result = RoundClueFormatter.Format(clue);

            Assert.AreEqual("금고를 열려면 디스크가 필요하다.", result);
        }

        [Test]
        public void Format_Player2_CorrectItemColor_ReturnsExpectedText()
        {
            var clue = new RoundClueDTO
            {
                Kind = RoundClueKind.CorrectItemColor,
                IntegerValue = (int)VaultKeyColor.Blue
            };

            string result = RoundClueFormatter.Format(clue);

            Assert.AreEqual("파란색 물건이 있어야 금고를 열 수 있다.", result);
        }

        [Test]
        public void Format_Player3_TrapItemColorAndKind_ReturnsExpectedText()
        {
            var clue = new RoundClueDTO
            {
                Kind = RoundClueKind.TrapItemColorAndKind,
                IntegerValue = (int)VaultKeyColor.Red,
                SecondValue = (int)VaultKeyType.SmallKey
            };

            string result = RoundClueFormatter.Format(clue);

            Assert.AreEqual("빨간색 작은 키 는 위험하니 건드려서는 안 된다.", result);
        }

        [Test]
        public void Format_Player4_ArrestTime_ReturnsExpectedText()
        {
            var clue = new RoundClueDTO
            {
                Kind = RoundClueKind.ArrestTime,
                IntegerValue = 17 * 60 + 30 // 17:30
            };

            string result = RoundClueFormatter.Format(clue);

            Assert.AreEqual("17:30에 경찰이 도착하니 위험하다.", result);
        }

        [Test]
        public void Distribute_4Players_4Clues_AssignsOneCluePerPlayer()
        {
            var playerIds = new List<int> { 1, 2, 3, 4 };
            var clues = new List<RoundClueDTO>
            {
                new RoundClueDTO { Kind = RoundClueKind.CorrectItemKind, IntegerValue = (int)VaultKeyType.CardKey },
                new RoundClueDTO { Kind = RoundClueKind.CorrectItemColor, IntegerValue = (int)VaultKeyColor.Yellow },
                new RoundClueDTO { Kind = RoundClueKind.TrapItemColorAndKind, IntegerValue = (int)VaultKeyColor.Red, SecondValue = (int)VaultKeyType.Disk },
                new RoundClueDTO { Kind = RoundClueKind.ArrestTime, IntegerValue = 1050 }
            };

            var assignments = RoundClueDistributor.Distribute(playerIds, clues);

            Assert.AreEqual(4, assignments.Count);
            foreach (var kvp in assignments)
            {
                Assert.AreEqual(1, kvp.Value.Count, $"Player {kvp.Key} should receive exactly 1 clue.");
            }
        }
    }
}

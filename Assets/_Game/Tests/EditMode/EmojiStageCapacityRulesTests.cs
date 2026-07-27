using System.Collections.Generic;
using GW_Devpirot.Player;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: EmojiStageCapacityRules 순수 C# 도메인 검증 로직에 대한 단체 단위 테스트입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class EmojiStageCapacityRulesTests
    {
        [TestCase(5, 4, true)]
        [TestCase(5, 5, false)]
        [TestCase(0, 9, true)]
        [TestCase(0, 10, false)]
        public void Validate_PlacementLimitTestCases(int startingAmount, int staticWorldAmount, bool expectedResult)
        {
            var entries = new List<EmojiStageCapacityEntry>
            {
                new EmojiStageCapacityEntry(101, startingAmount > 0 ? startingAmount : 5, startingAmount > 0 ? staticWorldAmount : 0),
                new EmojiStageCapacityEntry(102, 5, 0),
                new EmojiStageCapacityEntry(103, 5, 0),
            };

            if (startingAmount == 0)
            {
                entries.Add(new EmojiStageCapacityEntry(104, 0, staticWorldAmount));
            }

            bool isValid = EmojiStageCapacityRules.Validate(entries, out string error);
            Assert.AreEqual(expectedResult, isValid, error);
            if (!expectedResult)
            {
                Assert.IsNotEmpty(error);
                if (startingAmount > 0)
                {
                    Assert.IsTrue(error.Contains("시작 로드아웃 이모지 타입"));
                }
                else
                {
                    Assert.IsTrue(error.Contains("신규 이모지 타입"));
                }
            }
        }

        [Test]
        public void Validate_EightActiveEmojiTypes_ReturnsTrue()
        {
            var entries = new List<EmojiStageCapacityEntry>
            {
                new EmojiStageCapacityEntry(101, 5, 0),
                new EmojiStageCapacityEntry(102, 5, 0),
                new EmojiStageCapacityEntry(103, 5, 0),
                new EmojiStageCapacityEntry(104, 0, 1),
                new EmojiStageCapacityEntry(105, 0, 1),
                new EmojiStageCapacityEntry(106, 0, 1),
                new EmojiStageCapacityEntry(107, 0, 1),
                new EmojiStageCapacityEntry(108, 0, 1),
            };

            bool isValid = EmojiStageCapacityRules.Validate(entries, out string error);

            Assert.IsTrue(isValid, error);
            Assert.IsEmpty(error);
        }

        [Test]
        public void Validate_NineActiveEmojiTypes_ReturnsFalseWithError()
        {
            var entries = new List<EmojiStageCapacityEntry>
            {
                new EmojiStageCapacityEntry(101, 5, 0),
                new EmojiStageCapacityEntry(102, 5, 0),
                new EmojiStageCapacityEntry(103, 5, 0),
                new EmojiStageCapacityEntry(104, 0, 1),
                new EmojiStageCapacityEntry(105, 0, 1),
                new EmojiStageCapacityEntry(106, 0, 1),
                new EmojiStageCapacityEntry(107, 0, 1),
                new EmojiStageCapacityEntry(108, 0, 1),
                new EmojiStageCapacityEntry(109, 0, 1),
            };

            bool isValid = EmojiStageCapacityRules.Validate(entries, out string error);

            Assert.IsFalse(isValid);
            StringAssert.Contains("총 이모지 종류 수(9종)", error);
            StringAssert.Contains("최대 허용 수량(8종)", error);
        }

        [Test]
        public void Validate_DuplicateItemId_ReturnsFalseWithError()
        {
            var entries = new List<EmojiStageCapacityEntry>
            {
                new EmojiStageCapacityEntry(101, 5, 0),
                new EmojiStageCapacityEntry(101, 5, 0), // Duplicate ItemId
                new EmojiStageCapacityEntry(102, 5, 0),
            };

            bool isValid = EmojiStageCapacityRules.Validate(entries, out string error);
            Assert.IsFalse(isValid);
            Assert.IsTrue(error.Contains("중복"));
        }

        [Test]
        public void Validate_NegativeAmounts_ReturnsFalseWithError()
        {
            var entries = new List<EmojiStageCapacityEntry>
            {
                new EmojiStageCapacityEntry(101, -1, 0),
                new EmojiStageCapacityEntry(102, 5, 0),
                new EmojiStageCapacityEntry(103, 5, -2),
            };

            bool isValid = EmojiStageCapacityRules.Validate(entries, out string error);
            Assert.IsFalse(isValid);
            Assert.IsTrue(error.Contains("음수"));
        }

        [Test]
        public void Validate_InvalidStartingLoadoutCount_ReturnsFalseWithError()
        {
            var entries = new List<EmojiStageCapacityEntry>
            {
                new EmojiStageCapacityEntry(101, 5, 0),
                new EmojiStageCapacityEntry(102, 5, 0), // Only 2 starting loadout types (< 3)
            };

            bool isValid = EmojiStageCapacityRules.Validate(entries, out string error);
            Assert.IsFalse(isValid);
            Assert.IsTrue(error.Contains("시작 로드아웃"));
        }

        [Test]
        public void Validate_ThreeStartingLoadoutTypes_EachWithFiveAmount_Passes()
        {
            var entries = new List<EmojiStageCapacityEntry>
            {
                new EmojiStageCapacityEntry(207, 5, 0),
                new EmojiStageCapacityEntry(202, 5, 0),
                new EmojiStageCapacityEntry(214, 5, 0),
            };

            bool isValid = EmojiStageCapacityRules.Validate(entries, out string error);
            Assert.IsTrue(isValid, error);
        }
    }
}

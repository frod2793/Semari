using GW_Devpirot.Network;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 플레이어 스폰 순서가 사용 가능한 캐릭터 변형에 순환 배정되는 규칙을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class PlayerCharacterSelectionLogicTests
    {
        /// <summary>
        /// [기능]: 세 캐릭터가 원숭이, 고양이, 강아지 순으로 반복 배정되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-21
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 신규 캐릭터 변형 순환 배정 계약을 추가했습니다.
        /// </summary>
        [TestCase(0, 0)]
        [TestCase(1, 1)]
        [TestCase(2, 2)]
        [TestCase(3, 0)]
        public void ResolveVariantIndex_ThreeVariants_ReturnsRoundRobinIndex(int spawnIndex, int expected)
        {
            int result = PlayerCharacterSelectionLogic.ResolveVariantIndex(spawnIndex, 3);

            Assert.AreEqual(expected, result);
        }

        /// <summary>
        /// [기능]: 음수 인덱스도 유효한 순환 인덱스로 정규화되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-21
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 방어적 음수 입력 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void ResolveVariantIndex_NegativeIndex_ReturnsNormalizedIndex()
        {
            int result = PlayerCharacterSelectionLogic.ResolveVariantIndex(-1, 3);

            Assert.AreEqual(2, result);
        }

        /// <summary>
        /// [기능]: 선택할 캐릭터가 없을 때 선택 불가 값을 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-21
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 빈 캐릭터 목록 계약을 추가했습니다.
        /// </summary>
        [TestCase(0)]
        [TestCase(-1)]
        public void ResolveVariantIndex_NoVariants_ReturnsUnavailable(int variantCount)
        {
            int result = PlayerCharacterSelectionLogic.ResolveVariantIndex(0, variantCount);

            Assert.AreEqual(-1, result);
        }
    }
}

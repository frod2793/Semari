using GW_Devpirot.UI;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 방 비밀번호 순수 C# 판정 규칙의 모든 분기를 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class RoomPasswordLogicTests
    {
        #region 비밀번호 판정 테스트
        /// <summary>
        /// [기능]: 비밀번호 설정과 입력 조합에 따라 예상 판정 결과를 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비밀번호 없음, 입력 요청, 허용, 거부 분기의 회귀 테스트를 추가했습니다.
        /// </summary>
        [TestCase(null, null, RoomPasswordValidationResult.NotRequired)]
        [TestCase("", "", RoomPasswordValidationResult.NotRequired)]
        [TestCase("Secret", null, RoomPasswordValidationResult.InputRequired)]
        [TestCase("Secret", "Secret", RoomPasswordValidationResult.Accepted)]
        [TestCase("Secret", "Wrong", RoomPasswordValidationResult.Rejected)]
        public void Validate_PasswordCombination_ReturnsExpectedResult(
            string configuredPassword,
            string inputPassword,
            RoomPasswordValidationResult expected)
        {
            RoomPasswordValidationResult result = RoomPasswordLogic.Validate(configuredPassword, inputPassword);

            Assert.AreEqual(expected, result);
        }
        #endregion
    }
}

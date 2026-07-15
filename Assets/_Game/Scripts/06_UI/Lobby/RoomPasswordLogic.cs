namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 방 비밀번호의 입력 필요 여부와 일치 여부를 순수 C# 규칙으로 판정합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class RoomPasswordLogic
    {
        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 설정된 비밀번호와 사용자 입력을 비교하여 방 입장 가능 여부를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Fusion SessionProperty 표현 문자열과 원문이 혼동되던 로직을 분리했습니다.
        /// </summary>
        public static RoomPasswordValidationResult Validate(string configuredPassword, string inputPassword)
        {
            if (string.IsNullOrEmpty(configuredPassword))
            {
                return RoomPasswordValidationResult.NotRequired;
            }

            if (string.IsNullOrEmpty(inputPassword))
            {
                return RoomPasswordValidationResult.InputRequired;
            }

            return inputPassword == configuredPassword
                ? RoomPasswordValidationResult.Accepted
                : RoomPasswordValidationResult.Rejected;
        }
        #endregion
    }

    /// <summary>
    /// [기능]: 방 비밀번호 판정 결과를 정의합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum RoomPasswordValidationResult
    {
        NotRequired,
        InputRequired,
        Accepted,
        Rejected
    }
}

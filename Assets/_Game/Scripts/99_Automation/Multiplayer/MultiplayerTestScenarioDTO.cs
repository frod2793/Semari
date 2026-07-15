using System;
using System.Globalization;

namespace GW_Devpirot.Automation.Multiplayer
{
    /// <summary>
    /// [기능]: 멀티플레이 자동화 프로세스의 역할을 정의합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum MultiplayerTestRole
    {
        Host,
        Client
    }

    /// <summary>
    /// [기능]: 멀티플레이 자동화 실행에 필요한 순수 데이터를 전달합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class MultiplayerTestScenarioDTO
    {
        #region 공개 프로퍼티 (Public Properties)

        public MultiplayerTestRole Role { get; set; }
        public string SessionName { get; set; }
        public string ResultPath { get; set; }
        public int ExpectedPlayers { get; set; }
        public float TimeoutSeconds { get; set; }

        #endregion

        #region 공개 메서드 (Public Methods)

        /// <summary>
        /// [기능]: 명령행 인자를 검증하여 멀티플레이 테스트 실행 DTO를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Host 및 Client 프로세스 공통 인자 파서를 추가했습니다.
        /// </summary>
        public static bool TryParse(string[] arguments, string defaultResultPath, out MultiplayerTestScenarioDTO scenario, out string error)
        {
            scenario = null;
            error = string.Empty;

            if (!ContainsFlag(arguments, "-multiplayerTest"))
            {
                return false;
            }

            if (!TryGetValue(arguments, "-role", out string roleValue)
                || !Enum.TryParse(roleValue, true, out MultiplayerTestRole role))
            {
                error = "-role 인자는 host 또는 client여야 합니다.";
                return false;
            }

            if (!TryGetValue(arguments, "-session", out string sessionName)
                || string.IsNullOrWhiteSpace(sessionName))
            {
                error = "-session 인자가 필요합니다.";
                return false;
            }

            int expectedPlayers = 2;
            if (TryGetValue(arguments, "-expectedPlayers", out string expectedPlayersValue)
                && (!int.TryParse(expectedPlayersValue, out expectedPlayers) || expectedPlayers < 2))
            {
                error = "-expectedPlayers 인자는 2 이상의 정수여야 합니다.";
                return false;
            }

            float timeoutSeconds = 45.0f;
            if (TryGetValue(arguments, "-timeout", out string timeoutValue)
                && (!float.TryParse(timeoutValue, NumberStyles.Float, CultureInfo.InvariantCulture, out timeoutSeconds)
                    || timeoutSeconds <= 0.0f))
            {
                error = "-timeout 인자는 0보다 큰 숫자여야 합니다.";
                return false;
            }

            string resultPath = defaultResultPath;
            if (TryGetValue(arguments, "-resultPath", out string resultPathValue)
                && !string.IsNullOrWhiteSpace(resultPathValue))
            {
                resultPath = resultPathValue;
            }

            scenario = new MultiplayerTestScenarioDTO
            {
                Role = role,
                SessionName = sessionName.Trim(),
                ResultPath = resultPath,
                ExpectedPlayers = expectedPlayers,
                TimeoutSeconds = timeoutSeconds
            };
            return true;
        }

        #endregion

        #region 내부 메서드 (Private Methods)

        /// <summary>
        /// [기능]: 명령행 인자에 지정된 플래그가 존재하는지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 대소문자를 구분하지 않는 플래그 탐색을 추가했습니다.
        /// </summary>
        private static bool ContainsFlag(string[] arguments, string flag)
        {
            if (arguments == null)
            {
                return false;
            }

            for (int index = 0; index < arguments.Length; index++)
            {
                if (string.Equals(arguments[index], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// [기능]: 지정된 명령행 키 다음에 위치한 값을 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 멀티플레이 테스트 인자의 공통 값 조회 로직을 추가했습니다.
        /// </summary>
        private static bool TryGetValue(string[] arguments, string key, out string value)
        {
            value = string.Empty;
            if (arguments == null)
            {
                return false;
            }

            for (int index = 0; index < arguments.Length - 1; index++)
            {
                if (string.Equals(arguments[index], key, StringComparison.OrdinalIgnoreCase))
                {
                    value = arguments[index + 1];
                    return true;
                }
            }

            return false;
        }

        #endregion
    }
}

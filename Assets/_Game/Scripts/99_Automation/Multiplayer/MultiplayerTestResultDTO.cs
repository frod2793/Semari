using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace GW_Devpirot.Automation.Multiplayer
{
    /// <summary>
    /// [기능]: 멀티플레이 자동화 프로세스의 최종 결과를 표현하는 순수 데이터 객체입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class MultiplayerTestResultDTO
    {
        #region 공개 프로퍼티 (Public Properties)

        public bool IsSuccess { get; set; }
        public string Role { get; set; }
        public string SessionName { get; set; }
        public string LastStep { get; set; }
        public string Error { get; set; }
        public int PlayerCount { get; set; }
        public int SpawnedPlayerCount { get; set; }
        public int SceneIndex { get; set; }
        public int InteractionChecksPassed { get; set; }
        public int InteractionChecksTotal { get; set; }
        public string InteractionFailureStep { get; set; }
        public string InteractionFailureObject { get; set; }
        public float PositionError { get; set; }
        public float RotationError { get; set; }
        public float ElapsedSeconds { get; set; }

        #endregion

        #region 공개 메서드 (Public Methods)

        /// <summary>
        /// [기능]: 테스트 결과를 외부 오케스트레이터가 읽을 수 있는 JSON 파일로 저장합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 프로세스별 구조화 결과 저장 기능을 추가했습니다.
        /// </summary>
        public void WriteJson(string path)
        {
            string directoryPath = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directoryPath))
            {
                Directory.CreateDirectory(directoryPath);
            }

            File.WriteAllText(path, ToJson(), Encoding.UTF8);
        }

        /// <summary>
        /// [기능]: 테스트 결과를 외부 JSON 라이브러리 없이 안정적인 JSON 문자열로 변환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 런타임 어셈블리 의존성을 추가하지 않는 결과 직렬화를 구현했습니다.
        /// </summary>
        public string ToJson()
        {
            var builder = new StringBuilder(384);
            builder.AppendLine("{");
            AppendBoolean(builder, "isSuccess", IsSuccess, true);
            AppendString(builder, "role", Role, true);
            AppendString(builder, "sessionName", SessionName, true);
            AppendString(builder, "lastStep", LastStep, true);
            AppendString(builder, "error", Error, true);
            AppendInteger(builder, "playerCount", PlayerCount, true);
            AppendInteger(builder, "spawnedPlayerCount", SpawnedPlayerCount, true);
            AppendInteger(builder, "sceneIndex", SceneIndex, true);
            AppendInteger(builder, "interactionChecksPassed", InteractionChecksPassed, true);
            AppendInteger(builder, "interactionChecksTotal", InteractionChecksTotal, true);
            AppendString(builder, "interactionFailureStep", InteractionFailureStep, true);
            AppendString(builder, "interactionFailureObject", InteractionFailureObject, true);
            AppendFloat(builder, "positionError", PositionError, true);
            AppendFloat(builder, "rotationError", RotationError, true);
            builder.Append("  \"elapsedSeconds\": ");
            builder.AppendLine(ElapsedSeconds.ToString("0.000", CultureInfo.InvariantCulture));
            builder.Append('}');
            return builder.ToString();
        }

        #endregion

        #region 내부 메서드 (Private Methods)

        /// <summary>
        /// [기능]: JSON 문자열 프로퍼티를 출력 버퍼에 추가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 결과 문자열의 특수문자 이스케이프 처리를 추가했습니다.
        /// </summary>
        private static void AppendString(StringBuilder builder, string key, string value, bool hasNext)
        {
            builder.Append("  \"");
            builder.Append(key);
            builder.Append("\": \"");
            builder.Append(Escape(value));
            builder.Append('"');
            AppendLineEnding(builder, hasNext);
        }

        /// <summary>
        /// [기능]: JSON 정수 프로퍼티를 출력 버퍼에 추가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 테스트 수치 결과 직렬화를 추가했습니다.
        /// </summary>
        private static void AppendInteger(StringBuilder builder, string key, int value, bool hasNext)
        {
            builder.Append("  \"");
            builder.Append(key);
            builder.Append("\": ");
            builder.Append(value);
            AppendLineEnding(builder, hasNext);
        }

        private static void AppendFloat(StringBuilder builder, string key, float value, bool hasNext)
        {
            builder.Append("  \"");
            builder.Append(key);
            builder.Append("\": ");
            builder.Append(value.ToString("0.000", CultureInfo.InvariantCulture));
            AppendLineEnding(builder, hasNext);
        }

        /// <summary>
        /// [기능]: JSON 불리언 프로퍼티를 출력 버퍼에 추가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 테스트 성공 여부 직렬화를 추가했습니다.
        /// </summary>
        private static void AppendBoolean(StringBuilder builder, string key, bool value, bool hasNext)
        {
            builder.Append("  \"");
            builder.Append(key);
            builder.Append("\": ");
            builder.Append(value ? "true" : "false");
            AppendLineEnding(builder, hasNext);
        }

        /// <summary>
        /// [기능]: JSON 프로퍼티 뒤의 쉼표와 줄바꿈을 일관되게 추가합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 결과 JSON 형식 생성을 공통화했습니다.
        /// </summary>
        private static void AppendLineEnding(StringBuilder builder, bool hasNext)
        {
            if (hasNext)
            {
                builder.Append(',');
            }

            builder.AppendLine();
        }

        /// <summary>
        /// [기능]: JSON 문자열에 포함될 수 없는 제어 문자를 이스케이프합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 실패 메시지의 따옴표와 줄바꿈을 안전하게 저장합니다.
        /// </summary>
        private static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\r", "\\r")
                .Replace("\n", "\\n");
        }

        #endregion
    }
}

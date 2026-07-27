using System.Collections.Generic;
using System.Text;
using GW_Devpirot.Data;
using GW_Devpirot.Items.Lab;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 개인 라운드 단서를 순수 로직으로 한국어 문장으로 변환합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class RoundClueFormatter
    {
        /// <summary>
        /// [기능]: 단일 개인 라운드 단서를 한국어 문장으로 변환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-27
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: CorrectKey를 LabKeyIdentity로 포맷하도록 수정했습니다.
        /// </summary>
        public static string Format(RoundClueDTO clue)
        {
            switch (clue.Kind)
            {
                case RoundClueKind.ArrestTime:
                    int minuteOfDay = ((clue.IntegerValue % (24 * 60)) + (24 * 60)) % (24 * 60);
                    return $"경찰은 {minuteOfDay / 60:00}:{minuteOfDay % 60:00}에 도착함";
                case RoundClueKind.CorrectKey:
                    LabKeyIdentity identity = (LabKeyIdentity)clue.IntegerValue;
                    return LabKeyRules.IsConcrete(identity)
                        ? $"{LabKeyRules.Format(identity)}를 가져다 대면 금고가 열림"
                        : string.Empty;
                case RoundClueKind.TrapKey:
                    return $"{FormatColor((VaultKeyColor)clue.IntegerValue)} 열쇠를 가져다 대면 함정이 작동함";
                default:
                    return string.Empty;
            }
        }

        /// <summary>
        /// [기능]: 탈출 카운트다운 남은 초를 한국어 문장으로 변환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public static string FormatEscapeCountdown(int remainingSeconds)
        {
            return remainingSeconds > 0 ? $"탈출까지 {remainingSeconds}초" : string.Empty;
        }

        /// <summary>
        /// [기능]: 탈출 카운트다운, 개인 라운드 단서, 기존 행동 미션 순으로 우선 배치합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-27
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 활성 탈출 카운트다운을 가장 높은 우선순위로 배치하도록 연동했습니다.
        /// </summary>
        public static string ResolvePriorityText(
            IReadOnlyList<RoundClueDTO> roundClues,
            string missionClue,
            int escapeCountdownSeconds = 0)
        {
            var builder = new StringBuilder();
            string countdownText = FormatEscapeCountdown(escapeCountdownSeconds);
            if (!string.IsNullOrEmpty(countdownText))
            {
                builder.Append(countdownText);
            }

            if (roundClues != null)
            {
                for (int index = 0; index < roundClues.Count; index++)
                {
                    string formatted = Format(roundClues[index]);
                    if (string.IsNullOrEmpty(formatted))
                    {
                        continue;
                    }

                    if (builder.Length > 0)
                    {
                        builder.AppendLine();
                    }

                    builder.Append(formatted);
                }
            }

            if (!string.IsNullOrEmpty(missionClue))
            {
                if (builder.Length > 0)
                {
                    builder.AppendLine();
                }

                builder.Append(missionClue);
            }

            return builder.ToString();
        }

        /// <summary>
        /// [기능]: 금고 개방 또는 로컬에서 관측한 함정 페널티 뒤에만 시계 위험 표시를 허용합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 마감 숫자 노출과 분리된 위험 강조 정책을 추가했습니다.
        /// </summary>
        public static bool IsClockRiskActive(RoundObjectivePhase phase, bool trapPenaltyObserved)
        {
            return phase == RoundObjectivePhase.VaultOpened || trapPenaltyObserved;
        }

        /// <summary>
        /// [기능]: 탈출 마커를 금고가 열린 탈출 단계에만 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 종료 단계와 잠금 단계의 마커 비노출 정책을 추가했습니다.
        /// </summary>
        public static bool ShouldShowExitMarker(RoundObjectivePhase phase)
        {
            return phase == RoundObjectivePhase.VaultOpened;
        }

        private static string FormatColor(VaultKeyColor color)
        {
            switch (color)
            {
                case VaultKeyColor.Red:
                    return "빨간색";
                case VaultKeyColor.Blue:
                    return "파란색";
                case VaultKeyColor.Green:
                    return "초록색";
                case VaultKeyColor.Purple:
                    return "보라색";
                case VaultKeyColor.Yellow:
                    return "노란색";
                default:
                    return "알 수 없는 색";
            }
        }
    }
}

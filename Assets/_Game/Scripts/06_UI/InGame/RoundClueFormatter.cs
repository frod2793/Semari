using System.Collections.Generic;
using System.Text;
using GW_Devpirot.Data;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 개인 라운드 단서와 목표 단계의 HUD 표현을 순수 로직으로 변환합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class RoundClueFormatter
    {
        /// <summary>
        /// [기능]: 단일 개인 라운드 단서를 한국어 문장으로 변환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 시간, 정답 열쇠와 함정 열쇠 표현을 추가했습니다.
        /// </summary>
        public static string Format(RoundClueDTO clue)
        {
            switch (clue.Kind)
            {
                case RoundClueKind.ArrestTime:
                    int minuteOfDay = ((clue.IntegerValue % (24 * 60)) + (24 * 60)) % (24 * 60);
                    return $"{minuteOfDay / 60:00}:{minuteOfDay % 60:00}에 경찰이 도착하니 위험하다.";
                case RoundClueKind.CorrectKey:
                case RoundClueKind.CorrectItemColor:
                    return $"{FormatColor((VaultKeyColor)clue.IntegerValue)} 물건이 있어야 금고를 열 수 있다.";
                case RoundClueKind.CorrectItemKind:
                    return $"금고를 열려면 {FormatType((VaultKeyType)clue.IntegerValue)}가 필요하다.";
                case RoundClueKind.TrapKey:
                    return $"{FormatColor((VaultKeyColor)clue.IntegerValue)} 열쇠를 가져다 대면 함정이 작동함";
                case RoundClueKind.TrapItemColorAndKind:
                    return $"{FormatColor((VaultKeyColor)clue.IntegerValue)} {FormatType((VaultKeyType)clue.SecondValue)} 는 위험하니 건드려서는 안 된다.";
                default:
                    return string.Empty;
            }
        }

        /// <summary>
        /// [기능]: 개인 라운드 단서를 우선 배치하고 기존 행동 미션 문구를 함께 보존합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 개인 정보가 없는 클라이언트에 마감을 합성하지 않는 우선 표시를 추가했습니다.
        /// </summary>
        public static string ResolvePriorityText(IReadOnlyList<RoundClueDTO> roundClues, string missionClue)
        {
            var builder = new StringBuilder();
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

        private static string FormatType(VaultKeyType type)
        {
            switch (type)
            {
                case VaultKeyType.CardKey:
                    return "카드 키";
                case VaultKeyType.Disk:
                    return "디스크";
                case VaultKeyType.SmallKey:
                    return "작은 키";
                default:
                    return "알 수 없는 물건";
            }
        }
    }
}

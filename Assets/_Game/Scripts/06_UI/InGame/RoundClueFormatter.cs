using System.Collections.Generic;
using System.Text;
using GW_Devpirot.Data;
using GW_Devpirot.Items.Lab;
using GW_Devpirot.Systems;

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
        /// </summary>
        public static string Format(RoundClueDTO clue)
        {
            switch (clue.Kind)
            {
                case RoundClueKind.ArrestTime:
                    int minuteOfDay = ((clue.IntegerValue % (24 * 60)) + (24 * 60)) % (24 * 60);
                    return $"경찰은 {minuteOfDay / 60:00}:{minuteOfDay % 60:00}에 도착함";
                case RoundClueKind.CorrectKeyKind:
                    return $"금고 열쇠 종류: {FormatKind((LabKeyKind)clue.IntegerValue)}";
                case RoundClueKind.CorrectKeyColor:
                    return $"금고 열쇠 색상: {FormatColor((VaultKeyColor)clue.IntegerValue)}";
                case RoundClueKind.CorrectKey:
                    return $"{FormatColor((VaultKeyColor)clue.IntegerValue)} 열쇠를 가져다 대면 금고가 열림";
                case RoundClueKind.TrapKey:
                    if (LabKeyRules.IsConcrete((LabKeyIdentity)clue.IntegerValue))
                    {
                        var (kind, color) = RoundClueDistributor.ExtractKindAndColor((LabKeyIdentity)clue.IntegerValue);
                        return $"{FormatColor(color)} {FormatKind(kind)}는 위험하니 건드려서는 안 된다.";
                    }
                    return $"{FormatColor((VaultKeyColor)clue.IntegerValue)} 열쇠를 가져다 대면 함정이 작동함";
                default:
                    return string.Empty;
            }
        }

        public static string FormatKind(LabKeyKind kind)
        {
            switch (kind)
            {
                case LabKeyKind.Card: return "카드키";
                case LabKeyKind.Floppy: return "플로피 디스크";
                case LabKeyKind.SmallKey: return "소형 열쇠";
                default: return "알 수 없음";
            }
        }

        /// <summary>
        /// [기능]: 접힘에서는 첫 유효 개인 단서만, 펼침에서는 전체를 표시하고 행동 미션을 보존합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-09-12
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 전원 탈출 카운트다운 제거에 따른 인자 정리.
        /// </summary>
        public static string ResolvePriorityText(IReadOnlyList<RoundClueDTO> roundClues, string missionClue, bool isExpanded = true)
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
                    if (!isExpanded)
                    {
                        break;
                    }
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

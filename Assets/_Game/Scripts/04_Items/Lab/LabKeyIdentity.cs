using System;
using System.Collections.Generic;

namespace GW_Devpirot.Items.Lab
{
    /// <summary>
    /// [기능]: 연구소 열쇠의 종류와 색상 조합을 식별합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum LabKeyIdentity
    {
        None = 0,
        CardRed = 1,
        CardBlue = 2,
        CardYellow = 3,
        FloppyRed = 4,
        FloppyBlue = 5,
        FloppyYellow = 6,
        SmallKeyRed = 7,
        SmallKeyBlue = 8,
        SmallKeyYellow = 9
    }

    /// <summary>
    /// [기능]: 연구소 열쇠의 전체 목록, 무작위 선택 및 표시 이름 규칙을 제공합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class LabKeyRules
    {
        private static readonly IReadOnlyList<LabKeyIdentity> s_all = Array.AsReadOnly(
            new[]
            {
                LabKeyIdentity.CardRed,
                LabKeyIdentity.CardBlue,
                LabKeyIdentity.CardYellow,
                LabKeyIdentity.FloppyRed,
                LabKeyIdentity.FloppyBlue,
                LabKeyIdentity.FloppyYellow,
                LabKeyIdentity.SmallKeyRed,
                LabKeyIdentity.SmallKeyBlue,
                LabKeyIdentity.SmallKeyYellow
            });

        /// <summary>
        /// [기능]: None을 제외한 아홉 가지 연구소 열쇠를 고정 순서로 반환합니다.
        /// </summary>
        public static IReadOnlyList<LabKeyIdentity> All => s_all;

        /// <summary>
        /// [기능]: 직렬화된 값이 실제 아홉 가지 연구소 열쇠 중 하나인지 반환합니다.
        /// </summary>
        public static bool IsConcrete(LabKeyIdentity identity)
        {
            int value = (int)identity;
            return value >= (int)LabKeyIdentity.CardRed
                && value <= (int)LabKeyIdentity.SmallKeyYellow;
        }

        /// <summary>
        /// [기능]: [0, 9) 범위 공급자를 사용해 연구소 열쇠 하나를 선택합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 범위 공급자와 반환 인덱스의 계약 검증을 추가했습니다.
        /// </summary>
        public static LabKeyIdentity Draw(Func<int, int, int> range)
        {
            if (range == null)
            {
                throw new ArgumentNullException(nameof(range));
            }

            int index = range(0, s_all.Count);
            if (index < 0 || index >= s_all.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(range), index, "범위 공급자는 [0, 9) 인덱스를 반환해야 합니다.");
            }

            return s_all[index];
        }

        /// <summary>
        /// [기능]: 연구소 열쇠 식별자를 구체적인 한국어 이름으로 변환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 아홉 가지 열쇠 이름과 미지정 이름을 정의했습니다.
        /// </summary>
        public static string Format(LabKeyIdentity identity)
        {
            return identity switch
            {
                LabKeyIdentity.CardRed => "빨간 카드키",
                LabKeyIdentity.CardBlue => "파란 카드키",
                LabKeyIdentity.CardYellow => "노란 카드키",
                LabKeyIdentity.FloppyRed => "빨간 플로피 디스크",
                LabKeyIdentity.FloppyBlue => "파란 플로피 디스크",
                LabKeyIdentity.FloppyYellow => "노란 플로피 디스크",
                LabKeyIdentity.SmallKeyRed => "빨간 소형 열쇠",
                LabKeyIdentity.SmallKeyBlue => "파란 소형 열쇠",
                LabKeyIdentity.SmallKeyYellow => "노란 소형 열쇠",
                _ => "열쇠 없음"
            };
        }
    }
}

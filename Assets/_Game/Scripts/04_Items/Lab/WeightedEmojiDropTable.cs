using System;
using System.Collections.Generic;
using UnityEngine;

namespace GW_Devpirot.Items.Lab
{
    /// <summary>
    /// [기능]: 유효한 이모지 카드 항목을 가중치에 따라 복원 추출합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CreateAssetMenu(fileName = "WeightedEmojiDropTable", menuName = "GW_Devpirot/Weighted Emoji Drop Table")]
    public sealed class WeightedEmojiDropTable : ScriptableObject
    {
        /// <summary>
        /// [기능]: 이모지 카드와 양수 가중치 한 쌍을 직렬화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Serializable]
        public sealed class Entry
        {
            [SerializeField] private EmojiCardData m_card;
            [SerializeField] private int m_weight;

            public EmojiCardData Card => m_card;
            public int Weight => m_weight;

            /// <summary>
            /// [기능]: 카드와 가중치로 드롭 항목을 생성합니다.
            /// [작성자]: 윤승종
            /// [수정 날짜]: 2026-07-26
            /// [마지막 수정 작성자]: 윤승종
            /// [수정 내용]: 테스트 가능한 직렬화 항목 생성자를 추가했습니다.
            /// </summary>
            public Entry(EmojiCardData card, int weight)
            {
                m_card = card;
                m_weight = weight;
            }
        }

        [SerializeField] private Entry[] m_entries = Array.Empty<Entry>();

        /// <summary>
        /// [기능]: 유효한 카드의 누적 가중치 구간 [0, total)에서 카드 하나를 추출합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: null 및 비양수 항목, 잘못된 범위 결과와 int 범위를 초과한 합계를 안전하게 제외합니다.
        /// </summary>
        public bool TryDraw(Func<int, int, int> range, out EmojiCardData card)
        {
            card = null;
            if (range == null)
            {
                return false;
            }

            long totalWeight = 0;
            foreach (Entry entry in ValidEntries())
            {
                totalWeight = checked(totalWeight + entry.Weight);
            }

            if (totalWeight <= 0 || totalWeight > int.MaxValue)
            {
                return false;
            }

            int totalRange = (int)totalWeight;
            int value = range(0, totalRange);
            if (value < 0 || value >= totalWeight)
            {
                return false;
            }

            long cumulative = 0;
            foreach (Entry entry in ValidEntries())
            {
                cumulative += entry.Weight;
                if (value < cumulative)
                {
                    card = entry.Card;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// [기능]: 같은 테이블에서 항목을 제거하지 않고 요청 개수만큼 반복 추출합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 어느 한 번이라도 추출에 실패하면 빈 배열을 반환하도록 정의했습니다.
        /// </summary>
        public EmojiCardData[] DrawMany(int count, Func<int, int, int> range)
        {
            if (count < 0 || range == null)
            {
                return Array.Empty<EmojiCardData>();
            }

            EmojiCardData[] results = new EmojiCardData[count];
            for (int index = 0; index < count; index++)
            {
                if (!TryDraw(range, out results[index]))
                {
                    return Array.Empty<EmojiCardData>();
                }
            }

            return results;
        }

        /// <summary>
        /// [기능]: 카드가 있고 가중치가 양수인 항목만 열거합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 추출 계산에서 무효 항목을 제외했습니다.
        /// </summary>
        private IEnumerable<Entry> ValidEntries()
        {
            if (m_entries == null)
            {
                yield break;
            }

            foreach (Entry entry in m_entries)
            {
                if (entry != null && entry.Card != null && entry.Weight > 0)
                {
                    yield return entry;
                }
            }
        }
    }
}

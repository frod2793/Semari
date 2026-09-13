using System;
using UnityEngine;

namespace GW_Devpirot.Items
{
    /// <summary>
    /// [기능]: 아이템 이름 키를 한국어로 해석하며 누락된 값은 기존 이름을 보존합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CreateAssetMenu(fileName = "KoreanItemNames", menuName = "GW_Devpirot/Korean Item Names")]
    public sealed class KoreanItemNameTable : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            [SerializeField] private string m_key;
            [SerializeField] private string m_koreanValue;
            public string Key => m_key;
            public string KoreanValue => m_koreanValue;

            /// <summary>
            /// [기능]: 이름 키와 한국어 값 한 쌍을 생성합니다.
            /// [작성자]: 윤승종
            /// </summary>
            public Entry(string key, string koreanValue)
            {
                m_key = key;
                m_koreanValue = koreanValue;
            }
        }

        [SerializeField] private Entry[] m_entries = Array.Empty<Entry>();

        /// <summary>
        /// [기능]: 키 또는 해석 값이 없으면 fallback을 그대로 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public string Resolve(string key, string fallback)
        {
            if (string.IsNullOrEmpty(key) || m_entries == null)
            {
                return fallback;
            }

            // ponytail: 현재 39개 이름은 순회합니다. 표시 비용이 측정 병목일 때만 인덱스를 추가합니다.
            for (int index = 0; index < m_entries.Length; index++)
            {
                if (string.Equals(m_entries[index].Key, key, StringComparison.Ordinal))
                {
                    return string.IsNullOrEmpty(m_entries[index].KoreanValue) ? fallback : m_entries[index].KoreanValue;
                }
            }

            return fallback;
        }
    }
}

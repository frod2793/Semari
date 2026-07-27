using System.Collections.Generic;
using UnityEngine;

namespace GW_Devpirot.Props
{
    /// <summary>
    /// [설명]: 오브젝트 드롭 테이블 JSON 파싱 검증 및 파손(One-shot Break) 조건 규칙을 전담하는 헬퍼 클래스입니다.
    /// [작성자]: Antigravity
    /// </summary>
    public static class PropDropRules
    {
        /// <summary>
        /// 드롭 테이블 JSON을 검증 및 파싱합니다.
        /// 전체 문자열이 null/empty이거나, JSON 문법 오류가 있거나, 
        /// 단 하나라도 유효하지 않은 드롭 항목(item <= 0, probability < 0 || > 1, quantity <= 0)이 있으면
        /// 전체 테이블을 거부(fail-closed)하고 false를 반환합니다.
        /// </summary>
        public static bool TryParse(string json, out IReadOnlyList<DropEntry> entries)
        {
            entries = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            string trimmed = json.Trim();
            string wrappedJson;

            if (trimmed.StartsWith("["))
            {
                wrappedJson = "{\"drops\":" + trimmed + "}";
            }
            else if (trimmed.StartsWith("{"))
            {
                wrappedJson = trimmed;
            }
            else
            {
                return false;
            }

            DropTableWrapper table = null;
            try
            {
                table = JsonUtility.FromJson<DropTableWrapper>(wrappedJson);
            }
            catch
            {
                return false;
            }

            if (table == null || table.drops == null)
            {
                return false;
            }

            foreach (var entry in table.drops)
            {
                if (entry == null)
                {
                    return false;
                }
                if (entry.item <= 0)
                {
                    return false;
                }
                if (entry.probability < 0f || entry.probability > 1f)
                {
                    return false;
                }
                if (entry.quantity <= 0)
                {
                    return false;
                }
            }

            entries = table.drops.AsReadOnly();
            return true;
        }

        /// <summary>
        /// 파손 조건(One-shot break) 여부를 결정합니다.
        /// object가 breakable이고, 아직 파손되지 않았으며, 유효한 파악/파괴 이벤트가 있을 때 true를 반환합니다.
        /// 이미 파손된 객체의 중복 데미지는 무시합니다.
        /// </summary>
        public static bool ShouldBreak(bool isBreakable, bool isAlreadyBroken, bool hasValidBreakEvent)
        {
            if (!isBreakable) return false;
            if (isAlreadyBroken) return false;
            return hasValidBreakEvent;
        }
    }
}

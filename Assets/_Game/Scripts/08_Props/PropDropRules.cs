using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GW_Devpirot.Props
{
    /// <summary>
    /// [설명]: 오브젝트 드롭 테이블 JSON 파싱 검증 및 파손(One-shot Break) 조건 규칙을 전담하는 헬퍼 클래스입니다.
    /// [작성자]: Antigravity
    /// </summary>
    public static class PropDropRules
    {
        private static readonly HashSet<string> AllowedDropEntryFields = new HashSet<string>(StringComparer.Ordinal)
        {
            "item",
            "probability",
            "quantity"
        };

        private static readonly HashSet<string> AllowedRootWrapperFields = new HashSet<string>(StringComparer.Ordinal)
        {
            "drops"
        };

        /// <summary>
        /// 드롭 테이블 JSON을 엄격하게(strict) 검증 및 파싱합니다.
        /// Newtonsoft.Json을 사용하여 문법 오류, trailing content, missing/empty drops,
        /// unknown 필드, missing 필드, 잘못된 타입/범위를 엄격하게 배척(fail-closed)합니다.
        /// </summary>
        public static bool TryParse(string json, out IReadOnlyList<DropEntry> entries)
        {
            entries = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                return false;
            }

            JToken token;
            try
            {
                using (var stringReader = new System.IO.StringReader(json))
                using (var jsonReader = new JsonTextReader(stringReader))
                {
                    jsonReader.DateParseHandling = DateParseHandling.None;
                    token = JToken.ReadFrom(jsonReader);

                    if (jsonReader.Read())
                    {
                        return false;
                    }
                }
            }
            catch
            {
                return false;
            }

            if (token == null)
            {
                return false;
            }

            JArray array;

            if (token.Type == JTokenType.Array)
            {
                array = (JArray)token;
            }
            else if (token.Type == JTokenType.Object)
            {
                JObject rootObj = (JObject)token;
                foreach (var prop in rootObj.Properties())
                {
                    if (!AllowedRootWrapperFields.Contains(prop.Name))
                    {
                        return false;
                    }
                }

                JToken dropsToken = rootObj["drops"];
                if (dropsToken == null || dropsToken.Type != JTokenType.Array)
                {
                    return false;
                }
                array = (JArray)dropsToken;
            }
            else
            {
                return false;
            }

            if (array.Count == 0)
            {
                return false;
            }

            List<DropEntry> list = new List<DropEntry>(array.Count);

            foreach (JToken itemToken in array)
            {
                if (itemToken == null || itemToken.Type != JTokenType.Object)
                {
                    return false;
                }

                JObject entryObj = (JObject)itemToken;

                foreach (var prop in entryObj.Properties())
                {
                    if (!AllowedDropEntryFields.Contains(prop.Name))
                    {
                        return false;
                    }
                }

                JToken itemProp = entryObj["item"];
                JToken probProp = entryObj["probability"];
                JToken quantProp = entryObj["quantity"];

                if (itemProp == null || probProp == null || quantProp == null)
                {
                    return false;
                }

                if (itemProp.Type != JTokenType.Integer)
                {
                    return false;
                }

                if (probProp.Type != JTokenType.Float && probProp.Type != JTokenType.Integer)
                {
                    return false;
                }

                if (quantProp.Type != JTokenType.Integer)
                {
                    return false;
                }

                int item = itemProp.Value<int>();
                float probability = probProp.Value<float>();
                int quantity = quantProp.Value<int>();

                if (item <= 0)
                {
                    return false;
                }

                if (probability < 0f || probability > 1f)
                {
                    return false;
                }

                if (quantity <= 0)
                {
                    return false;
                }

                list.Add(new DropEntry
                {
                    item = item,
                    probability = probability,
                    quantity = quantity
                });
            }

            entries = list.AsReadOnly();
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

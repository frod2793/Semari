using UnityEngine;
using System.Collections.Generic;
using System.Linq;

namespace GW_Devpirot.Items
{
    /// <summary>
    /// [기능]: 프로젝트 내의 모든 아이템 데이터를 관리하는 데이터베이스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [CreateAssetMenu(fileName = "ItemDatabase", menuName = "GW_Devpirot/Item Database")]
    public class ItemDatabase : ScriptableObject
    {
        [SerializeField] private List<ItemData> m_allItemData;

        /// <summary>
        /// [기능]: 등록된 모든 아이템 데이터 목록을 반환합니다.
        /// </summary>
        public IReadOnlyList<ItemData> AllItems => m_allItemData;

        private Dictionary<int, ItemData> m_itemCache;

        public ItemData GetItem(int id)
        {
            if (m_allItemData == null || m_allItemData.Count == 0)
            {
                Debug.LogError("[ItemDatabase] 아이템 데이터 목록이 비어있습니다. 에셋 설정을 확인하세요.");
                return null;
            }

            if (m_itemCache == null || m_itemCache.Count != m_allItemData.Count)
            {
                // [Optimization]: 중복 ID 체크 포함하여 캐시 생성
                m_itemCache = new Dictionary<int, ItemData>();
                foreach (var data in m_allItemData)
                {
                    if (data == null) continue;
                    if (m_itemCache.ContainsKey(data.ID))
                    {
                        Debug.LogError($"[ItemDatabase] 중복된 ID 감지: {data.ID} ({data.ItemName})");
                        continue;
                    }
                    m_itemCache.Add(data.ID, data);
                }
            }

            if (m_itemCache.TryGetValue(id, out var foundData))
            {
                return foundData;
            }

            Debug.LogWarning($"[ItemDatabase] ID {id}인 아이템을 찾을 수 없습니다. (에셋 목록에 ID가 누락되었는지 확인하십시오.)");
            return null;
        }
    }
}

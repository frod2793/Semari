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

        private Dictionary<int, ItemData> m_itemCache;

        public ItemData GetItem(int id)
        {
            if (m_itemCache == null || m_itemCache.Count != m_allItemData.Count)
            {
                m_itemCache = m_allItemData.ToDictionary(x => x.ID, x => x);
            }

            if (m_itemCache.TryGetValue(id, out var data))
            {
                return data;
            }

            Debug.LogWarning($"[ItemDatabase] ID {id}인 아이템을 찾을 수 없습니다.");
            return null;
        }
    }
}

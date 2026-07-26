using Fusion;
using GW_Devpirot.Items.Lab;
using UnityEngine;

namespace GW_Devpirot.Items
{
    /// <summary>
    /// [기능]: 연구소 아이템의 권위 기반 체력, 파괴 표시 및 이모지 카드 드롭을 처리합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [RequireComponent(typeof(ItemPickup))]
    public sealed class LabItemDestructible : NetworkBehaviour, IDestructible
    {
        [Networked]
        public float CurrentHealth { get; set; }

        [Networked, OnChangedRender(nameof(OnDestroyedChanged))]
        public NetworkBool IsDestroyed { get; set; }

        private TickTimer m_despawnTimer;
        private ItemPickup m_itemPickup;

        public override void Spawned()
        {
            m_itemPickup = GetComponent<ItemPickup>();
            if (HasStateAuthority && m_itemPickup.ItemData is LabItemData itemData)
            {
                CurrentHealth = itemData.MaxHealth;
            }

            ApplyDestroyedPresentation();
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || !IsDestroyed || !m_despawnTimer.Expired(Runner))
            {
                return;
            }

            m_despawnTimer = TickTimer.None;
            if (Object != null && Object.IsValid)
            {
                Runner.Despawn(Object);
            }
        }

        /// <summary>
        /// [기능]: 상태 권위에서만 양수 피해를 적용하고 최초 치명타 한 번만 파괴를 처리합니다.
        /// </summary>
        public bool ApplyDamage(float damage)
        {
            if (damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage) || !HasStateAuthority || IsDestroyed)
            {
                return false;
            }

            m_itemPickup ??= GetComponent<ItemPickup>();
            if (m_itemPickup.ItemData is not LabItemData itemData || !itemData.IsDestructible)
            {
                return false;
            }

            float remainingHealth = Mathf.Max(0f, CurrentHealth - damage);
            CurrentHealth = remainingHealth;
            if (remainingHealth > 0f)
            {
                return true;
            }

            IsDestroyed = true;
            ApplyDestroyedPresentation();
            SpawnDrops(itemData);
            m_despawnTimer = TickTimer.CreateFromTicks(Runner, 1);
            return true;
        }

        public void OnDamage(float amount, Vector3 point, Vector3 direction)
        {
            ApplyDamage(amount);
        }

        private void OnDestroyedChanged()
        {
            ApplyDestroyedPresentation();
        }

        private void ApplyDestroyedPresentation()
        {
            bool isDestroyed = IsDestroyed;
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int index = 0; index < renderers.Length; index++)
            {
                renderers[index].enabled = !isDestroyed;
            }

            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            for (int index = 0; index < colliders.Length; index++)
            {
                colliders[index].enabled = !isDestroyed;
            }
        }

        private void SpawnDrops(LabItemData itemData)
        {
            if (itemData.DropCount == 0)
            {
                return;
            }

            EmojiCardData[] cards = itemData.DropTable != null
                ? itemData.DropTable.DrawMany(itemData.DropCount, Random.Range)
                : System.Array.Empty<EmojiCardData>();
            if (cards.Length != itemData.DropCount)
            {
                Debug.LogError($"[LabItemDestructible] {name}의 카드 드롭 선택에 실패했습니다.", this);
                return;
            }

            for (int index = 0; index < cards.Length; index++)
            {
                if (cards[index] == null || cards[index].WorldPrefab == null)
                {
                    Debug.LogError($"[LabItemDestructible] {name}의 카드 월드 프리팹이 누락되었습니다.", this);
                    return;
                }
            }

            for (int index = 0; index < cards.Length; index++)
            {
                EmojiCardData card = cards[index];
                Runner.Spawn(
                    card.WorldPrefab,
                    transform.position,
                    Quaternion.identity,
                    null,
                    (runner, spawnedObject) =>
                    {
                        ItemPickup pickup = spawnedObject.GetComponentInChildren<ItemPickup>();
                        if (pickup != null)
                        {
                            pickup.SetItemID(card.ID);
                        }
                    });
            }
        }
    }
}

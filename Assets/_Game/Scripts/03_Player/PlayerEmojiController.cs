using UnityEngine;
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Items;
using GW_Devpirot.Projectiles;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어의 이모지 카드 투척 기능을 제어합니다.
    /// [작성자]: 윤승종 (수정: Antigravity)
    /// [수정 날짜]: 2026-02-12
    /// [마지막 수정 작성자]: Antigravity
    /// [수정 내용]: NetworkInputData 필드 변경 반영 및 코드 스타일 정리
    /// </summary>
    public class PlayerEmojiController : NetworkBehaviour
    {
        #region 설정 및 참조 (Settings & References)
        [Header("투척 설정")]
        [SerializeField] private float m_throwForce = 15.0f;
        [SerializeField] private float m_throwUpwardForce = 2.0f;
        [SerializeField] private float m_cooldown = 0.5f;
        [SerializeField] private Vector3 m_spawnOffset = new Vector3(0, 1.5f, 0.5f);

        [Header("테스트 데이터")]
        [SerializeField] private EmojiCardData m_defaultCard;

        private PlayerInventory m_inventory;

        [Networked] private TickTimer ThrowCooldown { get; set; }
        [Networked] private NetworkButtons m_prevButtons { get; set; }
        #endregion

        #region 네트워크 생명주기 (Network Lifecycle)
        public override void Spawned()
        {
            m_inventory = GetComponent<PlayerInventory>();
        }

        public override void FixedUpdateNetwork()
        {
            if (GetInput(out NetworkInputData data))
            {
                if (data.Buttons.WasPressed(m_prevButtons, MyButtons.Throw))
                {
                    TryThrowCard(data);
                }
                m_prevButtons = data.Buttons;
            }
        }
        #endregion

        #region 내부 투척 로직 (Internal Throw Logic)
        private void TryThrowCard(NetworkInputData input)
        {
            if (!ThrowCooldown.ExpiredOrNotRunning(Runner)) return;

            if (m_inventory == null) m_inventory = GetComponent<PlayerInventory>();
            
            int selectedIndex = m_inventory.SelectedSlotIndex;
            InventoryItem item = m_inventory.Items[selectedIndex];

            if (item.IsEmpty)
            {
                 Debug.LogWarning("[PlayerEmojiController] 선택된 슬롯이 비어있습니다.");
                 return;
            }

            if (NetworkManager.Instance == null || NetworkManager.Instance.ItemDatabase == null) return;
            
            ItemData data = NetworkManager.Instance.ItemDatabase.GetItem(item.ItemID);
            var emojiCard = data as EmojiCardData;

            if (emojiCard == null || emojiCard.ProjectilePrefab == null)
            {
                Debug.LogWarning($"[PlayerEmojiController] 선택된 아이템({data?.ItemName})은 이모지 카드가 아닙니다.");
                return;
            }

            if (Runner.IsServer)
            {
                SpawnProjectile(input, emojiCard);
                m_inventory.RPC_ConsumeItem(selectedIndex, 1);
            }

            ThrowCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
        }

        private void SpawnProjectile(NetworkInputData input, EmojiCardData card)
        {
            Vector3 spawnPos = transform.position + (transform.rotation * m_spawnOffset);
            
            // 시선 방향 (Pitch/Yaw 적용)
            Quaternion lookRotation = Quaternion.Euler(input.Pitch, input.Yaw, 0);
            Vector3 throwDir = lookRotation * Vector3.forward;

            // [New]: 투사체 생성 시 onBeforeSpawn 콜백을 통해 데이터를 초기화합니다 (v26: ItemPickup ID도 함께 할당)
            NetworkObject no = Runner.Spawn(card.ProjectilePrefab, spawnPos, lookRotation, Object.InputAuthority, (runner, obj) => 
            {
                if (obj.TryGetComponent(out EmojiProjectile projectile))
                {
                    projectile.Initialize(card.ID);
                }

                // [V30]: ItemPickup이 자식 오브젝트(예: world_card)에 있을 수 있으므로 InChildren으로 탐색합니다.
                var pickup = obj.GetComponentInChildren<ItemPickup>(true);
                if (pickup != null)
                {
                    pickup.SetItemID(card.ID);
                }
            });
            
            if (no.TryGetComponent(out Rigidbody rb))
            {
                Vector3 force = (throwDir * m_throwForce) + (Vector3.up * m_throwUpwardForce);
                rb.AddForce(force, ForceMode.Impulse);
                rb.AddTorque(Random.insideUnitSphere * 10f, ForceMode.Impulse);
            }
            
            Debug.Log($"[PlayerEmojiController] '{card.ItemName}'(ID: {card.ID}) 투척 완료.");
        }
        #endregion
    }
}


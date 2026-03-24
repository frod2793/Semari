using UnityEngine;
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Items;
using GW_Devpirot.Projectiles;
using VContainer;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [설명]: 플레이어의 이모지 카드 투척 기능을 제어합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerEmojiController : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("투척 설정")]
        [SerializeField] private float m_throwForce = 15.0f;
        [SerializeField] private float m_throwUpwardForce = 2.0f;
        [SerializeField] private float m_cooldown = 0.5f;
        [SerializeField] private Vector3 m_spawnOffset = new Vector3(0, 1.5f, 0.5f);

        [Header("테스트 데이터")]
        [SerializeField] private EmojiCardData m_defaultCard;
        #endregion

        #region 내부 필드
        /// <summary>
        /// [설명]: 플레이어의 인벤토리 컴포넌트 참조입니다.
        /// </summary>
        private PlayerInventory m_inventory;

        /// <summary>
        /// [설명]: 투척 쿨타임을 관리하는 네트워크 타이머입니다.
        /// </summary>
        [Networked] private TickTimer m_throwCooldown { get; set; }

        /// <summary>
        /// [설명]: 이전 프레임의 버튼 입력 상태입니다.
        /// </summary>
        [Networked] private NetworkButtons m_prevButtons { get; set; }

        /// <summary>
        /// [설명]: 의존성 주입된 네트워크 매니저입니다.
        /// </summary>
        [Inject] private NetworkManager m_networkManagerInjected;
        #endregion

        #region 유니티 생명주기
        public override void Spawned()
        {
            m_inventory = GetComponent<PlayerInventory>();
            EnsureDependencies();
            Debug.Log($"[PlayerEmojiController] Spawned: Inventory={(m_inventory != null ? "OK" : "NULL")}, NetManager={(m_networkManagerInjected != null ? "OK" : "NULL")}");
        }

        private void EnsureDependencies()
        {
            if (m_networkManagerInjected == null)
            {
                m_networkManagerInjected = FindFirstObjectByType<NetworkManager>();
                if (m_networkManagerInjected != null)
                {
                    Debug.Log("[PlayerEmojiController] NetworkManager 수동 할당 성공 (DI 폴백)");
                }
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (GetInput(out NetworkInputData data))
            {
                if (data.Buttons.WasPressed(m_prevButtons, MyButtons.Throw))
                {
                    Debug.Log($"[PlayerEmojiController] Throw 버튼 입력 감지 (Authority: {Object.HasStateAuthority})");
                    TryThrowCard(data);
                }
                m_prevButtons = data.Buttons;
            }
        }
        #endregion

        #region 내부 로직
        private void TryThrowCard(NetworkInputData input)
        {
            if (!m_throwCooldown.ExpiredOrNotRunning(Runner)) return;

            if (m_inventory == null) m_inventory = GetComponent<PlayerInventory>();
            
            int selectedIndex = m_inventory.SelectedSlotIndex;
            InventoryItem item = m_inventory.Items[selectedIndex];

            if (item.IsEmpty)
            {
                 Debug.LogWarning("[PlayerEmojiController] 선택된 슬롯이 비어있습니다.");
                 return;
            }

            if (m_networkManagerInjected == null) EnsureDependencies();
            
            if (m_networkManagerInjected == null || m_networkManagerInjected.ItemDatabase == null)
            {
                Debug.LogError("[PlayerEmojiController] ItemDatabase에 접근할 수 없습니다!");
                return;
            }
            ItemData data = m_networkManagerInjected.ItemDatabase.GetItem(item.ItemID);
            var emojiCard = data as EmojiCardData;

            if (emojiCard == null || emojiCard.ProjectilePrefab == null)
            {
                Debug.LogWarning($"[PlayerEmojiController] 선택된 아이템({(data != null ? data.ItemName : "NULL")})은 이모지 카드가 아닙니다.");
                return;
            }

            if (Runner.IsServer)
            {
                SpawnProjectile(input, emojiCard, item.RecoveryCount);
                m_inventory.RPC_ConsumeItem(selectedIndex, 1);
            }

            m_throwCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
        }

        private void SpawnProjectile(NetworkInputData input, EmojiCardData card, int recoveryCount)
        {
            Vector3 spawnPos = transform.position + (transform.rotation * m_spawnOffset);
            
            // 시선 방향 (Pitch/Yaw 적용)
            Quaternion lookRotation = Quaternion.Euler(input.Pitch, input.Yaw, 0);
            Vector3 throwDir = lookRotation * Vector3.forward;

            // [Request]: 투사체 프리펩 자체의 로테이션도 항상 0,0,0으로 초기화하여 생성
            NetworkObject no = Runner.Spawn(card.ProjectilePrefab, spawnPos, Quaternion.identity, Object.InputAuthority, (runner, obj) => 
            {
                if (obj.TryGetComponent(out EmojiProjectile projectile))
                {
                    projectile.Initialize(card.ID, throwDir, recoveryCount);
                    Debug.Log($"[PlayerEmojiController] Initializing Projectile: ID={card.ID}, Recovery={recoveryCount}");
                }

                // [V30]: ItemPickup이 자식 오브젝트(예: world_card)에 있을 수 있으므로 InChildren으로 탐색합니다.
                var pickup = obj.GetComponentInChildren<ItemPickup>(true);
                if (pickup != null)
                {
                    Debug.Log($"[PlayerEmojiController] Spawn 내부 진입 - ItemPickup 발견. ID 주입 시도: {card.ID}, Recovery: {recoveryCount}");
                    pickup.SetItemID(card.ID);
                    pickup.RecoveryCount = recoveryCount;
                }
                else
                {
                    Debug.LogError("[PlayerEmojiController] Spawn 내부 진입 - ItemPickup을 찾을 수 없습니다!");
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


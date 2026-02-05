using UnityEngine;
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Items;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어의 이모지 카드 투척 기능을 제어합니다.
    /// [작성자]: 윤승종
    /// [수정]: AntiGravity (Clean Code & SRP)
    /// </summary>
    public class PlayerEmojiController : NetworkBehaviour
    {
        [Header("투척 설정")]
        [SerializeField] private float m_throwForce = 15.0f;
        [SerializeField] private float m_throwUpwardForce = 2.0f;
        [SerializeField] private float m_cooldown = 0.5f;
        [SerializeField] private Vector3 m_spawnOffset = new Vector3(0, 1.5f, 0.5f);

        [Header("테스트 데이터 (Fallback)")]
        [SerializeField] private EmojiCardData m_defaultCard; // 인벤토리에 실물이 없을 때의 테스트용 (또는 null)

        private PlayerInventory m_inventory;

        [Networked] private TickTimer ThrowCooldown { get; set; }
        [Networked] private NetworkButtons m_prevButtons { get; set; }

        public override void Spawned()
        {
            m_inventory = GetComponent<PlayerInventory>();
        }

        public override void FixedUpdateNetwork()
        {
            if (GetInput(out NetworkInputData data))
            {
                if (data.buttons.WasPressed(m_prevButtons, MyButtons.Throw))
                {
                    TryThrowCard(data);
                }
                m_prevButtons = data.buttons;
            }
        }

        private void TryThrowCard(NetworkInputData input)
        {
            if (!ThrowCooldown.ExpiredOrNotRunning(Runner)) return;

            // [Step 1] 인벤토리에서 현재 선택된 아이템 정보 가져오기
            if (m_inventory == null) m_inventory = GetComponent<PlayerInventory>();
            
            int selectedIndex = m_inventory.SelectedSlotIndex;
            InventoryItem item = m_inventory.Items[selectedIndex];

            if (item.IsEmpty)
            {
                 Debug.LogWarning("[PlayerEmojiController] 선택된 슬롯이 비어있습니다.");
                 return;
            }

            // [Step 2] 아이템 데이터 로드 및 타입 확인
            if (NetworkManager.Instance == null || NetworkManager.Instance.ItemDatabase == null) return;
            
            ItemData data = NetworkManager.Instance.ItemDatabase.GetItem(item.ItemID);
            var emojiCard = data as EmojiCardData;

            if (emojiCard == null || emojiCard.ProjectilePrefab == null)
            {
                Debug.LogWarning($"[PlayerEmojiController] 선택된 아이템({data?.ItemName})은 이모지 카드가 아닙니다.");
                return;
            }

            // [Step 3] 투척 실행
            if (Runner.IsServer)
            {
                SpawnProjectile(input, emojiCard);
                
                // [Step 4] 수량 소모
                m_inventory.RPC_ConsumeItem(selectedIndex, 1);
            }

            // 쿨타임 설정
            ThrowCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
        }

        private void SpawnProjectile(NetworkInputData input, EmojiCardData card)
        {
            // 발사 위치 및 방향 계산
            Vector3 spawnPos = transform.position + (transform.rotation * m_spawnOffset);
            
            // 시선 방향 (Pitch/Yaw 적용)
            Quaternion lookRotation = Quaternion.Euler(input.pitch, input.yaw, 0);
            Vector3 throwDir = lookRotation * Vector3.forward;

            // 투사체 생성
            NetworkObject no = Runner.Spawn(card.ProjectilePrefab, spawnPos, lookRotation, Object.InputAuthority);
            
            // 물리 힘 적용
            Rigidbody rb = no.GetComponent<Rigidbody>();
            if (rb != null)
            {
                Vector3 force = (throwDir * m_throwForce) + (Vector3.up * m_throwUpwardForce);
                rb.AddForce(force, ForceMode.Impulse);
                
                // 회전 효과 (선택사항)
                rb.AddTorque(Random.insideUnitSphere * 10f, ForceMode.Impulse);
            }
            
            Debug.Log($"[PlayerEmojiController] '{card.ItemName}' 투척 완료! (남은 수량 차감 요청됨)");
        }
    }
}

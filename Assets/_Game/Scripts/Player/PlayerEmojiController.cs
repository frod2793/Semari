using UnityEngine;
using Fusion;
using GW_Devpirot.Network;
using GW_Devpirot.Items;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어의 이모지 카드 투척 기능을 제어합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerEmojiController : NetworkBehaviour
    {
        [Header("투척 설정")]
        [SerializeField] private float m_throwForce = 15.0f;
        [SerializeField] private float m_throwUpwardForce = 2.0f;
        [SerializeField] private float m_cooldown = 0.5f;
        [SerializeField] private Vector3 m_spawnOffset = new Vector3(0, 1.5f, 0.5f);

        [Header("테스트 데이터")]
        [SerializeField] private EmojiCardData m_defaultCard; // 테스트용 기본 카드

        [Networked] private TickTimer ThrowCooldown { get; set; }
        [Networked] private NetworkButtons _prevButtons { get; set; }

        public override void FixedUpdateNetwork()
        {
            if (GetInput(out NetworkInputData data))
            {
                if (data.buttons.WasPressed(_prevButtons, MyButtons.Throw))
                {
                    TryThrowCard(data);
                }
                _prevButtons = data.buttons;
            }
        }

        private void TryThrowCard(NetworkInputData input)
        {
            if (ThrowCooldown.ExpiredOrNotRunning(Runner))
            {
                // [Validation] 카드 데이터 확인
                // TODO: 실제 인벤토리나 덱 시스템과 연동 필요 (현재는 테스트용 카드 사용)
                if (m_defaultCard == null || m_defaultCard.ProjectilePrefab == null)
                {
                    Debug.LogWarning("[PlayerEmojiController] 투척할 카드 데이터가 없습니다.");
                    return;
                }

                // [Action] 투척
                if (Runner.IsServer)
                {
                     SpawnProjectile(input);
                }
                
                // 쿨타임 설정
                ThrowCooldown = TickTimer.CreateFromSeconds(Runner, m_cooldown);
            }
        }

        private void SpawnProjectile(NetworkInputData input)
        {
            // 발사 위치 및 방향 계산
            Vector3 spawnPos = transform.position + (transform.rotation * m_spawnOffset);
            
            // 시선 방향 (Pitch/Yaw 적용)
            Quaternion lookRotation = Quaternion.Euler(input.pitch, input.yaw, 0);
            Vector3 throwDir = lookRotation * Vector3.forward;

            // 투사체 생성
            NetworkObject no = Runner.Spawn(m_defaultCard.ProjectilePrefab, spawnPos, lookRotation, Object.InputAuthority);
            
            // 물리 힘 적용
            Rigidbody rb = no.GetComponent<Rigidbody>();
            if (rb != null)
            {
                Vector3 force = (throwDir * m_throwForce) + (Vector3.up * m_throwUpwardForce);
                rb.AddForce(force, ForceMode.Impulse);
                
                // 회전 효과 (선택사항)
                rb.AddTorque(Random.insideUnitSphere * 10f, ForceMode.Impulse);
            }
            else
            {
                 Debug.LogError("[PlayerEmojiController] 생성된 투사체에 Rigidbody가 없습니다!");
            }
            
            Debug.Log($"[PlayerEmojiController] 카드 투척 완료! (Force: {m_throwForce})");
        }
    }
}

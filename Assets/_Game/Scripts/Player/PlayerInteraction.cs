using Fusion;
using UnityEngine;
using GW_Devpirot.Items;

using GW_Devpirot.Network;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어의 상호작용(아이템 습득 등) 로직을 처리합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerInteraction : NetworkBehaviour
    {
        [Header("상호작용 설정 (Interaction Settings)")]
        [SerializeField] private float m_interactionRange = 3.0f;
        [SerializeField] private LayerMask m_interactionLayer;

        [Networked] private NetworkButtons m_previousButtons { get; set; }

        private PlayerInputHandler m_inputHandler;
        private PlayerInventory m_inventory;

        public override void Spawned()
        {
            m_inputHandler = GetComponent<PlayerInputHandler>();
            m_inventory = GetComponent<PlayerInventory>();
        }

        public override void FixedUpdateNetwork()
        {
            if (GetInput(out NetworkInputData input))
            {
                // [Feature] 상호작용 버튼(E) 체크
                if (input.buttons.WasPressed(m_previousButtons, MyButtons.Interact))
                {
                    PerformInteraction();
                }

                // 버튼 상태 저장 (다음 프레임 비교용)
                m_previousButtons = input.buttons;
            }
        }

        private void PerformInteraction()
        {
            // 카메라 방향으로 레이캐스트
            Ray ray = new Ray(Camera.main.transform.position, Camera.main.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, m_interactionRange, m_interactionLayer))
            {
                var pickup = hit.collider.GetComponent<ItemPickup>();
                if (pickup != null)
                {
                    Debug.Log($"[상호작용] 아이템 발견: {pickup.ItemData.ItemName}");
                    m_inventory.RPC_TryAddItem(pickup.ItemData.ID, pickup.Amount);
                    pickup.RPC_Collect();
                    
                    // [UX] 즉각적인 피드백을 위해 로컬에서 콜라이더 비활성화 (Raycast 재감지 방지)
                    if (hit.collider != null) hit.collider.enabled = false;

                    // UI 숨김 및 감지 초기화
                    GW_Devpirot.UI.InteractionUI.Instance.Hide();
                    m_lastDetectedPickup = null;
                }
            }
        }


        private void Update()
        {
            // [UI Display] 로컬 플레이어만 UI 갱신
            if (Object != null && Object.HasInputAuthority)
            {
                CheckForInteractableUI();
            }
        }

        private ItemPickup m_lastDetectedPickup;
        private Camera m_mainCamera; // [Optimization] Camera.main 캐싱

        private void CheckForInteractableUI()
        {
            if (GW_Devpirot.UI.InteractionUI.Instance == null) return;
            
            // [Optimization] Camera.main 캐싱 (매 프레임 접근 방지)
            if (m_mainCamera == null) m_mainCamera = Camera.main;
            if (m_mainCamera == null) return;

            Ray ray = new Ray(m_mainCamera.transform.position, m_mainCamera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, m_interactionRange, m_interactionLayer))
            {
                var pickup = hit.collider.GetComponent<ItemPickup>();
                if (pickup != null)
                {
                    // [Optimization] 타겟이 변경되었을 때만 로그 출력 및 UI 갱신 (GC 최소화)
                    if (m_lastDetectedPickup != pickup)
                    {
                        Debug.Log($"[상호작용] 아이템 발견: {pickup.ItemData.ItemName}");
                        m_lastDetectedPickup = pickup;
                        
                        // UI 갱신 (한글화)
                        GW_Devpirot.UI.InteractionUI.Instance.Show($"[E] {pickup.ItemData.ItemName} 획득");
                    }
                    return;
                }
            }

            // 아무것도 감지되지 않음
            if (m_lastDetectedPickup != null)
            {
                m_lastDetectedPickup = null;
                // 감지 대상을 잃었을 때만 숨김 처리
                GW_Devpirot.UI.InteractionUI.Instance.Hide();
            }
        }

        private void OnDrawGizmosSelected()
        {
            // 상호작용 범위 시각화
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, m_interactionRange);
        }
    }
}

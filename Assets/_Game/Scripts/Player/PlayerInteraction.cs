using Fusion;
using UnityEngine;
using GW_Devpirot.Items;
using GW_Devpirot.Network;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [기능]: 플레이어의 상호작용(아이템 습득 등) 로직을 처리합니다.
    /// [작성자]: 윤승종 (수정: Antigravity)
    /// [수정 날짜]: 2026-02-12
    /// [마지막 수정 작성자]: Antigravity
    /// [수정 내용]: NetworkInputData 필드 변경 반영 및 코드 스타일 정리
    /// </summary>
    public class PlayerInteraction : NetworkBehaviour
    {
        #region 설정 및 참조 (Settings & References)
        [Header("상호작용 설정")]
        [SerializeField] private float m_interactionRange = 3.0f;
        [SerializeField] private LayerMask m_interactionLayer;

        [Networked] private NetworkButtons m_previousButtons { get; set; }

        private PlayerInputHandler m_inputHandler;
        private PlayerInventory m_inventory;
        private ItemPickup m_lastDetectedPickup;
        private Camera m_mainCamera;
        #endregion

        #region 네트워크 생명주기 (Network Lifecycle)
        public override void Spawned()
        {
            m_inputHandler = GetComponent<PlayerInputHandler>();
            m_inventory = GetComponent<PlayerInventory>();
        }

        public override void FixedUpdateNetwork()
        {
            if (GetInput(out NetworkInputData input))
            {
                // 상호작용 버튼(E) 체크
                if (input.Buttons.WasPressed(m_previousButtons, MyButtons.Interact))
                {
                    PerformInteraction();
                }

                m_previousButtons = input.Buttons;
            }
        }
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        private void Update()
        {
            // 로컬 플레이어만 UI 갱신
            if (Object != null && Object.HasInputAuthority)
            {
                CheckForInteractableUI();
            }
        }
        #endregion

        #region 내부 상호작용 로직 (Internal Interaction Logic)
        private void PerformInteraction()
        {
            if (m_mainCamera == null) m_mainCamera = Camera.main;
            if (m_mainCamera == null) return;

            Ray ray = new Ray(m_mainCamera.transform.position, m_mainCamera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, m_interactionRange, m_interactionLayer))
            {
                var pickup = hit.collider.GetComponent<ItemPickup>();
                if (pickup != null)
                {
                    Debug.Log($"[상호작용] 아이템 발견: {pickup.ItemData.ItemName}");
                    m_inventory.RPC_TryAddItem(pickup.ItemData.ID, pickup.Amount);
                    pickup.RPC_Collect();
                    
                    if (hit.collider != null) hit.collider.enabled = false;

                    GW_Devpirot.UI.InteractionUI.Instance.Hide();
                    m_lastDetectedPickup = null;
                }
            }
        }

        private void CheckForInteractableUI()
        {
            if (GW_Devpirot.UI.InteractionUI.Instance == null) return;
            
            if (m_mainCamera == null) m_mainCamera = Camera.main;
            if (m_mainCamera == null) return;

            Ray ray = new Ray(m_mainCamera.transform.position, m_mainCamera.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, m_interactionRange, m_interactionLayer))
            {
                var pickup = hit.collider.GetComponent<ItemPickup>();
                if (pickup != null)
                {
                    if (m_lastDetectedPickup != pickup)
                    {
                        m_lastDetectedPickup = pickup;
                        GW_Devpirot.UI.InteractionUI.Instance.Show($"[E] {pickup.ItemData.ItemName} 획득");
                    }
                    return;
                }
            }

            if (m_lastDetectedPickup != null)
            {
                m_lastDetectedPickup = null;
                GW_Devpirot.UI.InteractionUI.Instance.Hide();
            }
        }
        #endregion

        #region 디버깅 (Debugging)
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, m_interactionRange);
        }
        #endregion
    }
}


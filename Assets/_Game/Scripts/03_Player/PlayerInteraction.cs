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
            float sphereRadius = 0.25f; // 반경을 0.25f로 약간 확장

            // [Fix]: SphereCastAll로 모든 충돌체를 검사하여 정확한 ItemPickup 대상을 찾음
            RaycastHit[] hits = Physics.SphereCastAll(ray, sphereRadius, m_interactionRange, m_interactionLayer);
            Debug.Log($"[Interact] SphereCastAll Hits={hits.Length}");
            
            foreach (var hit in hits)
            {
                var pickup = hit.collider.GetComponentInParent<ItemPickup>();
                if (pickup != null)
                {
                    Debug.Log($"[상호작용] 아이템 발견: {pickup.ItemData.ItemName} (Distance: {hit.distance})");
                    m_inventory.RPC_TryAddItem(pickup.ItemData.ID, pickup.Amount);
                    pickup.RPC_Collect();
                    
                    // 아이템 수집 후 서버 흐름에 의해 Despawn되므로 로컬 콜라이더 비활성화는 불필요합니다.
                    // (필요시 로컬 피드백용으로만 남겨두고 서버 흐름에 맡깁니다.)

                    GW_Devpirot.UI.InteractionUI.Instance.Hide();
                    m_lastDetectedPickup = null;
                    return; // 첫 번째 유효한 아이템 획득 시 종료
                }
            }

            // Fallback: 정면 레이캐스트로 아무것도 못 찾았을 때 카메라 근처 아이템 탐색
            Collider[] overlaps = Physics.OverlapSphere(m_mainCamera.transform.position + m_mainCamera.transform.forward * 1.5f, 1.5f, m_interactionLayer);
            foreach (var collider in overlaps)
            {
                var pickup = collider.GetComponentInParent<ItemPickup>();
                if (pickup != null)
                {
                    Debug.Log($"[상호작용] Fallback 탐색으로 아이템 발견: {pickup.ItemData.ItemName}");
                    m_inventory.RPC_TryAddItem(pickup.ItemData.ID, pickup.Amount);
                    pickup.RPC_Collect();
                    GW_Devpirot.UI.InteractionUI.Instance.Hide();
                    m_lastDetectedPickup = null;
                    return;
                }
            }
            Debug.Log("[Interact] 상호작용 대상 아이템 미발견: SphereCastAll 및 Fallback 탐색 모두 실패");
        }

        private void CheckForInteractableUI()
        {
            if (GW_Devpirot.UI.InteractionUI.Instance == null) return;
            
            if (m_mainCamera == null) m_mainCamera = Camera.main;
            if (m_mainCamera == null) return;

            Ray ray = new Ray(m_mainCamera.transform.position, m_mainCamera.transform.forward);
            float sphereRadius = 0.25f;

            RaycastHit[] hits = Physics.SphereCastAll(ray, sphereRadius, m_interactionRange, m_interactionLayer);
            foreach (var hit in hits)
            {
                var pickup = hit.collider.GetComponentInParent<ItemPickup>();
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

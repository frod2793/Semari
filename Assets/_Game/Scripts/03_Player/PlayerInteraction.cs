using Fusion;
using UnityEngine;
using GW_Devpirot.Items;
using GW_Devpirot.Network;
using GW_Devpirot.UI;

namespace GW_Devpirot.Player
{
    /// <summary>
    /// [설명]: 플레이어의 상호작용(아이템 습득, 오브젝트 조작 등) 로직을 통합 관리하는 클래스입니다.
    /// IInteractable 인터페이스를 활용하여 구체 클래스에 의존하지 않는 유연한 구조를 가집니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class PlayerInteraction : NetworkBehaviour
    {
        #region 에디터 설정
        [Header("상호작용 범위 설정")]
        [SerializeField, Tooltip("[설명]: 상호작용이 가능한 최대 거리입니다.")]
        private float m_interactionRange = 3.0f;

        [SerializeField, Tooltip("[설명]: 상호작용 가능한 대상들의 레이어입니다.")]
        private LayerMask m_interactionLayer;
        #endregion

        #region 내부 필드
        [Networked] private NetworkButtons m_previousButtons { get; set; }

        private IInteractable m_lastDetectedInteractable;
        private Camera m_mainCamera;
        private SimpleNetworkPlayerController m_playerController;
        #endregion

        #region 네트워크 생명주기
        public override void Spawned()
        {
            m_playerController = GetComponent<SimpleNetworkPlayerController>();
        }

        public override void FixedUpdateNetwork()
        {
            // 입력 권한이 있는 경우에만 처리
            if (GetInput(out NetworkInputData input))
            {
                // [진단]: 버튼 입력 감지
                if (input.Buttons.WasPressed(m_previousButtons, MyButtons.Interact))
                {
                    Debug.Log($"[Interaction] 상호작용 버튼(E) 입력 감지 (권한: {HasInputAuthority})");
                    PerformInteraction();
                }

                m_previousButtons = input.Buttons;
            }
        }
        #endregion

        #region 유니티 생명주기
        private void Update()
        {
            // 로컬 클라이언트에서만 UI 피드백을 위해 대상을 상시 감지합니다.
            if (Object != null && Object.HasInputAuthority)
            {
                UpdateInteractionUI();
            }
        }
        #endregion

        #region 내부 상호작용 로직
        /// <summary>
        /// [설명]: 실제로 상호작용을 실행하는 핵심 메서드입니다.
        /// </summary>
        private void PerformInteraction()
        {
            IInteractable target = GetLookInteractable();
            if (target != null)
            {
                Debug.Log($"[Interaction] 대상 발견: {target.GetInteractText()} (상호작용 가능: {target.CanInteract()})");
                if (target.CanInteract())
                {
                    // [추가]: 줍기 애니메이션 재생 (서버/클라이언트 동기화)
                    if (m_playerController != null)
                    {
                        m_playerController.RPC_PlayPickUpAnimation();
                    }

                    // 전략 패턴 적용: 구체적인 타입을 몰라도 Interact를 통해 고유 로직 실행
                    target.Interact(Runner, Object.InputAuthority);
                }
            }
            else
            {
                Debug.LogWarning("[Interaction] 상호작용 대상을 찾지 못한 상태에서 실행 시도됨.");
            }
        }

        /// <summary>
        /// [설명]: 현재 바라보고 있는 방향의 상호작용 대상을 탐색하여 UI를 갱신합니다.
        /// </summary>
        private void UpdateInteractionUI()
        {
            if (InteractionUI.Instance == null) return;

            IInteractable currentInteractable = GetLookInteractable();

            if (currentInteractable != null)
            {
                if (m_lastDetectedInteractable != currentInteractable)
                {
                    m_lastDetectedInteractable = currentInteractable;
                    InteractionUI.Instance.Show(currentInteractable.GetInteractText());
                }
            }
            else if (m_lastDetectedInteractable != null)
            {
                m_lastDetectedInteractable = null;
                InteractionUI.Instance.Hide();
            }
        }

        /// <summary>
        /// [설명]: 카메라 시선을 기준으로 상호작용 가능한 객체를 찾습니다.
        /// SphereCast를 사용하여 판정 범위를 보정합니다.
        /// </summary>
        private IInteractable GetLookInteractable()
        {
            if (m_mainCamera == null) m_mainCamera = Camera.main;
            if (m_mainCamera == null) return null;

            Ray ray = new Ray(m_mainCamera.transform.position, m_mainCamera.transform.forward);
            float sphereRadius = 0.25f;

            if (Physics.SphereCast(ray, sphereRadius, out RaycastHit hit, m_interactionRange, m_interactionLayer, QueryTriggerInteraction.Collide))
            {
                var target = hit.collider.GetComponentInParent<IInteractable>();
                if (target != null)
                {
                    // Debug.Log($"[Interaction] 레이캐스트 적중: {hit.collider.gameObject.name} -> IInteractable 발견");
                }
                return target;
            }

            return null;
        }
        #endregion

        #region 디버그 로직
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, m_interactionRange);
            
            if (m_mainCamera != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawLine(m_mainCamera.transform.position, m_mainCamera.transform.position + m_mainCamera.transform.forward * m_interactionRange);
            }
        }
        #endregion
    }
}

using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Items.Lab;
using GW_Devpirot.Managers;
using UnityEngine;

namespace GW_Devpirot.Props
{
    /// <summary>
    /// [기능]: 서버에서 금고 열쇠를 판정하고 현재 목표 단계에 맞춰 문 표시를 갱신합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class VaultController : NetworkBehaviour
    {
        [SerializeField] private GameManager m_gameManager;
        [SerializeField] private Collider m_doorCollider;
        [SerializeField] private Animator m_animator;
        [SerializeField] private DoorTweenController m_doorTween;

        private readonly HashSet<NetworkId> m_handledKeyIds = new HashSet<NetworkId>();

        /// <summary>현재 금고 개방 여부를 반환합니다.</summary>
        public bool IsOpen => m_gameManager != null
            && m_gameManager.Object != null
            && m_gameManager.Object.IsValid
            && m_gameManager.ObjectivePhase == RoundObjectivePhase.VaultOpened;

        /// <summary>
        /// [기능]: 직렬화된 문 collider가 누락돼도 같은 GameObject의 필수 collider를 연결합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 금고 문 collider 필수 계약을 초기화 시 검증합니다.
        /// </summary>
        private void Awake()
        {
            ResolveReferences();
            ValidateDoorCollider();
        }

        /// <summary>
        /// [기능]: 네트워크 스폰 시 현재 목표 단계를 문 표시에 즉시 반영합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: late join에서도 현재 금고 상태와 표시를 일치시킵니다.
        /// </summary>
        public override void Spawned()
        {
            ResolveReferences();
            if (!ValidateDoorCollider())
            {
                return;
            }

            if (m_gameManager != null)
            {
                m_gameManager.OnObjectivePhaseChanged -= HandleObjectivePhaseChanged;
                m_gameManager.OnObjectivePhaseChanged += HandleObjectivePhaseChanged;
            }

            OpenVisuals(true);
        }

        /// <summary>
        /// [기능]: 목표 단계 변경 구독을 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 네트워크 despawn 뒤 중복 표시 갱신을 방지합니다.
        /// </summary>
        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            if (m_gameManager != null)
            {
                m_gameManager.OnObjectivePhaseChanged -= HandleObjectivePhaseChanged;
            }

            m_handledKeyIds.Clear();
        }

        /// <summary>
        /// [기능]: 현재 금고 상태에 맞춰 문 collider와 Animator를 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Animator 유무와 무관하게 collider 상태를 반영합니다.
        /// </summary>
        public void OpenVisuals(bool immediate = false)
        {
            ResolveReferences();
            if (!ValidateDoorCollider())
            {
                return;
            }

            if (m_gameManager == null || m_gameManager.Object == null || !m_gameManager.Object.IsValid)
            {
                return;
            }

            bool isOpen = IsOpen;
            m_doorCollider.enabled = !isOpen;

            if (m_animator != null)
            {
                m_animator.SetBool("Open", isOpen);
            }

            if (m_doorTween != null)
            {
                m_doorTween.SetOpen(isOpen, immediate);
            }
        }

        /// <summary>
        /// [기능]: 서버 권위에서 접촉한 금고 열쇠를 한 번만 판정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 동일 네트워크 열쇠의 중복 접촉을 원자적으로 차단합니다.
        /// </summary>
        private void OnTriggerEnter(Collider other)
        {
            ResolveReferences();
            if (m_gameManager == null || m_gameManager.Object == null || !m_gameManager.Object.HasStateAuthority
                || m_gameManager.ObjectivePhase != RoundObjectivePhase.Locked)
            {
                return;
            }

            ItemPickup pickup = ResolveSpawnedPickup(other, out NetworkObject keyObject);
            if (pickup == null || keyObject == null || !keyObject.IsValid || !m_handledKeyIds.Add(keyObject.Id))
            {
                return;
            }

            bool handled;
            if (pickup.ItemData is LabItemData labItemData
                && labItemData.LabKeyIdentity != LabKeyIdentity.None)
            {
                if (labItemData.LabKeyIdentity == m_gameManager.CorrectLabKeyIdentity)
                {
                    handled = m_gameManager.TryOpenVault(labItemData.LabKeyIdentity);
                }
                else if (labItemData.LabKeyIdentity == m_gameManager.TrapLabKeyIdentity)
                {
                    handled = m_gameManager.TryApplyTrapPenalty(labItemData.LabKeyIdentity);
                }
                else
                {
                    handled = false;
                }
            }
            else if (pickup.ItemData is VaultKeyData)
            {
                handled = false;
            }
            else
            {
                handled = false;
            }

            if (!handled)
            {
                m_handledKeyIds.Remove(keyObject.Id);
                return;
            }

            OpenVisuals();
            m_gameManager.Runner.Despawn(keyObject);
        }

        /// <summary>
        /// [기능]: 접촉 collider의 스폰된 금고 열쇠 데이터와 네트워크 객체를 찾습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 자식 collider와 상위 ItemPickup 구조를 모두 지원합니다.
        /// </summary>
        private static ItemPickup ResolveSpawnedPickup(Collider other, out NetworkObject keyObject)
        {
            keyObject = null;
            if (other == null)
            {
                return null;
            }

            ItemPickup pickup = other.GetComponentInParent<ItemPickup>();
            if (pickup == null)
            {
                return null;
            }

            keyObject = pickup.GetComponentInParent<NetworkObject>();
            return pickup;
        }

        /// <summary>
        /// [기능]: 직렬화 참조가 없을 때 현재 계층과 씬에서 필요한 참조를 복구합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 런타임 생성 및 late join 초기화를 지원합니다.
        /// </summary>
        private void ResolveReferences()
        {
            if (m_gameManager == null)
            {
                m_gameManager = GetComponentInParent<GameManager>();
                if (m_gameManager == null)
                {
                    m_gameManager = FindFirstObjectByType<GameManager>();
                }
            }

            if (m_doorCollider == null)
            {
                m_doorCollider = GetComponent<Collider>();
            }

            if (m_animator == null)
            {
                m_animator = GetComponent<Animator>();
            }

            if (m_doorTween == null)
            {
                m_doorTween = GetComponentInChildren<DoorTweenController>(true);
            }
        }

        /// <summary>
        /// [기능]: 문 collider 필수 참조가 실제로 연결됐는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 잘못 구성된 금고가 조용히 표시 갱신을 건너뛰지 않게 합니다.
        /// </summary>
        private bool ValidateDoorCollider()
        {
            if (m_doorCollider != null)
            {
                return true;
            }

            Debug.LogError("[VaultController] 문 Collider가 필요합니다.", this);
            enabled = false;
            return false;
        }

        /// <summary>
        /// [기능]: GameManager의 OnChangedRender 전달 이벤트에서 문 표시를 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 프록시의 목표 단계 변경을 즉시 반영합니다.
        /// </summary>
        private void HandleObjectivePhaseChanged(RoundObjectivePhase phase)
        {
            if (phase == RoundObjectivePhase.Locked)
            {
                m_handledKeyIds.Clear();
            }

            OpenVisuals();
        }
    }
}

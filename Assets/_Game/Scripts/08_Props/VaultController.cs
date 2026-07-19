using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Items;
using GW_Devpirot.Managers;
using UnityEngine;

namespace GW_Devpirot.Props
{
    /// <summary>
    /// [기능]: 서버에서 금고 열쇠를 판정하고 현재 목표 단계에 맞춰 문 표시를 갱신합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class VaultController : NetworkBehaviour
    {
        [SerializeField] private GameManager m_gameManager;
        [SerializeField] private Collider m_doorCollider;
        [SerializeField] private Animator m_animator;

        private readonly HashSet<NetworkId> m_handledKeyIds = new HashSet<NetworkId>();

        /// <summary>현재 금고 개방 여부를 반환합니다.</summary>
        public bool IsOpen => m_gameManager != null && m_gameManager.ObjectivePhase == RoundObjectivePhase.VaultOpened;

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
            if (m_gameManager != null)
            {
                m_gameManager.OnObjectivePhaseChanged -= HandleObjectivePhaseChanged;
                m_gameManager.OnObjectivePhaseChanged += HandleObjectivePhaseChanged;
            }

            OpenVisuals();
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
        public void OpenVisuals()
        {
            ResolveReferences();
            bool isOpen = IsOpen;
            if (m_doorCollider != null)
            {
                m_doorCollider.enabled = !isOpen;
            }

            if (m_animator != null)
            {
                m_animator.SetBool("Open", isOpen);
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

            VaultKeyData key = ResolveSpawnedKey(other, out NetworkObject keyObject);
            if (key == null || keyObject == null || !keyObject.IsValid || !m_handledKeyIds.Add(keyObject.Id))
            {
                return;
            }

            bool handled = key.Color == m_gameManager.CorrectKeyColor
                ? m_gameManager.TryOpenVault(key.Color)
                : key.Color == m_gameManager.TrapKeyColor && m_gameManager.TryApplyTrapPenalty(key.Color);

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
        private static VaultKeyData ResolveSpawnedKey(Collider other, out NetworkObject keyObject)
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
            return pickup.ItemData as VaultKeyData;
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
            OpenVisuals();
        }
    }
}

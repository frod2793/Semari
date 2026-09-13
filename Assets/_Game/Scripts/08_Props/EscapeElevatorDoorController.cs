using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Managers;
using UnityEngine;

namespace GW_Devpirot.Props
{
    /// <summary>
    /// [기능]: 라운드 목표 단계(금고 개방 등) 변경에 따라 탈출 엘리베이터 문 상태를 제어합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class EscapeElevatorDoorController : MonoBehaviour
    {
        [SerializeField] private GameManager m_gameManager;
        [SerializeField] private DoorTweenController m_door;

        private bool m_hasLoggedMissingReference;

        /// <summary>현재 탈출 엘리베이터 문이 열려있는지 여부를 반환합니다.</summary>
        public bool IsOpen => m_door != null && m_door.IsOpen;

        private void OnEnable()
        {
            ResolveReferences();
            if (m_gameManager != null)
            {
                m_gameManager.OnObjectivePhaseChanged -= HandleObjectivePhaseChanged;
                m_gameManager.OnObjectivePhaseChanged += HandleObjectivePhaseChanged;
            }

            RefreshFromCurrentPhase(true);
        }

        private void OnDisable()
        {
            if (m_gameManager != null)
            {
                m_gameManager.OnObjectivePhaseChanged -= HandleObjectivePhaseChanged;
            }
        }

        /// <summary>
        /// [기능]: 직렬화 참조가 없는 경우 GameManager와 DoorTweenController를 컴포넌트 탐색하여 보완 연결합니다.
        /// </summary>
        private void ResolveReferences()
        {
            if (m_gameManager == null)
            {
                m_gameManager = GetComponentInParent<GameManager>();
            }

            if (m_gameManager == null)
            {
                m_gameManager = FindFirstObjectByType<GameManager>();
            }

            if (m_door == null)
            {
                m_door = GetComponent<DoorTweenController>();
            }

            if (m_door == null)
            {
                m_door = GetComponentInChildren<DoorTweenController>();
            }

            if ((m_gameManager == null || m_door == null) && !m_hasLoggedMissingReference)
            {
                m_hasLoggedMissingReference = true;
                Debug.LogError("[EscapeElevatorDoorController] GameManager 또는 DoorTweenController 참조가 누락되었습니다.", this);
            }
        }

        /// <summary>
        /// [기능]: GameManager의 현재 목표 단계에 따라 문 개방/닫힘 상태를 적용합니다.
        /// </summary>
        public void RefreshFromCurrentPhase(bool immediate)
        {
            if (m_gameManager == null || m_door == null || m_gameManager.Object == null || !m_gameManager.Object.IsValid)
            {
                return;
            }

            ApplyObjectivePhase(m_gameManager.ObjectivePhase, immediate);
        }

        private void HandleObjectivePhaseChanged(RoundObjectivePhase phase) => ApplyObjectivePhase(phase, false);

        private void ApplyObjectivePhase(RoundObjectivePhase phase, bool immediate)
        {
            if (m_door == null)
            {
                return;
            }

            if (phase == RoundObjectivePhase.Locked)
            {
                m_door.SetOpen(false, immediate);
            }
            else if (phase == RoundObjectivePhase.VaultOpened)
            {
                m_door.SetOpen(true, immediate);
            }
        }
    }
}

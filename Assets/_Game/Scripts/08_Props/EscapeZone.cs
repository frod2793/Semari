using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Managers;
using GW_Devpirot.Player;
using UnityEngine;

namespace GW_Devpirot.Props
{
    /// <summary>
    /// [기능]: 금고 개방 후 활성 플레이어 전원이 들어오면 서버에서 탈출 완료를 요청합니다.
    /// [작성자]: 윤승종
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class EscapeZone : NetworkBehaviour
    {
        [SerializeField] private GameManager m_gameManager;
        [SerializeField] private Collider m_triggerCollider;
        [SerializeField] private GameObject m_marker;

        private const float k_CountdownDuration = 10f;

        [Networked] private TickTimer EscapeCountdown { get; set; }

        private readonly HashSet<int> m_playersInside = new HashSet<int>();
        private readonly HashSet<int> m_activePlayerIds = new HashSet<int>();
        private readonly HashSet<int> m_previousActivePlayerIds = new HashSet<int>();
        private readonly Dictionary<int, HashSet<int>> m_playerColliderIds = new Dictionary<int, HashSet<int>>();
        private readonly List<int> m_disconnectedPlayerIds = new List<int>();
        private bool m_hasAttemptedGameManagerResolution;

        /// <summary>현재 탈출 구역이 금고 개방 단계에 활성화됐는지 반환합니다.</summary>
        public bool IsActive { get; private set; }

        /// <summary>서버 권위 탈출 카운트다운이 진행 중인지 반환합니다.</summary>
        public bool IsEscapeCountdownActive => IsActive
            && Object != null
            && Object.IsValid
            && Runner != null
            && EscapeCountdown.RemainingTime(Runner).HasValue
            && EscapeCountdown.RemainingTime(Runner).Value > 0f;

        /// <summary>클라이언트/프록시가 표시할 올림 처리된 탈출 남은 초를 반환합니다.</summary>
        public int EscapeCountdownRemainingSeconds => IsEscapeCountdownActive
            ? Mathf.CeilToInt(EscapeCountdown.RemainingTime(Runner).Value)
            : 0;

        /// <summary>탈출 구역 안에 있는 입력 권한 플레이어 ID의 읽기 전용 진단 뷰입니다.</summary>
        public IReadOnlyCollection<int> PlayersInside => m_playersInside;

        /// <summary>Collider 계약을 설정하고 초기 비활성 표시를 적용합니다.</summary>
        private void Awake()
        {
            if (m_triggerCollider == null)
            {
                m_triggerCollider = GetComponent<Collider>();
            }

            m_triggerCollider.isTrigger = true;
            ApplyActiveState(false);
        }

        /// <summary>스폰 시 현재 네트워크 목표 단계를 즉시 표시합니다.</summary>
        public override void Spawned()
        {
            ResolveGameManager();
            RefreshActiveState();
        }

        /// <summary>프록시의 late state와 변경된 목표 단계를 표시합니다.</summary>
        public override void Render()
        {
            RefreshActiveState();
        }

        /// <summary>서버 tick마다 활성 참가자를 재조정하고 전원 집결 10초 카운트다운을 처리합니다.</summary>
        public override void FixedUpdateNetwork()
        {
            ResolveGameManager();
            RefreshActiveState();
            if (!Runner.IsServer || !IsActive || m_gameManager == null)
            {
                if (Object != null && Object.HasStateAuthority)
                {
                    EscapeCountdown = default;
                }

                m_previousActivePlayerIds.Clear();
                return;
            }

            m_activePlayerIds.Clear();
            foreach (PlayerRef player in Runner.ActivePlayers)
            {
                m_activePlayerIds.Add(player.RawEncoded);
            }

            ReconcileActivePlayers(m_activePlayerIds);

            if (!m_activePlayerIds.SetEquals(m_previousActivePlayerIds))
            {
                if (Object != null && Object.HasStateAuthority)
                {
                    EscapeCountdown = default;
                }
                m_previousActivePlayerIds.Clear();
                m_previousActivePlayerIds.UnionWith(m_activePlayerIds);
            }

            if (AreAllActivePlayersInside())
            {
                if (EscapeCountdown.Expired(Runner))
                {
                    if (m_gameManager.ObjectivePhase == RoundObjectivePhase.VaultOpened)
                    {
                        m_gameManager.TryCompleteEscape(m_playersInside);
                    }

                    if (Object != null && Object.HasStateAuthority)
                    {
                        EscapeCountdown = default;
                    }
                }
                else if (!EscapeCountdown.RemainingTime(Runner).HasValue)
                {
                    if (Object != null && Object.HasStateAuthority)
                    {
                        EscapeCountdown = TickTimer.CreateFromSeconds(Runner, k_CountdownDuration);
                    }
                }
            }
            else
            {
                if (Object != null && Object.HasStateAuthority)
                {
                    EscapeCountdown = default;
                }
            }
        }

        /// <summary>캐릭터 collider 진입을 입력 권한 플레이어별로 중복 없이 기록합니다.</summary>
        private void OnTriggerEnter(Collider other)
        {
            if (!TryGetPlayerContact(other, out int playerId, out int colliderId))
            {
                return;
            }

            if (!m_playerColliderIds.TryGetValue(playerId, out HashSet<int> colliderIds))
            {
                colliderIds = new HashSet<int>();
                m_playerColliderIds.Add(playerId, colliderIds);
            }

            colliderIds.Add(colliderId);
            m_playersInside.Add(playerId);
        }

        /// <summary>마지막 캐릭터 collider가 이탈할 때만 플레이어를 내부 집합에서 제거합니다.</summary>
        private void OnTriggerExit(Collider other)
        {
            if (!TryGetPlayerContact(other, out int playerId, out int colliderId)
                || !m_playerColliderIds.TryGetValue(playerId, out HashSet<int> colliderIds))
            {
                return;
            }

            colliderIds.Remove(colliderId);
            if (colliderIds.Count > 0)
            {
                return;
            }

            m_playerColliderIds.Remove(playerId);
            m_playersInside.Remove(playerId);
        }

        /// <summary>현재 active 집합에서 이탈한 플레이어의 접촉 상태를 제거합니다.</summary>
        private void ReconcileActivePlayers(HashSet<int> activePlayerIds)
        {
            m_disconnectedPlayerIds.Clear();
            foreach (int playerId in m_playersInside)
            {
                if (!activePlayerIds.Contains(playerId))
                {
                    m_disconnectedPlayerIds.Add(playerId);
                }
            }

            for (int index = 0; index < m_disconnectedPlayerIds.Count; index++)
            {
                int playerId = m_disconnectedPlayerIds[index];
                m_playersInside.Remove(playerId);
                m_playerColliderIds.Remove(playerId);
            }

            if (!ReferenceEquals(activePlayerIds, m_activePlayerIds))
            {
                m_activePlayerIds.Clear();
                m_activePlayerIds.UnionWith(activePlayerIds);
            }
        }

        /// <summary>활성 플레이어가 한 명 이상이고 모두 내부 집합에 포함되는지 판정합니다.</summary>
        private bool AreAllActivePlayersInside()
        {
            return m_activePlayerIds.Count > 0 && m_activePlayerIds.IsSubsetOf(m_playersInside);
        }

        /// <summary>NetworkCharacterBridge의 입력 권한과 collider ID를 추출합니다.</summary>
        private static bool TryGetPlayerContact(Collider other, out int playerId, out int colliderId)
        {
            playerId = default;
            colliderId = default;
            if (other == null)
            {
                return false;
            }

            NetworkCharacterBridge bridge = other.GetComponentInParent<NetworkCharacterBridge>();
            if (bridge == null || bridge.Object == null || bridge.Object.InputAuthority == PlayerRef.None)
            {
                return false;
            }

            playerId = bridge.Object.InputAuthority.RawEncoded;
            colliderId = other.GetInstanceID();
            return true;
        }

        /// <summary>현재 목표 단계에 맞춰 collider와 표시 오브젝트를 갱신합니다.</summary>
        private void RefreshActiveState()
        {
            bool shouldBeActive = m_gameManager != null
                && m_gameManager.Object != null
                && m_gameManager.Object.IsValid
                && m_gameManager.Runner != null
                && m_gameManager.ObjectivePhase == RoundObjectivePhase.VaultOpened;
            ApplyActiveState(shouldBeActive);
        }

        /// <summary>활성 상태를 collider와 표시 오브젝트에 일관되게 적용합니다.</summary>
        private void ApplyActiveState(bool isActive)
        {
            IsActive = isActive;
            if (m_triggerCollider != null)
            {
                m_triggerCollider.enabled = isActive;
            }

            if (m_marker != null)
            {
                m_marker.SetActive(isActive);
            }

            if (!isActive)
            {
                if (Object != null && Object.HasStateAuthority)
                {
                    EscapeCountdown = default;
                }

                m_playersInside.Clear();
                m_playerColliderIds.Clear();
                m_previousActivePlayerIds.Clear();
            }
        }

        /// <summary>직렬화되지 않은 런타임 생성 경로에서 GameManager를 찾습니다.</summary>
        private void ResolveGameManager()
        {
            if (m_gameManager != null || m_hasAttemptedGameManagerResolution)
            {
                return;
            }

            m_hasAttemptedGameManagerResolution = true;
            if (m_gameManager == null)
            {
                m_gameManager = GetComponentInParent<GameManager>();
            }

            if (m_gameManager == null)
            {
                m_gameManager = FindFirstObjectByType<GameManager>();
            }

            if (m_gameManager == null)
            {
                Debug.LogError("[EscapeZone] GameManager를 찾을 수 없어 탈출 판정을 비활성화합니다.", this);
            }
        }
    }
}

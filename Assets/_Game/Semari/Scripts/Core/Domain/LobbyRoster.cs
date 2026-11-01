using System;
using Semari.Core.Domain;

namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 호스트 권위 로비 상태 관리 클래스 (순수 C#).
    ///         모든 상태 변경은 LobbyRules를 통과해야만 적용되며, 변경 성공 시 Revision이 단조 증가한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LobbyRoster
    {
        #region 내부 필드 (Private Fields)
        private readonly int[] m_playerIds = new int[LobbyRules.SlotCount];
        private readonly Animal[] m_animals = new Animal[LobbyRules.SlotCount];
        private readonly bool[] m_isReady = new bool[LobbyRules.SlotCount];
        private int m_hostPlayerId;
        private LobbyStage m_stage = LobbyStage.None;
        private int m_revision;
        #endregion

        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 현재 상태를 불변 LobbySnapshot으로 반환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public LobbySnapshot Snapshot => new LobbySnapshot(
            m_revision,
            m_stage,
            m_hostPlayerId,
            new LobbySlot(m_playerIds[0], m_animals[0], m_isReady[0]),
            new LobbySlot(m_playerIds[1], m_animals[1], m_isReady[1]),
            new LobbySlot(m_playerIds[2], m_animals[2], m_isReady[2])
        );
        #endregion

        #region 상태 조작 (State Operations)
        /// <summary>
        /// [기능]: 세션 시작 시 호스트 상태로 초기화한다. 호스트는 슬롯 0에 배정되고 Revision은 1부터 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Reset(int hostPlayerId)
        {
            m_hostPlayerId = hostPlayerId;
            m_stage = LobbyStage.Lobby;
            m_revision = 1;
            for (int i = 0; i < LobbyRules.SlotCount; i++)
            {
                m_playerIds[i] = 0;
                m_animals[i] = Animal.None;
                m_isReady[i] = false;
            }
            if (hostPlayerId > LobbySlot.EmptyPlayerId)
            {
                m_playerIds[0] = hostPlayerId;
            }
        }

        /// <summary>
        /// [기능]: 활성 플레이어 목록과 슬롯을 동기화한다.
        ///         이탈한 플레이어의 슬롯을 비우고(동물·준비 해제), 새 플레이어를 첫 빈 슬롯에 배정한다.
        ///         상태 변경이 있으면 Revision을 증가시키고 true를 반환한다 (LINQ 없음).
        /// [작성자]: 윤승종
        /// </summary>
        public bool SyncPlayers(int[] activeIds, int count)
        {
            bool changed = false;

            // 1. 없어진 플레이어 슬롯 비우기
            for (int i = 0; i < LobbyRules.SlotCount; i++)
            {
                int currentId = m_playerIds[i];
                if (currentId <= LobbySlot.EmptyPlayerId)
                {
                    continue;
                }

                bool isStillPresent = false;
                for (int k = 0; k < count; k++)
                {
                    if (activeIds[k] == currentId)
                    {
                        isStillPresent = true;
                        break;
                    }
                }

                if (!isStillPresent)
                {
                    m_playerIds[i] = LobbySlot.EmptyPlayerId;
                    m_animals[i] = Animal.None;
                    m_isReady[i] = false;
                    changed = true;
                }
            }

            // 2. 새 플레이어를 첫 빈 슬롯에 배정
            for (int k = 0; k < count; k++)
            {
                int candidateId = activeIds[k];
                if (candidateId <= LobbySlot.EmptyPlayerId)
                {
                    continue;
                }

                bool alreadyAssigned = false;
                for (int i = 0; i < LobbyRules.SlotCount; i++)
                {
                    if (m_playerIds[i] == candidateId)
                    {
                        alreadyAssigned = true;
                        break;
                    }
                }

                if (alreadyAssigned)
                {
                    continue;
                }

                for (int i = 0; i < LobbyRules.SlotCount; i++)
                {
                    if (m_playerIds[i] == LobbySlot.EmptyPlayerId)
                    {
                        m_playerIds[i] = candidateId;
                        m_animals[i] = Animal.None;
                        m_isReady[i] = false;
                        changed = true;
                        break;
                    }
                }
            }

            if (changed)
            {
                m_revision++;
            }
            return changed;
        }

        /// <summary>
        /// [기능]: 동물 선택을 적용한다. LobbyRules 통과 시에만 변경하고 Revision을 증가시킨다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryApplySelect(int playerId, Animal animal)
        {
            LobbySnapshot current = Snapshot;
            int slot = current.FindSlot(playerId);
            if (slot < 0 || !LobbyRules.CanSelect(current, slot, animal))
            {
                return false;
            }

            m_animals[slot] = animal;
            m_revision++;
            return true;
        }

        /// <summary>
        /// [기능]: 준비 토글을 적용한다. LobbyRules 통과 시에만 변경하고 Revision을 증가시킨다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryApplyReady(int playerId, bool isReady)
        {
            LobbySnapshot current = Snapshot;
            int slot = current.FindSlot(playerId);
            if (slot < 0 || !LobbyRules.CanSetReady(current, slot, isReady))
            {
                return false;
            }

            m_isReady[slot] = isReady;
            m_revision++;
            return true;
        }

        /// <summary>
        /// [기능]: 레벨 시작을 시도한다 (Starting 단계 진입). 시작 4조건 충족 시에만 성공.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryBeginStart()
        {
            LobbySnapshot current = Snapshot;
            if (!LobbyRules.CanStart(current))
            {
                return false;
            }

            m_stage = LobbyStage.Starting;
            m_revision++;
            return true;
        }

        /// <summary>
        /// [기능]: 씬 로드 완료 후 InLevel 단계로 완료 처리한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void CompleteStart()
        {
            m_stage = LobbyStage.InLevel;
            m_revision++;
        }

        /// <summary>
        /// [기능]: 씬 로드 실패 또는 예외 시 Starting에서 다시 Lobby 단계로 복구한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void AbortStart()
        {
            m_stage = LobbyStage.Lobby;
            m_revision++;
        }
        #endregion
        /// <summary>
        /// [기능]: 레벨에서 로비 상태로 복귀한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool ReturnToLobby()
        {
            if (m_stage != LobbyStage.InLevel)
            {
                return false;
            }
            m_stage = LobbyStage.Lobby;
            Array.Clear(m_isReady, 0, m_isReady.Length);
            m_revision++;
            return true;
        }
    }
}

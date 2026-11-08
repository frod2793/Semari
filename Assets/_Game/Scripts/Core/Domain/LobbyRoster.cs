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
        private readonly string[] m_nicknames = new string[LobbyRules.SlotCount];
        private readonly ushort[] m_votes = new ushort[LobbyRules.SlotCount];
        private readonly StageCatalog m_catalog;
        private SwapRequest m_pendingSwap;
        private uint m_nextSwapId;
        private ushort m_selectedStageId;
        private bool m_uiEnabled;
        /// <summary>
        /// [기능]: 카탈로그를 사용하여 로비 상태를 생성한다.
        /// [작성자]: 윤승종
        /// </summary>
        public LobbyRoster(StageCatalog catalog = null)
        {
            m_catalog = catalog ?? new StageCatalog();
        }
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
            new LobbySlot(m_playerIds[0], m_animals[0], m_isReady[0], m_nicknames[0], m_votes[0]),
            new LobbySlot(m_playerIds[1], m_animals[1], m_isReady[1], m_nicknames[1], m_votes[1]),
            new LobbySlot(m_playerIds[2], m_animals[2], m_isReady[2], m_nicknames[2], m_votes[2]),
            m_selectedStageId, m_pendingSwap
        );
        #endregion

        #region 상태 조작 (State Operations)
        /// <summary>
        /// [기능]: 세션 시작 시 호스트 상태로 초기화한다. 호스트는 슬롯 0에 배정되고 Revision은 1부터 시작한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Reset(int hostPlayerId)
        {
            m_uiEnabled = false;
            m_pendingSwap = default;
            m_nextSwapId = 0;
            m_selectedStageId = 0;
            Array.Clear(m_nicknames, 0, m_nicknames.Length);
            Array.Clear(m_votes, 0, m_votes.Length);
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
                    if (m_uiEnabled)
                    {
                        if (m_pendingSwap.FromPlayerId == currentId || m_pendingSwap.ToPlayerId == currentId)
                        {
                            m_pendingSwap = default;
                        }
                        Array.Clear(m_votes, 0, m_votes.Length);
                        if (m_stage == LobbyStage.StageSelection)
                        {
                            m_stage = LobbyStage.Lobby;
                            Array.Clear(m_isReady, 0, m_isReady.Length);
                        }
                    }
                    m_nicknames[i] = null;
                    m_votes[i] = 0;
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
            if (slot < 0 || (m_pendingSwap.Id != 0 && (m_pendingSwap.FromPlayerId == playerId || m_pendingSwap.ToPlayerId == playerId)) || (m_uiEnabled && m_isReady[slot] == isReady) || !LobbyRules.CanSetReady(current, slot, isReady))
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
            if (m_uiEnabled)
            {
                Array.Clear(m_isReady, 0, m_isReady.Length);
                Array.Clear(m_votes, 0, m_votes.Length);
                m_selectedStageId = 0;
                m_pendingSwap = default;
            }
            m_revision++;
        }
        /// <summary>
        /// [기능]: 빈 동물과 닉네임에 UI 기본값을 배정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void EnsureUiDefaults(uint epoch)
        {
            m_uiEnabled = true;
            bool changed = false;
            string[] adjectives = { "용감한", "즐거운", "다정한", "빠른" };
            string[] nouns = { "친구", "모험가", "탐험가", "여행자" };
            for (int i = 0; i < LobbyRules.SlotCount; i++)
            {
                if (m_playerIds[i] == 0)
                {
                    continue;
                }
                if (!LobbyRules.IsValidAnimal(m_animals[i]))
                {
                    for (int a = 1; a <= 3; a++)
                    {
                        bool used = false;
                        for (int j = 0; j < LobbyRules.SlotCount; j++)
                        {
                            if (m_playerIds[j] != 0 && (int)m_animals[j] == a)
                            {
                                used = true;
                            }
                        }
                        if (!used)
                        {
                            m_animals[i] = (Animal)a;
                            changed = true;
                            break;
                        }
                    }
                }
                if (string.IsNullOrEmpty(m_nicknames[i]))
                {
                    uint seed = epoch ^ (uint)m_playerIds[i];
                    m_nicknames[i] = adjectives[seed % 4] + nouns[(seed / 4) % 4];
                    changed = true;
                }
            }
            if (changed)
            {
                m_revision++;
            }
        }
        /// <summary>
        /// [기능]: 유효한 닉네임을 확정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryApplyNickname(int playerId, string nickname)
        {
            int slot = Snapshot.FindSlot(playerId);
            if (!m_uiEnabled || m_stage != LobbyStage.Lobby || slot < 0 || !LobbyUiRules.TryNormalizeNickname(nickname, out string value) || m_nicknames[slot] == value)
            {
                return false;
            }
            m_nicknames[slot] = value;
            m_revision++;
            return true;
        }
        /// <summary>
        /// [기능]: 유효한 교환 요청을 등록한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryRequestSwap(int fromId, int toId, int expectedRevision, double nowSeconds)
        {
            var snapshot = Snapshot;
            if (!m_uiEnabled || m_stage != LobbyStage.Lobby || m_pendingSwap.Id != 0 || expectedRevision != m_revision || fromId == toId || snapshot.FindSlot(fromId) < 0 || snapshot.FindSlot(toId) < 0 || !LobbyRules.IsValidAnimal(snapshot.GetSlot(snapshot.FindSlot(fromId)).Animal) || !LobbyRules.IsValidAnimal(snapshot.GetSlot(snapshot.FindSlot(toId)).Animal) || double.IsNaN(nowSeconds) || double.IsInfinity(nowSeconds) || nowSeconds < 0 || nowSeconds > (long.MaxValue / 1000d) - 15)
            {
                return false;
            }
            m_nextSwapId++;
            if (m_nextSwapId == 0)
            {
                m_nextSwapId++;
            }
            m_pendingSwap = new SwapRequest(m_nextSwapId, fromId, toId, (long)((nowSeconds + 15) * 1000));
            m_revision++;
            return true;
        }
        /// <summary>
        /// [기능]: 교환 응답을 확정하고 수락 시 역할을 교환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryReplySwap(int playerId, uint requestId, bool accept, double nowSeconds)
        {
            if (!m_uiEnabled || m_stage != LobbyStage.Lobby || requestId == 0 || m_pendingSwap.Id != requestId || m_pendingSwap.ToPlayerId != playerId || double.IsNaN(nowSeconds) || double.IsInfinity(nowSeconds) || nowSeconds < 0 || nowSeconds * 1000 >= m_pendingSwap.ExpiresAtHostMilliseconds)
            {
                return false;
            }
            int from = Snapshot.FindSlot(m_pendingSwap.FromPlayerId), to = Snapshot.FindSlot(playerId);
            if (from < 0 || to < 0)
            {
                return false;
            }
            if (accept)
            {
                Animal animal = m_animals[from];
                m_animals[from] = m_animals[to];
                m_animals[to] = animal;
                m_isReady[from] = false;
                m_isReady[to] = false;
            }
            m_pendingSwap = default;
            m_revision++;
            return true;
        }
        /// <summary>
        /// [기능]: 만료된 교환 요청을 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool ExpireSwap(double nowSeconds)
        {
            if (!m_uiEnabled || m_pendingSwap.Id == 0 || double.IsNaN(nowSeconds) || double.IsInfinity(nowSeconds) || nowSeconds < 0 || nowSeconds > long.MaxValue / 1000d || nowSeconds * 1000 < m_pendingSwap.ExpiresAtHostMilliseconds)
            {
                return false;
            }
            m_pendingSwap = default;
            m_revision++;
            return true;
        }
        /// <summary>
        /// [기능]: 준비 조건을 확인하고 스테이지 선택으로 전환한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryEnterStageSelection()
        {
            if (!m_uiEnabled || !LobbyUiRules.CanEnterStageSelection(Snapshot))
            {
                return false;
            }
            Array.Clear(m_votes, 0, m_votes.Length);
            m_selectedStageId = 0;
            m_stage = LobbyStage.StageSelection;
            m_revision++;
            return true;
        }
        /// <summary>
        /// [기능]: 실행 가능한 스테이지 투표를 확정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryApplyStageVote(int playerId, ushort stageId)
        {
            int slot = Snapshot.FindSlot(playerId);
            if (!m_uiEnabled || m_stage != LobbyStage.StageSelection || slot < 0 || !m_catalog.TryGet(stageId, out var stage) || !stage.IsPlayable || m_votes[slot] == stageId)
            {
                return false;
            }
            m_votes[slot] = stageId;
            m_revision++;
            return true;
        }
        /// <summary>
        /// [기능]: 전원 합의된 스테이지의 시작을 확정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryBeginSelectedStage()
        {
            if (!m_uiEnabled || !LobbyUiRules.CanBeginSelectedStage(Snapshot, m_catalog))
            {
                return false;
            }
            m_selectedStageId = m_votes[0];
            m_stage = LobbyStage.Starting;
            m_revision++;
            return true;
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
            if (m_uiEnabled)
            {
                Array.Clear(m_votes, 0, m_votes.Length);
                m_selectedStageId = 0;
                m_pendingSwap = default;
            }
            m_revision++;
            return true;
        }
    }
}

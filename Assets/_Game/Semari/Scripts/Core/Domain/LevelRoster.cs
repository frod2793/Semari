namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: InLevel 로비 스냅샷으로부터 슬롯별 플레이어·동물 스폰 배정을 관리하고 중복 스폰을 방지한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LevelRoster
    {
        #region 내부 필드 (Private Fields)
        private readonly int[] m_playerIds = new int[LobbyRules.SlotCount];
        private readonly Animal[] m_animals = new Animal[LobbyRules.SlotCount];
        private readonly bool[] m_assigned = new bool[LobbyRules.SlotCount];
        #endregion

        #region 프로퍼티 (Properties)
        /// <summary>
        /// [기능]: 유효하게 로드된 점유 슬롯 비트마스크 (3슬롯 유효 로드 시 0b111 = 7, 미로드 시 0).
        /// [작성자]: 윤승종
        /// </summary>
        public int OccupiedSlotMask { get; private set; }
        #endregion

        #region 상태 조작 (State Operations)
        /// <summary>
        /// [기능]: Stage==InLevel이고 3슬롯 모두 유효한 플레이어·동물(중복 없음)을 가진 스냅샷만 로드한다.
        ///         비-InLevel 스냅샷이나 유효하지 않은 슬롯 구성은 무시한다.
        ///         N5b(LevelNetSync)는 레벨 로드마다 새 Scoped LevelRoster 인스턴스를 생성해 유효 InLevel 스냅샷을 1회 Load한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Load(in LobbySnapshot lobby)
        {
            if (lobby.Stage != LobbyStage.InLevel)
            {
                return;
            }

            LobbySlot s0 = lobby.Slot0;
            LobbySlot s1 = lobby.Slot1;
            LobbySlot s2 = lobby.Slot2;

            if (!s0.IsOccupied || !s1.IsOccupied || !s2.IsOccupied ||
                !LobbyRules.IsValidAnimal(s0.Animal) ||
                !LobbyRules.IsValidAnimal(s1.Animal) ||
                !LobbyRules.IsValidAnimal(s2.Animal) ||
                s0.PlayerId == s1.PlayerId || s0.PlayerId == s2.PlayerId || s1.PlayerId == s2.PlayerId ||
                s0.Animal == s1.Animal || s0.Animal == s2.Animal || s1.Animal == s2.Animal)
            {
                return;
            }

            m_playerIds[0] = s0.PlayerId;
            m_playerIds[1] = s1.PlayerId;
            m_playerIds[2] = s2.PlayerId;

            m_animals[0] = s0.Animal;
            m_animals[1] = s1.Animal;
            m_animals[2] = s2.Animal;

            m_assigned[0] = false;
            m_assigned[1] = false;
            m_assigned[2] = false;

            OccupiedSlotMask = LevelRules.FullSlotMask;
        }

        /// <summary>
        /// [기능]: 지정한 플레이어 ID에 대해 배정된 동물과 슬롯 인덱스를 1회 한정으로 할당한다.
        ///         같은 플레이어 ID로 두 번째 호출하거나 빈/미등록 플레이어이면 false를 반환해 중복 스폰을 차단한다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool TryAssign(int playerId, out Animal animal, out int slot)
        {
            animal = Animal.None;
            slot = -1;

            if (playerId <= LobbySlot.EmptyPlayerId || OccupiedSlotMask == 0)
            {
                return false;
            }

            for (int i = 0; i < LobbyRules.SlotCount; i++)
            {
                if (m_playerIds[i] == playerId)
                {
                    if (m_assigned[i])
                    {
                        return false;
                    }

                    m_assigned[i] = true;
                    animal = m_animals[i];
                    slot = i;
                    return true;
                }
            }

            return false;
        }
        #endregion
    }
}

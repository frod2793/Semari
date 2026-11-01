namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 동물 선택·준비·시작 조건 순수 판정 클래스. 호스트 권위 검증과 클라이언트 버튼 판정이 같은 함수를 쓴다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-10-29
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: R1-2 동물 유효 범위(Dog..Hamster) 검증 추가 및 CanStart에서 Starting 단계 허용
    /// </summary>
    public static class LobbyRules
    {
        #region 상수 (Constants)
        public const int SlotCount = 3;
        #endregion

        #region 판정 규칙 (Rule Evaluation)
        /// <summary>
        /// [기능]: 동물이 유효한 3종(Dog..Hamster) 범위에 속하는지 판정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool IsValidAnimal(Animal animal)
        {
            return animal >= Animal.Dog && animal <= Animal.Hamster;
        }

        /// <summary>
        /// [기능]: 지정 슬롯에서 해당 동물을 선택할 수 있는지 판정한다.
        ///         Stage=Lobby, 슬롯 점유, 미준비, 유효 동물(Dog..Hamster), 타 슬롯 미선점일 때만 true.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanSelect(in LobbySnapshot snapshot, int slotIndex, Animal animal)
        {
            if (slotIndex < 0 || slotIndex >= SlotCount)
            {
                return false;
            }
            if (snapshot.Stage != LobbyStage.Lobby)
            {
                return false;
            }
            if (!IsValidAnimal(animal))
            {
                return false;
            }

            LobbySlot target = snapshot.GetSlot(slotIndex);
            if (!target.IsOccupied || target.IsReady)
            {
                return false;
            }

            for (int i = 0; i < SlotCount; i++)
            {
                if (i == slotIndex)
                {
                    continue;
                }
                LobbySlot other = snapshot.GetSlot(i);
                if (other.IsOccupied && other.Animal == animal)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// [기능]: 지정 슬롯의 준비 상태를 변경할 수 있는지 판정한다.
        ///         Stage=Lobby, 슬롯 점유, 준비 켤 때는 유효한 동물(Dog..Hamster)이 선택되어 있어야 한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanSetReady(in LobbySnapshot snapshot, int slotIndex, bool isReady)
        {
            if (slotIndex < 0 || slotIndex >= SlotCount)
            {
                return false;
            }
            if (snapshot.Stage != LobbyStage.Lobby)
            {
                return false;
            }

            LobbySlot target = snapshot.GetSlot(slotIndex);
            if (!target.IsOccupied)
            {
                return false;
            }
            if (isReady && !IsValidAnimal(target.Animal))
            {
                return false;
            }
            return true;
        }

        /// <summary>
        /// [기능]: 3인 점유, 3인 준비 완료, 3종 유효 동물(Dog..Hamster) 상이 선택 여부를 판정한다 (Stage와 무관한 공통 3인 조건).
        /// [작성자]: 윤승종
        /// </summary>
        public static bool HasReadyPlayers(in LobbySnapshot snapshot)
        {
            LobbySlot s0 = snapshot.Slot0;
            LobbySlot s1 = snapshot.Slot1;
            LobbySlot s2 = snapshot.Slot2;

            if (!s0.IsOccupied || !s1.IsOccupied || !s2.IsOccupied)
            {
                return false;
            }
            if (!s0.IsReady || !s1.IsReady || !s2.IsReady)
            {
                return false;
            }

            if (!IsValidAnimal(s0.Animal) || !IsValidAnimal(s1.Animal) || !IsValidAnimal(s2.Animal))
            {
                return false;
            }
            if (s0.Animal == s1.Animal || s0.Animal == s2.Animal || s1.Animal == s2.Animal)
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// [기능]: 호스트가 게임을 시작할 수 있는 4대 조건(Stage=Lobby, 3인 점유, 3인 준비, 3종 유효 동물 상이)을 충족하는지 판정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanStart(in LobbySnapshot snapshot)
        {
            if (snapshot.Stage != LobbyStage.Lobby)
            {
                return false;
            }

            return HasReadyPlayers(snapshot);
        }
        #endregion
    }
}

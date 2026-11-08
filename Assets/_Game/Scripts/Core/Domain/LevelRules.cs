namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 인게임 퍼즐 상호작용(상자 밀기, 탑승, 열쇠 획득, 문 개방, 클리어) 순수 판정 클래스.
    ///         호스트 권위 검증과 클라이언트 UI 표시가 동일한 순수 함수를 공유한다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class LevelRules
    {
        #region 상수 (Constants)
        public const int FullSlotMask = (1 << LobbyRules.SlotCount) - 1;
        #endregion

        #region 판정 규칙 (Rule Evaluation)
        /// <summary>
        /// [기능]: 상자 크기 열거형이 정의된 범위(Small..Large)인지 판정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool IsValidBoxSize(BoxSize size)
        {
            return size >= BoxSize.Small && size <= BoxSize.Large;
        }

        /// <summary>
        /// [기능]: 지정한 동물이 해당 크기의 상자를 밀 수 있는지 판정한다 (D-08).
        ///         Small: 전원(Tier>=1), Medium: 고양이·강아지(Tier>=2), Large: 강아지(Tier>=3).
        ///         미정의 동물·상자 크기 열거형은 거절한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanPush(in AnimalTraits pusher, BoxSize size)
        {
            if (!LobbyRules.IsValidAnimal(pusher.Animal) || pusher.PushTier <= 0 || pusher.WeightTier <= 0)
            {
                return false;
            }

            switch (size)
            {
                case BoxSize.Small:
                    return pusher.PushTier >= AnimalCatalog.HamsterTier;
                case BoxSize.Medium:
                    return pusher.PushTier >= AnimalCatalog.CatTier;
                case BoxSize.Large:
                    return pusher.PushTier >= AnimalCatalog.DogTier;
                default:
                    return false;
            }
        }

        /// <summary>
        /// [기능]: 지정한 동물이 좁은 통로에 진입할 수 있는지 판정한다 (D-09, 햄스터 전용).
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanEnterNarrowGap(in AnimalTraits animal)
        {
            if (!LobbyRules.IsValidAnimal(animal.Animal) || animal.WeightTier <= 0)
            {
                return false;
            }

            return animal.CanEnterNarrowGap;
        }

        /// <summary>
        /// [기능]: carrier 동물 위에 rider 동물이 탑승할 수 있는지 판정한다 (D-01, G-14).
        ///         고양이(CanCarryRider)가 햄스터(CanRide) 1마리만 태울 수 있으며,
        ///         중첩 탑승이나 이미 탑승/운반 점유 중인 상태는 거절한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanBoard(
            in AnimalTraits carrier,
            in AnimalTraits rider,
            bool riderHasRider,
            bool carrierHasRider)
        {
            if (!LobbyRules.IsValidAnimal(carrier.Animal) || !LobbyRules.IsValidAnimal(rider.Animal))
            {
                return false;
            }
            if (carrier.WeightTier <= 0 || rider.WeightTier <= 0)
            {
                return false;
            }
            if (riderHasRider || carrierHasRider)
            {
                return false;
            }
            if (carrier.Animal == rider.Animal)
            {
                return false;
            }

            return carrier.Animal == Animal.Cat &&
                   carrier.CanCarryRider &&
                   !carrier.CanRide &&
                   rider.Animal == Animal.Hamster &&
                   rider.CanRide &&
                   !rider.CanCarryRider;
        }

        /// <summary>
        /// [기능]: 지정한 동물이 열쇠를 획득할 수 있는지 판정한다 (D-02).
        ///         유효한 3종 동물 중 어느 동물이나 미보유 상태에서 최대 1개 보유할 수 있다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanPickUpKey(in AnimalTraits animal, bool alreadyHolding)
        {
            if (alreadyHolding)
            {
                return false;
            }
            if (!LobbyRules.IsValidAnimal(animal.Animal) || animal.WeightTier <= 0)
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// [기능]: 요청 플레이어가 현재 레벨 상태에서 출구 문을 열 수 있는지 판정한다 (D-03).
        ///         Playing 단계에서 문이 닫혀 있고 유효한 요청 플레이어가 현재 열쇠 보유자일 때만 true.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanOpenDoor(in LevelSnapshot s, int requesterPlayerId)
        {
            if (requesterPlayerId <= LobbySlot.EmptyPlayerId)
            {
                return false;
            }
            if (s.Phase != LevelPhase.Playing || s.AbortReason != AbortReason.None)
            {
                return false;
            }
            if (s.IsDoorOpen)
            {
                return false;
            }

            return s.KeyHolderPlayerId == requesterPlayerId;
        }

        /// <summary>
        /// [기능]: 현재 레벨이 클리어 조건을 충족하는지 판정한다 (G-07, G-12, D-12).
        ///         Playing 단계, 중단 사유 없음, 문 열림, 3개 슬롯 전원 점유(0b111), 3명 전원 출구 진입(0b111)일 때만 true.
        ///         2인 잔류나 Aborted 상태에서는 클리어할 수 없다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool IsCleared(in LevelSnapshot s, int occupiedSlotMask)
        {
            if (s.Phase != LevelPhase.Playing || s.AbortReason != AbortReason.None)
            {
                return false;
            }
            if (!s.IsDoorOpen)
            {
                return false;
            }
            if (occupiedSlotMask != FullSlotMask)
            {
                return false;
            }

            return s.ExitMask == FullSlotMask;
        }
        #endregion
    }
}

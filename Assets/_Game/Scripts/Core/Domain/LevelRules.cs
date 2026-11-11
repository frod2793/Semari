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
        /// <summary>자동 탑승에 필요한 탑승자 발과 운반자 발의 최소 높이 차(m). 사양서 v0.1 7쪽, 적용 기본값 Q1.</summary>
        public const float MountMinHeight = 0.30f;
        /// <summary>햄스터를 태운 고양이의 점프 최고점(m). 사양서 v0.1 4쪽.</summary>
        public const float LoadedCatJumpHeight = 1.15f;
        /// <summary>햄스터를 태운 고양이의 최대 속도(m/s). 사양서 v0.1 4쪽.</summary>
        public const float LoadedCatMaxSpeed = 3.10f;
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
        /// [기능]: 지정한 동물이 해당 크기의 상자를 혼자 밀 수 있는지 판정한다 (사양서 v0.1 5쪽).
        ///         동물 밀기 상한(MU) ≥ 상자 질량(MU)일 때 허용하며 상자 위 하중은 더하지 않는다(적용 기본값 Q9).
        ///         미정의 동물·상자 크기 열거형은 거절한다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 등급 비교를 LoadRules MU 비교로 교체
        /// </summary>
        public static bool CanPush(in AnimalTraits pusher, BoxSize size)
        {
            if (!LobbyRules.IsValidAnimal(pusher.Animal) || !IsValidBoxSize(size))
            {
                return false;
            }

            return LoadRules.CanPush(pusher.PushLimit, LoadRules.BoxMass(size));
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
        /// [기능]: carrier 동물 위에 rider 동물이 탑승할 수 있는지 판정한다 (사양서 v0.1 7쪽).
        ///         태울 수 있는 동물(CanCarryRider: 강아지·고양이)이 탈 수 있는 동물(CanRide: 햄스터) 1마리만 태우며,
        ///         중첩 탑승이나 이미 탑승/운반 점유 중인 상태는 거절한다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: 고양이 하드코딩을 능력 플래그 판정으로 일반화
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

            return carrier.CanCarryRider &&
                   !carrier.CanRide &&
                   rider.CanRide &&
                   !rider.CanCarryRider;
        }

        /// <summary>
        /// [기능]: 점프 착지 자동 탑승을 판정한다 (사양서 v0.1 7쪽, 적용 기본값 Q1).
        ///         CanBoard 통과 + 운반자 접지 + 탑승자 하강 중 + 발 높이 차 MountMinHeight 이상 + 수평 거리 reach 이하.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanAutoMount(
            in AnimalTraits carrier,
            in AnimalTraits rider,
            bool carrierHasRider,
            bool isCarrierGrounded,
            float riderVerticalVelocity,
            float riderFootAboveCarrierFoot,
            float horizontalDistance,
            float reach)
        {
            return CanBoard(carrier, rider, false, carrierHasRider) &&
                   isCarrierGrounded &&
                   riderVerticalVelocity < 0 &&
                   riderFootAboveCarrierFoot >= MountMinHeight - 1e-5f &&
                   horizontalDistance <= reach;
        }

        /// <summary>
        /// [기능]: 햄스터를 태운 운반자의 점프 최고점을 반환한다. 고양이만 1.15 m로 보정하고 강아지는 원값(적용 기본값 Q3).
        /// [작성자]: 윤승종
        /// </summary>
        public static float LoadedJumpHeight(Animal carrier, float baseHeight)
        {
            return carrier == Animal.Cat ? LoadedCatJumpHeight : baseHeight;
        }

        /// <summary>
        /// [기능]: 햄스터를 태운 운반자의 최대 속도를 반환한다. 고양이만 3.10 m/s로 보정하고 강아지는 원값(적용 기본값 Q3).
        /// [작성자]: 윤승종
        /// </summary>
        public static float LoadedMaxSpeed(Animal carrier, float baseSpeed)
        {
            return carrier == Animal.Cat ? LoadedCatMaxSpeed : baseSpeed;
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
        /// [기능]: 요청 플레이어가 들고 있는 열쇠를 내려놓을 수 있는지 판정한다 (사양서 v0.1 7쪽).
        ///         Playing 단계에서 유효한 요청 플레이어가 현재 열쇠 보유자일 때만 true.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanDropKey(in LevelSnapshot s, int requesterPlayerId)
        {
            return s.Phase == LevelPhase.Playing && requesterPlayerId > LobbySlot.EmptyPlayerId && s.KeyHolderPlayerId == requesterPlayerId;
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

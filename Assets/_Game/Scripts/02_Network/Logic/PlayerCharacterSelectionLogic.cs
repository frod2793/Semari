namespace GW_Devpirot.Network
{
    /// <summary>
    /// [기능]: 플레이어 스폰 순서를 사용 가능한 캐릭터 변형 인덱스로 변환합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class PlayerCharacterSelectionLogic
    {
        /// <summary>
        /// [기능]: 스폰 순서에 대응하는 순환 캐릭터 변형 인덱스를 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-21
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 원숭이·고양이·강아지의 결정론적 순환 배정을 지원합니다.
        /// </summary>
        /// <param name="spawnIndex">0부터 시작하는 서버 스폰 순서입니다.</param>
        /// <param name="variantCount">사용 가능한 캐릭터 변형 수입니다.</param>
        /// <returns>0부터 시작하는 변형 인덱스이며, 변형이 없으면 -1입니다.</returns>
        public static int ResolveVariantIndex(int spawnIndex, int variantCount)
        {
            if (variantCount <= 0)
            {
                return -1;
            }

            int remainder = spawnIndex % variantCount;
            return remainder < 0 ? remainder + variantCount : remainder;
        }
    }
}

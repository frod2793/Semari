namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 고양이 야간 시야 표식 판독과 고양이가 세우는 안내판 도형 규칙을 계산하는 순수 함수 모음(사양서 v0.1 7쪽).
    /// [작성자]: 윤승종
    /// </summary>
    public static class NightVisionRules
    {
        #region 상수 (Constants)
        /// <summary>관찰대에서 표식 윤곽을 볼 수 있는 최대 거리(m).</summary>
        public const float ReadDistance = 12f;
        /// <summary>안내판 도형 수(1..3, 0은 빈 판). 레벨 설계서 수령 전 기본값.</summary>
        public const int SignShapeCount = 3;
        /// <summary>안내판 하나가 장치 비트에서 차지하는 비트 수(0..3 표현).</summary>
        public const int SignBits = 2;
        #endregion

        #region 판정 (Rule Evaluation)
        /// <summary>
        /// [기능]: 고양이가 관찰대 위에 있고 표식까지 12 m 이내일 때만 윤곽을 볼 수 있다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanReadMark(Animal animal, bool isOnLookout, float distance)
        {
            return animal == Animal.Cat && isOnLookout && distance >= 0 && distance <= ReadDistance + 0.0001f;
        }

        /// <summary>
        /// [기능]: 안내판 도형을 정할 수 있는 동물인지 판정한다(고양이만).
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanSetSign(Animal animal)
        {
            return animal == Animal.Cat;
        }

        /// <summary>
        /// [기능]: 현재 도형 다음 도형을 반환한다. 빈 판(0)이나 범위 밖이면 1, 마지막 도형 다음은 다시 1.
        /// [작성자]: 윤승종
        /// </summary>
        public static int NextSignShape(int current)
        {
            return current < 1 || current >= SignShapeCount ? 1 : current + 1;
        }
        #endregion
    }
}

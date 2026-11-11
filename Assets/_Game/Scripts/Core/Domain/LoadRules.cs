namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 퍼즐 질량(MU) 기반 상자 질량·밀기 판정·운반 하중·볼 수납 폭을 계산하는 순수 함수 모음(사양서 v0.1 2·5·7쪽).
    ///         MU는 판정 전용이며 Rigidbody 질량과 별개다(적용 기본값 Q10).
    /// [작성자]: 윤승종
    /// </summary>
    public static class LoadRules
    {
        #region 상수 (Constants)
        /// <summary>햄스터 볼에 넣을 수 있는 물체 최대 폭(m).</summary>
        public const float PouchMaxWidth = 0.22f;
        /// <summary>소형 상자 질량(MU).</summary>
        public const float SmallBoxMass = 1.3f;
        /// <summary>중형 상자 질량(MU).</summary>
        public const float MediumBoxMass = 3.5f;
        /// <summary>대형 상자 질량(MU).</summary>
        public const float LargeBoxMass = 8.0f;
        #endregion

        #region 계산 (Calculations)
        /// <summary>
        /// [기능]: 상자 크기별 질량(MU)을 반환한다. 소 1.3 / 중 3.5 / 대 8.0, 미정의 크기는 무한대(밀 수 없음).
        /// [작성자]: 윤승종
        /// </summary>
        public static float BoxMass(BoxSize size)
        {
            switch (size)
            {
                case BoxSize.Small: return SmallBoxMass;
                case BoxSize.Medium: return MediumBoxMass;
                case BoxSize.Large: return LargeBoxMass;
                default: return float.PositiveInfinity;
            }
        }

        /// <summary>
        /// [기능]: 밀기 상한(MU)이 상자 질량(MU) 이상이면 혼자 밀 수 있다. 상자 위 하중은 더하지 않는다(적용 기본값 Q9).
        /// [작성자]: 윤승종
        /// </summary>
        public static bool CanPush(float pushLimit, float boxMass)
        {
            return pushLimit > 0 && pushLimit >= boxMass;
        }

        /// <summary>
        /// [기능]: 자기 MU에 탑승자 MU를 더한 운반 하중을 반환한다(적용 기본값 Q8: 탑승 햄스터 포함).
        /// [작성자]: 윤승종
        /// </summary>
        public static float CarriedLoad(in AnimalTraits self, bool hasRider, in AnimalTraits rider)
        {
            return self.PuzzleMass + (hasRider ? rider.PuzzleMass : 0);
        }

        /// <summary>
        /// [기능]: 물체 폭이 햄스터 볼 최대 폭(0.22 m) 이하인지 판정한다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool FitsPouch(float width)
        {
            return width > 0 && width <= PouchMaxWidth + 1e-5f;
        }
        #endregion
    }
}

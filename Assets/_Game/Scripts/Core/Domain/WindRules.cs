namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 선풍기 바람이 동물을 미는 속도를 계산하는 순수 함수 모음(사양서 v0.1 6쪽). 햄스터만 밀리고 차폐되면 0.80 m/s.
    /// [작성자]: 윤승종
    /// </summary>
    public static class WindRules
    {
        #region 상수 (Constants)
        /// <summary>노출된 햄스터를 미는 속도(m/s).</summary>
        public const float ExposedSpeed = 6.20f;
        /// <summary>강아지·고양이·상자 뒤에 가려진 햄스터를 미는 속도(m/s).</summary>
        public const float ShieldedSpeed = 0.80f;
        #endregion

        /// <summary>
        /// [기능]: 동물과 차폐 여부로 바람에 밀리는 속도(m/s)를 반환한다. 햄스터 외에는 0.
        /// [작성자]: 윤승종
        /// </summary>
        public static float PushSpeed(Animal animal, bool isShielded)
        {
            if (animal != Animal.Hamster) { return 0; }
            return isShielded ? ShieldedSpeed : ExposedSpeed;
        }
    }
}

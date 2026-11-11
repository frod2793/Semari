using System;

namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 동물별 1인칭 눈높이·3인칭 거리·시점별 수직 FOV와 벽 충돌 거리 클램프를 계산하는 순수 함수 모음(사양서 v0.1 7쪽).
    /// [작성자]: 윤승종
    /// </summary>
    public static class CameraRig
    {
        #region 상수 (Constants)
        /// <summary>1인칭 수직 FOV(도).</summary>
        public const float FirstPersonFov = 60f;
        /// <summary>3인칭 수직 FOV(도).</summary>
        public const float ThirdPersonFov = 55f;
        #endregion

        #region 조회 (Query Methods)
        /// <summary>
        /// [기능]: 동물의 1인칭 눈높이(m)를 반환한다. 강아지 0.84 / 고양이 0.59 / 햄스터 0.25, 그 외 0.
        /// [작성자]: 윤승종
        /// </summary>
        public static float EyeHeight(Animal animal)
        {
            switch (animal)
            {
                case Animal.Dog: return 0.84f;
                case Animal.Cat: return 0.59f;
                case Animal.Hamster: return 0.25f;
                default: return 0;
            }
        }

        /// <summary>
        /// [기능]: 동물의 3인칭 기준 거리(m)를 반환한다. 강아지 3.20 / 고양이 2.80 / 햄스터 1.90, 그 외 0.
        /// [작성자]: 윤승종
        /// </summary>
        public static float ThirdPersonDistance(Animal animal)
        {
            switch (animal)
            {
                case Animal.Dog: return 3.20f;
                case Animal.Cat: return 2.80f;
                case Animal.Hamster: return 1.90f;
                default: return 0;
            }
        }

        /// <summary>
        /// [기능]: 시점별 수직 FOV를 반환한다. 1인칭 60°, 3인칭 55°.
        /// [작성자]: 윤승종
        /// </summary>
        public static float VerticalFov(bool isFirstPerson)
        {
            return isFirstPerson ? FirstPersonFov : ThirdPersonFov;
        }

        /// <summary>
        /// [기능]: 벽에 막히면 카메라 거리를 (충돌 거리 − margin)으로 줄인다. 막히지 않으면(hitDistance &lt; 0) 원거리, 결과는 0 이상.
        /// [작성자]: 윤승종
        /// </summary>
        public static float ClampDistance(float desired, float hitDistance, float margin)
        {
            if (hitDistance < 0 || hitDistance >= desired) { return Math.Max(0, desired); }
            return Math.Max(0, Math.Min(desired, hitDistance - margin));
        }
        #endregion
    }
}

using System;

namespace Semari.Core.Domain
{
    /// <summary>
    /// [기능]: 동물별 1인칭 눈높이·3인칭 거리·시점별 수직 FOV와 벽 충돌 거리 클램프를 계산하는 순수 함수 모음(사양서 v0.1 7쪽).
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-11-11 [마지막 수정 작성자]: 윤승종 [수정 내용]: near clip 0.05, 동물별 벽 검사 반지름, 카메라가 몸 안에 들어올 때 몸 숨김 판정
    /// </summary>
    public static class CameraRig
    {
        #region 상수 (Constants)
        /// <summary>1인칭 수직 FOV(도).</summary>
        public const float FirstPersonFov = 60f;
        /// <summary>3인칭 수직 FOV(도).</summary>
        public const float ThirdPersonFov = 55f;
        /// <summary>카메라 near clip(m). 가장 얇은 햄스터 캡슐 반지름 0.115보다 작아야 벽 너머가 보이지 않는다.</summary>
        public const float NearClip = 0.05f;
        /// <summary>벽 검사 구 반지름 상한(m).</summary>
        public const float MaxCollisionRadius = 0.2f;
        /// <summary>몸을 숨기기 시작하는 캡슐 반지름 바깥 여유(m).</summary>
        public const float HideBodyMargin = 0.1f;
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
        /// [기능]: 동물 캡슐 반지름(m)을 반환한다. 사양서 v0.1 2쪽 지름 0.80 / 0.49 / 0.23의 절반, 그 외 0.
        /// [작성자]: 윤승종
        /// </summary>
        public static float CapsuleRadius(Animal animal)
        {
            switch (animal)
            {
                case Animal.Dog: return 0.40f;
                case Animal.Cat: return 0.245f;
                case Animal.Hamster: return 0.115f;
                default: return 0;
            }
        }

        /// <summary>
        /// [기능]: 3인칭 벽 검사 구 반지름 = min(0.2, 캡슐 반지름 × 0.9). 햄스터는 폭 0.40 통로 안에서 시작부터 벽과 겹치지 않는다.
        /// [작성자]: 윤승종
        /// </summary>
        public static float CollisionRadius(Animal animal)
        {
            float radius = CapsuleRadius(animal) * 0.9f;
            return radius <= 0 ? MaxCollisionRadius : Math.Min(MaxCollisionRadius, radius);
        }

        /// <summary>
        /// [기능]: 3인칭 카메라가 벽에 밀려 몸 가까이(캡슐 반지름 + 0.1 미만) 들어오면 몸을 숨긴다.
        /// [작성자]: 윤승종
        /// </summary>
        public static bool ShouldHideBody(float distance, float capsuleRadius)
        {
            return distance < capsuleRadius + HideBodyMargin;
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

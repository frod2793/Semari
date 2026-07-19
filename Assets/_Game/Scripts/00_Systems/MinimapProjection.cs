using UnityEngine;

namespace GW_Devpirot.Minimap
{
    /// <summary>
    /// [기능]: 미니맵 이미지가 표현하는 월드 X/Z 평면의 중심과 크기를 보관합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct MinimapWorldBounds
    {
        /// <summary>
        /// 베이크 이미지 기준인 월드 X/Z 중심을 가져옵니다.
        /// 마커의 플레이어 상대 투영에서는 두 위치에 공통 적용되어 대수적으로 상쇄됩니다.
        /// </summary>
        public Vector2 Center { get; }

        /// <summary>미니맵 이미지 전체에 대응하는 월드 X/Z 크기를 가져옵니다.</summary>
        public Vector2 Size { get; }

        /// <summary>두 월드 축의 크기가 투영에 사용 가능한지 여부를 가져옵니다.</summary>
        public bool IsValid => IsFinite(Center.x)
            && IsFinite(Center.y)
            && IsFinite(Size.x)
            && IsFinite(Size.y)
            && Size.x > 0.0f
            && Size.y > 0.0f;

        /// <summary>
        /// [기능]: 미니맵 월드 범위를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 월드 중심과 X/Z 크기를 초기화합니다.
        /// </summary>
        public MinimapWorldBounds(Vector2 center, Vector2 size)
        {
            Center = center;
            Size = size;
        }

        /// <summary>
        /// [기능]: 단일 실수 값이 NaN 또는 무한대가 아닌지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 범위 유효성 검사를 위한 유한값 판정을 추가했습니다.
        /// </summary>
        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }

    /// <summary>
    /// [기능]: 미니맵 화면 좌표와 뷰포트 내부 가시성을 전달합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public readonly struct MinimapProjectionResult
    {
        /// <summary>뷰포트 중심 기준의 비클램프 화면 좌표를 가져옵니다.</summary>
        public Vector2 AnchoredPosition { get; }

        /// <summary>화면 좌표가 뷰포트 안에 있는지 여부를 가져옵니다.</summary>
        public bool IsVisible { get; }

        /// <summary>
        /// [기능]: 미니맵 투영 결과를 생성합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 화면 좌표와 가시성 값을 초기화합니다.
        /// </summary>
        public MinimapProjectionResult(Vector2 anchoredPosition, bool isVisible)
        {
            AnchoredPosition = anchoredPosition;
            IsVisible = isVisible;
        }
    }

    /// <summary>
    /// [기능]: 월드 X/Z 좌표를 회전하는 로컬 플레이어 중심 미니맵 좌표로 투영합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class MinimapProjection
    {
        /// <summary>
        /// [기능]: 월드 위치를 로컬 플레이어 기준으로 회전 및 확대해 미니맵 화면 좌표로 변환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 할당 없는 상대 좌표 투영과 안전 실패 정책을 구현했습니다.
        /// </summary>
        public static MinimapProjectionResult Project(
            Vector2 worldPosition,
            Vector2 localPlayerWorldPosition,
            float localHeadingDegrees,
            float northRotationDegrees,
            MinimapWorldBounds worldBounds,
            float zoom,
            Vector2 viewportSize)
        {
            if (!IsFinite(worldPosition)
                || !IsFinite(localPlayerWorldPosition)
                || !IsFinite(localHeadingDegrees)
                || !IsFinite(northRotationDegrees)
                || !worldBounds.IsValid
                || !IsFinite(zoom)
                || zoom <= 0.0f
                || !IsFinite(viewportSize)
                || viewportSize.x <= 0.0f
                || viewportSize.y <= 0.0f)
            {
                return new MinimapProjectionResult(Vector2.zero, false);
            }

            Vector2 worldFromCenter = worldPosition - worldBounds.Center;
            Vector2 localFromCenter = localPlayerWorldPosition - worldBounds.Center;
            Vector2 relativePosition = worldFromCenter - localFromCenter;
            float radians = (localHeadingDegrees + northRotationDegrees) * Mathf.Deg2Rad;
            float sine = Mathf.Sin(radians);
            float cosine = Mathf.Cos(radians);
            var rotatedPosition = new Vector2(
                relativePosition.x * cosine - relativePosition.y * sine,
                relativePosition.x * sine + relativePosition.y * cosine);

            var anchoredPosition = new Vector2(
                rotatedPosition.x / worldBounds.Size.x * viewportSize.x * zoom,
                rotatedPosition.y / worldBounds.Size.y * viewportSize.y * zoom);
            if (!IsFinite(anchoredPosition))
            {
                return new MinimapProjectionResult(Vector2.zero, false);
            }

            Vector2 viewportHalfSize = viewportSize * 0.5f;
            bool isVisible = Mathf.Abs(anchoredPosition.x) <= viewportHalfSize.x
                && Mathf.Abs(anchoredPosition.y) <= viewportHalfSize.y;

            return new MinimapProjectionResult(anchoredPosition, isVisible);
        }

        /// <summary>
        /// [기능]: 단일 실수 값이 NaN 또는 무한대가 아닌지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 투영 입력의 유한값 판정을 추가했습니다.
        /// </summary>
        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        /// <summary>
        /// [기능]: 벡터의 모든 성분이 NaN 또는 무한대가 아닌지 확인합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 벡터 투영 입력의 유한값 판정을 추가했습니다.
        /// </summary>
        private static bool IsFinite(Vector2 value)
        {
            return IsFinite(value.x) && IsFinite(value.y);
        }
    }
}

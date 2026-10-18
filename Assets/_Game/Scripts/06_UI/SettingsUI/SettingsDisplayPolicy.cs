using System;
using System.Collections.Generic;
using System.Linq;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: Windows PC 환경의 해상도 필터링, 정렬, 최적 해상도 매칭 및 화면 모드 결정을 수행하는 엔진 비의존 순수 정책 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class SettingsDisplayPolicy
    {
        /// <summary>
        /// [기능]: 해상도 너비, 높이, 주사율을 캡슐화한 순수 불변 구조체입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public readonly struct ResolutionItem : IEquatable<ResolutionItem>
        {
            public int Width { get; }
            public int Height { get; }
            public int RefreshRate { get; }

            /// <summary>
            /// [기능]: 너비, 높이, 주사율을 검증하고 ResolutionItem 구조체를 초기화합니다.
            /// [작성자]: 윤승종
            /// </summary>
            public ResolutionItem(int width, int height, int refreshRate = 60)
            {
                Width = Math.Max(1, width);
                Height = Math.Max(1, height);
                RefreshRate = Math.Max(1, refreshRate);
            }

            /// <summary>
            /// [기능]: 다른 ResolutionItem 인스턴스와 너비, 높이, 주사율의 동일 여부를 비교합니다.
            /// [작성자]: 윤승종
            /// </summary>
            public bool Equals(ResolutionItem other)
            {
                return Width == other.Width && Height == other.Height && RefreshRate == other.RefreshRate;
            }

            /// <summary>
            /// [기능]: 임의의 객체와 ResolutionItem 동일성을 비교합니다.
            /// [작성자]: 윤승종
            /// </summary>
            public override bool Equals(object obj)
            {
                return obj is ResolutionItem other && Equals(other);
            }

            /// <summary>
            /// [기능]: 해상도 너비, 높이, 주사율을 기반으로 고유 해시코드를 산출합니다.
            /// [작성자]: 윤승종
            /// </summary>
            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = 17;
                    hash = hash * 23 + Width.GetHashCode();
                    hash = hash * 23 + Height.GetHashCode();
                    hash = hash * 23 + RefreshRate.GetHashCode();
                    return hash;
                }
            }

            /// <summary>
            /// [기능]: 해상도를 '너비 x 높이' 형태의 문자열로 포맷팅합니다.
            /// [작성자]: 윤승종
            /// </summary>
            public override string ToString() => $"{Width} x {Height}";
        }

        private const int k_MinSupportedWidth = 1024;
        private const int k_MinSupportedHeight = 720;

        /// <summary>
        /// [기능]: 원시 해상도 목록에서 최소 지원 해상도 이상만 필터링하고 동일 너비/높이 중 최고 주사율로 중복을 제거하여 정렬합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public static List<ResolutionItem> FilterAndSortResolutions(IEnumerable<ResolutionItem> rawResolutions)
        {
            if (rawResolutions == null)
            {
                return GetDefaultFallbackResolutions();
            }

            var grouped = new Dictionary<(int width, int height), ResolutionItem>();

            foreach (var item in rawResolutions)
            {
                if (item.Width < k_MinSupportedWidth || item.Height < k_MinSupportedHeight)
                {
                    continue;
                }

                var key = (item.Width, item.Height);
                if (!grouped.TryGetValue(key, out var existing) || item.RefreshRate > existing.RefreshRate)
                {
                    grouped[key] = item;
                }
            }

            if (grouped.Count == 0)
            {
                return GetDefaultFallbackResolutions();
            }

            return grouped.Values
                .OrderBy(r => r.Width)
                .ThenBy(r => r.Height)
                .ThenBy(r => r.RefreshRate)
                .ToList();
        }

        /// <summary>
        /// [기능]: 목표 너비와 높이에 가장 적합한 해상도 항목의 인덱스를 검색합니다 (완전일치 우선, 거리 차이 차순).
        /// [작성자]: 윤승종
        /// </summary>
        public static int FindBestResolutionIndex(IReadOnlyList<ResolutionItem> resolutions, int targetWidth, int targetHeight)
        {
            if (resolutions == null || resolutions.Count == 0)
            {
                return 0;
            }

            // 1순위: 너비/높이 완전 일치 검색
            for (int i = 0; i < resolutions.Count; i++)
            {
                if (resolutions[i].Width == targetWidth && resolutions[i].Height == targetHeight)
                {
                    return i;
                }
            }

            // 2순위: 픽셀 유클리드 거리 제곱 최단거리 검색
            int bestIndex = 0;
            long bestDistanceSq = long.MaxValue;

            for (int i = 0; i < resolutions.Count; i++)
            {
                long dw = resolutions[i].Width - targetWidth;
                long dh = resolutions[i].Height - targetHeight;
                long distSq = dw * dw + dh * dh;

                if (distSq < bestDistanceSq)
                {
                    bestDistanceSq = distSq;
                    bestIndex = i;
                }
            }

            return bestIndex;
        }

        /// <summary>
        /// [기능]: 지원 해상도 조회가 불가능하거나 비어있을 때 사용할 표준 PC 해상도 목록을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public static List<ResolutionItem> GetDefaultFallbackResolutions()
        {
            return new List<ResolutionItem>
            {
                new ResolutionItem(1280, 720, 60),
                new ResolutionItem(1600, 900, 60),
                new ResolutionItem(1920, 1080, 60),
                new ResolutionItem(2560, 1440, 60),
                new ResolutionItem(3840, 2160, 60)
            };
        }
    }
}

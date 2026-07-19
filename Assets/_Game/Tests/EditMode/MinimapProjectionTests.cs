using System;
using GW_Devpirot.Minimap;
using NUnit.Framework;
using UnityEngine;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 미니맵 월드 좌표의 로컬 플레이어 상대 화면 투영 정책을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class MinimapProjectionTests
    {
        private const float Tolerance = 0.0001f;

        /// <summary>
        /// [기능]: 맵 중심과 직사각형 맵의 네 모서리를 각 축 크기에 맞춰 투영하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중심과 직사각형 경계 투영 계약을 추가했습니다.
        /// </summary>
        [TestCase(0.0f, 0.0f, 0.0f, 0.0f)]
        [TestCase(-100.0f, -50.0f, -100.0f, -50.0f)]
        [TestCase(-100.0f, 50.0f, -100.0f, 50.0f)]
        [TestCase(100.0f, -50.0f, 100.0f, -50.0f)]
        [TestCase(100.0f, 50.0f, 100.0f, 50.0f)]
        public void Project_RectangularMapCenterAndCorners_UsesIndependentAxisSizes(
            float worldX,
            float worldZ,
            float expectedX,
            float expectedY)
        {
            var bounds = new MinimapWorldBounds(Vector2.zero, new Vector2(200.0f, 100.0f));

            MinimapProjectionResult result = MinimapProjection.Project(
                new Vector2(worldX, worldZ),
                Vector2.zero,
                0.0f,
                0.0f,
                bounds,
                1.0f,
                new Vector2(200.0f, 100.0f));

            AssertPosition(result, new Vector2(expectedX, expectedY));
            Assert.IsTrue(result.IsVisible);
        }

        /// <summary>
        /// [기능]: Unity yaw 기준 전방과 오른쪽이 각각 UI 위쪽과 오른쪽으로 투영되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: Unity XZ yaw와 UI XY 축의 의미 기반 회전 계약으로 수정했습니다.
        /// </summary>
        [TestCase(0.0f, 0.0f, 50.0f, 50.0f, 0.0f)]
        [TestCase(90.0f, 50.0f, 0.0f, 0.0f, -50.0f)]
        [TestCase(180.0f, 0.0f, -50.0f, -50.0f, 0.0f)]
        [TestCase(270.0f, -50.0f, 0.0f, 0.0f, 50.0f)]
        public void Project_UnityYaw_MapsForwardUpAndRightRight(
            float headingDegrees,
            float forwardWorldX,
            float forwardWorldZ,
            float rightWorldX,
            float rightWorldZ)
        {
            var bounds = new MinimapWorldBounds(Vector2.zero, new Vector2(200.0f, 200.0f));

            MinimapProjectionResult forwardResult = MinimapProjection.Project(
                new Vector2(forwardWorldX, forwardWorldZ),
                Vector2.zero,
                headingDegrees,
                0.0f,
                bounds,
                1.0f,
                new Vector2(200.0f, 200.0f));
            MinimapProjectionResult rightResult = MinimapProjection.Project(
                new Vector2(rightWorldX, rightWorldZ),
                Vector2.zero,
                headingDegrees,
                0.0f,
                bounds,
                1.0f,
                new Vector2(200.0f, 200.0f));

            AssertPosition(forwardResult, new Vector2(0.0f, 50.0f));
            AssertPosition(rightResult, new Vector2(50.0f, 0.0f));
        }

        /// <summary>
        /// [기능]: 베이크 이미지 북쪽 보정이 heading에 더해져 양의 수학 2D 회전을 적용하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 북쪽 보정의 양의 수학 회전 부호를 명시했습니다.
        /// </summary>
        [Test]
        public void Project_NorthRotation_AddsToLocalHeading()
        {
            var bounds = new MinimapWorldBounds(Vector2.zero, new Vector2(200.0f, 200.0f));

            MinimapProjectionResult result = MinimapProjection.Project(
                new Vector2(50.0f, 0.0f),
                Vector2.zero,
                30.0f,
                60.0f,
                bounds,
                1.0f,
                new Vector2(200.0f, 200.0f));

            AssertPosition(result, new Vector2(0.0f, 50.0f));
        }

        /// <summary>
        /// [기능]: 월드 원점이 아닌 로컬 플레이어 위치가 미니맵 상대 원점으로 투영되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 로컬 플레이어 상대 원점 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void Project_LocalPlayerWorldPosition_IsRelativeOrigin()
        {
            var bounds = new MinimapWorldBounds(new Vector2(300.0f, -100.0f), new Vector2(400.0f, 200.0f));
            var localPlayerWorldPosition = new Vector2(350.0f, -75.0f);

            MinimapProjectionResult result = MinimapProjection.Project(
                localPlayerWorldPosition,
                localPlayerWorldPosition,
                270.0f,
                45.0f,
                bounds,
                2.0f,
                new Vector2(320.0f, 180.0f));

            AssertPosition(result, Vector2.zero);
            Assert.IsTrue(result.IsVisible);
        }

        /// <summary>
        /// [기능]: 베이크 중심과 두 월드 위치의 공통 이동이 플레이어 상대 투영 결과를 바꾸지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 맵 중심 기준 계산의 translation-invariance 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void Project_CommonWorldTranslation_ReturnsIdenticalRelativePosition()
        {
            var originalCenter = new Vector2(300.0f, -100.0f);
            var translation = new Vector2(1000.0f, 500.0f);
            var size = new Vector2(400.0f, 200.0f);
            var worldPosition = new Vector2(360.0f, -50.0f);
            var localPlayerWorldPosition = new Vector2(340.0f, -70.0f);

            MinimapProjectionResult original = MinimapProjection.Project(
                worldPosition,
                localPlayerWorldPosition,
                37.0f,
                8.0f,
                new MinimapWorldBounds(originalCenter, size),
                1.5f,
                new Vector2(320.0f, 180.0f));
            MinimapProjectionResult translated = MinimapProjection.Project(
                worldPosition + translation,
                localPlayerWorldPosition + translation,
                37.0f,
                8.0f,
                new MinimapWorldBounds(originalCenter + translation, size),
                1.5f,
                new Vector2(320.0f, 180.0f));

            AssertPosition(translated, original.AnchoredPosition);
            Assert.AreEqual(original.IsVisible, translated.IsVisible);
        }

        /// <summary>
        /// [기능]: 화면 밖 결과를 숨기되 좌표를 뷰포트 경계로 제한하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비클램프와 가시성 경계 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void Project_OutsideViewport_ReturnsUnclampedHiddenPosition()
        {
            var bounds = new MinimapWorldBounds(Vector2.zero, new Vector2(100.0f, 100.0f));

            MinimapProjectionResult result = MinimapProjection.Project(
                new Vector2(75.0f, 0.0f),
                Vector2.zero,
                0.0f,
                0.0f,
                bounds,
                1.0f,
                new Vector2(100.0f, 100.0f));

            AssertPosition(result, new Vector2(75.0f, 0.0f));
            Assert.IsFalse(result.IsVisible);
        }

        /// <summary>
        /// [기능]: 줌이 최종 화면 오프셋을 확대하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 줌 배율 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void Project_Zoom_ScalesAnchoredPosition()
        {
            var bounds = new MinimapWorldBounds(Vector2.zero, new Vector2(200.0f, 100.0f));

            MinimapProjectionResult result = MinimapProjection.Project(
                new Vector2(25.0f, 10.0f),
                Vector2.zero,
                0.0f,
                0.0f,
                bounds,
                2.0f,
                new Vector2(200.0f, 100.0f));

            AssertPosition(result, new Vector2(50.0f, 20.0f));
        }

        /// <summary>
        /// [기능]: 잘못된 맵 크기, 줌 또는 뷰포트가 예외와 NaN 없이 숨김 결과를 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 유효하지 않은 입력의 안전 실패 계약을 추가했습니다.
        /// </summary>
        [TestCase(0.0f, 100.0f, 1.0f, 100.0f, 100.0f)]
        [TestCase(100.0f, -1.0f, 1.0f, 100.0f, 100.0f)]
        [TestCase(100.0f, 100.0f, 0.0f, 100.0f, 100.0f)]
        [TestCase(100.0f, 100.0f, 1.0f, 0.0f, 100.0f)]
        [TestCase(100.0f, 100.0f, 1.0f, 100.0f, -1.0f)]
        public void Project_InvalidInput_ReturnsFiniteHiddenResult(
            float boundsWidth,
            float boundsHeight,
            float zoom,
            float viewportWidth,
            float viewportHeight)
        {
            var bounds = new MinimapWorldBounds(Vector2.zero, new Vector2(boundsWidth, boundsHeight));

            MinimapProjectionResult result = MinimapProjection.Project(
                new Vector2(10.0f, 20.0f),
                Vector2.zero,
                0.0f,
                0.0f,
                bounds,
                zoom,
                new Vector2(viewportWidth, viewportHeight));

            AssertPosition(result, Vector2.zero);
            Assert.IsFalse(result.IsVisible);
            Assert.IsFalse(float.IsNaN(result.AnchoredPosition.x));
            Assert.IsFalse(float.IsNaN(result.AnchoredPosition.y));
            Assert.IsFalse(float.IsInfinity(result.AnchoredPosition.x));
            Assert.IsFalse(float.IsInfinity(result.AnchoredPosition.y));
        }

        /// <summary>
        /// [기능]: 월드 위치와 로컬 플레이어 위치의 비유한 성분을 안전하게 거부하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 위치 입력의 NaN과 무한대 회귀 테스트를 추가했습니다.
        /// </summary>
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Project_NonFinitePositionComponent_ReturnsFiniteHiddenResult(float invalidValue)
        {
            var bounds = new MinimapWorldBounds(Vector2.zero, new Vector2(100.0f, 100.0f));

            AssertHiddenFinite(MinimapProjection.Project(
                new Vector2(invalidValue, 10.0f), Vector2.zero, 0.0f, 0.0f, bounds, 1.0f, Vector2.one));
            AssertHiddenFinite(MinimapProjection.Project(
                new Vector2(10.0f, invalidValue), Vector2.zero, 0.0f, 0.0f, bounds, 1.0f, Vector2.one));
            AssertHiddenFinite(MinimapProjection.Project(
                Vector2.zero, new Vector2(invalidValue, 10.0f), 0.0f, 0.0f, bounds, 1.0f, Vector2.one));
            AssertHiddenFinite(MinimapProjection.Project(
                Vector2.zero, new Vector2(10.0f, invalidValue), 0.0f, 0.0f, bounds, 1.0f, Vector2.one));
        }

        /// <summary>
        /// [기능]: 진행 방향과 북쪽 회전의 비유한 값을 안전하게 거부하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 각도 입력의 NaN과 무한대 회귀 테스트를 추가했습니다.
        /// </summary>
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Project_NonFiniteAngle_ReturnsFiniteHiddenResult(float invalidValue)
        {
            var bounds = new MinimapWorldBounds(Vector2.zero, new Vector2(100.0f, 100.0f));

            AssertHiddenFinite(MinimapProjection.Project(
                Vector2.one, Vector2.zero, invalidValue, 0.0f, bounds, 1.0f, Vector2.one));
            AssertHiddenFinite(MinimapProjection.Project(
                Vector2.one, Vector2.zero, 0.0f, invalidValue, bounds, 1.0f, Vector2.one));
        }

        /// <summary>
        /// [기능]: 범위, 줌과 뷰포트의 비유한 값을 안전하게 거부하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 투영 설정 입력의 NaN과 무한대 회귀 테스트를 추가했습니다.
        /// </summary>
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Project_NonFiniteBoundsZoomOrViewport_ReturnsFiniteHiddenResult(float invalidValue)
        {
            var validSize = new Vector2(100.0f, 100.0f);

            AssertHiddenFinite(ProjectWithBounds(
                new MinimapWorldBounds(new Vector2(invalidValue, 0.0f), validSize), 1.0f, Vector2.one));
            AssertHiddenFinite(ProjectWithBounds(
                new MinimapWorldBounds(new Vector2(0.0f, invalidValue), validSize), 1.0f, Vector2.one));
            AssertHiddenFinite(ProjectWithBounds(
                new MinimapWorldBounds(Vector2.zero, new Vector2(invalidValue, 100.0f)), 1.0f, Vector2.one));
            AssertHiddenFinite(ProjectWithBounds(
                new MinimapWorldBounds(Vector2.zero, new Vector2(100.0f, invalidValue)), 1.0f, Vector2.one));
            AssertHiddenFinite(ProjectWithBounds(
                new MinimapWorldBounds(Vector2.zero, validSize), invalidValue, Vector2.one));
            AssertHiddenFinite(ProjectWithBounds(
                new MinimapWorldBounds(Vector2.zero, validSize), 1.0f, new Vector2(invalidValue, 1.0f)));
            AssertHiddenFinite(ProjectWithBounds(
                new MinimapWorldBounds(Vector2.zero, validSize), 1.0f, new Vector2(1.0f, invalidValue)));
        }

        /// <summary>
        /// [기능]: 유한한 입력의 중간 계산이 오버플로되어도 유한한 숨김 결과를 반환하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 상대 위치 산술 오버플로 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Project_FiniteInputsOverflowingArithmetic_ReturnsFiniteHiddenResult()
        {
            var bounds = new MinimapWorldBounds(Vector2.zero, Vector2.one);

            MinimapProjectionResult result = MinimapProjection.Project(
                new Vector2(float.MaxValue, 0.0f),
                new Vector2(-float.MaxValue, 0.0f),
                0.0f,
                0.0f,
                bounds,
                float.MaxValue,
                Vector2.one);

            AssertHiddenFinite(result);
        }

        /// <summary>
        /// [기능]: 반복 투영 호출이 현재 스레드의 관리 힙을 할당하지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 고빈도 투영 경로의 무할당 계약을 추가했습니다.
        /// </summary>
        [Test]
        public void Project_RepeatedCalls_DoesNotAllocateManagedMemory()
        {
            var bounds = new MinimapWorldBounds(Vector2.zero, new Vector2(200.0f, 100.0f));
            var viewportSize = new Vector2(320.0f, 180.0f);
            MinimapProjection.Project(Vector2.one, Vector2.zero, 15.0f, 5.0f, bounds, 1.25f, viewportSize);
            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();

            for (int i = 0; i < 1000; i++)
            {
                MinimapProjection.Project(Vector2.one, Vector2.zero, 15.0f, 5.0f, bounds, 1.25f, viewportSize);
            }

            long allocatedAfter = GC.GetAllocatedBytesForCurrentThread();
            Assert.AreEqual(allocatedBefore, allocatedAfter);
        }

        /// <summary>
        /// [기능]: 실제 위치와 기대 위치가 허용 오차 안에서 같은지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 벡터 검증 중복을 제거했습니다.
        /// </summary>
        private static void AssertPosition(MinimapProjectionResult result, Vector2 expected)
        {
            Assert.AreEqual(expected.x, result.AnchoredPosition.x, Tolerance);
            Assert.AreEqual(expected.y, result.AnchoredPosition.y, Tolerance);
        }

        /// <summary>
        /// [기능]: 지정한 범위, 줌과 뷰포트로 대표 위치를 투영합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비유한 설정 테스트의 중복 호출을 통합했습니다.
        /// </summary>
        private static MinimapProjectionResult ProjectWithBounds(
            MinimapWorldBounds bounds,
            float zoom,
            Vector2 viewportSize)
        {
            return MinimapProjection.Project(
                Vector2.one, Vector2.zero, 0.0f, 0.0f, bounds, zoom, viewportSize);
        }

        /// <summary>
        /// [기능]: 투영 결과가 유한한 원점 숨김 결과인지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비유한 입력 안전 실패 검증을 통합했습니다.
        /// </summary>
        private static void AssertHiddenFinite(MinimapProjectionResult result)
        {
            AssertPosition(result, Vector2.zero);
            Assert.IsFalse(result.IsVisible);
            Assert.IsFalse(float.IsNaN(result.AnchoredPosition.x));
            Assert.IsFalse(float.IsNaN(result.AnchoredPosition.y));
            Assert.IsFalse(float.IsInfinity(result.AnchoredPosition.x));
            Assert.IsFalse(float.IsInfinity(result.AnchoredPosition.y));
        }
    }
}

using System;
using GW_Devpirot.Systems;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 라운드 시간 제한과 전원 탈출 완료 정책을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class RoundObjectiveLogicTests
    {
        /// <summary>
        /// [기능]: 금고 개방 제한과 기존 제한 중 이른 시각을 선택하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 금고 개방 이후 체포 제한 계산 테스트를 추가했습니다.
        /// </summary>
        [TestCase(180, 40, 70)]
        [TestCase(60, 40, 60)]
        public void ResolveVaultDeadline_UsesEarlierDeadline(int current, int openedAt, int expected)
        {
            Assert.That(RoundClockRules.ResolveVaultDeadline(current, openedAt), Is.EqualTo(expected));
        }

        /// <summary>
        /// [기능]: 함정 페널티가 현재 시각에 닿으면 즉시 체포 기한이 지난 것으로 판정하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 함정 페널티 하한과 체포 경계 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void ApplyTrapPenalty_WhenPenaltyReachesNow_IsImmediatelyExpired()
        {
            int deadline = RoundClockRules.ApplyTrapPenalty(70, 45);

            Assert.That(deadline, Is.EqualTo(45));
            Assert.That(RoundClockRules.HasArrestDeadlinePassed(45, deadline), Is.True);
        }

        /// <summary>
        /// [기능]: 활성 플레이어가 없거나 일부만 탈출 구역에 있으면 완료되지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 빈 집합, 부분 집합과 전원 진입 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void EscapePolicy_RejectsEmptyAndPartialSets()
        {
            Assert.That(
                EscapeCompletionPolicy.AreAllActivePlayersInside(Array.Empty<int>(), Array.Empty<int>()),
                Is.False);
            Assert.That(
                EscapeCompletionPolicy.AreAllActivePlayersInside(new[] { 1, 2 }, new[] { 1 }),
                Is.False);
            Assert.That(
                EscapeCompletionPolicy.AreAllActivePlayersInside(new[] { 1, 2 }, new[] { 2, 1 }),
                Is.True);
        }

        /// <summary>
        /// [기능]: 중복 활성 ID가 한 명의 활성 플레이어로 처리되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 활성 ID 중복 제거 계약 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void EscapePolicy_DeduplicatesActivePlayers()
        {
            Assert.That(
                EscapeCompletionPolicy.AreAllActivePlayersInside(new[] { 1, 1 }, new[] { 1 }),
                Is.True);
        }

        /// <summary>
        /// [기능]: 시작 시각과 경과 분을 하루 범위로 정규화하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 자정 순환과 음수 정규화 테스트를 추가했습니다.
        /// </summary>
        [TestCase(990, 90, 1080)]
        [TestCase(1430, 20, 10)]
        [TestCase(0, -1, 1439)]
        public void ToMinuteOfDay_NormalizesWithinDay(int startMinuteOfDay, int elapsedMinutes, int expected)
        {
            Assert.That(RoundClockRules.ToMinuteOfDay(startMinuteOfDay, elapsedMinutes), Is.EqualTo(expected));
        }
    }
}

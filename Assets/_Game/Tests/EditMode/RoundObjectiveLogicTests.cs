using System;
using System.Collections.Generic;
using GW_Devpirot.Data;
using GW_Devpirot.Items.Lab;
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
            int deadline = RoundClockRules.ApplyTrapPenalty(45, 45);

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

        [Test]
        public void DrawDistinct_ReturnsUniqueIdentitiesFromNineKeySet()
        {
            int callCount = 0;
            RoundKeySelection selection = RoundKeyRules.DrawDistinct((minimum, maximum) => callCount++ == 0 ? 0 : 0);

            Assert.That(selection.Correct, Is.EqualTo(LabKeyIdentity.CardRed));
            Assert.That(selection.Trap, Is.EqualTo(LabKeyIdentity.CardBlue));
            Assert.That(selection.Correct, Is.Not.EqualTo(selection.Trap));
        }

        [Test]
        public void DrawStartMinuteOfDay_ReturnsHourlyMinutes()
        {
            Assert.That(RoundClockRules.DrawStartMinuteOfDay((min, max) => 14), Is.EqualTo(840));
        }

        [Test]
        public void DeadlineCandidates_ContainEveryThirtyMinuteCandidateFromSixtyToOneEighty()
        {
            Assert.That(RoundClockRules.ArrestDeadlineCandidates, Is.EqualTo(new[] { 60, 90, 120, 150, 180 }));
        }

        [Test]
        public void InitialParticipantBarrier_WaitsForSnapshotAndIgnoresLateJoiners()
        {
            IReadOnlyList<int> snapshot = InitialRoundParticipants.Capture(new[] { 9, 2 });

            Assert.That(InitialRoundParticipants.AreAllReady(snapshot, new[] { 2, 7 }), Is.False);
            Assert.That(InitialRoundParticipants.AreAllReady(snapshot, new[] { 9, 2, 7 }), Is.True);
            Assert.That(snapshot, Is.EqualTo(new[] { 2, 9 }));
        }

        [Test]
        public void RoundClockEventGate_EmitsInitialAndChangedMinuteOnlyOnce()
        {
            var gate = new RoundClockEventGate();

            Assert.That(gate.TryObserve(960, 0, out int initialMinute), Is.True);
            Assert.That(initialMinute, Is.EqualTo(960));
            Assert.That(gate.TryObserve(960, 0, out _), Is.False);
            Assert.That(gate.TryObserve(959, 1, out _), Is.False);
            Assert.That(gate.TryObserve(960, 1, out int nextMinute), Is.True);
            Assert.That(nextMinute, Is.EqualTo(961));
        }

        [Test]
        public void RoundRequestPolicy_RejectsNonServerNonPlayingAndTerminalRequests()
        {
            Assert.That(RoundRequestPolicy.CanMutate(false, true, RoundObjectivePhase.Locked), Is.False);
            Assert.That(RoundRequestPolicy.CanMutate(true, false, RoundObjectivePhase.Locked), Is.False);
            Assert.That(RoundRequestPolicy.CanMutate(true, true, RoundObjectivePhase.Cleared), Is.False);
            Assert.That(RoundRequestPolicy.CanMutate(true, true, RoundObjectivePhase.Arrested), Is.False);
            Assert.That(RoundRequestPolicy.CanMutate(true, true, RoundObjectivePhase.Locked), Is.True);
        }

        [Test]
        public void RoundTimeoutPolicy_EnablesLegacyTimerOnlyInTestMode()
        {
            Assert.That(RoundTimeoutPolicy.ShouldCreateLegacyTimer(false), Is.False);
            Assert.That(RoundTimeoutPolicy.ShouldCreateLegacyTimer(true), Is.True);
        }

        [Test]
        public void TryOpenVault_RejectsNoAuthorityWrongColorDuplicateAndTerminalWithoutMutation()
        {
            var initial = new RoundObjectiveState(RoundObjectivePhase.Locked, 10, 100);
            RoundObjectiveState state = initial;

            Assert.That(RoundObjectiveTransition.TryOpenVault(ref state, false, VaultKeyColor.Red, VaultKeyColor.Red), Is.False);
            Assert.That(state, Is.EqualTo(initial));
            Assert.That(RoundObjectiveTransition.TryOpenVault(ref state, true, VaultKeyColor.Blue, VaultKeyColor.Red), Is.False);
            Assert.That(state, Is.EqualTo(initial));

            Assert.That(RoundObjectiveTransition.TryOpenVault(ref state, true, VaultKeyColor.Red, VaultKeyColor.Red), Is.True);
            RoundObjectiveState opened = state;
            Assert.That(RoundObjectiveTransition.TryOpenVault(ref state, true, VaultKeyColor.Red, VaultKeyColor.Red), Is.False);
            Assert.That(state, Is.EqualTo(opened));

            state = new RoundObjectiveState(RoundObjectivePhase.Cleared, 10, 100);
            RoundObjectiveState terminal = state;
            Assert.That(RoundObjectiveTransition.TryOpenVault(ref state, true, VaultKeyColor.Red, VaultKeyColor.Red), Is.False);
            Assert.That(state, Is.EqualTo(terminal));
        }

        [Test]
        public void TryApplyTrapPenalty_RejectsInvalidRequestsWithoutMutation()
        {
            var initial = new RoundObjectiveState(RoundObjectivePhase.Locked, 45, 100);
            RoundObjectiveState state = initial;

            Assert.That(RoundObjectiveTransition.TryApplyTrapPenalty(ref state, false, VaultKeyColor.Blue, VaultKeyColor.Blue), Is.False);
            Assert.That(state, Is.EqualTo(initial));
            Assert.That(RoundObjectiveTransition.TryApplyTrapPenalty(ref state, true, VaultKeyColor.Red, VaultKeyColor.Blue), Is.False);
            Assert.That(state, Is.EqualTo(initial));

            state = new RoundObjectiveState(RoundObjectivePhase.Arrested, 45, 100);
            RoundObjectiveState terminal = state;
            Assert.That(RoundObjectiveTransition.TryApplyTrapPenalty(ref state, true, VaultKeyColor.Blue, VaultKeyColor.Blue), Is.False);
            Assert.That(state, Is.EqualTo(terminal));
        }

        [Test]
        public void TryOpenVault_WithLabKeyIdentity_RequiresExactKeyMatch()
        {
            var initial = new RoundObjectiveState(RoundObjectivePhase.Locked, 10, 100);
            RoundObjectiveState state = initial;

            Assert.That(RoundObjectiveTransition.TryOpenVault(ref state, true, LabKeyIdentity.CardBlue, LabKeyIdentity.CardRed), Is.False);
            Assert.That(state, Is.EqualTo(initial));

            Assert.That(RoundObjectiveTransition.TryOpenVault(ref state, true, LabKeyIdentity.CardRed, LabKeyIdentity.CardRed), Is.True);
            Assert.That(state.Phase, Is.EqualTo(RoundObjectivePhase.VaultOpened));
        }

        [Test]
        public void TryApplyTrapPenalty_WithLabKeyIdentity_RequiresExactKeyMatch()
        {
            var initial = new RoundObjectiveState(RoundObjectivePhase.Locked, 45, 100);
            RoundObjectiveState state = initial;

            Assert.That(RoundObjectiveTransition.TryApplyTrapPenalty(ref state, true, LabKeyIdentity.FloppyRed, LabKeyIdentity.FloppyBlue), Is.False);
            Assert.That(state, Is.EqualTo(initial));

            Assert.That(RoundObjectiveTransition.TryApplyTrapPenalty(ref state, true, LabKeyIdentity.FloppyBlue, LabKeyIdentity.FloppyBlue), Is.True);
            Assert.That(state.ArrestDeadlineMinutes, Is.EqualTo(60));
        }

        [Test]
        public void TryComplete_WhenDeadlineAlsoPassed_ArrestWins()
        {
            var state = new RoundObjectiveState(RoundObjectivePhase.VaultOpened, 30, 30);

            RoundObjectiveTransition.ResolveTick(ref state, true);

            Assert.That(state.Phase, Is.EqualTo(RoundObjectivePhase.Arrested));
        }

        [Test]
        public void ResolveTick_RequiresOpenedVaultAndAllActivePlayers()
        {
            var locked = new RoundObjectiveState(RoundObjectivePhase.Locked, 10, 100);
            RoundObjectiveTransition.ResolveTick(ref locked, true);
            Assert.That(locked.Phase, Is.EqualTo(RoundObjectivePhase.Locked));

            var opened = new RoundObjectiveState(RoundObjectivePhase.VaultOpened, 10, 100);
            RoundObjectiveTransition.ResolveTick(ref opened, false);
            Assert.That(opened.Phase, Is.EqualTo(RoundObjectivePhase.VaultOpened));

            RoundObjectiveTransition.ResolveTick(ref opened, true);
            Assert.That(opened.Phase, Is.EqualTo(RoundObjectivePhase.Cleared));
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

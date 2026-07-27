using System;
using System.Collections.Generic;
using GW_Devpirot.Data;
using GW_Devpirot.Items.Lab;

namespace GW_Devpirot.Systems
{
    public readonly struct RoundKeySelection : IEquatable<RoundKeySelection>
    {
        public RoundKeySelection(LabKeyIdentity correct, LabKeyIdentity trap)
        {
            Correct = correct;
            Trap = trap;
        }

        public LabKeyIdentity Correct { get; }
        public LabKeyIdentity Trap { get; }

        public bool Equals(RoundKeySelection other)
        {
            return Correct == other.Correct && Trap == other.Trap;
        }

        public override bool Equals(object obj)
        {
            return obj is RoundKeySelection other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine((int)Correct, (int)Trap);
        }
    }

    public static class RoundKeyRules
    {
        public static RoundKeySelection DrawDistinct(IReadOnlyList<LabKeyIdentity> candidates, Func<int, int, int> range)
        {
            if (candidates == null)
            {
                throw new ArgumentNullException(nameof(candidates));
            }

            if (candidates.Count == 0)
            {
                throw new ArgumentException("Candidates list cannot be empty.", nameof(candidates));
            }

            if (range == null)
            {
                throw new ArgumentNullException(nameof(range));
            }

            int correctIndex = range(0, candidates.Count);
            int trapOffset = range(0, candidates.Count - 1);
            int trapIndex = trapOffset >= correctIndex ? trapOffset + 1 : trapOffset;
            return new RoundKeySelection(candidates[correctIndex], candidates[trapIndex]);
        }

        public static RoundKeySelection DrawDistinct(Func<int, int, int> range)
        {
            return DrawDistinct(LabKeyRules.All, range);
        }
    }

    public static class InitialRoundParticipants
    {
        public static IReadOnlyList<int> Capture(IEnumerable<int> playerIds)
        {
            var snapshot = new List<int>(playerIds ?? Array.Empty<int>());
            snapshot.Sort();
            return snapshot.AsReadOnly();
        }

        public static bool AreAllReady(IReadOnlyList<int> snapshot, IEnumerable<int> readyPlayerIds)
        {
            if (snapshot == null || snapshot.Count == 0 || readyPlayerIds == null)
            {
                return false;
            }

            var ready = new HashSet<int>(readyPlayerIds);
            for (int index = 0; index < snapshot.Count; index++)
            {
                if (!ready.Contains(snapshot[index]))
                {
                    return false;
                }
            }

            return true;
        }
    }

    public sealed class RoundClockEventGate
    {
        private bool m_hasValue;
        private int m_lastMinuteOfDay;

        public bool TryObserve(int startMinuteOfDay, int elapsedMinutes, out int minuteOfDay)
        {
            minuteOfDay = RoundClockRules.ToMinuteOfDay(startMinuteOfDay, elapsedMinutes);
            if (m_hasValue && minuteOfDay == m_lastMinuteOfDay)
            {
                return false;
            }

            m_hasValue = true;
            m_lastMinuteOfDay = minuteOfDay;
            return true;
        }
    }

    public static class RoundRequestPolicy
    {
        public static bool CanMutate(bool hasServerAuthority, bool isPlaying, RoundObjectivePhase phase)
        {
            return hasServerAuthority && isPlaying && !RoundObjectiveTransition.IsTerminal(phase);
        }
    }

    public static class RoundTimeoutPolicy
    {
        public static bool ShouldCreateLegacyTimer(bool isTestMode)
        {
            return isTestMode;
        }
    }

    public static class RoundObjectiveTransition
    {
        public static bool TryOpenVault(
            ref RoundObjectiveState state,
            bool hasAuthority,
            VaultKeyColor usedColor,
            VaultKeyColor correctColor)
        {
            if (!hasAuthority || state.Phase != RoundObjectivePhase.Locked || usedColor != correctColor)
            {
                return false;
            }

            state = new RoundObjectiveState(
                RoundObjectivePhase.VaultOpened,
                state.ElapsedMinutes,
                RoundClockRules.ResolveVaultDeadline(state.ArrestDeadlineMinutes, state.ElapsedMinutes));
            return true;
        }

        public static bool TryOpenVault(
            ref RoundObjectiveState state,
            bool hasAuthority,
            LabKeyIdentity usedKey,
            LabKeyIdentity correctKey)
        {
            if (!hasAuthority || state.Phase != RoundObjectivePhase.Locked || usedKey == LabKeyIdentity.None || usedKey != correctKey)
            {
                return false;
            }

            state = new RoundObjectiveState(
                RoundObjectivePhase.VaultOpened,
                state.ElapsedMinutes,
                RoundClockRules.ResolveVaultDeadline(state.ArrestDeadlineMinutes, state.ElapsedMinutes));
            return true;
        }

        public static bool TryApplyTrapPenalty(
            ref RoundObjectiveState state,
            bool hasAuthority,
            VaultKeyColor usedColor,
            VaultKeyColor trapColor)
        {
            if (!hasAuthority || IsTerminal(state.Phase) || usedColor != trapColor)
            {
                return false;
            }

            state = new RoundObjectiveState(
                state.Phase,
                state.ElapsedMinutes,
                RoundClockRules.ApplyTrapPenalty(state.ArrestDeadlineMinutes, state.ElapsedMinutes));
            return true;
        }

        public static bool TryApplyTrapPenalty(
            ref RoundObjectiveState state,
            bool hasAuthority,
            LabKeyIdentity usedKey,
            LabKeyIdentity trapKey)
        {
            if (!hasAuthority || IsTerminal(state.Phase) || usedKey == LabKeyIdentity.None || usedKey != trapKey)
            {
                return false;
            }

            state = new RoundObjectiveState(
                state.Phase,
                state.ElapsedMinutes,
                RoundClockRules.ApplyTrapPenalty(state.ArrestDeadlineMinutes, state.ElapsedMinutes));
            return true;
        }

        public static void ResolveTick(ref RoundObjectiveState state, bool allActiveInside)
        {
            if (IsTerminal(state.Phase))
            {
                return;
            }

            if (RoundClockRules.HasArrestDeadlinePassed(state.ElapsedMinutes, state.ArrestDeadlineMinutes))
            {
                state = new RoundObjectiveState(RoundObjectivePhase.Arrested, state.ElapsedMinutes, state.ArrestDeadlineMinutes);
                return;
            }

            if (state.Phase == RoundObjectivePhase.VaultOpened && allActiveInside)
            {
                state = new RoundObjectiveState(RoundObjectivePhase.Cleared, state.ElapsedMinutes, state.ArrestDeadlineMinutes);
            }
        }

        public static bool IsTerminal(RoundObjectivePhase phase)
        {
            return phase == RoundObjectivePhase.Cleared || phase == RoundObjectivePhase.Arrested;
        }
    }

    /// <summary>
    /// [기능]: 라운드 체포 제한과 게임 시각을 계산합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class RoundClockRules
    {
        private static readonly IReadOnlyList<int> s_arrestDeadlineCandidates =
            Array.AsReadOnly(new[] { 60, 90, 120, 150, 180 });

        public const int VaultArrestDelayMinutes = 30;
        public const int TrapPenaltyMinutes = 15;
        public static IReadOnlyList<int> ArrestDeadlineCandidates => s_arrestDeadlineCandidates;

        public static int DrawStartMinuteOfDay(Func<int, int, int> range)
        {
            if (range == null)
            {
                throw new ArgumentNullException(nameof(range));
            }

            return range(0, 24) * 60;
        }

        /// <summary>
        /// [기능]: 기존 제한과 금고 개방 이후 제한 중 이른 시각을 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 금고 개방 체포 제한 계산을 추가했습니다.
        /// </summary>
        public static int ResolveVaultDeadline(int currentDeadline, int openedAtElapsedMinutes)
        {
            return Math.Min(currentDeadline, checked(openedAtElapsedMinutes + VaultArrestDelayMinutes));
        }

        /// <summary>
        /// [기능]: 체포 제한을 함정 페널티만큼 앞당기되 현재 시각보다 이르게 만들지 않습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 함정 페널티 적용 규칙을 추가했습니다.
        /// </summary>
        public static int ApplyTrapPenalty(int currentDeadline, int elapsedMinutes)
        {
            return Math.Max(elapsedMinutes, currentDeadline - TrapPenaltyMinutes);
        }

        /// <summary>
        /// [기능]: 현재 경과 분이 체포 제한에 도달했는지 판정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 체포 제한 경계 판정을 추가했습니다.
        /// </summary>
        public static bool HasArrestDeadlinePassed(int elapsedMinutes, int deadline)
        {
            return elapsedMinutes >= deadline;
        }

        /// <summary>
        /// [기능]: 시작 시각과 경과 분을 24시간 범위의 분으로 정규화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 하루 시각 정규화 계산을 추가했습니다.
        /// </summary>
        public static int ToMinuteOfDay(int startMinuteOfDay, int elapsedMinutes)
        {
            int value = (startMinuteOfDay + elapsedMinutes) % 1440;
            return value < 0 ? value + 1440 : value;
        }
    }

    /// <summary>
    /// [기능]: 활성 플레이어 전원이 탈출 구역 안에 있는지 판정합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public static class EscapeCompletionPolicy
    {
        /// <summary>
        /// [기능]: 중복을 제거한 활성 ID가 한 개 이상이고 모두 내부 ID에 포함되는지 판정합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 전원 탈출 완료 정책을 추가했습니다.
        /// </summary>
        public static bool AreAllActivePlayersInside(
            IEnumerable<int> activePlayerIds,
            IEnumerable<int> insidePlayerIds)
        {
            if (activePlayerIds == null || insidePlayerIds == null)
            {
                return false;
            }

            var activePlayers = new HashSet<int>(activePlayerIds);
            if (activePlayers.Count == 0)
            {
                return false;
            }

            var insidePlayers = new HashSet<int>(insidePlayerIds);
            return activePlayers.IsSubsetOf(insidePlayers);
        }
    }
}

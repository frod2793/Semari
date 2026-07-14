using GW_Devpirot.Systems;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 인게임 HUD의 시간 환산과 가방 무게 감속 규칙을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class InGameHUDLogicTests
    {
        /// <summary>
        /// [기능]: 16시 30분에서 게임 90분 경과 시 18시가 되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 게임 시계 환산 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Clock_ElapsedNinetyMinutes_ReturnsEighteenOClock()
        {
            InGameClockLogic logic = new InGameClockLogic();
            int totalMinutes = logic.CalculateTotalMinutes(16, 30, 90);

            Assert.AreEqual(18, logic.CalculateHour(totalMinutes));
            Assert.AreEqual(0, logic.CalculateMinute(totalMinutes));
        }

        /// <summary>
        /// [기능]: 게임 시각이 자정을 넘어갈 때 다음 날 시각으로 순환되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 24시간 순환 경계 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Clock_CrossesMidnight_WrapsToNextDay()
        {
            InGameClockLogic logic = new InGameClockLogic();

            int totalMinutes = logic.CalculateTotalMinutes(23, 50, 20);

            Assert.AreEqual(0, logic.CalculateHour(totalMinutes));
            Assert.AreEqual(10, logic.CalculateMinute(totalMinutes));
        }

        /// <summary>
        /// [기능]: 음수 경과 시간이 이전 날의 유효한 시각으로 정규화되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 음수 모듈러 보정 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Clock_NegativeElapsedMinutes_NormalizesWithinDay()
        {
            InGameClockLogic logic = new InGameClockLogic();

            int totalMinutes = logic.CalculateTotalMinutes(0, 0, -1);

            Assert.AreEqual(23, logic.CalculateHour(totalMinutes));
            Assert.AreEqual(59, logic.CalculateMinute(totalMinutes));
        }

        /// <summary>
        /// [기능]: 시간 단서 목표 30분 전부터 경고가 활성화되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 시간 단서 점멸 경계 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void ClockWarning_ThirtyGameMinutesBeforeTarget_IsActive()
        {
            InGameClockLogic logic = new InGameClockLogic();

            Assert.IsTrue(logic.IsWarningActive(30, 120));
            Assert.IsFalse(logic.IsWarningActive(29, 120));
            Assert.IsFalse(logic.IsWarningActive(61, 120));
        }

        /// <summary>
        /// [기능]: 시간 단서가 없을 때 경고가 비활성 상태인지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 음수 목표 시간 예외 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void ClockWarning_MissingTimeConstraint_ReturnsFalse()
        {
            InGameClockLogic logic = new InGameClockLogic();

            bool result = logic.IsWarningActive(0, -1);

            Assert.IsFalse(result);
        }

        /// <summary>
        /// [기능]: 시간 단서 경고가 정확히 목표 시각까지 활성화되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 경고 종료 경계 테스트를 추가했습니다.
        /// </summary>
        [TestCase(30, true)]
        [TestCase(60, true)]
        [TestCase(61, false)]
        public void ClockWarning_TargetBoundary_ReturnsExpectedState(int elapsedGameMinutes, bool expected)
        {
            InGameClockLogic logic = new InGameClockLogic();

            bool result = logic.IsWarningActive(elapsedGameMinutes, 120);

            Assert.AreEqual(expected, result);
        }

        /// <summary>
        /// [기능]: 가방 무게 감속이 40% 아래로 내려가지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 이동속도 최저 배율 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void CarryWeight_HeavyBag_ClampsToMinimumSpeed()
        {
            LinearCarryWeightPolicy policy = new LinearCarryWeightPolicy();

            Assert.AreEqual(0.8f, policy.CalculateSpeedMultiplier(10.0f), 0.0001f);
            Assert.AreEqual(0.4f, policy.CalculateSpeedMultiplier(100.0f), 0.0001f);
            Assert.AreEqual(1.0f, policy.CalculateSpeedMultiplier(-5.0f), 0.0001f);
        }

        /// <summary>
        /// [기능]: 최근 이모지 사용자가 최신순으로 보관되고 최대 수를 초과하면 오래된 사용자가 제거되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 텍스트 피드를 이미지 피드로 변경하면서 사용 순서 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void EmojiFeed_AddFourEntries_KeepsLatestThreeInOrder()
        {
            EmojiFeedHistory history = new EmojiFeedHistory(3, 3);

            history.Add(1, 100);
            history.Add(2, 200);
            history.Add(3, 300);
            history.Add(4, 400);

            Assert.AreEqual(3, history.Count);
            Assert.AreEqual(4, history.GetPlayerRawId(0));
            Assert.AreEqual(400, history.GetItemId(0, 0));
            Assert.AreEqual(3, history.GetPlayerRawId(1));
            Assert.AreEqual(300, history.GetItemId(1, 0));
            Assert.AreEqual(2, history.GetPlayerRawId(2));
            Assert.AreEqual(200, history.GetItemId(2, 0));
        }

        /// <summary>
        /// [기능]: 동일 사용자의 최근 이모지 3개가 하나의 행에 최신순으로 누적되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: PDF의 사용자별 말풍선 레이아웃에 맞춘 그룹화 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void EmojiFeed_SamePlayer_KeepsThreeEmojiIconsInOneRow()
        {
            EmojiFeedHistory history = new EmojiFeedHistory(3, 3);

            history.Add(1, 100);
            history.Add(1, 200);
            history.Add(1, 300);
            history.Add(1, 400);

            Assert.AreEqual(1, history.Count);
            Assert.AreEqual(3, history.GetEmojiCount(0));
            Assert.AreEqual(400, history.GetItemId(0, 0));
            Assert.AreEqual(300, history.GetItemId(0, 1));
            Assert.AreEqual(200, history.GetItemId(0, 2));
        }

        /// <summary>
        /// [기능]: 기존 사용자가 다시 이모지를 사용하면 해당 행이 최상단으로 이동하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 채팅형 최근 사용자 정렬 규칙을 검증합니다.
        /// </summary>
        [Test]
        public void EmojiFeed_ExistingPlayerMovesToTopAndKeepsHistory()
        {
            EmojiFeedHistory history = new EmojiFeedHistory(3, 3);

            history.Add(1, 100);
            history.Add(2, 200);
            history.Add(1, 300);

            Assert.AreEqual(1, history.GetPlayerRawId(0));
            Assert.AreEqual(300, history.GetItemId(0, 0));
            Assert.AreEqual(100, history.GetItemId(0, 1));
            Assert.AreEqual(2, history.GetPlayerRawId(1));
        }
    }
}

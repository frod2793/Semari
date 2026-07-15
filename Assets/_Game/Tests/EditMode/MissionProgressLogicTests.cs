using System.Collections.Generic;
using Fusion;
using GW_Devpirot.Data;
using GW_Devpirot.Systems;
using NUnit.Framework;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: 미션 행동과 시간 제약의 순수 C# 완료 판정을 검증합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class MissionProgressLogicTests
    {
        /// <summary>
        /// [기능]: 행동 일치와 시간 제약을 모두 만족해야 완료되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 미션 판정 로직 분리 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void CanComplete_RequiresExpectedBehaviorAndElapsedTime()
        {
            var missionPieces = new List<MissionComponentDTO>
            {
                new MissionComponentDTO { Behavior = EMissionBehavior.Jump },
                new MissionComponentDTO { Constraint = EMissionConstraint.Time, DetailData = (NetworkString<_32>)"90" }
            };
            var logic = new MissionProgressLogic();

            logic.Configure(missionPieces);

            NUnit.Framework.Assert.IsFalse(logic.CanComplete(EMissionBehavior.Kick, 120.0f));
            NUnit.Framework.Assert.IsFalse(logic.CanComplete(EMissionBehavior.Jump, 89.9f));
            NUnit.Framework.Assert.IsTrue(logic.CanComplete(EMissionBehavior.Jump, 90.0f));
        }

        /// <summary>
        /// [기능]: 새 미션 구성 시 이전 행동과 시간 제약이 초기화되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 스테이지 전환 시 이전 조건 잔존 회귀 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Configure_NewMission_ResetsPreviousConditions()
        {
            var logic = new MissionProgressLogic();
            logic.Configure(new List<MissionComponentDTO>
            {
                new MissionComponentDTO { Behavior = EMissionBehavior.Kick },
                new MissionComponentDTO { Constraint = EMissionConstraint.Time, DetailData = (NetworkString<_32>)"120" }
            });

            logic.Configure(new List<MissionComponentDTO>
            {
                new MissionComponentDTO { Behavior = EMissionBehavior.Put }
            });

            NUnit.Framework.Assert.AreEqual(EMissionBehavior.Put, logic.ExpectedBehavior);
            NUnit.Framework.Assert.AreEqual(0.0f, logic.TimeConstraintSeconds, 0.0001f);
            NUnit.Framework.Assert.IsTrue(logic.CanComplete(EMissionBehavior.Put, 0.0f));
        }

        /// <summary>
        /// [기능]: null 미션 구성 입력이 판정 상태를 안전하게 초기화하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: null 입력 방어 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Configure_NullMission_DisablesCompletion()
        {
            var logic = new MissionProgressLogic();
            logic.Configure(new List<MissionComponentDTO>
            {
                new MissionComponentDTO { Behavior = EMissionBehavior.Jump }
            });

            logic.Configure(null);

            NUnit.Framework.Assert.AreEqual(EMissionBehavior.None, logic.ExpectedBehavior);
            NUnit.Framework.Assert.IsFalse(logic.CanComplete(EMissionBehavior.Jump, 100.0f));
        }

        /// <summary>
        /// [기능]: 잘못된 시간 문자열이 0초 제약으로 안전하게 처리되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 네트워크 문자열 파싱 실패 경계 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void Configure_InvalidTimeText_UsesZeroSeconds()
        {
            var logic = new MissionProgressLogic();

            logic.Configure(new List<MissionComponentDTO>
            {
                new MissionComponentDTO { Behavior = EMissionBehavior.Kick },
                new MissionComponentDTO { Constraint = EMissionConstraint.Time, DetailData = (NetworkString<_32>)"invalid" }
            });

            NUnit.Framework.Assert.AreEqual(0.0f, logic.TimeConstraintSeconds, 0.0001f);
            NUnit.Framework.Assert.IsTrue(logic.CanComplete(EMissionBehavior.Kick, 0.0f));
        }

        /// <summary>
        /// [기능]: 행동 단서가 없는 미션은 시간 경과와 무관하게 완료되지 않는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 필수 행동 누락 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void CanComplete_MissingBehavior_ReturnsFalse()
        {
            var logic = new MissionProgressLogic();
            logic.Configure(new List<MissionComponentDTO>
            {
                new MissionComponentDTO { Place = EMissionPlace.Anywhere }
            });

            bool result = logic.CanComplete(EMissionBehavior.Jump, 1000.0f);

            NUnit.Framework.Assert.IsFalse(result);
        }
    }
}

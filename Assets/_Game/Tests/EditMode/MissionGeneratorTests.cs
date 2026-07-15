using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;
using GW_Devpirot.Systems;
using GW_Devpirot.Data;
using System.Linq;

namespace GW_Devpirot.Tests
{
    /// <summary>
    /// [기능]: MissionGenerator가 기획서의 통제된 조합 풀 안에서만 미션을 생성하는지 검증합니다.
    /// </summary>
    public class MissionGeneratorTests
    {
        #region 테스트 환경
        private Random.State m_previousRandomState;

        /// <summary>
        /// [기능]: 각 테스트가 동일한 난수 상태에서 독립적으로 시작하도록 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 전역 Unity Random 상태 오염을 방지합니다.
        /// </summary>
        [SetUp]
        public void SetUp()
        {
            m_previousRandomState = Random.state;
            Random.InitState(20260714);
        }

        /// <summary>
        /// [기능]: 테스트가 사용한 Unity Random 상태를 원래 값으로 복원합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 다른 테스트와 런타임 난수에 영향을 주지 않도록 정리합니다.
        /// </summary>
        [TearDown]
        public void TearDown()
        {
            Random.state = m_previousRandomState;
        }
        #endregion

        #region 생성 및 분배 테스트
        [Test]
        public void GenerateAndDistribute_AlwaysReturnsValidCombinations()
        {
            // 1. 유효한 조합 풀 (기획서 기준)
            var validCombinations = new List<(EMissionPlace, EMissionTarget, EMissionBehavior)>
            {
                (EMissionPlace.Anywhere, EMissionTarget.Anyone, EMissionBehavior.Kick),
                (EMissionPlace.Anywhere, EMissionTarget.Anyone, EMissionBehavior.Jump),
                (EMissionPlace.Anywhere, EMissionTarget.Anyone, EMissionBehavior.Put)
            };

            int playerCount = 4;
            List<int> players = new List<int> { 1, 2, 3, 4 };

            // 2. 100번 반복 테스트하여 랜덤성 검증
            for (int i = 0; i < 100; i++)
            {
                var distribution = MissionGenerator.GenerateAndDistribute(playerCount, players);
                
                Assert.IsNotNull(distribution, "분배 결과가 null입니다.");

                // 생성된 전체 조각 수집 (중복 제거)
                var allPieces = new HashSet<MissionComponentDTO>();
                foreach (var pieces in distribution.Values)
                {
                    foreach(var p in pieces)
                    {
                        allPieces.Add(p);
                    }
                }

                // 각 카테고리 요소 추출 (없으면 None)
                var place = allPieces.FirstOrDefault(p => p.Place != EMissionPlace.None).Place;
                var target = allPieces.FirstOrDefault(p => p.Target != EMissionTarget.None).Target;
                var behavior = allPieces.FirstOrDefault(p => p.Behavior != EMissionBehavior.None).Behavior;

                // 3. 생성된 조합이 허용된 풀 안에 존재하는지 검증
                bool isValid = validCombinations.Contains((place, target, behavior));
                Assert.IsTrue(isValid, $"[실패] 허용되지 않은 미션 조합이 발생했습니다! 장소: {place}, 대상: {target}, 행동: {behavior}");

                // 4. 플레이어 정보 결손 방지 (무결성 검증)
                foreach (var pId in players)
                {
                    Assert.Greater(distribution[pId].Count, 0, $"[실패] 플레이어 {pId}가 아무런 미션 정보도 받지 못했습니다.");
                }
            }
        }

        /// <summary>
        /// [기능]: 플레이어 정보가 유효하지 않을 때 미션 생성을 거부하는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 0명, null, 빈 목록 입력 경계 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void GenerateAndDistribute_InvalidPlayers_ReturnsNull()
        {
            NUnit.Framework.Assert.IsNull(MissionGenerator.GenerateAndDistribute(0, new List<int>()));
            NUnit.Framework.Assert.IsNull(MissionGenerator.GenerateAndDistribute(1, null));
            NUnit.Framework.Assert.IsNull(MissionGenerator.GenerateAndDistribute(1, new List<int>()));
        }

        /// <summary>
        /// [기능]: 전달된 인원 수가 실제 목록보다 커도 목록 범위 안에서 안전하게 분배되는지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 플레이어 수 불일치 경계 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void GenerateAndDistribute_PlayerCountExceedsList_UsesActualPlayers()
        {
            var players = new List<int> { 10, 20 };

            Dictionary<int, List<MissionComponentDTO>> result = MissionGenerator.GenerateAndDistribute(4, players);

            NUnit.Framework.Assert.IsNotNull(result);
            NUnit.Framework.Assert.AreEqual(2, result.Count);
            NUnit.Framework.Assert.IsTrue(result.ContainsKey(10));
            NUnit.Framework.Assert.IsTrue(result.ContainsKey(20));
            NUnit.Framework.Assert.Greater(result[10].Count, 0);
            NUnit.Framework.Assert.Greater(result[20].Count, 0);
        }

        /// <summary>
        /// [기능]: 시간 제약이 생성될 경우 90~180초 범위의 10초 단위 값인지 검증합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 시간 단서 데이터 범위 테스트를 추가했습니다.
        /// </summary>
        [Test]
        public void GenerateAndDistribute_TimeConstraint_UsesSupportedRange()
        {
            var players = new List<int> { 1, 2, 3, 4 };

            for (int iteration = 0; iteration < 100; iteration++)
            {
                Dictionary<int, List<MissionComponentDTO>> distribution = MissionGenerator.GenerateAndDistribute(players.Count, players);
                foreach (List<MissionComponentDTO> pieces in distribution.Values)
                {
                    for (int i = 0; i < pieces.Count; i++)
                    {
                        MissionComponentDTO piece = pieces[i];
                        if (piece.Constraint != EMissionConstraint.Time)
                        {
                            continue;
                        }

                        int seconds = int.Parse(piece.DetailData.ToString());
                        NUnit.Framework.Assert.GreaterOrEqual(seconds, 90);
                        NUnit.Framework.Assert.LessOrEqual(seconds, 180);
                        NUnit.Framework.Assert.AreEqual(0, seconds % 10);
                    }
                }
            }
        }
        #endregion
    }
}

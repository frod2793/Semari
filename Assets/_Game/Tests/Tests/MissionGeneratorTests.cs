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
        [Test]
        public void GenerateAndDistribute_AlwaysReturnsValidCombinations()
        {
            // 1. 유효한 조합 풀 (기획서 기준)
            var validCombinations = new List<(EMissionPlace, EMissionTarget, EMissionBehavior)>
            {
                (EMissionPlace.Top, EMissionTarget.Object, EMissionBehavior.Kick),
                (EMissionPlace.Top, EMissionTarget.Object, EMissionBehavior.Put),
                (EMissionPlace.Top, EMissionTarget.Player, EMissionBehavior.Kick),
                (EMissionPlace.Top, EMissionTarget.Player, EMissionBehavior.Gaze),
                (EMissionPlace.Top, EMissionTarget.Anyone, EMissionBehavior.Kick)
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
    }
}

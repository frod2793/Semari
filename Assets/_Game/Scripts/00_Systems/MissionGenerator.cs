using System.Collections.Generic;
using UnityEngine;
using GW_Devpirot.Data;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 미션 조합 생성 및 플레이어별 정보 분배 알고리즘을 담당하는 순수 C# 클래스입니다.
    /// [설명]: MonoBehaviour를 상속받지 않으며, 서버에서만 호출되어 결과를 반환합니다.
    /// </summary>
    public static class MissionGenerator
    {
        #region 조합 데이터 구조
        private struct MissionSet
        {
            public EMissionPlace Place;
            public EMissionTarget Target;
            public EMissionBehavior Behavior;

            public MissionSet(EMissionPlace p, EMissionTarget t, EMissionBehavior b)
            {
                Place = p;
                Target = t;
                Behavior = b;
            }
        }

        /// <summary>
        /// [설명]: 기획서에 명시된 허용 가능한 (장소, 대상, 행동) 조합 풀입니다.
        /// </summary>
        private static readonly List<MissionSet> m_combinationPool = new List<MissionSet>
        {
            new MissionSet(EMissionPlace.Top, EMissionTarget.Object, EMissionBehavior.Kick),
            new MissionSet(EMissionPlace.Top, EMissionTarget.Object, EMissionBehavior.Put),
            new MissionSet(EMissionPlace.Top, EMissionTarget.Player, EMissionBehavior.Kick),
            new MissionSet(EMissionPlace.Top, EMissionTarget.Player, EMissionBehavior.Gaze),
            new MissionSet(EMissionPlace.Top, EMissionTarget.Anyone, EMissionBehavior.Kick)
            // ... 추후 기획 확정에 따라 추가 가능
        };
        #endregion

        #region 퍼블릭 메서드 (API)
        /// <summary>
        /// [기능]: 새로운 미션을 생성하고 플레이어 수에 맞춰 분배된 DTO 맵을 반환합니다.
        /// </summary>
        /// <param name="playerCount">현재 세션의 유효 플레이어 수</param>
        /// <param name="allPlayers">플레이어 식별자 리스트 (예: PlayerRef)</param>
        public static Dictionary<int, List<MissionComponentDTO>> GenerateAndDistribute(int playerCount, List<int> allPlayers)
        {
            if (playerCount <= 0) return null;

            // 1. 미션 조합 및 제약 조건 결정
            var selectedSet = m_combinationPool[Random.Range(0, m_combinationPool.Count)];
            var selectedConstraint = (EMissionConstraint)Random.Range(0, System.Enum.GetValues(typeof(EMissionConstraint)).Length);

            // 2. DTO 조각 생성 (None 제외)
            List<MissionComponentDTO> missionPieces = new List<MissionComponentDTO>();
            
            missionPieces.Add(new MissionComponentDTO { Place = selectedSet.Place, DetailData = GetDetailForPlace(selectedSet.Place) });
            missionPieces.Add(new MissionComponentDTO { Target = selectedSet.Target, DetailData = GetDetailForTarget(selectedSet.Target) });
            missionPieces.Add(new MissionComponentDTO { Behavior = selectedSet.Behavior });

            if (selectedConstraint != EMissionConstraint.None)
            {
                missionPieces.Add(new MissionComponentDTO { Constraint = selectedConstraint, DetailData = GetDetailForConstraint(selectedConstraint) });
            }

            // 3. 분배 (무결성 보장 알고리즘)
            var distribution = new Dictionary<int, List<MissionComponentDTO>>();
            foreach (var pId in allPlayers)
            {
                distribution[pId] = new List<MissionComponentDTO>();
            }

            // 3-1. 모든 조각이 적어도 한 번은 분배되도록 셔플 후 순차 배정
            Shuffle(missionPieces);
            for (int i = 0; i < missionPieces.Count; i++)
            {
                int targetPlayerIdx = i % playerCount;
                distribution[allPlayers[targetPlayerIdx]].Add(missionPieces[i]);
            }

            // 3-2. 아무 정보도 못 받은 플레이어에게 무작위 정보 하나 복사 지급 (중복 허용)
            foreach (var pId in allPlayers)
            {
                if (distribution[pId].Count == 0)
                {
                    int randIdx = Random.Range(0, missionPieces.Count);
                    distribution[pId].Add(missionPieces[randIdx]);
                }
            }

            return distribution;
        }
        #endregion

        #region 상세 데이터 결정 로직 (가상 구현)
        private static string GetDetailForPlace(EMissionPlace place)
        {
            return place switch
            {
                EMissionPlace.Top => "상자", // 실제로는 맵 데이터에서 가져와야 함
                EMissionPlace.From => "A 구역",
                _ => ""
            };
        }

        private static string GetDetailForTarget(EMissionTarget target)
        {
            return target switch
            {
                EMissionTarget.Object => "빨간 공",
                EMissionTarget.Player => "Player_2", // 실제 닉네임
                _ => ""
            };
        }

        private static string GetDetailForConstraint(EMissionConstraint constraint)
        {
            return constraint switch
            {
                EMissionConstraint.Time => (Random.Range(2, 6) * 10).ToString(), // 20~50초
                EMissionConstraint.Except => "Player_3",
                _ => ""
            };
        }
        #endregion

        #region 최적화 헬퍼
        /// <summary>
        /// [설명]: Fisher-Yates 셔플 알고리즘 (GC 방지용)
        /// </summary>
        private static void Shuffle<T>(List<T> list)
        {
            int n = list.Count;
            while (n > 1)
            {
                n--;
                int k = Random.Range(0, n + 1);
                T value = list[k];
                list[k] = list[n];
                list[n] = value;
            }
        }
        #endregion
    }
}

using System.Collections.Generic;
using System.Globalization;
using GW_Devpirot.Data;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 현재 미션 조각을 해석하고 서버가 검증한 행동의 완료 가능 여부를 계산합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class MissionProgressLogic
    {
        #region 프로퍼티
        public EMissionBehavior ExpectedBehavior { get; private set; }
        public float TimeConstraintSeconds { get; private set; }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 미션 조각에서 행동과 시간 제약을 추출하여 판정 상태를 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: NetworkBehaviour에서 미션 판정 규칙을 순수 C# 로직으로 분리했습니다.
        /// </summary>
        /// <param name="missionPieces">현재 미션의 전체 조각입니다.</param>
        public void Configure(IReadOnlyList<MissionComponentDTO> missionPieces)
        {
            ExpectedBehavior = EMissionBehavior.None;
            TimeConstraintSeconds = 0.0f;

            if (missionPieces == null)
            {
                return;
            }

            for (int i = 0; i < missionPieces.Count; i++)
            {
                MissionComponentDTO piece = missionPieces[i];
                if (piece.Behavior != EMissionBehavior.None)
                {
                    ExpectedBehavior = piece.Behavior;
                }

                if (piece.Constraint == EMissionConstraint.Time)
                {
                    float.TryParse(
                        piece.DetailData.ToString(),
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out float parsedSeconds);
                    TimeConstraintSeconds = parsedSeconds < 0.0f ? 0.0f : parsedSeconds;
                }
            }
        }

        /// <summary>
        /// [기능]: 행동 종류와 경과 시간이 현재 미션의 완료 조건을 충족하는지 반환합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 행동 일치와 시간 제약을 하나의 무상태 판정으로 통합했습니다.
        /// </summary>
        /// <param name="behavior">서버가 검증한 행동입니다.</param>
        /// <param name="elapsedSeconds">미션 생성 후 경과한 서버 시뮬레이션 시간입니다.</param>
        /// <returns>모든 완료 조건을 충족하면 true를 반환합니다.</returns>
        public bool CanComplete(EMissionBehavior behavior, float elapsedSeconds)
        {
            return ExpectedBehavior != EMissionBehavior.None
                && behavior == ExpectedBehavior
                && elapsedSeconds >= TimeConstraintSeconds;
        }
        #endregion
    }
}

using System;

namespace GW_Devpirot.Models
{
    #region 데이터 모델 (DTO)
    /// <summary>
    /// [기능]: 게임 세션의 진행 상태(거리, 목표치)를 관리하는 데이터 전송 객체입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [Serializable]
    public class MatchDataDTO
    {
        public float CurrentDistance = 0f;
        public float TargetDistance = 100f;
        public bool IsGameFinished = false;

        /// <summary>
        /// [기능]: 진행률을 0~1 사이의 값으로 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public float Progress => Math.Clamp(CurrentDistance / TargetDistance, 0f, 1f);
    }
    #endregion
}

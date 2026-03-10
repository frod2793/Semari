namespace GW_Devpirot.Managers
{
    /// <summary>
    /// [설명]: 게임의 전반적인 진행 상태를 정의하는 열거형입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public enum GameState
    {
        /// <summary> [설명]: 게임 시작 전 대기 상태 </summary>
        Waiting = 0,
        
        /// <summary> [설명]: 인게임 플레이 진행 중 상태 </summary>
        Playing = 1,
        
        /// <summary> [설명]: 게임 종료 및 결과 처리 상태 </summary>
        Ending = 2
    }
}

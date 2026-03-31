using System;

#region 뷰모델
/// <summary>
/// [설명]: 게임 진행도를 관리하고 UI에 알리는 뷰모델입니다.
/// </summary>
public class ProgressViewModel
{
    #region 내부 필드
    private readonly MatchDataDTO m_matchData;
    #endregion

    #region 프로퍼티
    public event Action<float> OnProgressChanged;
    public event Action OnGoalReached;
    #endregion

    public ProgressViewModel(MatchDataDTO matchData)
    {
        m_matchData = matchData;
    }

    #region 핵심 로직
    /// <summary>
    /// [설명]: 매 프레임 거리를 업데이트하고 이벤트를 발생시킵니다.
    /// </summary>
    public void UpdateProgress(float deltaTime, float speed)
    {
        if (m_matchData == null || m_matchData.IsGameFinished) return;

        m_matchData.CurrentDistance += deltaTime * speed;
        OnProgressChanged?.Invoke(m_matchData.Progress);

        if (m_matchData.CurrentDistance >= m_matchData.TargetDistance)
        {
            m_matchData.IsGameFinished = true;
            OnGoalReached?.Invoke();
        }
    }
    #endregion
}
#endregion

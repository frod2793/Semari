using System;
using GW_Devpirot.Models;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 게임 진행도를 관리하고 UI에 알리는 뷰모델입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class ProgressViewModel
    {
        #region 내부 필드 (Private Fields)
        private readonly MatchDataDTO m_matchData;
        #endregion

        #region 프로퍼티 (Properties)
        public event Action<float> OnProgressChanged;
        public event Action OnGoalReached;
        #endregion

        #region 초기화 (Initialization)
        /// <summary>
        /// [기능]: 진행도 관리를 위한 DTO 객체를 주입받아 생성자를 초기화합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 초기 구현 및 주석 표준화
        /// </summary>
        public ProgressViewModel(MatchDataDTO matchData)
        {
            m_matchData = matchData;
        }
        #endregion

        #region 핵심 로직 (Core Logic)
        /// <summary>
        /// [기능]: 매 프레임 거리를 업데이트하고 이벤트를 발생시킵니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중괄호 생략 금지 규칙 적용 및 널 체크 보완
        /// </summary>
        public void UpdateProgress(float deltaTime, float speed)
        {
            if (m_matchData == null || m_matchData.IsGameFinished)
            {
                return;
            }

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
}

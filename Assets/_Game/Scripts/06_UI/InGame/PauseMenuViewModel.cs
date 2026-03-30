using System;
using System.Collections.Generic;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 일시 정지 메뉴의 상태, 플레이어 리스트 및 이벤트를 뷰에 전달하는 뷰모델입니다.
    /// [작성자]: 윤승종 (Updated by Gemini)
    /// </summary>
    public class PauseMenuViewModel : IDisposable
    {
        #region 내부 필드
        private readonly PauseMenuLogic m_logic;
        #endregion

        #region 이벤트
        public event Action<bool> OnPauseStateChanged;
        public event Action OnPlayerListUpdated;
        #endregion

        #region 프로퍼티
        public bool IsPaused => m_logic.IsPaused;
        public IReadOnlyList<InGamePlayerInfo> PlayerList => m_logic.PlayerList;
        #endregion

        #region 생성자
        public PauseMenuViewModel(PauseMenuLogic logic)
        {
            m_logic = logic;
            m_logic.OnPauseStateChanged += HandlePauseStateChanged;
            m_logic.OnPlayerListUpdated += HandlePlayerListUpdated;
        }
        #endregion

        #region 공개 메서드
        public void Resume() => m_logic.Resume();
        public void SetPause(bool pause) => m_logic.SetPause(pause);
        public void TogglePause() => m_logic.SetPause(!m_logic.IsPaused);
        public void QuitGame() => m_logic.QuitGame();
        
        public void RefreshPlayerList() => m_logic.RefreshPlayerList();
        #endregion

        #region 내부 로직
        private void HandlePauseStateChanged(bool pause)
        {
            OnPauseStateChanged?.Invoke(pause);
        }

        private void HandlePlayerListUpdated()
        {
            OnPlayerListUpdated?.Invoke();
        }
        #endregion

        #region 인터페이스 구현
        public void Dispose()
        {
            if (m_logic != null)
            {
                m_logic.OnPauseStateChanged -= HandlePauseStateChanged;
                m_logic.OnPlayerListUpdated -= HandlePlayerListUpdated;
                m_logic.Dispose(); // Logic도 함께 정리
            }
        }
        #endregion
    }
}

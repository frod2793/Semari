using System;
using UnityEngine;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 네트워크 연결 중 시각적 대기 상태(로딩)를 관리하는 순수 C# 뷰모델 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class LoadingPanelViewModel
    {
        #region 이벤트
        public event Action<string, bool> OnLoadingStateChanged;
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 로딩 화면을 특정 메시지와 함께 표시하도록 요청합니다.
        /// </summary>
        public void Show(string message)
        {
            OnLoadingStateChanged?.Invoke(message, true);
        }

        /// <summary>
        /// [기능]: 로딩 화면을 숨깁니다.
        /// </summary>
        public void Hide()
        {
            OnLoadingStateChanged?.Invoke(string.Empty, false);
        }
        #endregion
    }
}

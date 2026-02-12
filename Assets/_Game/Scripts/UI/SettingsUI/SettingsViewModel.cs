using System;
using UnityEngine;

namespace GW_Devpirot.UI 
{
    /// <summary>
    /// 설정 뷰 모델 클래스
    /// [작성자]: 윤승종
    /// </summary>
    public class SettingsViewModel
    {
        #region 내부 필드 (Private Fields)
        private readonly SettingsLogic m_logic;
        private float m_sensitivity;
        private bool m_isPanelOpen;
        #endregion

        #region 공개 이벤트 (Public Events)
        /// <summary>
        /// 마우스 감도 변경 이벤트
        /// [작성자]: 윤승종
        /// [기능]: 마우스 감도가 변경되었을 때 발생하는 이벤트
        /// </summary>
        public event Action<float> OnSensitivityChanged;
        
        /// <summary>
        /// 패널 상태 변경 이벤트
        /// [작성자]: 윤승종
        /// [기능]: 패널 상태가 변경되었을 때 발생하는 이벤트
        /// </summary>
        public event Action<bool> OnPanelStateChanged;
        #endregion

        #region 공개 속성 (Public Properties)
        /// <summary>
        /// 마우스 감도
        /// [작성자]: 윤승종
        /// [기능]: 현재 마우스 감도 값을 반환
        /// </summary>
        public float Sensitivity => m_sensitivity;
        
        /// <summary>
        /// 패널 열림 상태
        /// [작성자]: 윤승종
        /// [기능]: 패널이 열려 있는지 여부를 반환
        /// </summary>
        public bool IsPanelOpen => m_isPanelOpen;
        #endregion

        #region 생성자 (Constructor)
        /// <summary>
        /// 설정 뷰 모델 생성자
        /// [작성자]: 윤승종
        /// [기능]: 뷰 모델을 초기화하고 로직과 연결
        /// </summary>
        /// <param name="logic">설정 로직</param>
        public SettingsViewModel(SettingsLogic logic)
        {
            m_logic = logic;
            m_sensitivity = m_logic.Sensitivity;

            m_logic.OnSensitivityChanged += HandleSensitivityChanged;
            m_logic.OnPanelStateChanged += HandlePanelStateChanged;
        }
        #endregion

        #region 이벤트 핸들러 (Event Handlers)
        /// <summary>
        /// 마우스 감도 변경 핸들러
        /// [작성자]: 윤승종
        /// [기능]: 마우스 감도가 변경되었을 때 호출되는 핸들러
        /// </summary>
        /// <param name="value">변경된 감도 값</param>
        private void HandleSensitivityChanged(float value)
        {
            m_sensitivity = value;
            OnSensitivityChanged?.Invoke(value);
        }

        /// <summary>
        /// 패널 상태 변경 핸들러
        /// [작성자]: 윤승종
        /// [기능]: 패널 상태가 변경되었을 때 호출되는 핸들러
        /// </summary>
        /// <param name="isOpen">패널 열림 상태</param>
        private void HandlePanelStateChanged(bool isOpen)
        {
            m_isPanelOpen = isOpen;
            OnPanelStateChanged?.Invoke(isOpen);
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// 마우스 감도 설정
        /// [작성자]: 윤승종
        /// [기능]: 마우스 감도를 설정
        /// </summary>
        /// <param name="value">설정할 감도 값</param>
        public void SetSensitivity(float value)
        {
            m_logic.SetSensitivity(value);
        }

        /// <summary>
        /// 패널 열기
        /// [작성자]: 윤승종
        /// [기능]: 설정 패널을 열기
        /// </summary>
        public void OpenPanel()
        {
            m_logic.OpenPanel();
        }

        /// <summary>
        /// 패널 닫기
        /// [작성자]: 윤승종
        /// [기능]: 설정 패널을 닫음
        /// </summary>
        public void ClosePanel()
        {
            m_logic.ClosePanel();
        }

        /// <summary>
        /// 리소스 해제
        /// [작성자]: 윤승종
        /// [기능]: 사용된 리소스를 해제
        /// </summary>
        public void Dispose()
        {
            m_logic.OnSensitivityChanged -= HandleSensitivityChanged;
            m_logic.OnPanelStateChanged -= HandlePanelStateChanged;
        }
        #endregion
    }
}
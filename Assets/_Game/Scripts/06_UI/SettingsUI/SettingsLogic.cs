using GW_Devpirot.Systems; 

namespace GW_Devpirot.UI  
{    
    /// <summary>
    /// 설정 로직 처리 클래스
    /// [작성자]: 윤승종
    /// </summary>
    public class SettingsLogic     
    {        
        #region 내부 필드 (Private Fields)        
        private readonly GameSettingsManager m_settingsManager;        
        private float m_currentSensitivity;        
        #endregion         
      
        #region 초기화 (Initialization)        
        /// <summary>
        /// SettingsLogic 초기화
        /// [작성자]: 윤승종
        /// [기능]: GameSettingsManager를 받아서 내부 필드 초기화
        /// </summary>
        /// <param name="settingsManager">게임 설정 관리자</param>
        public SettingsLogic(GameSettingsManager settingsManager)        
        {            
            m_settingsManager = settingsManager;            
            m_currentSensitivity = m_settingsManager.MouseSensitivity;        
        }        
        #endregion         
      
        #region 공개 메서드 (Public Methods)        
        /// <summary>
        /// 마우스 감도 변경 이벤트
        /// [작성자]: 윤승종
        /// [기능]: 마우스 감도가 변경되었을 때 호출되는 이벤트
        /// </summary>
        public event System.Action<float> OnSensitivityChanged;        
        
        /// <summary>
        /// 설정 패널 상태 변경 이벤트
        /// [작성자]: 윤승종
        /// [기능]: 설정 패널이 열렸거나 닫혔을 때 호출되는 이벤트
        /// </summary>
        public event System.Action<bool> OnPanelStateChanged;        
        
        /// <summary>
        /// 현재 마우스 감도 값
        /// [작성자]: 윤승종
        /// [기능]: 현재 설정된 마우스 감도 값을 반환
        /// </summary>
        public float Sensitivity => m_currentSensitivity;         
        
        /// <summary>
        /// 마우스 감도 설정
        /// [작성자]: 윤승종
        /// [기능]: 마우스 감도를 설정하고 변경 이벤트를 발생시킴
        /// [파라미터]: value - 설정할 마우스 감도 값
        /// </summary>
        /// <param name="value">설정할 마우스 감도</param>
        public void SetSensitivity(float value)        
        {            
            m_currentSensitivity = value;            
            m_settingsManager.MouseSensitivity = value;            
            OnSensitivityChanged?.Invoke(value);        
        }         
        
        /// <summary>
        /// 설정 패널 열기
        /// [작성자]: 윤승종
        /// [기능]: 설정 패널을 열고 상태 변경 이벤트를 발생시킴
        /// </summary>
        public void OpenPanel()        
        {            
            OnPanelStateChanged?.Invoke(true);        
        }         
        
        /// <summary>
        /// 설정 패널 닫기
        /// [작성자]: 윤승종
        /// [기능]: 설정 패널을 닫고 상태 변경 이벤트를 발생시킴
        /// </summary>
        public void ClosePanel()        
        {            
            OnPanelStateChanged?.Invoke(false);        
        }        
        #endregion     
    } 
}
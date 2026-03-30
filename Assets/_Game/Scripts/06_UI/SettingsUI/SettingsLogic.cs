using GW_Devpirot.Systems; 
using UnityEngine;
using UnityEngine.InputSystem;
using System;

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
        }        
        #endregion         
      
        #region 공개 이벤트
        public event Action<float> OnSensitivityChanged;
        public event Action<float, float, float> OnAudioSettingsChanged;
        public event Action<int, int, bool> OnGraphicsSettingsChanged;
        public event Action<bool> OnPanelStateChanged;
        #endregion

        #region 프로퍼티
        public float Sensitivity => m_settingsManager.MouseSensitivity;
        public AudioSettingsDTO Audio => m_settingsManager.Audio;
        public GraphicsSettingsDTO Graphics => m_settingsManager.Graphics;
        #endregion

        #region 공개 메서드 (Public Methods)        
        public void SetSensitivity(float value)        
        {            
            m_settingsManager.MouseSensitivity = value;
            m_settingsManager.SaveSettings();
            OnSensitivityChanged?.Invoke(value);        
        }         

        public void SetAudioVolume(float master, float bgm, float sfx)
        {
            var audio = m_settingsManager.Audio;
            audio.MasterVolume = master;
            audio.BGMVolume = bgm;
            audio.SFXVolume = sfx;
            
            // 실제 볼륨 적용 로직 (AudioMixer 등) - 여기서는 데이터만 갱신
            m_settingsManager.SaveSettings();
            OnAudioSettingsChanged?.Invoke(master, bgm, sfx);
        }

        public void SetGraphics(int resIndex, int qualityIndex, bool isFull)
        {
            var graphics = m_settingsManager.Graphics;
            graphics.ResolutionIndex = resIndex;
            graphics.QualityIndex = qualityIndex;
            graphics.IsFullScreen = isFull;

            // 실제 그래픽 적용
            QualitySettings.SetQualityLevel(qualityIndex);
            Screen.fullScreen = isFull;
            
            m_settingsManager.SaveSettings();
            OnGraphicsSettingsChanged?.Invoke(resIndex, qualityIndex, isFull);
        }

        public void OpenPanel()        
        {            
            OnPanelStateChanged?.Invoke(true);        
        }         
        
        public void ClosePanel()        
        {            
            m_settingsManager.SaveSettings();
            OnPanelStateChanged?.Invoke(false);        
        }

        /// <summary>
        /// [기능]: 특정 액션의 키 바인딩을 변경합니다.
        /// </summary>
        public void RebindAction(InputAction action, int bindingIndex, Action onComplete)
        {
            action.Disable();
            
            var operation = action.PerformInteractiveRebinding(bindingIndex)
                .WithControlsExcluding("Mouse")
                .OnMatchWaitForAnother(0.1f)
                .OnComplete(op => 
                {
                    op.Dispose();
                    action.Enable();
                    UpdateInputBindings(action);
                    onComplete?.Invoke();
                })
                .Start();
        }

        private void UpdateInputBindings(InputAction action)
        {
            var bindings = m_settingsManager.SettingsData.InputBindings;
            var binding = bindings.Find(b => b.ActionName == action.name);
            
            if (binding == null)
            {
                binding = new InputBindingDTO { ActionName = action.name };
                bindings.Add(binding);
            }
            
            binding.BindingPath = action.bindings[0].effectivePath;
            m_settingsManager.SaveSettings();
        }
        #endregion     
    } 
}
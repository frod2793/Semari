using System;
using UnityEngine;
using UnityEngine.InputSystem;
using GW_Devpirot.Systems;

namespace GW_Devpirot.UI 
{
    /// <summary>
    /// 설정 뷰 모델 클래스
    /// [작성자]: 윤승종
    /// </summary>
    public class SettingsViewModel : IDisposable
    {
        #region 내부 필드 (Private Fields)
        private readonly SettingsLogic m_logic;
        private float m_sensitivity;
        private bool m_isPanelOpen;
        #endregion

        #region 공개 이벤트 (Public Events)
        public event Action<float> OnSensitivityChanged;
        public event Action<float, float, float> OnAudioSettingsChanged;
        public event Action<int, int, bool> OnGraphicsSettingsChanged;
        public event Action<bool> OnPanelStateChanged;
        #endregion

        #region 공개 속성 (Public Properties)
        public float Sensitivity => m_sensitivity;
        public AudioSettingsDTO Audio => m_logic.Audio;
        public GraphicsSettingsDTO Graphics => m_logic.Graphics;
        public bool IsPanelOpen => m_isPanelOpen;
        #endregion

        #region 생성자 (Constructor)
        public SettingsViewModel(SettingsLogic logic)
        {
            m_logic = logic;
            m_sensitivity = m_logic.Sensitivity;

            m_logic.OnSensitivityChanged += HandleSensitivityChanged;
            m_logic.OnAudioSettingsChanged += HandleAudioSettingsChanged;
            m_logic.OnGraphicsSettingsChanged += HandleGraphicsSettingsChanged;
            m_logic.OnPanelStateChanged += HandlePanelStateChanged;
        }
        #endregion

        #region 이벤트 핸들러 (Event Handlers)
        private void HandleSensitivityChanged(float value)
        {
            m_sensitivity = value;
            OnSensitivityChanged?.Invoke(value);
        }

        private void HandleAudioSettingsChanged(float master, float bgm, float sfx)
        {
            OnAudioSettingsChanged?.Invoke(master, bgm, sfx);
        }

        private void HandleGraphicsSettingsChanged(int res, int quality, bool full)
        {
            OnGraphicsSettingsChanged?.Invoke(res, quality, full);
        }

        private void HandlePanelStateChanged(bool isOpen)
        {
            m_isPanelOpen = isOpen;
            OnPanelStateChanged?.Invoke(isOpen);
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        public void SetSensitivity(float value)
        {
            m_logic.SetSensitivity(value);
        }

        public void SetAudioVolume(float master, float bgm, float sfx)
        {
            m_logic.SetAudioVolume(master, bgm, sfx);
        }

        public void SetGraphics(int res, int quality, bool full)
        {
            m_logic.SetGraphics(res, quality, full);
        }

        public void StartRebinding(InputAction action, int bindingIndex, Action onComplete)
        {
            m_logic.RebindAction(action, bindingIndex, onComplete);
        }

        public void OpenPanel()
        {
            m_logic.OpenPanel();
        }

        public void ClosePanel()
        {
            m_logic.ClosePanel();
        }

        public void Dispose()
        {
            m_logic.OnSensitivityChanged -= HandleSensitivityChanged;
            m_logic.OnAudioSettingsChanged -= HandleAudioSettingsChanged;
            m_logic.OnGraphicsSettingsChanged -= HandleGraphicsSettingsChanged;
            m_logic.OnPanelStateChanged -= HandlePanelStateChanged;
        }
        #endregion
    }
}
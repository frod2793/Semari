using System;
using System.Collections.Generic;
using GW_Devpirot.Systems;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 환경설정 비즈니스 로직(해상도 목록 필터링, 감도/오디오/그래픽 변경, 키 바인딩)을 처리하는 로직 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class SettingsLogic
    {
        #region 내부 필드
        private readonly GameSettingsManager m_settingsManager;
        private readonly List<SettingsDisplayPolicy.ResolutionItem> m_resolutions = new List<SettingsDisplayPolicy.ResolutionItem>();
        #endregion

        #region 초기화
        /// <summary>
        /// [기능]: GameSettingsManager를 전달받고 지원 해상도 목록을 필터링 및 정렬하여 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public SettingsLogic(GameSettingsManager settingsManager)
        {
            m_settingsManager = settingsManager ?? throw new ArgumentNullException(nameof(settingsManager));
            InitializeResolutions();
        }

        /// <summary>
        /// [기능]: 현재 시스템의 원시 해상도 목록을 순수 정책에 따라 필터링하고 중복을 제거하여 목록을 구축합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void InitializeResolutions()
        {
            m_resolutions.Clear();
            var rawList = new List<SettingsDisplayPolicy.ResolutionItem>();

            foreach (var r in Screen.resolutions)
            {
                int refresh = (int)Math.Round(r.refreshRateRatio.value > 0 ? r.refreshRateRatio.value : 60.0);
                rawList.Add(new SettingsDisplayPolicy.ResolutionItem(r.width, r.height, refresh));
            }

            m_resolutions.AddRange(SettingsDisplayPolicy.FilterAndSortResolutions(rawList));
        }
        #endregion

        #region 공개 이벤트
        /// <summary>
        /// [기능]: 마우스 감도가 변경될 때 통지되는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action<float> OnSensitivityChanged;

        /// <summary>
        /// [기능]: 오디오 볼륨(마스터, BGM, SFX)이 변경될 때 통지되는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action<float, float, float> OnAudioSettingsChanged;

        /// <summary>
        /// [기능]: 그래픽 설정(해상도 인덱스, 품질 레벨, 전체화면 여부)이 변경될 때 통지되는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action<int, int, bool> OnGraphicsSettingsChanged;

        /// <summary>
        /// [기능]: 설정 패널의 열림/닫힘 가시성 상태가 변경될 때 통지되는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action<bool> OnPanelStateChanged;
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [기능]: 현재 저장된 마우스 감도 수치를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public float Sensitivity => m_settingsManager.MouseSensitivity;

        /// <summary>
        /// [기능]: 현재 저장된 오디오 설정 DTO를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public AudioSettingsDTO Audio => m_settingsManager.Audio;

        /// <summary>
        /// [기능]: 현재 저장된 그래픽 설정 DTO를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public GraphicsSettingsDTO Graphics => m_settingsManager.Graphics;

        /// <summary>
        /// [기능]: 필터링 및 중복 제거가 완료된 유효 해상도 목록을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public IReadOnlyList<SettingsDisplayPolicy.ResolutionItem> Resolutions => m_resolutions;
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 마우스 감도를 설정하고 디스크에 저장합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetSensitivity(float value)
        {
            m_settingsManager.MouseSensitivity = value;
            OnSensitivityChanged?.Invoke(m_settingsManager.MouseSensitivity);
        }

        /// <summary>
        /// [기능]: 오디오 볼륨(마스터, BGM, SFX)을 설정하고 저장합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetAudioVolume(float master, float bgm, float sfx)
        {
            m_settingsManager.SetAudioVolume(master, bgm, sfx);
            OnAudioSettingsChanged?.Invoke(m_settingsManager.Audio.MasterVolume, m_settingsManager.Audio.BGMVolume, m_settingsManager.Audio.SFXVolume);
        }

        /// <summary>
        /// [기능]: 선택된 해상도 인덱스, 품질 레벨, 전체화면 모드를 적용하고 저장합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetGraphics(int resIndex, int qualityIndex, bool isFull)
        {
            int width = 1920;
            int height = 1080;

            if (resIndex >= 0 && resIndex < m_resolutions.Count)
            {
                width = m_resolutions[resIndex].Width;
                height = m_resolutions[resIndex].Height;
            }

            m_settingsManager.SetGraphics(width, height, qualityIndex, isFull, resIndex);
            OnGraphicsSettingsChanged?.Invoke(resIndex, qualityIndex, isFull);
        }

        /// <summary>
        /// [기능]: 모든 설정을 기본값으로 초기화하고 UI 상태 변경 이벤트를 일괄 발행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ResetSettings()
        {
            m_settingsManager.ResetSettings();

            int matchedResIndex = SettingsDisplayPolicy.FindBestResolutionIndex(
                m_resolutions,
                m_settingsManager.Graphics.ResolutionWidth,
                m_settingsManager.Graphics.ResolutionHeight);

            OnSensitivityChanged?.Invoke(m_settingsManager.MouseSensitivity);
            OnAudioSettingsChanged?.Invoke(m_settingsManager.Audio.MasterVolume, m_settingsManager.Audio.BGMVolume, m_settingsManager.Audio.SFXVolume);
            OnGraphicsSettingsChanged?.Invoke(matchedResIndex, m_settingsManager.Graphics.QualityIndex, m_settingsManager.Graphics.IsFullScreen);
        }

        /// <summary>
        /// [기능]: 설정 패널 활성화 상태를 발행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OpenPanel()
        {
            OnPanelStateChanged?.Invoke(true);
        }

        /// <summary>
        /// [기능]: 설정 패널을 닫고 현재 변경사항 저장을 확정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ClosePanel()
        {
            m_settingsManager.SaveSettings();
            OnPanelStateChanged?.Invoke(false);
        }

        /// <summary>
        /// [기능]: 특정 액션의 키 바인딩을 대화형으로 재설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void RebindAction(InputAction action, int bindingIndex, Action onComplete)
        {
            if (action == null) return;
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

        /// <summary>
        /// [기능]: 재바인딩된 액션 경로를 DTO에 기록하고 저장합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateInputBindings(InputAction action)
        {
            var bindings = m_settingsManager.SettingsData.InputBindings;
            var binding = bindings.Find(b => b.ActionName == action.name);

            if (binding == null)
            {
                binding = new InputBindingDTO { ActionName = action.name };
                bindings.Add(binding);
            }

            binding.BindingPath = action.bindings.Count > 0 ? action.bindings[0].effectivePath : string.Empty;
            m_settingsManager.SaveSettings();
        }
        #endregion
    }
}
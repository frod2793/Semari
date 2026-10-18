using System;
using System.Collections.Generic;
using System.Linq;
using GW_Devpirot.Systems;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 설정 UI View와 비즈니스 Logic 사이의 데이터 바인딩 및 상태 알림을 중계하는 ViewModel 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class SettingsViewModel : IDisposable
    {
        #region 내부 필드
        private readonly SettingsLogic m_logic;
        private float m_sensitivity;
        private bool m_isPanelOpen;
        private readonly List<string> m_resolutionOptions = new List<string>();
        private readonly List<string> m_qualityOptions = new List<string>();
        #endregion

        #region 공개 이벤트
        /// <summary>
        /// [기능]: 감도 수치가 변경될 때 발행되는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action<float> OnSensitivityChanged;

        /// <summary>
        /// [기능]: 오디오 볼륨(마스터, BGM, SFX)이 변경될 때 발행되는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action<float, float, float> OnAudioSettingsChanged;

        /// <summary>
        /// [기능]: 그래픽 설정(해상도, 품질, 전체화면)이 변경될 때 발행되는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action<int, int, bool> OnGraphicsSettingsChanged;

        /// <summary>
        /// [기능]: 설정 패널의 가시성이 변경될 때 발행되는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action<bool> OnPanelStateChanged;
        #endregion

        #region 공개 속성
        /// <summary>
        /// [기능]: 현재 감도 수치를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public float Sensitivity => m_sensitivity;

        /// <summary>
        /// [기능]: 오디오 설정 DTO를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public AudioSettingsDTO Audio => m_logic.Audio;

        /// <summary>
        /// [기능]: 그래픽 설정 DTO를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public GraphicsSettingsDTO Graphics => m_logic.Graphics;

        /// <summary>
        /// [기능]: 현재 패널이 열려 있는지 여부를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsPanelOpen => m_isPanelOpen;

        /// <summary>
        /// [기능]: 지원 해상도 구조체 목록을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public IReadOnlyList<SettingsDisplayPolicy.ResolutionItem> Resolutions => m_logic.Resolutions;

        /// <summary>
        /// [기능]: 드롭다운에 표시할 해상도 문자열 목록을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public IReadOnlyList<string> ResolutionOptions => m_resolutionOptions;

        /// <summary>
        /// [기능]: 드롭다운에 표시할 그래픽 품질 프리셋 문자열 목록을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public IReadOnlyList<string> QualityOptions => m_qualityOptions;
        #endregion

        #region 생성자
        /// <summary>
        /// [기능]: Logic 인스턴스를 주입받고 이벤트 구독 및 드롭다운 옵션 문자열을 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public SettingsViewModel(SettingsLogic logic)
        {
            m_logic = logic ?? throw new ArgumentNullException(nameof(logic));
            m_sensitivity = m_logic.Sensitivity;

            // 해상도 옵션 문자열 초기화
            m_resolutionOptions.Clear();
            foreach (var res in m_logic.Resolutions)
            {
                m_resolutionOptions.Add(res.ToString());
            }

            // 품질 옵션 문자열 초기화 (기존 QualitySettings 반영)
            m_qualityOptions.Clear();
            if (QualitySettings.names != null && QualitySettings.names.Length > 0)
            {
                m_qualityOptions.AddRange(QualitySettings.names);
            }
            else
            {
                m_qualityOptions.AddRange(new[] { "Low", "Medium", "High", "Ultra" });
            }

            m_logic.OnSensitivityChanged += HandleSensitivityChanged;
            m_logic.OnAudioSettingsChanged += HandleAudioSettingsChanged;
            m_logic.OnGraphicsSettingsChanged += HandleGraphicsSettingsChanged;
            m_logic.OnPanelStateChanged += HandlePanelStateChanged;
        }
        #endregion

        #region 이벤트 핸들러
        /// <summary>
        /// [기능]: 감도 변경 이벤트를 수신하여 로컬 값을 갱신하고 View에 알립니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleSensitivityChanged(float value)
        {
            m_sensitivity = value;
            OnSensitivityChanged?.Invoke(value);
        }

        /// <summary>
        /// [기능]: 오디오 볼륨 변경 이벤트를 View에 전파합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleAudioSettingsChanged(float master, float bgm, float sfx)
        {
            OnAudioSettingsChanged?.Invoke(master, bgm, sfx);
        }

        /// <summary>
        /// [기능]: 그래픽 설정 변경 이벤트를 View에 전파합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleGraphicsSettingsChanged(int res, int quality, bool full)
        {
            OnGraphicsSettingsChanged?.Invoke(res, quality, full);
        }

        /// <summary>
        /// [기능]: 패널 가시성 상태 변경 이벤트를 수신하여 View에 전파합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandlePanelStateChanged(bool isOpen)
        {
            m_isPanelOpen = isOpen;
            OnPanelStateChanged?.Invoke(isOpen);
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 마우스 감도 수치를 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetSensitivity(float value)
        {
            m_logic.SetSensitivity(value);
        }

        /// <summary>
        /// [기능]: 마스터, BGM, SFX 볼륨을 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetAudioVolume(float master, float bgm, float sfx)
        {
            m_logic.SetAudioVolume(master, bgm, sfx);
        }

        /// <summary>
        /// [기능]: 해상도 인덱스, 품질 레벨, 전체화면 여부를 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetGraphics(int res, int quality, bool full)
        {
            m_logic.SetGraphics(res, quality, full);
        }

        /// <summary>
        /// [기능]: 모든 설정을 기본값으로 리셋합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ResetSettings()
        {
            m_logic.ResetSettings();
        }

        /// <summary>
        /// [기능]: 특정 키 바인딩 재설정을 시작합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void StartRebinding(InputAction action, int bindingIndex, Action onComplete)
        {
            m_logic.RebindAction(action, bindingIndex, onComplete);
        }

        /// <summary>
        /// [기능]: 설정 패널 열기를 요청합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OpenPanel()
        {
            m_logic.OpenPanel();
        }

        /// <summary>
        /// [기능]: 설정 패널 닫기를 요청합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ClosePanel()
        {
            m_logic.ClosePanel();
        }

        /// <summary>
        /// [기능]: 이벤트 구독을 해제하고 리소스를 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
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
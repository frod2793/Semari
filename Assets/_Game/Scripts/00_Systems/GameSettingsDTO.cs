using System;
using System.Collections.Generic;

namespace GW_Devpirot.Systems
{
    #region 데이터 모델 (DTO)
    /// <summary>
    /// [기능]: 마스터, BGM, SFX 볼륨 설정 데이터를 담는 엔진 비의존 순수 DTO 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [Serializable]
    public class AudioSettingsDTO
    {
        public float MasterVolume = 1.0f;
        public float BGMVolume = 0.8f;
        public float SFXVolume = 0.8f;

        /// <summary>
        /// [기능]: 기본 볼륨 설정값으로 AudioSettingsDTO를 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public AudioSettingsDTO() { }

        /// <summary>
        /// [기능]: 지정된 볼륨 수치로 AudioSettingsDTO를 초기화하고 유효 범위를 보정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public AudioSettingsDTO(float masterVolume, float bgmVolume, float sfxVolume)
        {
            MasterVolume = SanitizeVolume(masterVolume, 1.0f);
            BGMVolume = SanitizeVolume(bgmVolume, 0.8f);
            SFXVolume = SanitizeVolume(sfxVolume, 0.8f);
        }

        /// <summary>
        /// [기능]: 오디오 설정 값의 NaN/무한대 여부를 검사하고 0.0 ~ 1.0 사이로 정규화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Sanitize()
        {
            MasterVolume = SanitizeVolume(MasterVolume, 1.0f);
            BGMVolume = SanitizeVolume(BGMVolume, 0.8f);
            SFXVolume = SanitizeVolume(SFXVolume, 0.8f);
        }

        /// <summary>
        /// [기능]: 단일 볼륨 수치가 유효한 유한 실수인지 확인하고 0.0 ~ 1.0 범위로 클램프합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static float SanitizeVolume(float val, float defaultVal)
        {
            if (float.IsNaN(val) || float.IsInfinity(val))
            {
                return defaultVal;
            }
            return Math.Max(0.0f, Math.Min(1.0f, val));
        }
    }

    /// <summary>
    /// [기능]: 해상도(너비, 높이, 주사율), 그래픽 품질, 전체화면 모드 데이터를 담는 엔진 비의존 순수 DTO 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [Serializable]
    public class GraphicsSettingsDTO
    {
        public int ResolutionIndex = 0;
        public int ResolutionWidth = 1920;
        public int ResolutionHeight = 1080;
        public int RefreshRate = 60;
        public int QualityIndex = 2; // Default: High
        public bool IsFullScreen = true;
        public int FullScreenMode = 1; // 1: FullScreenWindow (Windows borderless 기본값. Unity FullScreenMode: ExclusiveFullScreen=0, FullScreenWindow=1, MaximizedWindow=2, Windowed=3)

        /// <summary>
        /// [기능]: 기본 그래픽 설정값으로 GraphicsSettingsDTO를 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public GraphicsSettingsDTO() { }

        /// <summary>
        /// [기능]: 그래픽 설정 값의 범위를 검증하고 손상되거나 비정상적인 값을 표준 기본값으로 복구합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Sanitize()
        {
            if (ResolutionWidth <= 0 || ResolutionHeight <= 0)
            {
                ResolutionWidth = 1920;
                ResolutionHeight = 1080;
            }

            if (RefreshRate <= 0)
            {
                RefreshRate = 60;
            }

            if (ResolutionIndex < 0)
            {
                ResolutionIndex = 0;
            }

            if (QualityIndex < 0)
            {
                QualityIndex = 0;
            }

            if (FullScreenMode < 0 || FullScreenMode > 3)
            {
                FullScreenMode = 1; // FullScreenWindow
            }
        }
    }

    /// <summary>
    /// [기능]: 액션 명칭과 바인딩 경로 데이터를 담는 순수 DTO 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [Serializable]
    public class InputBindingDTO
    {
        public string ActionName;
        public string BindingPath;

        /// <summary>
        /// [기능]: 빈 InputBindingDTO 인스턴스를 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public InputBindingDTO() { }
    }

    /// <summary>
    /// [기능]: 감도, 오디오, 그래픽, 키 바인딩 등 게임의 전체 환경설정 데이터를 통합 관리하는 엔진 비의존 순수 DTO 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    [Serializable]
    public class GameSettingsDTO
    {
        public float MouseSensitivity = 1.0f;
        public AudioSettingsDTO Audio = new AudioSettingsDTO();
        public GraphicsSettingsDTO Graphics = new GraphicsSettingsDTO();
        public List<InputBindingDTO> InputBindings = new List<InputBindingDTO>();

        /// <summary>
        /// [기능]: 기본 환경설정값으로 GameSettingsDTO를 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public GameSettingsDTO() { }

        /// <summary>
        /// [기능]: 감도 및 오디오/그래픽의 NaN, 무한대, null 참조를 복구하고 허용 범위로 정규화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Sanitize()
        {
            if (float.IsNaN(MouseSensitivity) || float.IsInfinity(MouseSensitivity) || MouseSensitivity < 0.1f || MouseSensitivity > 5.0f)
            {
                MouseSensitivity = (float.IsNaN(MouseSensitivity) || float.IsInfinity(MouseSensitivity) || MouseSensitivity <= 0f)
                    ? 1.0f
                    : Math.Max(0.1f, Math.Min(5.0f, MouseSensitivity));
            }

            if (Audio == null)
            {
                Audio = new AudioSettingsDTO();
            }
            else
            {
                Audio.Sanitize();
            }

            if (Graphics == null)
            {
                Graphics = new GraphicsSettingsDTO();
            }
            else
            {
                Graphics.Sanitize();
            }

            if (InputBindings == null)
            {
                InputBindings = new List<InputBindingDTO>();
            }
        }
    }
    #endregion
}

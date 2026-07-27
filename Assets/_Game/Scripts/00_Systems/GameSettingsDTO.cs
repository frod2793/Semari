using System;
using System.Collections.Generic;
using UnityEngine;

namespace GW_Devpirot.Systems
{
    #region 데이터 모델 (DTO)
    /// <summary>
    /// [설명]: 오디오 설정 데이터를 담는 DTO입니다.
    /// </summary>
    [Serializable]
    public class AudioSettingsDTO
    {
        public float MasterVolume = 1.0f;
        public float BGMVolume = 0.8f;
        public float SFXVolume = 0.8f;

        public AudioSettingsDTO() { }

        public AudioSettingsDTO(float masterVolume, float bgmVolume, float sfxVolume)
        {
            MasterVolume = masterVolume;
            BGMVolume = bgmVolume;
            SFXVolume = sfxVolume;
        }
    }

    /// <summary>
    /// [설명]: 그래픽 설정 데이터를 담는 DTO입니다.
    /// </summary>
    [Serializable]
    public class GraphicsSettingsDTO
    {
        public int ResolutionIndex = 0;
        public int QualityIndex = 2; // Default: High
        public bool IsFullScreen = true;
    }

    /// <summary>
    /// [설명]: 키 바인딩 데이터를 담는 DTO입니다.
    /// </summary>
    [Serializable]
    public class InputBindingDTO
    {
        public string ActionName;
        public string BindingPath;
    }

    /// <summary>
    /// [설명]: 게임의 전체 설정을 통합 관리하는 DTO 클래스입니다.
    /// </summary>
    [Serializable]
    public class GameSettingsDTO
    {
        public float MouseSensitivity = 1.0f;
        public AudioSettingsDTO Audio = new AudioSettingsDTO();
        public GraphicsSettingsDTO Graphics = new GraphicsSettingsDTO();
        public List<InputBindingDTO> InputBindings = new List<InputBindingDTO>();
    }
    #endregion
}

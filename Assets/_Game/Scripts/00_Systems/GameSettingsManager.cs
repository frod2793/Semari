using System;
using System.Collections.Generic;
using System.IO;
using GW_Devpirot.UI;
using Newtonsoft.Json;
using UnityEngine;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 게임의 각종 설정(감도, 오디오, 해상도, 품질, 화면 모드)을 관리하고 디스크에 영속화하며 엔진에 즉시 적용하는 매니저 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class GameSettingsManager : MonoBehaviour
    {
        #region 내부 필드
        private const string k_SettingsFileName = "GameSettings.json";
        private string m_settingsPath;

        private GameSettingsDTO m_settingsData;
        #endregion

        #region 프로퍼티
        /// <summary>
        /// [기능]: 마우스 감도를 조회하거나 설정하며 변경 시 단 1회 저장을 수행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public float MouseSensitivity
        {
            get
            {
                EnsureInitialized();
                return m_settingsData.MouseSensitivity;
            }
            set
            {
                EnsureInitialized();
                m_settingsData.MouseSensitivity = Mathf.Clamp(value, 0.1f, 5.0f);
                SaveSettings(); // SaveSettings 내부에서 OnSettingsChanged 1회 단일 발행
            }
        }

        /// <summary>
        /// [기능]: 오디오 설정 DTO를 조회합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public AudioSettingsDTO Audio
        {
            get
            {
                EnsureInitialized();
                return m_settingsData.Audio;
            }
        }

        /// <summary>
        /// [기능]: 그래픽 설정 DTO를 조회합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public GraphicsSettingsDTO Graphics
        {
            get
            {
                EnsureInitialized();
                return m_settingsData.Graphics;
            }
        }

        /// <summary>
        /// [기능]: 전체 환경설정 통합 DTO를 조회합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public GameSettingsDTO SettingsData
        {
            get
            {
                EnsureInitialized();
                return m_settingsData;
            }
        }

        /// <summary>
        /// [기능]: 설정 데이터가 변경되어 디스크에 저장될 때 발행되는 이벤트입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public event Action OnSettingsChanged;
        #endregion

        #region 유니티 생명주기
        /// <summary>
        /// [기능]: 매니저 기동 시 설정을 초기화하고 디스플레이 및 그래픽 품질을 엔진에 실적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Awake()
        {
            EnsureInitialized();
            ApplySettingsToEngine();
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [기능]: DTO가 로드되지 않았다면 파일에서 즉시 로드하여 널 참조를 방지하고 기본값을 안전하게 보장합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void EnsureInitialized()
        {
            if (m_settingsData != null) return;

            if (string.IsNullOrEmpty(m_settingsPath))
            {
                m_settingsPath = Path.Combine(Application.persistentDataPath, k_SettingsFileName);
            }

            LoadSettings();
        }

        /// <summary>
        /// [기능]: 모니터 환경을 감지하여 저장된 해상도/품질을 유효한 범위로 동기화하고 실제 Unity 엔진 런타임에 적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ApplySettingsToEngine()
        {
            if (m_settingsData == null) return;
            m_settingsData.Sanitize();

            // 1. 품질 레벨 검증 및 DTO 동기화 후 적용
            int qualityLevel = Mathf.Clamp(m_settingsData.Graphics.QualityIndex, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            m_settingsData.Graphics.QualityIndex = qualityLevel;
            QualitySettings.SetQualityLevel(qualityLevel, true);

            // 2. 현재 모니터의 실제 지원 해상도 목록과 매칭하여 동기화
            var rawList = new List<SettingsDisplayPolicy.ResolutionItem>();
            foreach (var r in Screen.resolutions)
            {
                int refresh = (int)Math.Round(r.refreshRateRatio.value > 0 ? r.refreshRateRatio.value : 60.0);
                rawList.Add(new SettingsDisplayPolicy.ResolutionItem(r.width, r.height, refresh));
            }

            var validResolutions = SettingsDisplayPolicy.FilterAndSortResolutions(rawList);
            int bestIdx = SettingsDisplayPolicy.FindBestResolutionIndex(
                validResolutions,
                m_settingsData.Graphics.ResolutionWidth,
                m_settingsData.Graphics.ResolutionHeight);

            // 모니터 변경으로 지원되지 않는 해상도인 경우 최적 지원 해상도로 DTO 동기화
            if (bestIdx >= 0 && bestIdx < validResolutions.Count)
            {
                var matched = validResolutions[bestIdx];
                m_settingsData.Graphics.ResolutionWidth = matched.Width;
                m_settingsData.Graphics.ResolutionHeight = matched.Height;
                m_settingsData.Graphics.RefreshRate = matched.RefreshRate;
                m_settingsData.Graphics.ResolutionIndex = bestIdx;
            }

            // 3. 화면 모드 및 해상도 엔진 적용
            int width = m_settingsData.Graphics.ResolutionWidth;
            int height = m_settingsData.Graphics.ResolutionHeight;
            bool isFull = m_settingsData.Graphics.IsFullScreen;
            FullScreenMode mode = isFull ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
            m_settingsData.Graphics.FullScreenMode = (int)mode;

#if !UNITY_EDITOR
            if (width > 0 && height > 0)
            {
                Screen.SetResolution(width, height, mode);
            }
#endif
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 설정을 파일에서 로드합니다. 파일 부재 또는 JSON 손상 시 안전한 기본값을 생성 및 복구합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void LoadSettings()
        {
            if (string.IsNullOrEmpty(m_settingsPath))
            {
                m_settingsPath = Path.Combine(Application.persistentDataPath, k_SettingsFileName);
            }

            if (File.Exists(m_settingsPath))
            {
                try
                {
                    string json = File.ReadAllText(m_settingsPath);
                    m_settingsData = JsonConvert.DeserializeObject<GameSettingsDTO>(json);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[GameSettingsManager] Failed to load settings: {e.Message}");
                    m_settingsData = null;
                }
            }

            if (m_settingsData == null)
            {
                m_settingsData = new GameSettingsDTO();
                PopulateDefaultResolution();
                SaveSettings(); // SaveSettings 내부에서 1회 OnSettingsChanged 발행
            }
            else
            {
                m_settingsData.Sanitize();
                ApplySettingsToEngine();
                OnSettingsChanged?.Invoke();
            }
        }

        /// <summary>
        /// [기능]: 현재 설정을 검증 후 JSON 파일로 저장하고 단 1회 변경 이벤트를 발행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SaveSettings()
        {
            EnsureInitialized();
            try
            {
                m_settingsData.Sanitize();
                string json = JsonConvert.SerializeObject(m_settingsData, Formatting.Indented);
                File.WriteAllText(m_settingsPath, json);
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameSettingsManager] Failed to save settings: {e.Message}");
            }

            OnSettingsChanged?.Invoke();
        }

        /// <summary>
        /// [기능]: 설정을 기본값으로 초기화하고 모니터 해상도를 동기화한 뒤 단 1회 저장 및 적용을 수행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ResetSettings()
        {
            EnsureInitialized();
            m_settingsData = new GameSettingsDTO();
            PopulateDefaultResolution();
            m_settingsData.Sanitize();

            ApplySettingsToEngine();
            SaveSettings(); // SaveSettings 내부에서 OnSettingsChanged 1회 발행 (중복 발행 방지)
        }

        /// <summary>
        /// [기능]: 오디오 볼륨(마스터, BGM, SFX)을 설정하고 저장합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetAudioVolume(float master, float bgm, float sfx)
        {
            EnsureInitialized();
            m_settingsData.Audio.MasterVolume = Mathf.Clamp01(master);
            m_settingsData.Audio.BGMVolume = Mathf.Clamp01(bgm);
            m_settingsData.Audio.SFXVolume = Mathf.Clamp01(sfx);

            SaveSettings(); // 1회 발행
        }

        /// <summary>
        /// [기능]: 그래픽 해상도, 품질 레벨, 전체화면 여부를 설정하고 엔진 적용 및 저장을 수행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetGraphics(int width, int height, int qualityIndex, bool isFullScreen, int resolutionIndex)
        {
            EnsureInitialized();
            m_settingsData.Graphics.ResolutionWidth = Mathf.Max(1024, width);
            m_settingsData.Graphics.ResolutionHeight = Mathf.Max(720, height);
            m_settingsData.Graphics.QualityIndex = qualityIndex;
            m_settingsData.Graphics.IsFullScreen = isFullScreen;
            m_settingsData.Graphics.ResolutionIndex = resolutionIndex;

            ApplySettingsToEngine();
            SaveSettings(); // 1회 발행
        }

        /// <summary>
        /// [기능]: 현재 모니터의 기본 해상도를 DTO 기본값으로 채웁니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void PopulateDefaultResolution()
        {
            if (m_settingsData?.Graphics == null) return;

            var cur = Screen.currentResolution;
            if (cur.width >= 1024 && cur.height >= 720)
            {
                m_settingsData.Graphics.ResolutionWidth = cur.width;
                m_settingsData.Graphics.ResolutionHeight = cur.height;
                m_settingsData.Graphics.RefreshRate = (int)Math.Round(cur.refreshRateRatio.value > 0 ? cur.refreshRateRatio.value : 60.0);
            }
            else
            {
                m_settingsData.Graphics.ResolutionWidth = 1920;
                m_settingsData.Graphics.ResolutionHeight = 1080;
                m_settingsData.Graphics.RefreshRate = 60;
            }
        }
        #endregion
    }
}

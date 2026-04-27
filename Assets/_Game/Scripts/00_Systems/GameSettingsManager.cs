using UnityEngine;
using System;
using System.IO;
using Newtonsoft.Json;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 게임의 각종 설정(감도, 오디오 등)을 관리하고 저장하는 매니저 클래스입니다.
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
                m_settingsData.MouseSensitivity = value;
                OnSettingsChanged?.Invoke();
            }
        }

        public AudioSettingsDTO Audio 
        {
            get 
            {
                EnsureInitialized();
                return m_settingsData.Audio;
            }
        }
        
        public GraphicsSettingsDTO Graphics 
        {
            get 
            {
                EnsureInitialized();
                return m_settingsData.Graphics;
            }
        }
        
        public GameSettingsDTO SettingsData 
        {
            get 
            {
                EnsureInitialized();
                return m_settingsData;
            }
        }

        public event Action OnSettingsChanged;
        #endregion

        #region 유니티 생명주기
        private void Awake()
        {
            EnsureInitialized();
        }
        #endregion

        #region 내부 로직
        /// <summary>
        /// [기능]: DTO가 로드되지 않았다면 파일에서 즉시 로드하여 널 참조를 방지합니다. (Lazy Initialization)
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
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 설정을 로드합니다. 파일이 없으면 기본값을 생성합니다.
        /// </summary>
        public void LoadSettings()
        {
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
                    m_settingsData = new GameSettingsDTO();
                }
            }
            else
            {
                m_settingsData = new GameSettingsDTO();
                SaveSettings();
            }
            
            OnSettingsChanged?.Invoke();
        }

        /// <summary>
        /// [기능]: 현재 설정을 JSON 파일로 저장합니다.
        /// </summary>
        public void SaveSettings()
        {
            EnsureInitialized();
            try
            {
                string json = JsonConvert.SerializeObject(m_settingsData, Formatting.Indented);
                File.WriteAllText(m_settingsPath, json);
            }
            catch (Exception e)
            {
                Debug.LogError($"[GameSettingsManager] Failed to save settings: {e.Message}");
            }
        }

        /// <summary>
        /// [기능]: 설정을 기본값으로 초기화합니다.
        /// </summary>
        public void ResetSettings()
        {
            EnsureInitialized();
            m_settingsData = new GameSettingsDTO();
            SaveSettings();
            OnSettingsChanged?.Invoke();
        }
        #endregion
    }
}

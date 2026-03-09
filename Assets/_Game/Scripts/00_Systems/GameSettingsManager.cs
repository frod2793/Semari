using UnityEngine;
using System;

namespace GW_Devpirot.Systems
{
    /// <summary>
    /// [기능]: 게임의 각종 설정(감도, 오디오 등)을 관리하고 저장하는 매니저 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class GameSettingsManager : MonoBehaviour
    {
        private static GameSettingsManager s_instance;
        public static GameSettingsManager Instance
        {
            get
            {
                if (s_instance == null)
                {
                    GameObject go = new GameObject("GameSettingsManager");
                    s_instance = go.AddComponent<GameSettingsManager>();
                    DontDestroyOnLoad(go);
                }
                return s_instance;
            }
        }

        private const string k_MouseSensitivityKey = "MouseSensitivity";
        private const float k_DefaultSensitivity = 1.0f;

        [SerializeField] private float m_mouseSensitivity = k_DefaultSensitivity;

        public float MouseSensitivity
        {
            get => m_mouseSensitivity;
            set
            {
                m_mouseSensitivity = value;
                PlayerPrefs.SetFloat(k_MouseSensitivityKey, m_mouseSensitivity);
                OnSettingsChanged?.Invoke();
            }
        }

        public event Action OnSettingsChanged;

        private void Awake()
        {
            if (s_instance == null)
            {
                s_instance = this;
                DontDestroyOnLoad(gameObject);
                LoadSettings();
            }
            else if (s_instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void LoadSettings()
        {
            m_mouseSensitivity = PlayerPrefs.GetFloat(k_MouseSensitivityKey, k_DefaultSensitivity);
        }

        public void SaveSettings()
        {
            PlayerPrefs.SetFloat(k_MouseSensitivityKey, m_mouseSensitivity);
            PlayerPrefs.Save();
        }
    }
}

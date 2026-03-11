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
#region 내부 필드
        private const string k_MouseSensitivityKey = "MouseSensitivity";
        private const float k_DefaultSensitivity = 1.0f;

        [SerializeField] private float m_mouseSensitivity = k_DefaultSensitivity;
#endregion

#region 프로퍼티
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
#endregion

#region 유니티 생명주기
        private void Awake()
        {
            LoadSettings();
        }
#endregion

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

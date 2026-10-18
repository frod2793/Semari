using System;
using UnityEngine;

namespace GW_Devpirot.Network.Voice
{
    /// <summary>[기능]: 기존 게임 설정과 분리된 버전별 음성 설정 저장 어댑터입니다. [작성자]: 윤승종</summary>
    public sealed class VoicePreferences
    {
        private const string m_key = "GW_Devpirot.VoiceSettings.v1";

        /// <summary>[기능]: 유효한 음성 설정만 로드하고 손상되거나 미지원인 데이터는 기본값을 반환합니다. [작성자]: 윤승종</summary>
        public VoiceChatSettings Load()
        {
            try
            {
                string json = PlayerPrefs.GetString(m_key, string.Empty);
                var settings = new VoiceChatSettings();
                // 기존 v1 JSON에 감도 필드가 없어도 기본 1배를 유지하는 추가 필드 마이그레이션입니다.
                if (!string.IsNullOrEmpty(json)) JsonUtility.FromJsonOverwrite(json, settings);
                return settings.Version == 1 ? settings.Copy() : new VoiceChatSettings();
            }
            catch (ArgumentException)
            {
                Debug.LogWarning("[Voice] 저장된 음성 설정이 유효하지 않아 기본값을 사용합니다.");
                return new VoiceChatSettings();
            }
        }

        /// <summary>[기능]: 마이크 활성 상태를 제외한 음성 설정을 저장합니다. [작성자]: 윤승종</summary>
        public void Save(VoiceChatSettings settings)
        {
            PlayerPrefs.SetString(m_key, JsonUtility.ToJson(settings.Copy()));
            PlayerPrefs.Save();
        }
    }
}

using System;

namespace GW_Devpirot.Network.Voice
{
    /// <summary>[기능]: 엔진 비의존 음성 설정 명령과 표시 상태를 제공합니다. [작성자]: 윤승종</summary>
    public sealed class VoiceSettingsViewModel : IDisposable
    {
        private VoiceChatSettings m_settings;
        private readonly Action<VoiceChatSettings> m_save;
        private IVoiceChatSession m_session;
        private readonly VoiceChatStatus m_offlineStatus;
        private readonly Func<string[]> m_readMicrophones;
        private string[] m_offlineMicrophones = Array.Empty<string>();
        public event Action Changed;
        public bool PushToTalk => m_settings.PushToTalk;
        public float RemoteVolume => m_settings.RemoteVolume;
        public float MicrophoneAmplification => m_settings.MicrophoneAmplification;
        public string SelectedMicrophone => m_settings.MicrophoneDevice;
        public string[] Microphones => m_session != null ? m_session.Microphones : m_offlineMicrophones;
        public bool MicrophoneEnabled => m_session != null && m_session.MicrophoneEnabled;
        public VoiceChatStatus Status => m_session != null ? m_session.Status : m_offlineStatus;

        /// <summary>[기능]: 음성 설정과 저장 경계를 명시적으로 주입합니다. [작성자]: 윤승종</summary>
        public VoiceSettingsViewModel(VoiceChatSettings settings, Action<VoiceChatSettings> save,
            VoiceChatStatus offlineStatus = VoiceChatStatus.SdkUnavailable, Func<string[]> readMicrophones = null)
        {
            m_settings = settings.Copy();
            m_save = save;
            m_offlineStatus = offlineStatus;
            m_readMicrophones = readMicrophones;
        }

        /// <summary>[기능]: 이전 세션을 음소거하고 새 Runner의 음성 세션을 연결합니다. [작성자]: 윤승종</summary>
        public void BindSession(IVoiceChatSession session)
        {
            if (ReferenceEquals(m_session, session)) return;
            if (m_session != null)
            {
                m_session.Changed -= Notify;
                m_session.SetMicrophoneEnabled(false);
            }
            m_session = session;
            if (m_session != null)
            {
                m_session.Apply(m_settings);
                m_session.Changed += Notify;
            }
            Notify();
        }

        /// <summary>[기능]: 명시적인 마이크 활성 버튼 명령을 전달합니다. [작성자]: 윤승종</summary>
        public void ToggleMicrophone() => m_session?.SetMicrophoneEnabled(!MicrophoneEnabled);

        /// <summary>[기능]: PTT 사용 여부를 저장하고 적용합니다. [작성자]: 윤승종</summary>
        public void SetPushToTalk(bool enabled) { m_settings.PushToTalk = enabled; Commit(); }

        /// <summary>[기능]: 선택한 마이크 이름을 저장하고 적용합니다. [작성자]: 윤승종</summary>
        public void SetMicrophone(string device) { m_settings.MicrophoneDevice = device ?? string.Empty; Commit(); }

        /// <summary>[기능]: 상대 음성 볼륨을 저장하고 적용합니다. [작성자]: 윤승종</summary>
        public void SetRemoteVolume(float volume) { m_settings.RemoteVolume = volume; Commit(); }

        /// <summary>[기능]: 마이크 입력 증폭 배율을 저장하고 SDK 어댑터에 전달합니다. [작성자]: 윤승종</summary>
        public void SetMicrophoneAmplification(float factor) { m_settings.MicrophoneAmplification = factor; Commit(); }

        /// <summary>[기능]: 마이크 목록 갱신 명령을 전달합니다. [작성자]: 윤승종</summary>
        public void RefreshMicrophones()
        {
            if (m_session != null) m_session.RefreshMicrophones();
            else
            {
                m_offlineMicrophones = m_readMicrophones != null ? m_readMicrophones() : Array.Empty<string>();
                Notify();
            }
        }

        /// <summary>[기능]: 정규화된 설정을 저장하고 현재 세션에 적용합니다. [작성자]: 윤승종</summary>
        private void Commit()
        {
            m_settings = m_settings.Copy();
            m_save(m_settings.Copy());
            m_session?.Apply(m_settings);
            Notify();
        }

        /// <summary>[기능]: 표시 변경을 구독자에게 알립니다. [작성자]: 윤승종</summary>
        private void Notify() => Changed?.Invoke();

        /// <summary>[기능]: 음소거와 세션 이벤트 해제로 소유 수명을 종료합니다. [작성자]: 윤승종</summary>
        public void Dispose() { BindSession(null); Changed = null; }
    }
}

using System;

namespace GW_Devpirot.Network.Voice
{
    /// <summary>[기능]: 엔진 비의존 음성 설정이며 마이크 활성 동의는 저장하지 않습니다. [작성자]: 윤승종</summary>
    [Serializable]
    public sealed class VoiceChatSettings
    {
        public int Version = 1;
        public bool PushToTalk = true;
        public string MicrophoneDevice = string.Empty;
        public float RemoteVolume = 1f;
        public float MicrophoneAmplification = 1f;

        /// <summary>[기능]: 저장값을 정규화한 독립 복사본을 반환합니다. [작성자]: 윤승종</summary>
        public VoiceChatSettings Copy()
        {
            return new VoiceChatSettings
            {
                PushToTalk = PushToTalk,
                MicrophoneDevice = MicrophoneDevice ?? string.Empty,
                RemoteVolume = float.IsNaN(RemoteVolume) || float.IsInfinity(RemoteVolume)
                    ? 1f : Math.Max(0f, Math.Min(1f, RemoteVolume)),
                MicrophoneAmplification = float.IsNaN(MicrophoneAmplification) || float.IsInfinity(MicrophoneAmplification)
                    ? 1f : Math.Max(0f, Math.Min(4f, MicrophoneAmplification))
            };
        }
    }

    /// <summary>[기능]: UI가 SDK 또는 엔진을 참조하지 않도록 음성 세션 상태를 전달합니다. [작성자]: 윤승종</summary>
    public enum VoiceChatStatus
    {
        SdkUnavailable, AppIdMissing, Disconnected, Connecting, Muted, Ready, Transmitting,
        PermissionDenied, NoMicrophone, DeviceUnavailable, RecordingFailed, Suspended, Failed
    }

    /// <summary>[기능]: ViewModel이 소비하는 런타임 음성 어댑터 경계입니다. [작성자]: 윤승종</summary>
    public interface IVoiceChatSession
    {
        event Action Changed;
        VoiceChatStatus Status { get; }
        bool MicrophoneEnabled { get; }
        string[] Microphones { get; }
        /// <summary>[기능]: 음성 설정을 적용합니다. [작성자]: 윤승종</summary>
        void Apply(VoiceChatSettings settings);
        /// <summary>[기능]: 명시적인 사용자 동의로 마이크를 활성화하거나 해제합니다. [작성자]: 윤승종</summary>
        void SetMicrophoneEnabled(bool enabled);
        /// <summary>[기능]: 입력 장치 목록을 새로 조회합니다. [작성자]: 윤승종</summary>
        void RefreshMicrophones();
    }
}

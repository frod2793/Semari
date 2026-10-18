#if GW_PHOTON_VOICE
using Fusion;
using global::Photon.Voice.Fusion;
using global::Photon.Voice.Unity;
using UnityEngine;

namespace GW_Devpirot.Network.Voice
{
    /// <summary>[기능]: 공식 Fusion Voice의 세션 동기화를 유지하고 원격 스트림을 실제 캐릭터에 연결합니다. [작성자]: 윤승종</summary>
    public sealed class PhotonVoiceSessionClient : FusionVoiceClient, INetworkRunnerCallbacks
    {
        public override bool AlwaysUsePrimaryRecorder => true;
        private VoiceRunnerHost m_host;
        private NetworkRunner m_runner;

        /// <summary>[기능]: 원격 스피커 생성에 필요한 Runner와 설정 소유자를 전달합니다. [작성자]: 윤승종</summary>
        public void Initialize(VoiceRunnerHost host, NetworkRunner runner) { m_host = host; m_runner = runner; }

        /// <summary>[기능]: Runner 콜백을 해제한 뒤 공식 SDK의 연결 및 음성 리소스를 정리합니다. [작성자]: 윤승종</summary>
        protected override void OnDestroy()
        {
            if (m_runner != null) m_runner.RemoveCallbacks(this);
            base.OnDestroy();
        }

        /// <summary>[기능]: 음성 방 이탈 콜백에서 녹음을 즉시 중단하고 공식 재연결 흐름을 유지합니다. [작성자]: 윤승종</summary>
        protected override void OnVoiceStateChanged(global::Photon.Realtime.ClientState fromState, global::Photon.Realtime.ClientState toState)
        {
            if (fromState == global::Photon.Realtime.ClientState.Joined && m_host != null) m_host.HandleVoiceRoomLeft();
            base.OnVoiceStateChanged(fromState, toState);
        }

        /// <summary>[기능]: SDK 2.64의 빈 Shutdown 콜백을 소유 어댑터에서 보완합니다. [작성자]: 윤승종</summary>
        void INetworkRunnerCallbacks.OnShutdown(NetworkRunner runner, ShutdownReason reason)
        {
            if (m_host != null) m_host.HandleVoiceRoomLeft();
            AutoConnectAndJoin = false;
            if (Client != null && Client.IsConnected) Disconnect();
        }

        /// <summary>[기능]: Photon actor ID와 분리된 스트림 식별자로 근접 음성 스피커를 생성합니다. [작성자]: 윤승종</summary>
        protected override Speaker InstantiateSpeakerForRemoteVoice(int playerId, byte voiceId, object userData)
        {
            // Voice actor ID(playerId)는 Fusion PlayerRef가 아닙니다. 자체 버전 태그를 검사합니다.
            if (!(userData is string identity) || !VoiceStreamIdentity.TryParse(identity, out int encodedPlayer)) return null;
            var speakerObject = new GameObject("ProximityVoiceSpeaker");
            speakerObject.transform.SetParent(transform, false);
            var source = speakerObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.mute = true;
            var speaker = speakerObject.AddComponent<Speaker>();
            speakerObject.AddComponent<VoiceProximitySpeaker>().Initialize(m_host, m_runner, encodedPlayer, source);
            speaker.OnRemoteVoiceRemoveAction += RemoveSpeaker;
            return speaker;
        }

        /// <summary>[기능]: 수신 스트림 종료 시 스피커와 재생 소스를 함께 해제합니다. [작성자]: 윤승종</summary>
        private void RemoveSpeaker(Speaker speaker)
        {
            if (speaker != null)
            {
                speaker.OnRemoteVoiceRemoveAction -= RemoveSpeaker;
                Destroy(speaker.gameObject);
            }
        }
    }
}
#endif

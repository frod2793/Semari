using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
#if GW_PHOTON_VOICE
using global::Photon.Voice;
using global::Photon.Voice.Unity;
using global::Photon.Voice.Unity.UtilityScripts;
#endif

namespace GW_Devpirot.Network.Voice
{
    /// <summary>[기능]: Runner 단위 공식 Photon Voice 어댑터와 녹음 수명을 소유합니다. [작성자]: 윤승종</summary>
    public sealed class VoiceRunnerHost : MonoBehaviour, IVoiceChatSession
    {
        [SerializeField, Min(0.1f)] private float m_nearDistance = 1f;
        [SerializeField, Min(0.2f)] private float m_farDistance = 20f;
        private VoiceChatSettings m_settings = new VoiceChatSettings();
        private VoiceChatStatus m_status = VoiceChatStatus.SdkUnavailable;
        private string[] m_microphones = Array.Empty<string>();
        private NetworkRunner m_runner;
        private bool m_microphoneEnabled;
        private float m_masterVolume = 1f;
#if GW_PHOTON_VOICE
        private Recorder m_recorder;
        private MicAmplifier m_amplifier;
        private PhotonVoiceSessionClient m_client;
        private int m_activationVersion;
        private bool m_permissionPending;
        private bool m_wasJoined;
        private float m_recordingStartedAt;
        private bool m_waitForPttRelease;
#endif
        public event Action Changed;
        public VoiceChatStatus Status => m_status;
        public bool MicrophoneEnabled => m_microphoneEnabled;
        public string[] Microphones => m_microphones;
        public float RemoteVolume => m_settings.RemoteVolume;
        public float MasterVolume => m_masterVolume;
        public float NearDistance => Mathf.Max(0.1f, m_nearDistance);
        public float FarDistance => Mathf.Max(NearDistance + 0.1f, m_farDistance);

        /// <summary>[기능]: 설정 조립 지점의 Inspector 거리 값을 적용합니다. [작성자]: 윤승종</summary>
        public void ConfigureDistances(float nearDistance, float farDistance)
        {
            m_nearDistance = float.IsNaN(nearDistance) || float.IsInfinity(nearDistance) ? 1f : Mathf.Max(0.1f, nearDistance);
            m_farDistance = float.IsNaN(farDistance) || float.IsInfinity(farDistance) ? 20f : Mathf.Max(m_nearDistance + 0.1f, farDistance);
        }

        /// <summary>[기능]: 기존 게임 설정 조립 경계에서 전달받은 마스터 볼륨을 적용합니다. [작성자]: 윤승종</summary>
        public void SetMasterVolume(float volume) => m_masterVolume = float.IsNaN(volume) || float.IsInfinity(volume) ? 1f : Mathf.Clamp01(volume);
        public bool HasVoiceRoom
        {
            get
            {
#if GW_PHOTON_VOICE
                return m_client != null && m_client.Client != null && m_client.Client.InRoom;
#else
                return false;
#endif
            }
        }

        /// <summary>[기능]: 모든 새 Runner에 실패 격리된 음성 어댑터를 연결하며 게임 접속은 계속합니다. [작성자]: 윤승종</summary>
        public static void Attach(NetworkRunner runner)
        {
            var host = runner.gameObject.AddComponent<VoiceRunnerHost>();
            try { host.Initialize(runner); }
            catch (Exception)
            {
                host.StopCapture();
#if GW_PHOTON_VOICE
                if (host.m_client != null)
                {
                    host.m_client.AutoConnectAndJoin = false;
                    if (host.m_client.Client != null && host.m_client.Client.IsConnected) host.m_client.Disconnect();
                    host.m_client.enabled = false;
                }
#endif
                host.enabled = false;
                host.SetStatus(VoiceChatStatus.Failed);
                Debug.LogWarning("[Voice] 음성 구성 실패. 게임 연결은 계속하며 음성은 비활성화합니다.");
            }
        }

        /// <summary>[기능]: SDK/AppId를 확인한 뒤 기본 OFF Recorder와 Fusion 세션 클라이언트를 구성합니다. [작성자]: 윤승종</summary>
        private void Initialize(NetworkRunner runner)
        {
            m_runner = runner;
            m_settings = new VoicePreferences().Load();
            RefreshMicrophones();
#if GW_PHOTON_VOICE
            if (!global::Fusion.Photon.Realtime.PhotonAppSettings.TryGetGlobal(out var appSettings)
                || !Guid.TryParse(appSettings.AppSettings.AppIdVoice, out _))
            {
                SetStatus(VoiceChatStatus.AppIdMissing);
                return;
            }
            var recorderObject = new GameObject("VoiceRecorder");
            recorderObject.SetActive(false);
            recorderObject.transform.SetParent(transform, false);
            m_recorder = recorderObject.AddComponent<Recorder>();
            m_recorder.RecordWhenJoined = false;
            m_recorder.RecordingEnabled = false;
            m_recorder.TransmitEnabled = false;
            m_recorder.SourceType = Recorder.InputSourceType.Microphone;
            m_recorder.MicrophoneType = Recorder.MicType.Unity;
            m_recorder.UseMicrophoneTypeFallback = false;
            m_recorder.StopRecordingWhenPaused = false; // 소유자가 focus/pause 후 명시 재동의를 요구합니다.
            m_recorder.VoiceDetection = false;
            m_recorder.DebugEchoMode = false;
            m_amplifier = recorderObject.AddComponent<MicAmplifier>();
            recorderObject.SetActive(true);
            m_client = gameObject.AddComponent<PhotonVoiceSessionClient>();
            m_client.Initialize(this, runner);
            m_client.UseFusionAppSettings = true;
            m_client.UseFusionAuthValues = false; // 별도 Voice 인증 설정을 임의로 재사용하지 않습니다.
            m_client.PrimaryRecorder = m_recorder;
            // SDK 2.64의 UsePrimaryRecorder는 getter-only이고 AlwaysUsePrimaryRecorder는 Inspector 힌트입니다.
            // 실제 public 등록 API로 Recorder 초기화를 보장합니다.
            if (!m_client.AddRecorder(m_recorder)) throw new InvalidOperationException("Recorder 등록 실패");
            runner.AddCallbacks(m_client);
            m_client.AutoConnectAndJoin = true;
            Apply(m_settings);
            SetStatus(VoiceChatStatus.Disconnected);
#else
            SetStatus(VoiceChatStatus.SdkUnavailable);
#endif
        }

        /// <summary>[기능]: 녹음을 먼저 중단하고 마이크 및 볼륨 설정을 적용합니다. [작성자]: 윤승종</summary>
        public void Apply(VoiceChatSettings settings)
        {
            var next = settings.Copy();
            bool captureConfigurationChanged = next.MicrophoneDevice != m_settings.MicrophoneDevice
                || next.PushToTalk != m_settings.PushToTalk;
            if (captureConfigurationChanged) StopCapture();
            m_settings = next;
#if GW_PHOTON_VOICE
            if (m_recorder != null)
                m_recorder.MicrophoneDevice = string.IsNullOrEmpty(m_settings.MicrophoneDevice)
                    ? DeviceInfo.Default : new DeviceInfo(m_settings.MicrophoneDevice);
            if (m_amplifier != null) m_amplifier.AmplificationFactor = m_settings.MicrophoneAmplification;
            if (captureConfigurationChanged) m_waitForPttRelease = true;
#endif
            Changed?.Invoke();
        }

        /// <summary>[기능]: SDK 미설치에서는 녹음을 시도하지 않고 사용자 버튼에서만 권한 요청을 시작합니다. [작성자]: 윤승종</summary>
        public void SetMicrophoneEnabled(bool enabled)
        {
#if GW_PHOTON_VOICE
            if (!enabled)
            {
                ++m_activationVersion;
                m_permissionPending = false;
                m_microphoneEnabled = false;
                StopCapture();
                if (m_recorder != null) SetStatus(HasVoiceRoom ? VoiceChatStatus.Muted : VoiceChatStatus.Disconnected);
                return;
            }
            if (m_recorder == null || m_permissionPending || !Application.isFocused || !HasVoiceRoom) return;
            m_permissionPending = true;
            RequestMicrophoneAsync(++m_activationVersion, this.GetCancellationTokenOnDestroy()).Forget();
#else
            SetStatus(VoiceChatStatus.SdkUnavailable);
#endif
        }

#if GW_PHOTON_VOICE
        /// <summary>[기능]: 취소와 재동의 세대를 검사한 뒤 권한 및 장치를 확인합니다. [작성자]: 윤승종</summary>
        private async UniTask RequestMicrophoneAsync(int version, CancellationToken cancellationToken)
        {
            try
            {
                await Application.RequestUserAuthorization(UserAuthorization.Microphone).ToUniTask(cancellationToken: cancellationToken);
                if (this == null || version != m_activationVersion || !Application.isFocused || !HasVoiceRoom) return;
                if (!Application.HasUserAuthorization(UserAuthorization.Microphone)) { SetStatus(VoiceChatStatus.PermissionDenied); return; }
                RefreshMicrophones();
                if (m_microphones.Length == 0) { SetStatus(VoiceChatStatus.NoMicrophone); return; }
                if (!IsSelectedDeviceAvailable()) { SetStatus(VoiceChatStatus.DeviceUnavailable); return; }
                m_microphoneEnabled = true;
                m_waitForPttRelease = true;
                SetStatus(VoiceChatStatus.Ready);
            }
            catch (OperationCanceledException) { }
            catch (Exception) { if (this != null) SetStatus(VoiceChatStatus.RecordingFailed); }
            finally { if (this != null && version == m_activationVersion) m_permissionPending = false; }
        }

        /// <summary>[기능]: 저장된 장치가 현재 목록에 실제 존재하는지 확인합니다. [작성자]: 윤승종</summary>
        private bool IsSelectedDeviceAvailable() => string.IsNullOrEmpty(m_settings.MicrophoneDevice)
            || Array.IndexOf(m_microphones, m_settings.MicrophoneDevice) >= 0;

        /// <summary>[기능]: 세션 연결과 입력을 관찰하며 PTT 해제, 연결 해제 또는 녹음 실패 시 소스를 중단합니다. [작성자]: 윤승종</summary>
        private void Update()
        {
            if (m_client == null || m_recorder == null || m_runner == null) return;
            bool joined = m_runner.IsRunning && HasVoiceRoom;
            if (!joined)
            {
                if (m_wasJoined) SetMicrophoneEnabled(false);
                StopCapture();
                m_wasJoined = false;
                bool failed = m_runner.IsRunning && m_client.Client != null && !m_client.Client.IsConnected
                    && m_client.Client.DisconnectedCause != global::Photon.Realtime.DisconnectCause.None;
                SetStatus(failed ? VoiceChatStatus.Failed : (m_runner.IsRunning ? VoiceChatStatus.Connecting : VoiceChatStatus.Disconnected));
                return;
            }
            m_wasJoined = true;
            bool pressed = Keyboard.current != null && Keyboard.current.vKey.isPressed;
            if (!pressed) m_waitForPttRelease = false;
            bool capture = m_microphoneEnabled && Application.isFocused
                && (!m_settings.PushToTalk || (pressed && !m_waitForPttRelease));
            if (capture && !m_recorder.RecordingEnabled)
            {
                RefreshMicrophones();
                if (m_microphones.Length == 0 || !IsSelectedDeviceAvailable())
                {
                    m_microphoneEnabled = false;
                    SetStatus(m_microphones.Length == 0 ? VoiceChatStatus.NoMicrophone : VoiceChatStatus.DeviceUnavailable);
                    return;
                }
                m_recorder.UserData = VoiceStreamIdentity.Encode(m_runner.LocalPlayer.RawEncoded);
                m_recorder.RecordingEnabled = true;
                m_recordingStartedAt = Time.unscaledTime;
            }
            if (!capture) StopCapture();
            else if (Time.unscaledTime - m_recordingStartedAt > 2f && !Microphone.IsRecording(
                string.IsNullOrEmpty(m_settings.MicrophoneDevice) ? null : m_settings.MicrophoneDevice))
            {
                m_microphoneEnabled = false;
                StopCapture();
                SetStatus(VoiceChatStatus.RecordingFailed);
                return;
            }
            m_recorder.TransmitEnabled = capture;
            if (m_microphoneEnabled) SetStatus(m_recorder.IsCurrentlyTransmitting ? VoiceChatStatus.Transmitting : VoiceChatStatus.Ready);
            else if (m_status == VoiceChatStatus.Disconnected || m_status == VoiceChatStatus.Connecting) SetStatus(VoiceChatStatus.Muted);
        }
#endif

        /// <summary>[기능]: SDK 상태 콜백에서 재연결 전에 마이크 동의를 즉시 취소합니다. [작성자]: 윤승종</summary>
        public void HandleVoiceRoomLeft() => SetMicrophoneEnabled(false);

        /// <summary>[기능]: 명시 갱신 또는 녹음 시작 시점에 장치 목록을 읽습니다. [작성자]: 윤승종</summary>
        public void RefreshMicrophones()
        {
            m_microphones = Microphone.devices;
            Changed?.Invoke();
        }

        /// <summary>[기능]: 송신과 녹음을 함께 끄고 SDK가 소스를 해제하도록 합니다. [작성자]: 윤승종</summary>
        private void StopCapture()
        {
#if GW_PHOTON_VOICE
            if (m_recorder != null) { m_recorder.TransmitEnabled = false; m_recorder.RecordingEnabled = false; }
#endif
        }

        /// <summary>[기능]: 상태가 실제 변경된 경우만 UI에 통지합니다. [작성자]: 윤승종</summary>
        private void SetStatus(VoiceChatStatus status)
        {
            if (m_status == status) return;
            m_status = status;
            Changed?.Invoke();
        }

        /// <summary>[기능]: 포커스 상실 시 즉시 마이크 동의를 해제합니다. [작성자]: 윤승종</summary>
        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                SetMicrophoneEnabled(false);
#if GW_PHOTON_VOICE
                if (m_recorder != null && HasVoiceRoom) SetStatus(VoiceChatStatus.Suspended);
#endif
            }
        }

        /// <summary>[기능]: 일시 정지 시 즉시 마이크 동의를 해제합니다. [작성자]: 윤승종</summary>
        private void OnApplicationPause(bool paused) { if (paused) SetMicrophoneEnabled(false); }

        /// <summary>[기능]: 비활성화 또는 Runner 교체 시 녹음과 서버 연결을 해제합니다. [작성자]: 윤승종</summary>
        private void OnDisable()
        {
            SetMicrophoneEnabled(false);
#if GW_PHOTON_VOICE
            if (m_client != null)
            {
                m_client.AutoConnectAndJoin = false;
                if (m_client.Client != null && m_client.Client.IsConnected) m_client.Disconnect();
            }
#endif
        }

        /// <summary>[기능]: SDK 소스와 UI 구독을 소유 수명 끝에서 정리합니다. [작성자]: 윤승종</summary>
        private void OnDestroy() { StopCapture(); Changed = null; }
    }
}

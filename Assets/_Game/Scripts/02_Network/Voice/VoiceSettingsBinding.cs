using System;
using Fusion;
using UnityEngine;
using GW_Devpirot.Systems;
using VContainer;

namespace GW_Devpirot.Network.Voice
{
    /// <summary>[기능]: 기존 설정 화면과 Runner의 음성 ViewModel을 명시적으로 조립합니다. [작성자]: 윤승종</summary>
    public sealed class VoiceSettingsBinding : MonoBehaviour, IDisposable
    {
        [SerializeField] private VoiceSettingsView m_view;
        [SerializeField, Min(0.1f)] private float m_nearDistance = 1f;
        [SerializeField, Min(0.2f)] private float m_farDistance = 20f;
        private VoiceSettingsViewModel m_viewModel;
        private NetworkManager m_manager;
        private GameSettingsManager m_gameSettings;
        private VoiceRunnerHost m_host;
        private bool m_disposed;

        /// <summary>[기능]: Runner 없는 아웃게임에서도 저장 설정과 대기 상태를 조립합니다. [작성자]: 윤승종</summary>
        private void Awake() => EnsureViewModel();

        /// <summary>[기능]: 씬 스코프의 명시 주입에서 기존 네트워크와 게임 설정을 전달받습니다. [작성자]: 윤승종</summary>
        [Inject]
        public void Construct(NetworkManager manager, GameSettingsManager settings) => Initialize(manager, settings);

        /// <summary>[기능]: 기존 설정 조립 지점이 전달한 NetworkManager의 이벤트를 연결합니다. [작성자]: 윤승종</summary>
        public void Initialize(NetworkManager manager, GameSettingsManager gameSettings = null)
        {
            Unsubscribe();
            m_disposed = false;
            m_manager = manager;
            m_gameSettings = gameSettings;
            EnsureViewModel();
            if (m_manager != null)
            {
                m_manager.OnJoinedSessionEvent += BindCurrentRunner;
                m_manager.OnPlayerJoinedEvent += OnPlayerJoined;
                m_manager.OnShutdownEvent += OnShutdown;
            }
            if (m_gameSettings != null) m_gameSettings.OnSettingsChanged += ApplyMasterVolume;
            BindCurrentRunner();
        }

        /// <summary>[기능]: 설정 저장 어댑터와 ViewModel을 이 조립 객체 수명으로 생성합니다. [작성자]: 윤승종</summary>
        private void EnsureViewModel()
        {
            if (m_viewModel != null) return;
            var preferences = new VoicePreferences();
#if GW_PHOTON_VOICE
            var offlineStatus = VoiceChatStatus.Disconnected;
#else
            var offlineStatus = VoiceChatStatus.SdkUnavailable;
#endif
            m_viewModel = new VoiceSettingsViewModel(preferences.Load(), preferences.Save, offlineStatus, ReadMicrophones);
            if (m_view != null) m_view.Initialize(m_viewModel);
            else Debug.LogWarning("[Voice] VoiceSettingsBinding의 View 참조가 없습니다.");
        }

        /// <summary>[기능]: 방 참가 전에도 장치 목록만 조회하며 권한 요청이나 녹음은 시작하지 않습니다. [작성자]: 윤승종</summary>
        private string[] ReadMicrophones() => Microphone.devices;

        /// <summary>[기능]: 새 세션의 Runner 음성 어댑터를 ViewModel에 전달합니다. [작성자]: 윤승종</summary>
        private void BindCurrentRunner()
        {
            var runner = m_manager != null ? m_manager.Runner : null;
            m_host = runner != null ? runner.GetComponent<VoiceRunnerHost>() : null;
            if (m_host != null) m_host.ConfigureDistances(m_nearDistance, m_farDistance);
            ApplyMasterVolume();
            m_viewModel.BindSession(m_host);
        }

        /// <summary>[기능]: 기존 설정 이벤트에서 마스터 볼륨을 음성 어댑터로 전달합니다. [작성자]: 윤승종</summary>
        private void ApplyMasterVolume()
        {
            if (m_host != null && m_gameSettings != null) m_host.SetMasterVolume(m_gameSettings.Audio.MasterVolume);
        }

        /// <summary>[기능]: 로컬 참가 콜백에서도 Runner 교체 후 새 음성 수명을 연결합니다. [작성자]: 윤승종</summary>
        private void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
        {
            if (player == runner.LocalPlayer) BindCurrentRunner();
        }

        /// <summary>[기능]: 세션 종료 시 이전 음성 서비스 구독을 해제합니다. [작성자]: 윤승종</summary>
        private void OnShutdown(ShutdownReason reason) => m_viewModel.BindSession(null);

        /// <summary>[기능]: 자신의 NetworkManager 이벤트만 해제합니다. [작성자]: 윤승종</summary>
        private void Unsubscribe()
        {
            // 네이티브 객체가 먼저 파괴되어도 관리 이벤트의 구독은 해제합니다.
            if (!ReferenceEquals(m_gameSettings, null)) m_gameSettings.OnSettingsChanged -= ApplyMasterVolume;
            if (!ReferenceEquals(m_manager, null))
            {
                m_manager.OnJoinedSessionEvent -= BindCurrentRunner;
                m_manager.OnPlayerJoinedEvent -= OnPlayerJoined;
                m_manager.OnShutdownEvent -= OnShutdown;
            }
            m_manager = null;
            m_gameSettings = null;
        }

        /// <summary>[기능]: 씬 스코프와 객체 파괴에서 비활성 화면의 구독 및 녹음을 멱등적으로 정리합니다. [작성자]: 윤승종</summary>
        public void Dispose()
        {
            if (m_disposed) return;
            m_disposed = true;
            // VM 정리가 Changed를 발행하기 전에 살아 있는 View를 해제합니다.
            if (m_view != null) m_view.Initialize(null);
            Unsubscribe();
            m_viewModel?.Dispose();
            m_viewModel = null;
            m_host = null;
        }

        /// <summary>[기능]: 활성화된 화면의 객체 파괴도 명시 정리 경로를 재사용합니다. [작성자]: 윤승종</summary>
        private void OnDestroy() => Dispose();
    }
}

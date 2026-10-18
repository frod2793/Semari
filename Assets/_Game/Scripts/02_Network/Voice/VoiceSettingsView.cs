using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GW_Devpirot.Network.Voice
{
    /// <summary>[기능]: 음성 설정 ViewModel만 표시하고 UI 입력 명령을 전달합니다. [작성자]: 윤승종</summary>
    public sealed class VoiceSettingsView : MonoBehaviour
    {
        [SerializeField] private Button m_microphoneButton;
        [SerializeField] private TMP_Text m_microphoneButtonText;
        [SerializeField] private Toggle m_pushToTalkToggle;
        [SerializeField] private TMP_Dropdown m_microphoneDropdown;
        [SerializeField] private Slider m_remoteVolumeSlider;
        [SerializeField] private Button m_refreshButton;
        [SerializeField] private TMP_Text m_statusText;
        [SerializeField] private Slider m_microphoneAmplificationSlider;
        [SerializeField] private TMP_Text m_microphoneAmplificationText;
        [SerializeField] private GameObject m_panel;
        [SerializeField] private Button m_openButton;
        [SerializeField] private Button m_closeButton;
        private VoiceSettingsViewModel m_viewModel;
        private readonly List<string> m_devices = new List<string>();
        private bool m_bound;

        /// <summary>[기능]: 명시 조립으로 받은 ViewModel을 표시하며 이전 구독을 해제합니다. [작성자]: 윤승종</summary>
        public void Initialize(VoiceSettingsViewModel viewModel)
        {
            Unbind();
            m_viewModel = viewModel;
            if (isActiveAndEnabled) Bind();
        }

        /// <summary>[기능]: View 활성 수명에서 표시와 입력을 구독합니다. [작성자]: 윤승종</summary>
        private void OnEnable() => Bind();

        /// <summary>[기능]: 숨겨진 View의 입력과 상태 구독을 해제합니다. [작성자]: 윤승종</summary>
        private void OnDisable()
        {
            Unbind();
            if (m_panel != null) m_panel.SetActive(false);
        }

        /// <summary>[기능]: 자신이 추가한 입력 리스너만 등록합니다. [작성자]: 윤승종</summary>
        private void Bind()
        {
            if (m_bound || m_viewModel == null) return;
            if (m_microphoneButton == null || m_microphoneButtonText == null || m_pushToTalkToggle == null
                || m_microphoneDropdown == null || m_remoteVolumeSlider == null || m_refreshButton == null || m_statusText == null
                || m_panel == null || m_openButton == null || m_closeButton == null)
            {
                Debug.LogWarning("[Voice] 음성 UI 참조 누락. ConfigurePhotonVoice 빌더에서 연결하세요.");
                return;
            }
            m_bound = true;
            m_viewModel.Changed += Render;
            m_microphoneButton.onClick.AddListener(func_ToggleMicrophone);
            m_pushToTalkToggle.onValueChanged.AddListener(func_SetPushToTalk);
            m_microphoneDropdown.onValueChanged.AddListener(func_SelectMicrophone);
            m_remoteVolumeSlider.onValueChanged.AddListener(func_SetRemoteVolume);
            m_refreshButton.onClick.AddListener(func_RefreshMicrophones);
            m_openButton.onClick.AddListener(func_OpenPanel);
            m_closeButton.onClick.AddListener(func_ClosePanel);
            if (m_microphoneAmplificationSlider != null) m_microphoneAmplificationSlider.onValueChanged.AddListener(func_SetMicrophoneAmplification);
            m_viewModel.RefreshMicrophones();
            Render();
        }

        /// <summary>[기능]: 표시 구독과 자신이 추가한 리스너를 쌍으로 해제합니다. [작성자]: 윤승종</summary>
        private void Unbind()
        {
            if (!m_bound) return;
            m_bound = false;
            m_viewModel.Changed -= Render;
            if (m_microphoneButton != null) m_microphoneButton.onClick.RemoveListener(func_ToggleMicrophone);
            if (m_pushToTalkToggle != null) m_pushToTalkToggle.onValueChanged.RemoveListener(func_SetPushToTalk);
            if (m_microphoneDropdown != null) m_microphoneDropdown.onValueChanged.RemoveListener(func_SelectMicrophone);
            if (m_remoteVolumeSlider != null) m_remoteVolumeSlider.onValueChanged.RemoveListener(func_SetRemoteVolume);
            if (m_refreshButton != null) m_refreshButton.onClick.RemoveListener(func_RefreshMicrophones);
            if (m_openButton != null) m_openButton.onClick.RemoveListener(func_OpenPanel);
            if (m_closeButton != null) m_closeButton.onClick.RemoveListener(func_ClosePanel);
            if (m_microphoneAmplificationSlider != null) m_microphoneAmplificationSlider.onValueChanged.RemoveListener(func_SetMicrophoneAmplification);
        }

        /// <summary>[기능]: 기존 설정 화면 위에 음성 설정 패널을 표시합니다. [작성자]: 윤승종</summary>
        public void func_OpenPanel()
        {
            if (m_panel != null) { m_panel.transform.SetAsLastSibling(); m_panel.SetActive(true); }
            func_RefreshMicrophones();
        }

        /// <summary>[기능]: 음성 패널을 닫아 기존 설정 화면을 다시 표시합니다. [작성자]: 윤승종</summary>
        public void func_ClosePanel() { if (m_panel != null) m_panel.SetActive(false); }

        /// <summary>[기능]: 마이크 버튼의 명시 활성 또는 음소거 명령입니다. [작성자]: 윤승종</summary>
        public void func_ToggleMicrophone() => m_viewModel?.ToggleMicrophone();
        /// <summary>[기능]: PTT 설정 입력을 전달합니다. [작성자]: 윤승종</summary>
        public void func_SetPushToTalk(bool enabled) => m_viewModel?.SetPushToTalk(enabled);
        /// <summary>[기능]: 마이크 드롭다운 선택을 전달합니다. [작성자]: 윤승종</summary>
        public void func_SelectMicrophone(int index)
        {
            if (index >= 0 && index < m_devices.Count) m_viewModel?.SetMicrophone(m_devices[index]);
        }
        /// <summary>[기능]: 상대 음량 슬라이더 입력을 전달합니다. [작성자]: 윤승종</summary>
        public void func_SetRemoteVolume(float volume) => m_viewModel?.SetRemoteVolume(volume);
        /// <summary>[기능]: 마이크 입력 감도 슬라이더의 배율을 전달합니다. [작성자]: 윤승종</summary>
        public void func_SetMicrophoneAmplification(float factor) => m_viewModel?.SetMicrophoneAmplification(factor);
        /// <summary>[기능]: 장치 목록 새로고침 명령을 전달합니다. [작성자]: 윤승종</summary>
        public void func_RefreshMicrophones() => m_viewModel?.RefreshMicrophones();

        /// <summary>[기능]: ViewModel 상태를 표시하며 저장값에 대한 자동 입력을 발생시키지 않습니다. [작성자]: 윤승종</summary>
        private void Render()
        {
            m_microphoneButtonText.text = m_viewModel.MicrophoneEnabled ? "마이크 끄기" : "마이크 켜기";
            m_microphoneButton.interactable = m_viewModel.Status == VoiceChatStatus.Muted
                || m_viewModel.Status == VoiceChatStatus.Ready || m_viewModel.Status == VoiceChatStatus.Transmitting
                || m_viewModel.Status == VoiceChatStatus.PermissionDenied || m_viewModel.Status == VoiceChatStatus.NoMicrophone
                || m_viewModel.Status == VoiceChatStatus.DeviceUnavailable || m_viewModel.Status == VoiceChatStatus.RecordingFailed
                || m_viewModel.Status == VoiceChatStatus.Suspended;
            m_pushToTalkToggle.SetIsOnWithoutNotify(m_viewModel.PushToTalk);
            m_remoteVolumeSlider.SetValueWithoutNotify(m_viewModel.RemoteVolume);
            if (m_microphoneAmplificationSlider != null) m_microphoneAmplificationSlider.SetValueWithoutNotify(m_viewModel.MicrophoneAmplification);
            if (m_microphoneAmplificationText != null) m_microphoneAmplificationText.text = $"마이크 감도 {m_viewModel.MicrophoneAmplification * 100f:0}%";
            m_statusText.text = StatusText(m_viewModel.Status);
            m_devices.Clear();
            m_devices.Add(string.Empty);
            m_devices.AddRange(m_viewModel.Microphones);
            if (!m_devices.Contains(m_viewModel.SelectedMicrophone)) m_devices.Add(m_viewModel.SelectedMicrophone);
            var options = new List<string>(m_devices);
            options[0] = "시스템 기본 마이크";
            m_microphoneDropdown.ClearOptions();
            m_microphoneDropdown.AddOptions(options);
            m_microphoneDropdown.SetValueWithoutNotify(m_devices.IndexOf(m_viewModel.SelectedMicrophone));
        }

        /// <summary>[기능]: 음성 상태를 사용자에게 한국어로 표시합니다. [작성자]: 윤승종</summary>
        private static string StatusText(VoiceChatStatus status)
        {
            switch (status)
            {
                case VoiceChatStatus.SdkUnavailable: return "음성 모듈 설치 대기 · 마이크 OFF";
                case VoiceChatStatus.AppIdMissing: return "음성 서비스 설정 대기 · 마이크 OFF";
                case VoiceChatStatus.Disconnected: return "방에 참가하면 음성을 사용할 수 있습니다.";
                case VoiceChatStatus.Connecting: return "음성 서비스 연결 중 · 마이크 OFF";
                case VoiceChatStatus.Muted: return "마이크 OFF · 켜기 버튼으로 활성화";
                case VoiceChatStatus.Ready: return "마이크 ON · PTT 사용 시 V키로 대화";
                case VoiceChatStatus.Transmitting: return "음성 송신 중 · 가까운 플레이어에게 들립니다.";
                case VoiceChatStatus.PermissionDenied: return "마이크 권한 거부 · 운영체제 마이크 권한을 확인하세요.";
                case VoiceChatStatus.NoMicrophone: return "마이크 없음 · 연결 후 목록을 새로고침하세요.";
                case VoiceChatStatus.DeviceUnavailable: return "선택한 마이크를 찾을 수 없습니다.";
                case VoiceChatStatus.RecordingFailed: return "녹음 시작 실패 · 장치와 운영체제 권한을 확인하세요.";
                case VoiceChatStatus.Suspended: return "포커스 상실 · 마이크를 다시 켜세요.";
                default: return "음성 연결 실패 · 게임 접속은 계속 사용할 수 있습니다.";
            }
        }
    }
}

using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;
using GW_Devpirot.Systems;
using UnityEngine.InputSystem;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 게임 설정을 표시하고 플레이어의 입력을 ViewModel로 전달하는 View 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class SettingsView : MonoBehaviour
    {
        #region UI 참조 (Inspector)
        [Header("Common")]
        [SerializeField] private GameObject m_settingPanel;
        [SerializeField] private Button m_closeButton;

        [Header("General")]
        [SerializeField] private Slider m_sensitivitySlider;
        [SerializeField] private TextMeshProUGUI m_sensitivityValueText;

        [Header("Audio")]
        [SerializeField] private Slider m_masterVolumeSlider;
        [SerializeField] private Slider m_bgmVolumeSlider;
        [SerializeField] private Slider m_sfxVolumeSlider;

        [Header("Graphics")]
        [SerializeField] private TMP_Dropdown m_resolutionDropdown;
        [SerializeField] private TMP_Dropdown m_qualityDropdown;
        [SerializeField] private Toggle m_fullScreenToggle;
        #endregion

        # region 내부 필드 (Private Fields)
        private GameSettingsManager m_settingsManager;
        private SettingsViewModel m_viewModel;
        private PauseMenuView m_pauseMenuView;
        private IObjectResolver m_container;
        private bool m_isInitialized = false;
        #endregion

        #region 초기화 및 바인딩 (DI)
        [Inject]
        public void Construct(GameSettingsManager settingsManager, VContainer.IObjectResolver container)
        {
            m_settingsManager = settingsManager;
            m_container = container;
        }

        /// <summary>
        /// [기능]: PauseMenuView를 지연 해소(Lazy Resolve)하여 순환 에러를 방지합니다.
        /// </summary>
        private PauseMenuView PauseMenuViewInjected
        {
            get
            {
                if (m_pauseMenuView == null && m_container != null)
                {
                    m_pauseMenuView = m_container.ResolveOrDefault<PauseMenuView>();
                }
                return m_pauseMenuView;
            }
        }
        #endregion

        #region 프로퍼티 (Properties)
        public bool IsPanelOpen => m_settingPanel != null ? m_settingPanel.activeSelf : gameObject.activeSelf;
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        private void Awake()
        {
            if (!m_isInitialized && m_settingsManager != null)
            {
                var logic = new SettingsLogic(m_settingsManager);
                var vm = new SettingsViewModel(logic);
                Initialize(vm);
            }
        }

        private void Update()
        {
            bool isActive = m_settingPanel != null ? m_settingPanel.activeSelf : gameObject.activeSelf;
            if (isActive && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                ClosePanel();
            }
        }

        private void OnDestroy()
        {
            UnbindViewModel();
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        public void OpenPanel()
        {
            if (!m_isInitialized && m_settingsManager != null)
            {
                var logic = new SettingsLogic(m_settingsManager);
                var vm = new SettingsViewModel(logic);
                Initialize(vm);
            }

            if (m_settingPanel != null) m_settingPanel.SetActive(true);
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            
            m_viewModel?.OpenPanel();
        }

        public void ClosePanel()
        {
            m_viewModel?.ClosePanel();
        }

        public void Initialize(SettingsViewModel viewModel)
        {
            if (m_isInitialized) UnbindViewModel();

            m_viewModel = viewModel;
            BindViewModel();
            SetupInitialUI();
            
            m_isInitialized = true;
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        private void BindViewModel()
        {
            m_viewModel.OnSensitivityChanged += UpdateSensitivityUI;
            m_viewModel.OnAudioSettingsChanged += UpdateAudioUI;
            m_viewModel.OnGraphicsSettingsChanged += UpdateGraphicsUI;
            m_viewModel.OnPanelStateChanged += UpdatePanelVisibility;

            if (m_sensitivitySlider != null) m_sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
            if (m_masterVolumeSlider != null) m_masterVolumeSlider.onValueChanged.AddListener(_ => OnAudioVolumeChanged());
            if (m_bgmVolumeSlider != null) m_bgmVolumeSlider.onValueChanged.AddListener(_ => OnAudioVolumeChanged());
            if (m_sfxVolumeSlider != null) m_sfxVolumeSlider.onValueChanged.AddListener(_ => OnAudioVolumeChanged());
            
            if (m_resolutionDropdown != null) m_resolutionDropdown.onValueChanged.AddListener(_ => OnGraphicsChanged());
            if (m_qualityDropdown != null) m_qualityDropdown.onValueChanged.AddListener(_ => OnGraphicsChanged());
            if (m_fullScreenToggle != null) m_fullScreenToggle.onValueChanged.AddListener(_ => OnGraphicsChanged());

            if (m_closeButton != null) m_closeButton.onClick.AddListener(OnCloseButtonClicked);
        }

        private void UnbindViewModel()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnSensitivityChanged -= UpdateSensitivityUI;
                m_viewModel.OnAudioSettingsChanged -= UpdateAudioUI;
                m_viewModel.OnGraphicsSettingsChanged -= UpdateGraphicsUI;
                m_viewModel.OnPanelStateChanged -= UpdatePanelVisibility;
                m_viewModel.Dispose();
            }

            if (m_sensitivitySlider != null) m_sensitivitySlider.onValueChanged.RemoveAllListeners();
            if (m_masterVolumeSlider != null) m_masterVolumeSlider.onValueChanged.RemoveAllListeners();
            if (m_bgmVolumeSlider != null) m_bgmVolumeSlider.onValueChanged.RemoveAllListeners();
            if (m_sfxVolumeSlider != null) m_sfxVolumeSlider.onValueChanged.RemoveAllListeners();
            if (m_resolutionDropdown != null) m_resolutionDropdown.onValueChanged.RemoveAllListeners();
            if (m_qualityDropdown != null) m_qualityDropdown.onValueChanged.RemoveAllListeners();
            if (m_fullScreenToggle != null) m_fullScreenToggle.onValueChanged.RemoveAllListeners();
            if (m_closeButton != null) m_closeButton.onClick.RemoveAllListeners();
        }

        private void SetupInitialUI()
        {
            // Resolution Dropdown Setup
            if (m_resolutionDropdown != null)
            {
                m_resolutionDropdown.ClearOptions();
                List<string> options = new List<string>();
                foreach (var res in Screen.resolutions)
                {
                    options.Add($"{res.width} x {res.height}");
                }
                m_resolutionDropdown.AddOptions(options);
            }

            UpdateSensitivityUI(m_viewModel.Sensitivity);
            UpdateAudioUI(m_viewModel.Audio.MasterVolume, m_viewModel.Audio.BGMVolume, m_viewModel.Audio.SFXVolume);
            UpdateGraphicsUI(m_viewModel.Graphics.ResolutionIndex, m_viewModel.Graphics.QualityIndex, m_viewModel.Graphics.IsFullScreen);
            UpdatePanelVisibility(m_viewModel.IsPanelOpen);
        }

        private void OnSensitivityChanged(float value) => m_viewModel.SetSensitivity(value);

        private void OnAudioVolumeChanged()
        {
            m_viewModel.SetAudioVolume(
                m_masterVolumeSlider ? m_masterVolumeSlider.value : m_viewModel.Audio.MasterVolume,
                m_bgmVolumeSlider ? m_bgmVolumeSlider.value : m_viewModel.Audio.BGMVolume,
                m_sfxVolumeSlider ? m_sfxVolumeSlider.value : m_viewModel.Audio.SFXVolume
            );
        }

        private void OnGraphicsChanged()
        {
            m_viewModel.SetGraphics(
                m_resolutionDropdown ? m_resolutionDropdown.value : m_viewModel.Graphics.ResolutionIndex,
                m_qualityDropdown ? m_qualityDropdown.value : m_viewModel.Graphics.QualityIndex,
                m_fullScreenToggle ? m_fullScreenToggle.isOn : m_viewModel.Graphics.IsFullScreen
            );
        }

        private void OnCloseButtonClicked() => ClosePanel();

        private void UpdateSensitivityUI(float value)
        {
            if (m_sensitivitySlider != null) m_sensitivitySlider.SetValueWithoutNotify(value);
            if (m_sensitivityValueText != null) m_sensitivityValueText.text = value.ToString("F2");
        }

        private void UpdateAudioUI(float master, float bgm, float sfx)
        {
            if (m_masterVolumeSlider != null) m_masterVolumeSlider.SetValueWithoutNotify(master);
            if (m_bgmVolumeSlider != null) m_bgmVolumeSlider.SetValueWithoutNotify(bgm);
            if (m_sfxVolumeSlider != null) m_sfxVolumeSlider.SetValueWithoutNotify(sfx);
        }

        private void UpdateGraphicsUI(int res, int quality, bool full)
        {
            if (m_resolutionDropdown != null) m_resolutionDropdown.SetValueWithoutNotify(res);
            if (m_qualityDropdown != null) m_qualityDropdown.SetValueWithoutNotify(quality);
            if (m_fullScreenToggle != null) m_fullScreenToggle.SetIsOnWithoutNotify(full);
        }

        private void UpdatePanelVisibility(bool isVisible)
        {
            if (m_settingPanel != null) m_settingPanel.SetActive(isVisible);
            else gameObject.SetActive(isVisible);
            
            if (isVisible)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                RestoreCursorState();
            }
        }

        private void RestoreCursorState()
        {
            PauseMenuLogic inputState = m_container != null ? m_container.ResolveOrDefault<PauseMenuLogic>() : null;
            if (inputState != null && inputState.IsInputBlocked)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }
            // 로비(빌드 인덱스 0)가 아닌 경우에만 커서 잠금 처리
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex != 0)
            {
                bool otherPanelOpen = false;

                // [Strict DI]: FindAnyObjectByType 제거. 주입된 m_pauseMenuView를 활용합니다.
                if (PauseMenuViewInjected != null && PauseMenuViewInjected.IsPanelOpen)
                {
                    otherPanelOpen = true;
                }

                if (!otherPanelOpen)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
            }
        }
        #endregion
    }
}

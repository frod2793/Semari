using System;
using System.Collections.Generic;
using GW_Devpirot.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 게임 환경설정(감도, 오디오 볼륨, 해상도, 품질, 전체화면 모드, 리셋)을 표시하고 입력을 ViewModel로 전달하는 View 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class SettingsView : MonoBehaviour
    {
        #region UI 참조 (Inspector) - 기존 필드명 엄격 보존
        [Header("Common")]
        [SerializeField] private GameObject m_settingPanel;
        [SerializeField] private Button m_closeButton;
        [SerializeField] private Button m_resetButton;

        [Header("General")]
        [SerializeField] private Slider m_sensitivitySlider;
        [SerializeField] private TextMeshProUGUI m_sensitivityValueText;

        [Header("Audio")]
        [SerializeField] private Slider m_masterVolumeSlider;
        [SerializeField] private TextMeshProUGUI m_masterVolumeValueText;
        [SerializeField] private Slider m_bgmVolumeSlider;
        [SerializeField] private TextMeshProUGUI m_bgmVolumeValueText;
        [SerializeField] private Slider m_sfxVolumeSlider;
        [SerializeField] private TextMeshProUGUI m_sfxVolumeValueText;

        [Header("Graphics")]
        [SerializeField] private TMP_Dropdown m_resolutionDropdown;
        [SerializeField] private TMP_Dropdown m_qualityDropdown;
        [SerializeField] private Toggle m_fullScreenToggle;
        #endregion

        #region 내부 필드
        private GameSettingsManager m_settingsManager;
        private SettingsViewModel m_viewModel;
        private PauseMenuView m_pauseMenuView;
        private IObjectResolver m_container;
        private bool m_isInitialized = false;

        // UI 이벤트 리스너 캐싱 (RemoveAllListeners 금지 원칙 준수)
        private UnityAction<float> m_sensitivityListener;
        private UnityAction<float> m_masterVolumeListener;
        private UnityAction<float> m_bgmVolumeListener;
        private UnityAction<float> m_sfxVolumeListener;
        private UnityAction<int> m_resolutionListener;
        private UnityAction<int> m_qualityListener;
        private UnityAction<bool> m_fullScreenListener;
        private UnityAction m_closeButtonListener;
        private UnityAction m_resetButtonListener;
        #endregion

        #region 초기화 및 바인딩 (DI)
        /// <summary>
        /// [기능]: VContainer 컨테이너 및 매니저 의존성을 주입받고 ViewModel을 멱등적으로 초기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public void Construct(GameSettingsManager settingsManager, IObjectResolver container)
        {
            m_settingsManager = settingsManager;
            m_container = container;

            EnsureViewModel();
        }

        /// <summary>
        /// [기능]: PauseMenuView를 지연 해소(Lazy Resolve)하여 순환 에러를 방지합니다.
        /// [작성자]: 윤승종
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

        #region 프로퍼티
        /// <summary>
        /// [기능]: 현재 설정 패널이 화면에 활성화되어 있는지 여부를 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public bool IsPanelOpen => m_settingPanel != null ? m_settingPanel.activeSelf : gameObject.activeSelf;
        #endregion

        #region 유니티 생명주기
        /// <summary>
        /// [기능]: 주입 완료된 매니저가 있을 때에만 ViewModel을 초기화하며 직접 씬 검색을 수행하지 않습니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Awake()
        {
            if (m_settingsManager != null)
            {
                EnsureViewModel();
            }
        }

        /// <summary>
        /// [기능]: 패널 활성화 상태에서 Esc 키 입력 시 닫기를 트리거합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Update()
        {
            bool isActive = m_settingPanel != null ? m_settingPanel.activeSelf : gameObject.activeSelf;
            if (isActive && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                ClosePanel();
            }
        }

        /// <summary>
        /// [기능]: 객체 파괴 시 등록된 리스너 및 ViewModel 바인딩을 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            UnbindViewModel();
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 설정 패널을 활성화하고 최신 설정값으로 UI를 갱신합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OpenPanel()
        {
            EnsureViewModel();

            if (m_settingPanel != null) m_settingPanel.SetActive(true);
            if (!gameObject.activeSelf) gameObject.SetActive(true);

            SetupInitialUI();
            m_viewModel?.OpenPanel();
        }

        /// <summary>
        /// [기능]: 설정 패널을 닫고 변경사항을 저장합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ClosePanel()
        {
            m_viewModel?.ClosePanel();
        }

        /// <summary>
        /// [기능]: ViewModel 인스턴스를 주입하여 뷰 바인딩 및 초기 UI 세팅을 완료합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Initialize(SettingsViewModel viewModel)
        {
            if (m_isInitialized) UnbindViewModel();

            m_viewModel = viewModel;
            BindViewModel();
            SetupInitialUI();

            m_isInitialized = true;
        }

        /// <summary>
        /// [기능]: Inspector UnityEvent 연결용 닫기 버튼 콜백 메서드입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void func_OnCloseButtonClicked()
        {
            ClosePanel();
        }

        /// <summary>
        /// [기능]: Inspector UnityEvent 연결용 리셋 버튼 콜백 메서드입니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void func_OnResetButtonClicked()
        {
            m_viewModel?.ResetSettings();
        }
        #endregion

        #region 내부 메서드
        /// <summary>
        /// [기능]: 주입된 GameSettingsManager를 통해 ViewModel을 초기화하며 직접 씬 객체를 검색하지 않습니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void EnsureViewModel()
        {
            if (m_isInitialized && m_viewModel != null) return;

            if (m_settingsManager != null)
            {
                var logic = new SettingsLogic(m_settingsManager);
                var vm = new SettingsViewModel(logic);
                Initialize(vm);
            }
        }

        /// <summary>
        /// [기능]: ViewModel 이벤트 및 UI 리스너를 명시적으로 구독합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void BindViewModel()
        {
            if (m_viewModel == null) return;

            m_viewModel.OnSensitivityChanged += UpdateSensitivityUI;
            m_viewModel.OnAudioSettingsChanged += UpdateAudioUI;
            m_viewModel.OnGraphicsSettingsChanged += UpdateGraphicsUI;
            m_viewModel.OnPanelStateChanged += UpdatePanelVisibility;

            // UI 리스너 캐싱 및 명시 등록
            m_sensitivityListener = OnSensitivityChanged;
            if (m_sensitivitySlider != null) m_sensitivitySlider.onValueChanged.AddListener(m_sensitivityListener);

            m_masterVolumeListener = _ => OnAudioVolumeChanged();
            if (m_masterVolumeSlider != null) m_masterVolumeSlider.onValueChanged.AddListener(m_masterVolumeListener);

            m_bgmVolumeListener = _ => OnAudioVolumeChanged();
            if (m_bgmVolumeSlider != null) m_bgmVolumeSlider.onValueChanged.AddListener(m_bgmVolumeListener);

            m_sfxVolumeListener = _ => OnAudioVolumeChanged();
            if (m_sfxVolumeSlider != null) m_sfxVolumeSlider.onValueChanged.AddListener(m_sfxVolumeListener);

            m_resolutionListener = _ => OnGraphicsChanged();
            if (m_resolutionDropdown != null) m_resolutionDropdown.onValueChanged.AddListener(m_resolutionListener);

            m_qualityListener = _ => OnGraphicsChanged();
            if (m_qualityDropdown != null) m_qualityDropdown.onValueChanged.AddListener(m_qualityListener);

            m_fullScreenListener = _ => OnGraphicsChanged();
            if (m_fullScreenToggle != null) m_fullScreenToggle.onValueChanged.AddListener(m_fullScreenListener);

            m_closeButtonListener = OnCloseButtonClicked;
            if (m_closeButton != null) m_closeButton.onClick.AddListener(m_closeButtonListener);

            m_resetButtonListener = OnResetButtonClicked;
            if (m_resetButton != null) m_resetButton.onClick.AddListener(m_resetButtonListener);
        }

        /// <summary>
        /// [기능]: 등록된 ViewModel 및 UI 리스너를 개별적으로 정확하게 해제합니다 (RemoveAllListeners 배제).
        /// [작성자]: 윤승종
        /// </summary>
        private void UnbindViewModel()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnSensitivityChanged -= UpdateSensitivityUI;
                m_viewModel.OnAudioSettingsChanged -= UpdateAudioUI;
                m_viewModel.OnGraphicsSettingsChanged -= UpdateGraphicsUI;
                m_viewModel.OnPanelStateChanged -= UpdatePanelVisibility;
                m_viewModel.Dispose();
                m_viewModel = null;
            }

            // RemoveAllListeners 대신 개별 RemoveListener 호출로 다른 스크립트의 리스너 보존
            if (m_sensitivitySlider != null && m_sensitivityListener != null)
            {
                m_sensitivitySlider.onValueChanged.RemoveListener(m_sensitivityListener);
                m_sensitivityListener = null;
            }

            if (m_masterVolumeSlider != null && m_masterVolumeListener != null)
            {
                m_masterVolumeSlider.onValueChanged.RemoveListener(m_masterVolumeListener);
                m_masterVolumeListener = null;
            }

            if (m_bgmVolumeSlider != null && m_bgmVolumeListener != null)
            {
                m_bgmVolumeSlider.onValueChanged.RemoveListener(m_bgmVolumeListener);
                m_bgmVolumeListener = null;
            }

            if (m_sfxVolumeSlider != null && m_sfxVolumeListener != null)
            {
                m_sfxVolumeSlider.onValueChanged.RemoveListener(m_sfxVolumeListener);
                m_sfxVolumeListener = null;
            }

            if (m_resolutionDropdown != null && m_resolutionListener != null)
            {
                m_resolutionDropdown.onValueChanged.RemoveListener(m_resolutionListener);
                m_resolutionListener = null;
            }

            if (m_qualityDropdown != null && m_qualityListener != null)
            {
                m_qualityDropdown.onValueChanged.RemoveListener(m_qualityListener);
                m_qualityListener = null;
            }

            if (m_fullScreenToggle != null && m_fullScreenListener != null)
            {
                m_fullScreenToggle.onValueChanged.RemoveListener(m_fullScreenListener);
                m_fullScreenListener = null;
            }

            if (m_closeButton != null && m_closeButtonListener != null)
            {
                m_closeButton.onClick.RemoveListener(m_closeButtonListener);
                m_closeButtonListener = null;
            }

            if (m_resetButton != null && m_resetButtonListener != null)
            {
                m_resetButton.onClick.RemoveListener(m_resetButtonListener);
                m_resetButtonListener = null;
            }

            m_isInitialized = false;
        }

        /// <summary>
        /// [기능]: 드롭다운 목록 옵션을 구축하고 ViewModel 현재 설정값으로 UI 컴포넌트들을 동기화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void SetupInitialUI()
        {
            if (m_viewModel == null) return;

            // 1. 해상도 드롭다운 구축
            if (m_resolutionDropdown != null)
            {
                m_resolutionDropdown.ClearOptions();
                var options = new List<string>(m_viewModel.ResolutionOptions);
                m_resolutionDropdown.AddOptions(options);

                int matchedIndex = SettingsDisplayPolicy.FindBestResolutionIndex(
                    m_viewModel.Resolutions,
                    m_viewModel.Graphics.ResolutionWidth,
                    m_viewModel.Graphics.ResolutionHeight);

                m_resolutionDropdown.SetValueWithoutNotify(matchedIndex);
            }

            // 2. 품질 레벨 드롭다운 구축
            if (m_qualityDropdown != null)
            {
                m_qualityDropdown.ClearOptions();
                var qualityOptions = new List<string>(m_viewModel.QualityOptions);
                m_qualityDropdown.AddOptions(qualityOptions);

                int qIndex = Mathf.Clamp(m_viewModel.Graphics.QualityIndex, 0, Mathf.Max(0, qualityOptions.Count - 1));
                m_qualityDropdown.SetValueWithoutNotify(qIndex);
            }

            // 3. 전체화면 토글
            if (m_fullScreenToggle != null)
            {
                m_fullScreenToggle.SetIsOnWithoutNotify(m_viewModel.Graphics.IsFullScreen);
            }

            // 4. 감도 및 오디오 동기화
            UpdateSensitivityUI(m_viewModel.Sensitivity);
            UpdateAudioUI(m_viewModel.Audio.MasterVolume, m_viewModel.Audio.BGMVolume, m_viewModel.Audio.SFXVolume);
            UpdatePanelVisibility(m_viewModel.IsPanelOpen);
        }

        /// <summary>
        /// [기능]: 감도 슬라이더 값 변경 시 ViewModel에 통지합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnSensitivityChanged(float value) => m_viewModel?.SetSensitivity(value);

        /// <summary>
        /// [기능]: 볼륨 슬라이더 값 변경 시 마스터, BGM, SFX 수치를 ViewModel에 일괄 통지합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnAudioVolumeChanged()
        {
            if (m_viewModel == null) return;

            float master = m_masterVolumeSlider ? m_masterVolumeSlider.value : m_viewModel.Audio.MasterVolume;
            float bgm = m_bgmVolumeSlider ? m_bgmVolumeSlider.value : m_viewModel.Audio.BGMVolume;
            float sfx = m_sfxVolumeSlider ? m_sfxVolumeSlider.value : m_viewModel.Audio.SFXVolume;

            m_viewModel.SetAudioVolume(master, bgm, sfx);
        }

        /// <summary>
        /// [기능]: 그래픽 설정 UI 변경 시 선택된 해상도, 품질, 전체화면 값을 ViewModel에 통지합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnGraphicsChanged()
        {
            if (m_viewModel == null) return;

            int resIndex = m_resolutionDropdown ? m_resolutionDropdown.value : m_viewModel.Graphics.ResolutionIndex;
            int qualityIndex = m_qualityDropdown ? m_qualityDropdown.value : m_viewModel.Graphics.QualityIndex;
            bool isFull = m_fullScreenToggle ? m_fullScreenToggle.isOn : m_viewModel.Graphics.IsFullScreen;

            m_viewModel.SetGraphics(resIndex, qualityIndex, isFull);
        }

        /// <summary>
        /// [기능]: 닫기 버튼 클릭 이벤트를 처리합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnCloseButtonClicked() => ClosePanel();

        /// <summary>
        /// [기능]: 리셋 버튼 클릭 이벤트를 처리합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnResetButtonClicked() => m_viewModel?.ResetSettings();

        /// <summary>
        /// [기능]: 감도 슬라이더 및 수치 텍스트 UI를 갱신합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateSensitivityUI(float value)
        {
            if (m_sensitivitySlider != null) m_sensitivitySlider.SetValueWithoutNotify(value);
            if (m_sensitivityValueText != null) m_sensitivityValueText.text = value.ToString("F2");
        }

        /// <summary>
        /// [기능]: 마스터, BGM, SFX 볼륨 슬라이더 및 수치 퍼센트 텍스트 UI를 갱신합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateAudioUI(float master, float bgm, float sfx)
        {
            if (m_masterVolumeSlider != null) m_masterVolumeSlider.SetValueWithoutNotify(master);
            if (m_masterVolumeValueText != null) m_masterVolumeValueText.text = $"{Mathf.RoundToInt(master * 100f)}%";

            if (m_bgmVolumeSlider != null) m_bgmVolumeSlider.SetValueWithoutNotify(bgm);
            if (m_bgmVolumeValueText != null) m_bgmVolumeValueText.text = $"{Mathf.RoundToInt(bgm * 100f)}%";

            if (m_sfxVolumeSlider != null) m_sfxVolumeSlider.SetValueWithoutNotify(sfx);
            if (m_sfxVolumeValueText != null) m_sfxVolumeValueText.text = $"{Mathf.RoundToInt(sfx * 100f)}%";
        }

        /// <summary>
        /// [기능]: 그래픽 설정 UI 컴포넌트들을 통지 없이 갱신합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateGraphicsUI(int res, int quality, bool full)
        {
            if (m_resolutionDropdown != null) m_resolutionDropdown.SetValueWithoutNotify(res);
            if (m_qualityDropdown != null) m_qualityDropdown.SetValueWithoutNotify(quality);
            if (m_fullScreenToggle != null) m_fullScreenToggle.SetIsOnWithoutNotify(full);
        }

        /// <summary>
        /// [기능]: 패널 활성화 상태 및 마우스 커서 잠금 상태를 갱신합니다.
        /// [작성자]: 윤승종
        /// </summary>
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

        /// <summary>
        /// [기능]: 인게임 환경에서 설정 창이 닫힐 때 마우스 커서 상태를 기존 게임 규칙에 맞춰 복원합니다.
        /// [작성자]: 윤승종
        /// </summary>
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

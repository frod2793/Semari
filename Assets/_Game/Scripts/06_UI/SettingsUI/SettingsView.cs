using UnityEngine;
using UnityEngine.UI;
using TMPro;

using GW_Devpirot.Systems;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 게임 설정을 표시하고 플레이어의 입력을 ViewModel로 전달하는 View 클래스입니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-02-11
    /// [마지막 수정 작성자]: Antigravity
    /// [수정 내용]: README 규칙에 따른 주석 및 리전 정리
    /// </summary>
    public class SettingsView : MonoBehaviour
    {
        #region UI 참조 (Inspector)
        [SerializeField] private Slider m_sensitivitySlider;
        [SerializeField] private TextMeshProUGUI m_sensitivityValueText;
        [SerializeField] private Button m_closeButton;
        [SerializeField] private GameObject m_settingPanel;
        #endregion

        #region 내부 필드 (Private Fields)
        private GameSettingsManager m_settingsManager;
        private SettingsViewModel m_viewModel;
        private bool m_isInitialized = false;
        #endregion

        #region 초기화 및 바인딩 (DI)
        /// <summary>
        /// [기능]: 의존성을 주입합니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public void Construct(GameSettingsManager settingsManager)
        {
            m_settingsManager = settingsManager;
        }
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        private void Awake()
        {
            InitializeReferences();
            // 자가 초기화 (인스펙터 등에서 별도 초기화되지 않았을 경우)
            if (!m_isInitialized && m_settingsManager != null)
            {
                var logic = new SettingsLogic(m_settingsManager);
                var vm = new SettingsViewModel(logic);
                Initialize(vm);
            }
        }

        private void Update()
        {
            // ESC 키로 닫기
            bool isActive = m_settingPanel != null ? m_settingPanel.activeSelf : gameObject.activeSelf;
            if (isActive && Input.GetKeyDown(KeyCode.Escape))
            {
                ClosePanel();
            }
        }

        private void OnDestroy()
        {
            if (m_isInitialized && m_viewModel != null)
            {
                m_viewModel.OnSensitivityChanged -= UpdateSliderValue;
                m_viewModel.OnPanelStateChanged -= UpdatePanelVisibility;
            }
            
            if (m_sensitivitySlider != null)
            {
                m_sensitivitySlider.onValueChanged.RemoveListener(OnSensitivityChanged);
            }
            
            if (m_closeButton != null)
            {
                m_closeButton.onClick.RemoveListener(OnCloseButtonClicked);
            }
        }
        #endregion

        #region 공개 메서드 (Public Methods)
        /// <summary>
        /// [기능]: 설정 패널을 엽니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void OpenPanel()
        {
            if (!m_isInitialized && m_settingsManager != null)
            {
                var logic = new SettingsLogic(m_settingsManager);
                var vm = new SettingsViewModel(logic);
                Initialize(vm);
            }

            if (m_settingPanel != null)
            {
                m_settingPanel.SetActive(true);
            }
            // 스크립트가 실행되려면 GameObject가 활성화되어 있어야 함 (기존 로직 유지)
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            
            m_viewModel?.OpenPanel();
        }

        /// <summary>
        /// [기능]: 설정 패널을 닫습니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void ClosePanel()
        {
            m_viewModel?.ClosePanel();
        }

        /// <summary>
        /// [기능]: ViewModel을 초기화하고 이벤트를 바인딩합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Initialize(SettingsViewModel viewModel)
        {
            m_viewModel = viewModel;
            
            // UI 데이터 바인딩
            m_viewModel.OnSensitivityChanged += UpdateSliderValue;
            m_viewModel.OnPanelStateChanged += UpdatePanelVisibility;
            
            // 이벤트 리스너 등록
            if (m_sensitivitySlider != null)
            {
                m_sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
            }
            
            if (m_closeButton != null)
            {
                m_closeButton.onClick.AddListener(OnCloseButtonClicked);
            }
            
            // 초기 상태 설정
            UpdateSliderValue(m_viewModel.Sensitivity);
            UpdatePanelVisibility(m_viewModel.IsPanelOpen);
            
            m_isInitialized = true;
        }
        #endregion

        #region 내부 메서드 (Private Methods)
        private void InitializeReferences()
        {
            if (m_sensitivitySlider == null) m_sensitivitySlider = GetComponentInChildren<Slider>();
            if (m_sensitivityValueText == null) m_sensitivityValueText = GetComponentInChildren<TextMeshProUGUI>();
            if (m_closeButton == null) m_closeButton = GetComponentInChildren<Button>();
        }

        private void OnSensitivityChanged(float value)
        {
            m_viewModel.SetSensitivity(value);
            UpdateValueText(value);
        }

        private void OnCloseButtonClicked()
        {
            ClosePanel();
        }

        private void UpdateSliderValue(float value)
        {
            if (m_sensitivitySlider != null) m_sensitivitySlider.value = value;
        }

        private void UpdateValueText(float value)
        {
            if (m_sensitivityValueText != null) m_sensitivityValueText.text = value.ToString("F2");
        }

        private void UpdatePanelVisibility(bool isVisible)
        {
            if (m_settingPanel != null) m_settingPanel.SetActive(isVisible);
            else gameObject.SetActive(isVisible);
            
            if (isVisible)
            {
                UpdateSliderValue(m_viewModel.Sensitivity);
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
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex != 0)
            {
                bool otherPanelOpen = false;
                var inGameUI = FindFirstObjectByType<InGameUIView>();

                if (inGameUI != null)
                {
                    // ViewModel이 아직 초기화되지 않았을 경우를 대비한 안전한 접근
                    otherPanelOpen = inGameUI.IsPlayerListActive();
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

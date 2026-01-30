using UnityEngine;
using UnityEngine.UI;
using TMPro; // TextMeshPro를 위한 네임스페이스
using GW_Devpirot.Systems;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 설정 패널(Setting Penal)의 UI 요소들을 제어하고 GameSettingsManager와 연동합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class SettingsUI : MonoBehaviour
    {
        [Header("UI 요소 (References)")]
        [SerializeField] private Slider m_sensitivitySlider;
        [SerializeField] private TextMeshProUGUI m_sensitivityValueText;
        [SerializeField] private Button m_closeButton;



        private void Start()
        {
            InitializeUI();
        }

        private void Update()
        {
            // ESC 키로 닫기 (활성화 상태일 때만)
            if (Input.GetKeyDown(KeyCode.Escape) && gameObject.activeInHierarchy)
            {
                ClosePanel();
            }
        }

        private void InitializeUI()
        {
            // 1. 슬라이더 참조가 없으면 자식에서 찾기 (자동 할당)
            if (m_sensitivitySlider == null)
            {
                m_sensitivitySlider = GetComponentInChildren<Slider>();
            }

            // [New] 닫기 버튼 참조가 없으면 자식에서 찾기
            if (m_closeButton == null)
            {
                // 이름으로 찾거나 컴포넌트로 찾기 (여기서는 컴포넌트로 찾되, 슬라이더의 핸들 등 다른 버튼과 혼동되지 않도록 주의)
                // 보통 닫기 버튼은 별도 명명되므로 Transform.Find 사용 권장
                var btnTrans = transform.Find("CloseButton");
                if (btnTrans != null)
                {
                    m_closeButton = btnTrans.GetComponent<Button>();
                }
            }

            // 2. 초기값 설정 (GameSettingsManager -> UI)
            if (GameSettingsManager.Instance != null && m_sensitivitySlider != null)
            {
                float currentSensitivity = GameSettingsManager.Instance.MouseSensitivity;
                m_sensitivitySlider.value = currentSensitivity;
                UpdateValueText(currentSensitivity);

                // 이벤트 리스너 등록
                m_sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
            }

            // [New] 닫기 버튼 리스너
            if (m_closeButton != null)
            {
                m_closeButton.onClick.AddListener(ClosePanel);
            }
        }

        public void OnSensitivityChanged(float value)
        {
            // 3. 값 변경 (UI -> GameSettingsManager)
            if (GameSettingsManager.Instance != null)
            {
                GameSettingsManager.Instance.MouseSensitivity = value;
                Debug.Log($"[SettingsUI] 마우스 감도 변경: {value}");
            }
            UpdateValueText(value);
        }

        private void UpdateValueText(float value)
        {
            if (m_sensitivityValueText != null)
            {
                m_sensitivityValueText.text = value.ToString("F2"); // 소수점 둘째자리까지 표시
            }
        }

        public void OpenPanel()
        {
            Debug.Log("[SettingsUI] 패널 활성화");
            gameObject.SetActive(true);
            
            // 패널이 열릴 때 UI 초기화 (슬라이더 값 등 최신화)
            InitializeUI();

            // 마우스 커서 해제
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void ClosePanel()
        {
            Debug.Log("[SettingsUI] 패널 비활성화");
            gameObject.SetActive(false);

            // 마우스 커서 잠금 (인게임 상황 반영)
            // 로비(0번 씬)가 아니고, 다른 UI 패널이 열려있지 않을 때만 커서 잠금
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex != 0)
            {
                // 인게임 UI 매니저의 플레이어 리스트 패널이 열려있는지 확인
                bool otherPanelOpen = false;
                var inGameUI = FindAnyObjectByType<InGameUIManager>();
                if (inGameUI != null && inGameUI.IsPlayerListActive())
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
    }
}

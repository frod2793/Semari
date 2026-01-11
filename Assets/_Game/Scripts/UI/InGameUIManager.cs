using System.Collections.Generic;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;

using GW_Devpirot.Network;
using GW_Devpirot.Player;
using GW_Devpirot.Systems;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 인게임 UI를 관리하는 매니저 클래스입니다.
    /// 플레이어 목록 표시, 게임 나가기, 패널 토글 및 입력 잠금 기능을 처리합니다.
    /// [작성자]: 윤승종
    /// </summary>
public class InGameUIManager : MonoBehaviour
{
    [Header("UI 참조 (UI References)")]
    [FormerlySerializedAs("_playerListPanel")]
    [SerializeField] private GameObject m_playerListPanel;        // 플레이어 목록 전체 패널 (Toggle 대상)

    [FormerlySerializedAs("_playerListContent")]
    [SerializeField] private Transform m_playerListContent;       // ScrollView의 Content

    [FormerlySerializedAs("_playerListItemPrefab")]
    [SerializeField] private GameObject m_playerListItemPrefab;   // 플레이어 목록 아이템 프리펩

    [FormerlySerializedAs("_leaveButton")]
    [SerializeField] private Button m_leaveButton;                // 나가기 버튼

    [FormerlySerializedAs("_toggleListButton")]
    [SerializeField] private Button m_toggleListButton;           // 패널 열기/닫기 토글 버튼

    [Header("설정 (Settings)")]
    [SerializeField] private Slider m_sensitivitySlider;         // 마우스 감도 슬라이더
    [SerializeField] private TMP_Text m_sensitivityValueText;    // 감도 수치 텍스트

    // 플레이어 목록 관리를 위한 딕셔너리
    private Dictionary<PlayerRef, GameObject> m_playerListEntries = new Dictionary<PlayerRef, GameObject>();

    #region 유니티 생명주기 (Unity Lifecycle)
    /// <summary>
    /// [기능]: 초기화 및 이벤트 구독을 수행합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void Start()
    {
        // 버튼 델리게이트 연결
        if (m_leaveButton != null)
        {
            m_leaveButton.onClick.AddListener(OnLeaveGameClicked);
        }

        if (m_toggleListButton != null)
        {
            m_toggleListButton.onClick.AddListener(OnToggleListClicked);
        }

        // 감도 슬라이더 초기화
        InitializeSettingsUI();

        // 초기 상태: 패널 닫기 (선택 사항)
        // if (m_playerListPanel != null) m_playerListPanel.SetActive(false);

        // NetworkManager 이벤트 구독
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoinedEvent += OnPlayerJoined;
            NetworkManager.Instance.OnPlayerLeftEvent += OnPlayerLeft;

            // 이미 접속해 있는 플레이어들을 위해 초기화
            if (NetworkManager.Instance.Runner != null && NetworkManager.Instance.Runner.IsRunning)
            {
                foreach (var player in NetworkManager.Instance.Runner.ActivePlayers)
                {
                    AddPlayerToList(player);
                }
            }
        }
    }

    /// <summary>
    /// [기능]: 객체 파괴 시 이벤트 구독을 해제합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void OnDestroy()
    {
        // 이벤트 구독 해제
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnPlayerJoinedEvent -= OnPlayerJoined;
            NetworkManager.Instance.OnPlayerLeftEvent -= OnPlayerLeft;
        }

        if (m_leaveButton != null) m_leaveButton.onClick.RemoveListener(OnLeaveGameClicked);
        if (m_toggleListButton != null) m_toggleListButton.onClick.RemoveListener(OnToggleListClicked);
        
        if (m_sensitivitySlider != null) m_sensitivitySlider.onValueChanged.RemoveListener(OnSensitivityChanged);
    }

    /// <summary>
    /// [기능]: 매 프레임 입력(Tab 키)을 감지합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void Update()
    {
        // 탭 키 입력 감지 (New Input System 직접 체크)
        // 패널이 열려 있어도 PlayerInput이 비활성화되지만, Keyboard.current는 동작하므로 이를 감지합니다.
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
        {
            TogglePlayerList();
        }
    }

    /// <summary>
    /// [기능]: 활성화 시 닉네임 변경 이벤트를 구독합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void OnEnable()
    {
        NetworkCharacterBridge.OnNicknameChanged += OnNicknameChanged;
    }

    /// <summary>
    /// [기능]: 비활성화 시 닉네임 변경 이벤트를 구독 해제합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void OnDisable()
    {
        NetworkCharacterBridge.OnNicknameChanged -= OnNicknameChanged;
    }
    #endregion

    #region 네트워크 이벤트 핸들러 (Network Event Handlers)
    /// <summary>
    /// [기능]: 플레이어 입장 시 목록에 추가합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화 및 기능 구현
    /// </summary>
    private void OnPlayerJoined(NetworkRunner runner, PlayerRef player)
    {
        AddPlayerToList(player);
    }

    /// <summary>
    /// [기능]: 플레이어 퇴장 시 목록에서 제거합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화 및 기능 구현
    /// </summary>
    private void OnPlayerLeft(NetworkRunner runner, PlayerRef player)
    {
        RemovePlayerFromList(player);
    }

    /// <summary>
    /// [기능]: 닉네임 변경 시 목록 UI를 갱신합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 이벤트 핸들러 연결
    /// </summary>
    private void OnNicknameChanged(NetworkCharacterBridge bridge)
    {
        // 최적화: 특정 플레이어의 항목만 갱신할 수도 있지만, 안전하게 전체 갱신 호출
        RefreshPlayerNames();
    }
    #endregion

    #region 목록 관리 (List Management)
    /// <summary>
    /// [기능]: UI 목록에 플레이어 항목을 추가합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void AddPlayerToList(PlayerRef player)
    {
        if (m_playerListEntries.ContainsKey(player)) return;

        if (m_playerListItemPrefab != null && m_playerListContent != null)
        {
            GameObject entry = Instantiate(m_playerListItemPrefab, m_playerListContent);
            m_playerListEntries.Add(player, entry);
            UpdateEntryText(player, entry);
        }
    }

    /// <summary>
    /// [기능]: 목록 아이템의 텍스트(닉네임 등)를 갱신합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 로컬/원격 플레이어 닉네임 표시 로직 통합
    /// </summary>
    private void UpdateEntryText(PlayerRef player, GameObject entry)
    {
        // 기본값: Player [ID]
        string displayName = $"Player {player.PlayerId}";
        
        // [Feature] 내 닉네임은 로컬 저장소에서 즉시 가져옵니다.
        if (player == NetworkManager.Instance.Runner.LocalPlayer)
        {
            if (NetworkManager.Instance != null && !string.IsNullOrEmpty(NetworkManager.Instance.LocalNickname))
            {
                displayName = NetworkManager.Instance.LocalNickname;
            }
        }
        else
        {
            // 현재 씬의 캐릭터들 검색 (최적화: Static Registry 사용)
            // NetworkCharacterBridge.ActiveInstances를 순회하여 O(N)으로 단축 (이전: FindObjectsByType Scenegraph 전체 탐색)
            foreach (var character in NetworkCharacterBridge.ActiveInstances)
            {
                if (character != null && character.Object != null && character.Object.InputAuthority == player)
                {
                    // 유효한 닉네임이 있으면 덮어쓰기
                    string nick = character.Nickname.ToString();
                    if (!string.IsNullOrEmpty(nick))
                    {
                        displayName = nick;
                    }
                    break;
                }
            }
        }

        // 자기 자신 표시 추가
        if (player == NetworkManager.Instance.Runner.LocalPlayer)
        {
            displayName += " (You)";
        }

        // UI 컴포넌트에 텍스트 적용 (TMP > Legacy Text)
        var tmpText = entry.GetComponentInChildren<TMP_Text>();
        if (tmpText != null)
        {
            tmpText.text = displayName;
        }
        else
        {
            var legacyText = entry.GetComponentInChildren<Text>();
            if (legacyText != null)
            {
                legacyText.text = displayName;
            }
        }
    }

    /// <summary>
    /// [기능]: 패널이 열릴 때 호출되어 목록 내 모든 플레이어의 닉네임을 최신화합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    public void RefreshPlayerNames()
    {
        foreach (var kvp in m_playerListEntries)
        {
            if (kvp.Value != null)
            {
                UpdateEntryText(kvp.Key, kvp.Value);
            }
        }
    }

    /// <summary>
    /// [기능]: UI 목록에서 플레이어 항목을 제거합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void RemovePlayerFromList(PlayerRef player)
    {
        if (m_playerListEntries.TryGetValue(player, out GameObject entry))
        {
            Destroy(entry);
            m_playerListEntries.Remove(player);
        }
    }
    #endregion

    #region UI 액션 및 입력 제어 (UI Actions & Input Control)
    /// <summary>
    /// [기능]: 게임 종료 버튼 클릭 시 호출됩니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void OnLeaveGameClicked()
    {
        if (NetworkManager.Instance != null && NetworkManager.Instance.Runner != null)
        {
            Debug.Log("[InGameUIManager] 게임 종료 중... (Leaving Game)");
            NetworkManager.Instance.Runner.Shutdown();
            SceneManager.LoadScene(0); // 타이틀 화면으로 이동
        }
    }

    /// <summary>
    /// [기능]: 토글 버튼 클릭 시 호출됩니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void OnToggleListClicked()
    {
        TogglePlayerList();
    }

    /// <summary>
    /// [기능]: 플레이어 목록 패널을 열거나 닫습니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void TogglePlayerList()
    {
        if (m_playerListPanel != null)
        {
            bool isActive = !m_playerListPanel.activeSelf;
            m_playerListPanel.SetActive(isActive);

            // [Feature] 패널 열릴 때 닉네임 목록 최신화
            if (isActive)
            {
                RefreshPlayerNames();
            }

            // 커서 및 입력 제어
            SetCursorAndInputState(isActive);
        }
    }

    /// <summary>
    /// [기능]: UI 상태에 따라 커서 및 플레이어 입력을 제어합니다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-01-10
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 초기 문서화
    /// </summary>
    private void SetCursorAndInputState(bool isOpen)
    {
        // 1. 커서 상태 설정
        if (isOpen)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        // 2. 플레이어 조작(이동, 회전) 제어
        if (NetworkManager.Instance != null && NetworkManager.Instance.LocalInput != null)
        {
            var starterInput = NetworkManager.Instance.LocalInput;
            var playerInputComponent = starterInput.GetComponent<PlayerInput>();

            if (isOpen)
            {
                // UI 열림 -> 입력 차단
                if (playerInputComponent != null) playerInputComponent.DeactivateInput();
                
                // 잔여 입력 초기화 (멈춤)
                starterInput.MoveInput = Vector2.zero;
                starterInput.LookInput = Vector2.zero;
                starterInput.JumpInput = false;
                starterInput.SprintInput = false;
                
                // (Optional) StarterAssetsInputs 내부 편의 변수도 제어
                starterInput.CursorInputForLook = false; 
            }
            else
            {
                // UI 닫힘 -> 입력 재개
                if (playerInputComponent != null) playerInputComponent.ActivateInput();
                starterInput.CursorInputForLook = true;
            }
        }
    }

    /// <summary>
    /// [기능]: 설정 UI 초기화 (슬라이더 값 등)
    /// </summary>
    private void InitializeSettingsUI()
    {
        if (m_sensitivitySlider != null && GameSettingsManager.Instance != null)
        {
            m_sensitivitySlider.value = GameSettingsManager.Instance.MouseSensitivity;
            UpdateSensitivityText(m_sensitivitySlider.value);
            m_sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
        }
    }

    private void OnSensitivityChanged(float value)
    {
        if (GameSettingsManager.Instance != null)
        {
            GameSettingsManager.Instance.MouseSensitivity = value;
            UpdateSensitivityText(value);
        }
    }

    private void UpdateSensitivityText(float value)
    {
        if (m_sensitivityValueText != null)
        {
            m_sensitivityValueText.text = value.ToString("F2");
        }
    }
    #endregion
}
}

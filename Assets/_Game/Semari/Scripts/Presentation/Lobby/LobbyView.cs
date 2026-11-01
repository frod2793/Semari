using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Semari.Presentation.Lobby
{
    /// <summary>
    /// [기능]: 로비 UI View. 입력·표시·수명만 담당하고 모든 판단은 LobbyViewModel에 위임한다.
    /// [작성자]: 윤승종
    /// [수정 날짜]: 2026-10-29
    /// [마지막 수정 작성자]: 윤승종
    /// [수정 내용]: 방 패널, 3개 슬롯 텍스트, 동물 3종 버튼, 준비·시작 버튼 직렬화 및 바인딩 추가
    /// </summary>
    public sealed class LobbyView : MonoBehaviour
    {
        #region UI 참조 (Inspector)
        [SerializeField] private TMP_InputField m_roomCodeInput;
        [SerializeField] private Button m_createButton;
        [SerializeField] private Button m_joinButton;
        [SerializeField] private Button m_leaveButton;
        [SerializeField] private TMP_Text m_statusText;

        [SerializeField] private GameObject m_roomPanel;
        [SerializeField] private TMP_Text[] m_slotTexts;
        [SerializeField] private Button[] m_animalButtons;
        [SerializeField] private Button m_readyButton;
        [SerializeField] private TMP_Text m_readyLabel;
        [SerializeField] private Button m_startButton;
        #endregion

        #region 내부 필드 (Private Fields)
        private LobbyViewModel m_viewModel;
        private bool m_isBound;
        private readonly string[] m_slotLabels = new string[3];
        #endregion

        /// <summary>
        /// [기능]: VContainer 주입 지점. 주입이 OnEnable보다 늦어도 이미 활성 상태면 여기서 바인딩한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public void Construct(LobbyViewModel viewModel)
        {
            m_viewModel = viewModel;
            if (isActiveAndEnabled)
            {
                Bind();
            }
        }

        #region 유니티 생명주기 (Unity Lifecycle)
        /// <summary>
        /// [기능]: 오브젝트 활성화 시 ViewModel이 주입되어 있으면 UI를 바인딩한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnEnable()
        {
            if (m_viewModel != null)
            {
                Bind();
            }
        }

        /// <summary>
        /// [기능]: 오브젝트 비활성화 시 UI 리스너 및 이벤트 구독을 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDisable()
        {
            Unbind();
        }
        #endregion

        #region 바인딩 (Binding)
        /// <summary>
        /// [기능]: 직렬화 참조를 검증하고 버튼 클릭 리스너 및 ViewModel 이벤트를 등록한 뒤 초기 상태를 발행한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Bind()
        {
            if (m_isBound)
            {
                return;
            }
            if (m_roomCodeInput == null || m_createButton == null || m_joinButton == null ||
                m_leaveButton == null || m_statusText == null || m_roomPanel == null ||
                m_readyButton == null || m_readyLabel == null || m_startButton == null ||
                m_slotTexts == null || m_slotTexts.Length != 3 ||
                m_animalButtons == null || m_animalButtons.Length != 3)
            {
                Debug.LogError($"[LobbyView] 직렬화 참조가 누락되었습니다: {name}. BuildSemariLobbyScene으로 씬을 다시 생성하거나 Inspector 연결을 확인하세요.");
                return;
            }

            for (int i = 0; i < 3; i++)
            {
                if (m_slotTexts[i] == null || m_animalButtons[i] == null)
                {
                    Debug.LogError($"[LobbyView] 슬롯 또는 동물 버튼 참조가 누락되었습니다 (인덱스 {i}): {name}.");
                    return;
                }
            }

            m_isBound = true;
            m_createButton.onClick.AddListener(func_OnCreateClicked);
            m_joinButton.onClick.AddListener(func_OnJoinClicked);
            m_leaveButton.onClick.AddListener(func_OnLeaveClicked);

            m_animalButtons[0].onClick.AddListener(func_OnDogClicked);
            m_animalButtons[1].onClick.AddListener(func_OnCatClicked);
            m_animalButtons[2].onClick.AddListener(func_OnHamsterClicked);
            m_readyButton.onClick.AddListener(func_OnReadyClicked);
            m_startButton.onClick.AddListener(func_OnStartClicked);

            m_viewModel.StatusTextChanged += HandleStatusText;
            m_viewModel.CanConnectChanged += HandleCanConnect;
            m_viewModel.CanLeaveChanged += HandleCanLeave;

            m_viewModel.SlotTextChanged += HandleSlotText;
            m_viewModel.SlotLinkTextChanged += HandleSlotLinkText;
            m_viewModel.AnimalButtonChanged += HandleAnimalButton;
            m_viewModel.ReadyButtonChanged += HandleReadyButton;
            m_viewModel.StartButtonChanged += HandleStartButton;
            m_viewModel.RoomPanelVisibleChanged += HandleRoomPanelVisible;

            m_viewModel.PublishCurrent();
        }

        /// <summary>
        /// [기능]: 등록된 모든 버튼 클릭 리스너와 ViewModel 이벤트 구독을 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Unbind()
        {
            if (!m_isBound)
            {
                return;
            }
            m_isBound = false;

            if (m_createButton != null)
            {
                m_createButton.onClick.RemoveListener(func_OnCreateClicked);
            }
            if (m_joinButton != null)
            {
                m_joinButton.onClick.RemoveListener(func_OnJoinClicked);
            }
            if (m_leaveButton != null)
            {
                m_leaveButton.onClick.RemoveListener(func_OnLeaveClicked);
            }

            if (m_animalButtons != null && m_animalButtons.Length == 3)
            {
                if (m_animalButtons[0] != null)
                {
                    m_animalButtons[0].onClick.RemoveListener(func_OnDogClicked);
                }
                if (m_animalButtons[1] != null)
                {
                    m_animalButtons[1].onClick.RemoveListener(func_OnCatClicked);
                }
                if (m_animalButtons[2] != null)
                {
                    m_animalButtons[2].onClick.RemoveListener(func_OnHamsterClicked);
                }
            }
            if (m_readyButton != null)
            {
                m_readyButton.onClick.RemoveListener(func_OnReadyClicked);
            }
            if (m_startButton != null)
            {
                m_startButton.onClick.RemoveListener(func_OnStartClicked);
            }

            if (m_viewModel != null)
            {
                m_viewModel.StatusTextChanged -= HandleStatusText;
                m_viewModel.CanConnectChanged -= HandleCanConnect;
                m_viewModel.CanLeaveChanged -= HandleCanLeave;

                m_viewModel.SlotTextChanged -= HandleSlotText;
                m_viewModel.SlotLinkTextChanged -= HandleSlotLinkText;
                m_viewModel.AnimalButtonChanged -= HandleAnimalButton;
                m_viewModel.ReadyButtonChanged -= HandleReadyButton;
                m_viewModel.StartButtonChanged -= HandleStartButton;
                m_viewModel.RoomPanelVisibleChanged -= HandleRoomPanelVisible;
            }
        }
        #endregion

        #region UI 콜백 (UI Callbacks)
        /// <summary>
        /// [기능]: 방 만들기 버튼 클릭 시 ViewModel의 비동기 생성을 호출한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void func_OnCreateClicked()
        {
            m_viewModel.CreateRoomAsync(m_roomCodeInput.text, destroyCancellationToken).Forget();
        }

        /// <summary>
        /// [기능]: 참가 버튼 클릭 시 ViewModel의 비동기 참가를 호출한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void func_OnJoinClicked()
        {
            m_viewModel.JoinRoomAsync(m_roomCodeInput.text, destroyCancellationToken).Forget();
        }

        /// <summary>
        /// [기능]: 나가기 버튼 클릭 시 ViewModel의 비동기 퇴장을 호출한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void func_OnLeaveClicked()
        {
            m_viewModel.LeaveAsync().Forget();
        }

        /// <summary>
        /// [기능]: 강아지 선택 버튼 클릭 시 동물 선택을 요청한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void func_OnDogClicked()
        {
            m_viewModel.SelectAnimal(0);
        }

        /// <summary>
        /// [기능]: 고양이 선택 버튼 클릭 시 동물 선택을 요청한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void func_OnCatClicked()
        {
            m_viewModel.SelectAnimal(1);
        }

        /// <summary>
        /// [기능]: 햄스터 선택 버튼 클릭 시 동물 선택을 요청한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void func_OnHamsterClicked()
        {
            m_viewModel.SelectAnimal(2);
        }

        /// <summary>
        /// [기능]: 준비 버튼 클릭 시 준비 토글을 요청한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void func_OnReadyClicked()
        {
            m_viewModel.ToggleReady();
        }

        /// <summary>
        /// [기능]: 시작 버튼 클릭 시 호스트 레벨 진입을 비동기 호출한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void func_OnStartClicked()
        {
            m_viewModel.StartLevelAsync().Forget();
        }
        #endregion

        #region 표시 (Presentation)
        /// <summary>
        /// [기능]: 상태 텍스트 UI를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleStatusText(string text)
        {
            m_statusText.text = text;
        }

        /// <summary>
        /// [기능]: 방 만들기/참가 버튼 및 방 코드 입력 상자의 상호작용 가능 여부를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleCanConnect(bool canConnect)
        {
            m_createButton.interactable = canConnect;
            m_joinButton.interactable = canConnect;
            m_roomCodeInput.interactable = canConnect;
        }

        /// <summary>
        /// [기능]: 나가기 버튼의 상호작용 가능 여부를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleCanLeave(bool canLeave)
        {
            m_leaveButton.interactable = canLeave;
        }

        /// <summary>
        /// [기능]: 특정 슬롯의 텍스트 UI를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleSlotText(int index, string text)
        {
            if (index >= 0 && index < m_slotTexts.Length && m_slotTexts[index] != null)
            {
                m_slotLabels[index] = text;
                m_slotTexts[index].text = text;
            }
        }

        /// <summary>
        /// [기능]: 기존 슬롯 텍스트 아래에 연결 상태 한 줄을 표시한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleSlotLinkText(int index, string text)
        {
            if (index >= 0 && index < m_slotTexts.Length && m_slotTexts[index] != null)
            {
                m_slotTexts[index].text = text.Length > 0 ? $"{m_slotLabels[index]}\n{text}" : m_slotLabels[index];
            }
        }

        /// <summary>
        /// [기능]: 특정 동물 버튼의 상호작용 가능 여부를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleAnimalButton(int index, bool interactable)
        {
            if (index >= 0 && index < m_animalButtons.Length && m_animalButtons[index] != null)
            {
                m_animalButtons[index].interactable = interactable;
            }
        }

        /// <summary>
        /// [기능]: 준비 버튼의 상호작용 가능 여부 및 레이블 텍스트를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleReadyButton(bool interactable, string label)
        {
            if (m_readyButton != null)
            {
                m_readyButton.interactable = interactable;
            }
            if (m_readyLabel != null)
            {
                m_readyLabel.text = label;
            }
        }

        /// <summary>
        /// [기능]: 시작 버튼의 표시 여부 및 상호작용 가능 여부를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleStartButton(bool visible, bool interactable)
        {
            if (m_startButton != null)
            {
                m_startButton.gameObject.SetActive(visible);
                m_startButton.interactable = interactable;
            }
        }

        /// <summary>
        /// [기능]: 방 패널의 표시 여부를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleRoomPanelVisible(bool visible)
        {
            if (m_roomPanel != null)
            {
                m_roomPanel.SetActive(visible);
            }
        }
        #endregion
    }
}

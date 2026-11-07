using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;
using Semari.Core.Domain;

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
        [SerializeField] private TMP_Text[] m_cardNicknames;
        [SerializeField] private TMP_Text[] m_cardReadyLabels;
        [SerializeField] private TMP_Text[] m_cardSelfLabels;
        [SerializeField] private Button[] m_animalButtons;
        [SerializeField] private Button m_readyButton;
        [SerializeField] private TMP_Text m_readyLabel;
        [SerializeField] private Button m_startButton;
        [SerializeField] private TMP_InputField m_nicknameInput;
        [SerializeField] private Button m_nicknameButton;
        [SerializeField] private Button[] m_swapButtons;
        [SerializeField] private GameObject m_swapPanel;
        [SerializeField] private TMP_Text m_swapText;
        [SerializeField] private Button m_swapAcceptButton;
        [SerializeField] private Button m_swapDeclineButton;
        [SerializeField] private Button m_inviteButton;
        [SerializeField] private Button m_copyCodeButton;
        [SerializeField] private TMP_InputField m_inviteText;
        [SerializeField] private Button m_otherRoomButton;
        [SerializeField] private GameObject m_otherRoomPanel;
        [SerializeField] private TMP_InputField m_otherRoomCodeInput;
        [SerializeField] private Button m_otherRoomJoinButton;
        [SerializeField] private Button m_otherRoomCreateButton;
        [SerializeField] private Button m_otherRoomCloseButton;
        [SerializeField] private Button m_helpButton;
        [SerializeField] private GameObject m_helpPanel;
        [SerializeField] private TMP_Text m_helpText;
        [SerializeField] private Button m_helpCloseButton;
        [SerializeField] private Button m_settingsButton;
        [SerializeField] private GameObject m_settingsPanel;
        [SerializeField] private Button m_settingsCloseButton;
        [SerializeField] private Button m_firstPersonButton;
        [SerializeField] private Button m_thirdPersonButton;
        [SerializeField] private GameObject m_selectionPanel;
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

            BindUi261105(true);
            if (m_viewModel.IsUiMode)
            {
                foreach (Button button in m_animalButtons)
                {
                    if (button != null)
                    {
                        button.gameObject.SetActive(false);
                    }
                }
                if (m_startButton != null) m_startButton.gameObject.SetActive(false);
            }
            if (m_inviteText != null) m_inviteText.readOnly = true;
            if (m_helpText != null) m_helpText.text = "준비 버튼을 눌러 게임을 시작하세요. 다른 플레이어에게 역할 교환을 요청할 수 있습니다. 모두 준비한 뒤 같은 스테이지를 선택하세요.";
            m_viewModel.PublishCurrent();
            m_viewModel.EnterAsync(destroyCancellationToken).Forget();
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
            BindUi261105(false);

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

        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void BindUi261105(bool bind)
        {
            if (bind)
            {
                if (m_nicknameButton != null)
                {
                    m_nicknameButton.onClick.AddListener(func_OnEditNicknameClicked);
                }

                if (m_swapButtons != null && m_swapButtons.Length >= 3)
                {
                    if (m_swapButtons[0] != null)
                    {
                        m_swapButtons[0].onClick.AddListener(func_OnSwap0);
                    }

                    if (m_swapButtons[1] != null)
                    {
                        m_swapButtons[1].onClick.AddListener(func_OnSwap1);
                    }

                    if (m_swapButtons[2] != null)
                    {
                        m_swapButtons[2].onClick.AddListener(func_OnSwap2);
                    }
                }

                if (m_swapAcceptButton != null)
                {
                    m_swapAcceptButton.onClick.AddListener(func_OnSwapAccepted);
                }

                if (m_swapDeclineButton != null)
                {
                    m_swapDeclineButton.onClick.AddListener(func_OnSwapDeclined);
                }

                if (m_inviteButton != null)
                {
                    m_inviteButton.onClick.AddListener(func_OnInviteClicked);
                }

                if (m_copyCodeButton != null)
                {
                    m_copyCodeButton.onClick.AddListener(func_OnCopyCodeClicked);
                }

                if (m_otherRoomButton != null)
                {
                    m_otherRoomButton.onClick.AddListener(func_OnOtherRoomClicked);
                }

                if (m_helpButton != null)
                {
                    m_helpButton.onClick.AddListener(func_OnHelpClicked);
                }

                if (m_settingsButton != null)
                {
                    m_settingsButton.onClick.AddListener(func_OnSettingsClicked);
                }

                if (m_firstPersonButton != null)
                {
                    m_firstPersonButton.onClick.AddListener(func_OnFirstPerson);
                }

                if (m_thirdPersonButton != null)
                {
                    m_thirdPersonButton.onClick.AddListener(func_OnThirdPerson);
                }

                m_viewModel.SwapButtonChanged += HandleSwapButton;
                m_viewModel.SwapPromptChanged += HandleSwapPrompt;
                m_viewModel.InviteStatusChanged += HandleInviteStatus;
                m_viewModel.SelectionVisibleChanged += HandleSelectionVisible;
                m_viewModel.ShareTextChanged += HandleShareText;
                if (m_otherRoomJoinButton != null)
                {
                    m_otherRoomJoinButton.onClick.AddListener(func_OnOtherRoomJoin);
                }

                if (m_otherRoomCreateButton != null)
                {
                    m_otherRoomCreateButton.onClick.AddListener(func_OnOtherRoomCreate);
                }

                if (m_otherRoomCloseButton != null)
                {
                    m_otherRoomCloseButton.onClick.AddListener(func_OnOtherRoomClose);
                }

                if (m_helpCloseButton != null)
                {
                    m_helpCloseButton.onClick.AddListener(func_OnHelpClose);
                }

                if (m_settingsCloseButton != null)
                {
                    m_settingsCloseButton.onClick.AddListener(func_OnSettingsClose);
                }
            }
            else
            {
                if (m_nicknameButton != null)
                {
                    m_nicknameButton.onClick.RemoveListener(func_OnEditNicknameClicked);
                }

                if (m_swapButtons != null && m_swapButtons.Length >= 3)
                {
                    if (m_swapButtons[0] != null)
                    {
                        m_swapButtons[0].onClick.RemoveListener(func_OnSwap0);
                    }

                    if (m_swapButtons[1] != null)
                    {
                        m_swapButtons[1].onClick.RemoveListener(func_OnSwap1);
                    }

                    if (m_swapButtons[2] != null)
                    {
                        m_swapButtons[2].onClick.RemoveListener(func_OnSwap2);
                    }
                }

                if (m_swapAcceptButton != null)
                {
                    m_swapAcceptButton.onClick.RemoveListener(func_OnSwapAccepted);
                }

                if (m_swapDeclineButton != null)
                {
                    m_swapDeclineButton.onClick.RemoveListener(func_OnSwapDeclined);
                }

                if (m_inviteButton != null)
                {
                    m_inviteButton.onClick.RemoveListener(func_OnInviteClicked);
                }

                if (m_copyCodeButton != null)
                {
                    m_copyCodeButton.onClick.RemoveListener(func_OnCopyCodeClicked);
                }

                if (m_otherRoomButton != null)
                {
                    m_otherRoomButton.onClick.RemoveListener(func_OnOtherRoomClicked);
                }

                if (m_helpButton != null)
                {
                    m_helpButton.onClick.RemoveListener(func_OnHelpClicked);
                }

                if (m_settingsButton != null)
                {
                    m_settingsButton.onClick.RemoveListener(func_OnSettingsClicked);
                }

                if (m_firstPersonButton != null)
                {
                    m_firstPersonButton.onClick.RemoveListener(func_OnFirstPerson);
                }

                if (m_thirdPersonButton != null)
                {
                    m_thirdPersonButton.onClick.RemoveListener(func_OnThirdPerson);
                }

                m_viewModel.SwapButtonChanged -= HandleSwapButton;
                m_viewModel.SwapPromptChanged -= HandleSwapPrompt;
                m_viewModel.InviteStatusChanged -= HandleInviteStatus;
                m_viewModel.SelectionVisibleChanged -= HandleSelectionVisible;
                m_viewModel.ShareTextChanged -= HandleShareText;
                if (m_otherRoomJoinButton != null)
                {
                    m_otherRoomJoinButton.onClick.RemoveListener(func_OnOtherRoomJoin);
                }

                if (m_otherRoomCreateButton != null)
                {
                    m_otherRoomCreateButton.onClick.RemoveListener(func_OnOtherRoomCreate);
                }

                if (m_otherRoomCloseButton != null)
                {
                    m_otherRoomCloseButton.onClick.RemoveListener(func_OnOtherRoomClose);
                }

                if (m_helpCloseButton != null)
                {
                    m_helpCloseButton.onClick.RemoveListener(func_OnHelpClose);
                }

                if (m_settingsCloseButton != null)
                {
                    m_settingsCloseButton.onClick.RemoveListener(func_OnSettingsClose);
                }
            }
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnEditNicknameClicked()
        {
            if (m_nicknameInput != null)
            {
                m_viewModel.EditNickname(m_nicknameInput.text);
            }
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnSwap0() => func_OnSwapClicked(m_viewModel.GetPlayerId(0));
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnSwap1() => func_OnSwapClicked(m_viewModel.GetPlayerId(1));
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnSwap2() => func_OnSwapClicked(m_viewModel.GetPlayerId(2));
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnSwapClicked(int targetPlayerId) => m_viewModel.RequestSwap(targetPlayerId);
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnSwapAccepted() => m_viewModel.ReplySwap(true);
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnSwapDeclined() => m_viewModel.ReplySwap(false);
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnInviteClicked()
        {
            if (m_inviteText != null)
            {
                m_inviteText.readOnly = true;
                m_inviteText.text = m_viewModel.ShareText;
            }

            m_viewModel.CopyInviteAsync(false, destroyCancellationToken).Forget();
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnCopyCodeClicked() => m_viewModel.CopyInviteAsync(true, destroyCancellationToken).Forget();
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnOtherRoomClicked()
        {
            OpenOtherRoomAsync().Forget();
        }

        /// <summary>[기능]: 퇴장 완료 후 활성 뷰에서만 방 선택을 연다. [작성자]: 윤승종</summary>
        private async UniTask OpenOtherRoomAsync()
        {
            var token = destroyCancellationToken;
            LobbyViewModel viewModel = m_viewModel;
            if (viewModel == null || viewModel.IsDisposed) return;
            await viewModel.LeaveAsync().AttachExternalCancellation(token).SuppressCancellationThrow();
            if (token.IsCancellationRequested || !m_isBound || !isActiveAndEnabled || !ReferenceEquals(viewModel, m_viewModel) || viewModel.IsDisposed)
            {
                return;
            }
            if (m_otherRoomPanel != null && viewModel.IsOffline)
            {
                m_otherRoomPanel.SetActive(true);
            }
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnHelpClicked()
        {
            if (m_helpPanel != null)
            {
                m_helpPanel.SetActive(!m_helpPanel.activeSelf);
            }
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnSettingsClicked()
        {
            if (m_settingsPanel != null)
            {
                m_settingsPanel.SetActive(!m_settingsPanel.activeSelf);
            }
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnFirstPerson() => m_viewModel.SetCameraMode(Semari.Core.Ports.CameraMode.FirstPerson);
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnThirdPerson() => m_viewModel.SetCameraMode(Semari.Core.Ports.CameraMode.ThirdPerson);
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void HandleSwapButton(int slot, bool enabled)
        {
            if (m_swapButtons != null && slot >= 0 && slot < m_swapButtons.Length && m_swapButtons[slot] != null)
            {
                m_swapButtons[slot].gameObject.SetActive(enabled);
            }
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void HandleSwapPrompt(string text, bool receiving, bool waiting)
        {
            if (m_swapPanel != null)
            {
                m_swapPanel.SetActive(receiving || waiting);
            }

            if (m_swapText != null)
            {
                m_swapText.text = text;
            }

            if (m_swapAcceptButton != null)
            {
                m_swapAcceptButton.gameObject.SetActive(receiving);
            }

            if (m_swapDeclineButton != null)
            {
                m_swapDeclineButton.gameObject.SetActive(receiving);
            }
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnOtherRoomJoin()
        {
            if (m_otherRoomCodeInput != null)
            {
                m_viewModel.JoinRoomAsync(m_otherRoomCodeInput.text, destroyCancellationToken).Forget();
            }
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnOtherRoomCreate()
        {
            m_viewModel.CreateNewRoomAsync(destroyCancellationToken).Forget();
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnOtherRoomClose()
        {
            if (m_otherRoomPanel != null)
            {
                m_otherRoomPanel.SetActive(false);
            }
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnHelpClose()
        {
            if (m_helpPanel != null)
            {
                m_helpPanel.SetActive(false);
            }
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnSettingsClose()
        {
            if (m_settingsPanel != null)
            {
                m_settingsPanel.SetActive(false);
            }
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void HandleShareText(string text)
        {
            if (m_inviteText != null)
            {
                m_inviteText.text = text;
            }
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void HandleInviteStatus(string text)
        {
            if (m_statusText != null)
            {
                m_statusText.text = text;
            }
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void HandleSelectionVisible(bool visible)
        {
            if (m_selectionPanel != null)
            {
                m_selectionPanel.SetActive(visible);
            }
        }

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
                if (m_viewModel.IsUiMode && m_cardNicknames != null && m_cardReadyLabels != null && m_cardSelfLabels != null &&
                    index < m_cardNicknames.Length && index < m_cardReadyLabels.Length && index < m_cardSelfLabels.Length &&
                    m_cardNicknames[index] != null && m_cardReadyLabels[index] != null && m_cardSelfLabels[index] != null)
                {
                    LobbySlot slot = m_viewModel.Snapshot.GetSlot(index);
                    m_slotTexts[index].text = !slot.IsOccupied ? "빈 자리" : slot.Animal == Animal.Dog ? "강아지" :
                        slot.Animal == Animal.Cat ? "고양이" : slot.Animal == Animal.Hamster ? "햄스터" : "미선택";
                    m_cardNicknames[index].text = slot.IsOccupied ? slot.Nickname : string.Empty;
                    m_cardReadyLabels[index].gameObject.SetActive(slot.IsOccupied && slot.IsReady);
                    m_cardSelfLabels[index].gameObject.SetActive(slot.IsOccupied && slot.PlayerId == m_viewModel.LocalPlayerId);
                    if (slot.IsOccupied && slot.PlayerId == m_viewModel.LocalPlayerId && m_nicknameButton != null)
                    {
                        RectTransform editRect = (RectTransform)m_nicknameButton.transform;
                        editRect.SetParent(m_cardNicknames[index].transform.parent, false);
                        editRect.anchorMin = editRect.anchorMax = editRect.pivot = new Vector2(.5f, .5f);
                        editRect.anchoredPosition = new Vector2(100, 0);
                        editRect.sizeDelta = new Vector2(36, 40);
                    }
                    return;
                }
                m_slotTexts[index].text = text;
            }
        }

        /// <summary>
        /// [기능]: 기존 슬롯 텍스트 아래에 연결 상태 한 줄을 표시한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleSlotLinkText(int index, string text)
        {
            if (m_viewModel.IsUiMode && m_cardNicknames != null && index >= 0 && index < m_cardNicknames.Length && m_cardNicknames[index] != null)
            {
                return;
            }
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
                m_readyLabel.text = m_viewModel.IsUiMode && label == "준비" ? "준비 완료!" : label;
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
                m_startButton.gameObject.SetActive(visible && !m_viewModel.IsUiMode);
                m_startButton.interactable = interactable;
            }
        }

        /// <summary>
        /// [기능]: 방 패널의 표시 여부를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleRoomPanelVisible(bool visible)
        {
            if (visible && m_otherRoomPanel != null) m_otherRoomPanel.SetActive(false);
            if (m_roomPanel != null)
            {
                m_roomPanel.SetActive(visible);
            }
        }
        #endregion
    }
}

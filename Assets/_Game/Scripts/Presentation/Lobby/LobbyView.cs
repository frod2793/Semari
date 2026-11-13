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
        [SerializeField] private Button m_leaveButton;

        [SerializeField] private TMP_Text[] m_slotTexts;
        [SerializeField] private TMP_Text[] m_cardNicknames;
        [SerializeField] private TMP_Text[] m_cardReadyLabels;
        [SerializeField] private TMP_Text[] m_cardSelfLabels;
        [SerializeField] private Button m_readyButton;
        [SerializeField] private TMP_Text m_readyLabel;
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
        [SerializeField] private TMP_Text m_roomCodeLabel;
        [SerializeField] private Image[] m_cardArtwork;
        [SerializeField] private Sprite[] m_animalArtwork;
        [SerializeField] private Sprite[] m_profileSprites;
        [SerializeField] private Sprite[] m_selfSprites;
        [SerializeField] private Image m_readyCaption;
        [SerializeField] private Sprite m_readySprite;
        [SerializeField] private Sprite m_readyDoneSprite;
        [SerializeField] private Sprite m_readyCaptionSprite;
        [SerializeField] private Sprite m_readyDoneCaptionSprite;
        [SerializeField] private Image m_swapSurface;
        [SerializeField] private Sprite m_swapReceivedSprite;
        [SerializeField] private Sprite m_swapWaitingSprite;
        [SerializeField] private Image m_swapIndicator;
        [SerializeField] private Sprite m_swapReceivedIndicator;
        [SerializeField] private Sprite m_swapWaitingIndicator;
        [SerializeField] private GameObject m_swapIndicatorBackground;
        #endregion

        #region 내부 필드 (Private Fields)
        private LobbyViewModel m_viewModel;
        private bool m_isBound;
        private TMP_Text m_statusFeedback;
        private TMP_Text m_inviteFeedback;
        private readonly string[] m_slotLabels = new string[3];
        #endregion

        /// <summary>
        /// [기능]: VContainer 주입 지점. 주입이 OnEnable보다 늦어도 이미 활성 상태면 여기서 바인딩한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public void Construct(LobbyViewModel viewModel)
        {
            Unbind();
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

        /// <summary>[기능]: 교환 응답 대기를 남은 시간과 구분되는 회전 표시로 표현한다. [작성자]: 윤승종</summary>
        private void Update()
        {
            if (m_swapIndicator != null && m_swapIndicator.gameObject.activeInHierarchy)
            {
                m_swapIndicator.rectTransform.Rotate(0f, 0f, -180f * Time.unscaledDeltaTime);
            }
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
            if (m_leaveButton == null || m_readyButton == null || m_readyLabel == null ||
                m_slotTexts == null || m_slotTexts.Length != 3)
            {
                Debug.LogError($"[LobbyView] 직렬화 참조가 누락되었습니다: {name}. BuildSemariLobbyScene으로 씬을 다시 생성하거나 Inspector 연결을 확인하세요.");
                return;
            }

            for (int i = 0; i < 3; i++)
            {
                if (m_slotTexts[i] == null)
                {
                    Debug.LogError($"[LobbyView] 슬롯 참조가 누락되었습니다 (인덱스 {i}): {name}.");
                    return;
                }
            }

            m_isBound = true;
            CreateFeedback();
            m_viewModel.StatusTextChanged += HandleStatusFeedback;
            m_viewModel.InviteStatusChanged += HandleInviteFeedback;
            m_leaveButton.onClick.AddListener(func_OnLeaveClicked);

            m_readyButton.onClick.AddListener(func_OnReadyClicked);

            m_viewModel.CanLeaveChanged += HandleCanLeave;

            m_viewModel.SlotTextChanged += HandleSlotText;
            m_viewModel.SlotLinkTextChanged += HandleSlotLinkText;
            m_viewModel.ReadyButtonChanged += HandleReadyButton;
            m_viewModel.RoomPanelVisibleChanged += HandleRoomPanelVisible;

            BindUi261105(true);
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
            if (m_viewModel != null)
            {
                m_viewModel.StatusTextChanged -= HandleStatusFeedback;
                m_viewModel.InviteStatusChanged -= HandleInviteFeedback;
            }
            DestroyFeedback();

            if (m_leaveButton != null)
            {
                m_leaveButton.onClick.RemoveListener(func_OnLeaveClicked);
            }

            if (m_readyButton != null)
            {
                m_readyButton.onClick.RemoveListener(func_OnReadyClicked);
            }
            if (m_viewModel != null)
            {
                m_viewModel.CanLeaveChanged -= HandleCanLeave;

                m_viewModel.SlotTextChanged -= HandleSlotText;
                m_viewModel.SlotLinkTextChanged -= HandleSlotLinkText;
                m_viewModel.ReadyButtonChanged -= HandleReadyButton;
                m_viewModel.RoomPanelVisibleChanged -= HandleRoomPanelVisible;
            }
        }
        #endregion

        #region UI 콜백 (UI Callbacks)
        /// <summary>
        /// [기능]: 나가기 버튼 클릭 시 ViewModel의 비동기 퇴장을 호출한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void func_OnLeaveClicked()
        {
            m_viewModel.LeaveAsync().Forget();
        }

        /// <summary>
        /// [기능]: 준비 버튼 클릭 시 준비 토글을 요청한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void func_OnReadyClicked()
        {
            m_viewModel.ToggleReady();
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
            HandleInviteFeedback(string.Empty);
            if (m_inviteText != null)
            {
                m_inviteText.readOnly = true;
                m_inviteText.text = m_viewModel.ShareText;
            }

            m_viewModel.CopyInviteAsync(false, destroyCancellationToken).Forget();
        }
        /// <summary>[기능]: 로비 화면 동작을 처리한다. [작성자]: 윤승종</summary>
        private void func_OnCopyCodeClicked()
        {
            HandleInviteFeedback(string.Empty);
            m_viewModel.CopyInviteAsync(true, destroyCancellationToken).Forget();
        }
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

            if (m_swapSurface != null)
            {
                m_swapSurface.sprite = receiving ? m_swapReceivedSprite : m_swapWaitingSprite;
                m_swapSurface.rectTransform.sizeDelta = new Vector2(1003f, receiving ? 348f : 227f);
                m_swapText.rectTransform.anchoredPosition = new Vector2(-40f, receiving ? 60f : 0f);
                m_swapIndicator.sprite = receiving ? m_swapReceivedIndicator : m_swapWaitingIndicator;
                m_swapIndicator.rectTransform.anchoredPosition = new Vector2(416f, receiving ? 115f : 0f);
                m_swapIndicatorBackground.SetActive(receiving);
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
            if (m_roomCodeLabel != null)
            {
                m_roomCodeLabel.text = "방 코드 | " + m_viewModel.RoomCode;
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

        /// <summary>[기능]: 기존 캔버스에 상태와 복사 결과 안내를 별도로 만든다. [작성자]: 윤승종</summary>
        private void CreateFeedback()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
            {
                Debug.LogWarning("[LobbyView] 안내 텍스트를 표시할 캔버스가 없습니다.");
                return;
            }
            m_statusFeedback = CreateFeedbackText(canvas.transform, "로비 상태 안내", -30);
            m_inviteFeedback = CreateFeedbackText(canvas.transform, "초대 복사 안내", -90);
        }

        /// <summary>[기능]: 입력을 가로막지 않는 한글 안내 텍스트를 생성한다. [작성자]: 윤승종</summary>
        private TMP_Text CreateFeedbackText(Transform parent, string label, float y)
        {
            GameObject node = new GameObject(label, typeof(RectTransform), typeof(TextMeshProUGUI));
            node.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)node.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(1000f, 56f);
            TMP_Text text = node.GetComponent<TMP_Text>();
            text.font = m_readyLabel.font;
            text.fontSize = 26f;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.color = m_readyCaption != null ? new Color(.31f, .28f, .28f) : Color.white;
            return text;
        }

        /// <summary>[기능]: 비활성화 시 동적으로 만든 안내를 제거한다. [작성자]: 윤승종</summary>
        private void DestroyFeedback()
        {
            if (m_statusFeedback != null)
            {
                m_statusFeedback.gameObject.SetActive(false);
                Destroy(m_statusFeedback.gameObject);
                m_statusFeedback = null;
            }
            if (m_inviteFeedback != null)
            {
                m_inviteFeedback.gameObject.SetActive(false);
                Destroy(m_inviteFeedback.gameObject);
                m_inviteFeedback = null;
            }
        }

        /// <summary>[기능]: 세션 및 오류 안내를 표시한다. [작성자]: 윤승종</summary>
        private void HandleStatusFeedback(string text)
        {
            if (m_statusFeedback != null)
            {
                m_statusFeedback.text = text;
            }
            if (m_viewModel != null && m_viewModel.IsOffline)
            {
                HandleInviteFeedback(string.Empty);
            }
        }

        /// <summary>[기능]: 초대 복사의 최종 결과만 표시한다. [작성자]: 윤승종</summary>
        private void HandleInviteFeedback(string text)
        {
            if (m_inviteFeedback != null)
            {
                m_inviteFeedback.text = text;
            }
        }

        #region 표시 (Presentation)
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
                    string nickname = slot.IsOccupied ? slot.Nickname : string.Empty;
                    bool nicknameChanged = m_cardNicknames[index].text != nickname;
                    m_cardNicknames[index].text = nickname;
                    m_cardReadyLabels[index].gameObject.SetActive(slot.IsOccupied && slot.IsReady);
                    m_cardSelfLabels[index].gameObject.SetActive(slot.IsOccupied && slot.PlayerId == m_viewModel.LocalPlayerId);
                    if (m_cardArtwork != null && index < m_cardArtwork.Length && m_cardArtwork[index] != null)
                    {
                        int animal = slot.IsOccupied ? (int)slot.Animal - 1 : index;
                        animal = Mathf.Clamp(animal, 0, 2);
                        m_cardArtwork[index].sprite = m_animalArtwork[animal];
                        m_cardArtwork[index].gameObject.SetActive(slot.IsOccupied);
                        m_slotTexts[index].rectTransform.anchoredPosition = slot.IsOccupied ? new Vector2(65f, -110f) : Vector2.zero;
                        m_slotTexts[index].rectTransform.sizeDelta = new Vector2(slot.IsOccupied ? 140f : 250f, 60f);
                        m_slotTexts[index].transform.parent.GetComponent<Image>().sprite = m_profileSprites[animal];
                        m_cardSelfLabels[index].GetComponentInChildren<Image>(true).sprite = m_selfSprites[animal];
                        bool self = slot.IsOccupied && slot.PlayerId == m_viewModel.LocalPlayerId;
                        m_cardNicknames[index].gameObject.SetActive(!self);
                        if (self && m_nicknameInput != null)
                        {
                            m_nicknameInput.transform.SetParent(m_cardNicknames[index].transform.parent, false);
                            RectTransform inputRect = (RectTransform)m_nicknameInput.transform;
                            inputRect.anchoredPosition = new Vector2(-24f, 0f);
                            inputRect.sizeDelta = new Vector2(210f, 55f);
                            if (!m_nicknameInput.isFocused && nicknameChanged) m_nicknameInput.SetTextWithoutNotify(slot.Nickname);
                        }
                    }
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
            if (m_readyCaption != null)
            {
                int local = m_viewModel.Snapshot.FindSlot(m_viewModel.LocalPlayerId);
                bool ready = local >= 0 && m_viewModel.Snapshot.GetSlot(local).IsReady;
                m_readyButton.image.sprite = ready ? m_readyDoneSprite : m_readySprite;
                m_readyCaption.sprite = ready ? m_readyDoneCaptionSprite : m_readyCaptionSprite;
            }
        }

        /// <summary>
        /// [기능]: 방 패널의 표시 여부를 갱신한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleRoomPanelVisible(bool visible)
        {
            if (visible && m_otherRoomPanel != null) m_otherRoomPanel.SetActive(false);
        }
        #endregion
    }
}

using System.Collections.Generic;
using DG.Tweening;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 대기실 상태를 표시하고 준비, 시작 및 퇴장 입력을 ViewModel에 전달합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class RoomWaitingPanelView : LobbySubViewBase
    {
        #region UI 참조 (Inspector)

        [Header("UI 참조")]
        [SerializeField] private TextMeshProUGUI m_roomNameText;
        [SerializeField] private TextMeshProUGUI m_playerCountText;
        [SerializeField] private Transform m_playerListContent;
        [SerializeField] private PlayerWaitingCardView m_playerCardPrefab;
        [SerializeField] private Button m_readyButton;
        [SerializeField] private TextMeshProUGUI m_readyButtonText;
        [SerializeField] private Button m_startGameButton;
        [SerializeField] private Button m_leaveButton;

        [Header("진입 연출")]
        [SerializeField, Range(0.1f, 3f)] private float m_entranceSpeed = 1f;
        [SerializeField] private RectTransform m_backButtonRect;
        [SerializeField] private RectTransform m_joinButtonRect;
        [SerializeField] private RectTransform m_goButtonRect;
        [SerializeField] private RectTransform m_titleRect;
        [SerializeField] private CanvasGroup m_titleCanvasGroup;
        [SerializeField] private RectTransform m_roomCodeRect;
        [SerializeField] private CanvasGroup m_roomCodeCanvasGroup;

        #endregion

        #region 내부 필드 (Private Fields)

        private const float k_SequenceDuration = 2.03f;
        private const float k_ControlStartTime = 0.20f;
        private const float k_ControlDuration = 0.70f;
        private const float k_InfoStartTime = 0.30f;
        private const float k_InfoDuration = 0.60f;
        private const float k_InfoFadeDuration = 0.10f;
        private const float k_CardStartTime = 0.54f;
        private const float k_CardStagger = 0.10f;
        private const float k_CardDuration = 1.10f;
        private const float k_CardOvershoot = 1.25f;
        private const float k_ControlOffset = 180f;
        private const float k_CardOffsetY = -760f;
        private const float k_CardSpacing = 77f;

        private static readonly Color[] s_PlayerAccentColors =
        {
            new Color(0.93f, 0.28f, 0.42f, 1f),
            new Color(1f, 0.85f, 0.20f, 1f),
            new Color(0.45f, 0.75f, 0.28f, 1f),
            new Color(0.35f, 0.58f, 0.85f, 1f)
        };

        private readonly Dictionary<PlayerRef, PlayerWaitingCardView> m_playerListEntries =
            new Dictionary<PlayerRef, PlayerWaitingCardView>();
        private readonly List<PlayerWaitingCardView> m_playerCardSlots = new List<PlayerWaitingCardView>();
        private readonly HashSet<PlayerRef> m_activePlayerSet = new HashSet<PlayerRef>();
        private readonly List<PlayerRef> m_playersToRemove = new List<PlayerRef>();
        private RoomWaitingPanelViewModel m_waitingPanelViewModel;
        private Sequence m_entranceSequence;
        private RectTransform[] m_cardRects;
        private Vector2[] m_cardTargetPositions;
        private Vector3[] m_cardTargetScales;
        private Vector2 m_backTargetPosition;
        private Vector2 m_joinTargetPosition;
        private Vector2 m_goTargetPosition;
        private Vector2 m_titleTargetPosition;
        private Vector2 m_roomCodeTargetPosition;
        private bool m_hasCachedEntranceState;
        private bool m_readyButtonWasInteractable;
        private bool m_startButtonWasInteractable;
        private bool m_leaveButtonWasInteractable;
        private bool m_isEntrancePrepared;
        private TextMeshProUGUI m_startMessageText;
        private CanvasGroup m_startMessageGroup;
        private Sequence m_startMessageSequence;

        #endregion

        #region 초기화 (Initialization)

        /// <summary>
        /// [기능]: VContainer로부터 대기실 ViewModel을 주입받습니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비 상태 UI를 포함한 ViewModel 바인딩을 유지합니다.
        /// </summary>
        [Inject]
        public void Construct(RoomWaitingPanelViewModel viewModel)
        {
            m_waitingPanelViewModel = viewModel;
            Debug.Log("[RoomWaitingPanelView] 대기실 ViewModel 주입을 완료했습니다.");
        }

        /// <summary>
        /// [기능]: 공통 로비 ViewModel을 기반 View에 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 기존 초기화 흐름을 유지했습니다.
        /// </summary>
        public override void Initialize(LobbyViewModel viewModel)
        {
            base.Initialize(viewModel);
        }

        #endregion

        #region 진입 연출 (Entrance Animation)

        /// <summary>
        /// [기능]: 룸 패널이 보이기 전에 컨트롤, 정보와 카드 슬롯을 진입 시작 상태로 준비합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void PrepareEntranceState()
        {
            StopEntrance();
            CacheEntranceTargets();

            if (!HasEntranceReferences())
            {
                Debug.LogError("[RoomWaitingPanelView] 룸 진입 연출의 필수 UI 참조가 누락되었습니다.");
                RestoreEntranceFinalState();
                return;
            }

            if (!m_isEntrancePrepared)
            {
                CacheInteractionState();
            }

            SetEntranceInteraction(false);
            m_backButtonRect.anchoredPosition =
                m_backTargetPosition + Vector2.left * k_ControlOffset;
            m_joinButtonRect.anchoredPosition =
                m_joinTargetPosition + Vector2.left * k_ControlOffset;
            m_goButtonRect.anchoredPosition =
                m_goTargetPosition + Vector2.right * k_ControlOffset;
            m_titleRect.anchoredPosition = m_titleTargetPosition + Vector2.up * 60f;
            m_titleCanvasGroup.alpha = 0f;
            m_roomCodeRect.anchoredPosition =
                m_roomCodeTargetPosition + Vector2.down * 60f;
            m_roomCodeCanvasGroup.alpha = 0f;

            for (int index = 0; index < m_cardRects.Length; index++)
            {
                m_cardRects[index].anchoredPosition =
                    m_cardTargetPositions[index] + Vector2.up * k_CardOffsetY;
                m_cardRects[index].localScale = m_cardTargetScales[index];
            }

            m_isEntrancePrepared = true;
        }

        /// <summary>
        /// [기능]: Room.mp4 순서로 룸 대기 패널 진입 연출을 재생합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void PlayEntrance()
        {
            PrepareEntranceState();
            if (!HasEntranceReferences())
            {
                return;
            }

            m_entranceSequence = DOTween.Sequence()
                .SetId(this)
                .SetUpdate(true);

            InsertControlTween(m_backButtonRect, m_backTargetPosition);
            InsertControlTween(m_joinButtonRect, m_joinTargetPosition);
            InsertControlTween(m_goButtonRect, m_goTargetPosition);
            InsertInfoTweens();
            InsertCardTweens();

            float remainingDuration =
                Mathf.Max(0f, k_SequenceDuration - m_entranceSequence.Duration());
            m_entranceSequence.AppendInterval(remainingDuration);
            m_entranceSequence.timeScale = Mathf.Clamp(m_entranceSpeed, 0.1f, 3f);
            m_entranceSequence.OnComplete(HandleEntranceCompleted);
        }

        /// <summary>
        /// [기능]: 패널이 비활성화될 때 진행 중인 룸 진입 연출을 종료합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDisable()
        {
            HideStartMessage();
            StopEntrance();
            if (m_isEntrancePrepared)
            {
                RestoreEntranceFinalState();
                m_isEntrancePrepared = false;
            }
        }

        /// <summary>
        /// [기능]: 룸 View 제거 시 진입 연출을 정리한 뒤 기반 수명주기 정리를 수행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        protected override void OnDestroy()
        {
            HideStartMessage();
            StopEntrance();
            base.OnDestroy();
        }

        /// <summary>
        /// [기능]: 연출 대상의 최종 위치와 카드 슬롯을 최초 한 번 캐시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void CacheEntranceTargets()
        {
            if (m_hasCachedEntranceState)
            {
                int availableCardCount = m_playerListContent != null
                    ? Mathf.Min(4, m_playerListContent.childCount)
                    : 0;
                if (m_cardRects == null || m_cardRects.Length != availableCardCount)
                {
                    CacheCardTargets();
                }

                return;
            }

            if (m_backButtonRect != null)
            {
                m_backTargetPosition = m_backButtonRect.anchoredPosition;
            }

            if (m_joinButtonRect != null)
            {
                m_joinTargetPosition = m_joinButtonRect.anchoredPosition;
            }

            if (m_goButtonRect != null)
            {
                m_goTargetPosition = m_goButtonRect.anchoredPosition;
            }

            if (m_titleRect != null)
            {
                m_titleTargetPosition = m_titleRect.anchoredPosition;
            }

            if (m_roomCodeRect != null)
            {
                m_roomCodeTargetPosition = m_roomCodeRect.anchoredPosition;
            }

            CacheCardTargets();
            m_hasCachedEntranceState = true;
        }

        /// <summary>
        /// [기능]: 플레이어 목록 아래의 첫 네 카드 RectTransform과 최종 위치를 캐시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void CacheCardTargets()
        {
            if (m_playerListContent == null)
            {
                m_cardRects = new RectTransform[0];
                m_cardTargetPositions = new Vector2[0];
                m_cardTargetScales = new Vector3[0];
                return;
            }

            LayoutGroup layoutGroup = m_playerListContent.GetComponent<LayoutGroup>();
            if (layoutGroup != null)
            {
                layoutGroup.enabled = false;
            }

            int cardCount = Mathf.Min(4, m_playerListContent.childCount);
            m_cardRects = new RectTransform[cardCount];
            m_cardTargetPositions = new Vector2[cardCount];
            m_cardTargetScales = new Vector3[cardCount];
            float totalWidth = 0f;
            for (int index = 0; index < cardCount; index++)
            {
                RectTransform cardRect =
                    m_playerListContent.GetChild(index) as RectTransform;
                m_cardRects[index] = cardRect;
                if (cardRect != null)
                {
                    m_cardTargetScales[index] = cardRect.localScale;
                    totalWidth += cardRect.rect.width * cardRect.localScale.x;
                }
            }

            totalWidth += k_CardSpacing * Mathf.Max(0, cardCount - 1);
            float nextX = -totalWidth * 0.5f;
            for (int index = 0; index < cardCount; index++)
            {
                RectTransform cardRect = m_cardRects[index];
                if (cardRect == null)
                {
                    continue;
                }

                float cardWidth = cardRect.rect.width * m_cardTargetScales[index].x;
                nextX += cardWidth * 0.5f;
                m_cardTargetPositions[index] = new Vector2(nextX, 0f);
                cardRect.anchoredPosition = m_cardTargetPositions[index];
                nextX += cardWidth * 0.5f + k_CardSpacing;
            }
        }

        /// <summary>
        /// [기능]: 룸 진입 연출의 필수 직렬화 참조가 연결되었는지 확인합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private bool HasEntranceReferences()
        {
            return m_backButtonRect != null
                && m_joinButtonRect != null
                && m_goButtonRect != null
                && m_titleRect != null
                && m_titleCanvasGroup != null
                && m_roomCodeRect != null
                && m_roomCodeCanvasGroup != null
                && m_cardRects != null;
        }

        /// <summary>
        /// [기능]: 연출 전 세 버튼의 실제 상호작용 상태를 보관합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void CacheInteractionState()
        {
            m_readyButtonWasInteractable =
                m_readyButton != null && m_readyButton.interactable;
            m_startButtonWasInteractable =
                m_startGameButton != null && m_startGameButton.interactable;
            m_leaveButtonWasInteractable =
                m_leaveButton != null && m_leaveButton.interactable;
        }

        /// <summary>
        /// [기능]: 룸 진입 연출 중 버튼과 호버 효과의 사용 가능 상태를 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void SetEntranceInteraction(bool isEnabled)
        {
            SetButtonInteraction(m_readyButton, isEnabled && m_readyButtonWasInteractable);
            SetButtonInteraction(
                m_startGameButton,
                isEnabled && m_startButtonWasInteractable);
            SetButtonInteraction(m_leaveButton, isEnabled && m_leaveButtonWasInteractable);
        }

        /// <summary>
        /// [기능]: 단일 버튼과 연결된 호버 효과의 사용 가능 상태를 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="button">상태를 변경할 버튼입니다.</param>
        /// <param name="isEnabled">상호작용과 호버 효과 활성 여부입니다.</param>
        private static void SetButtonInteraction(Button button, bool isEnabled)
        {
            if (button == null)
            {
                return;
            }

            button.interactable = isEnabled;
            ButtonHoverEffect hover = button.GetComponent<ButtonHoverEffect>();
            if (hover != null)
            {
                hover.enabled = isEnabled;
            }
        }

        /// <summary>
        /// [기능]: 가장자리 컨트롤의 이동 Tween을 Sequence 시작 지점에 삽입합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void InsertControlTween(RectTransform target, Vector2 finalPosition)
        {
            m_entranceSequence.Insert(
                k_ControlStartTime,
                DOTween.To(
                    () => target.anchoredPosition,
                    value => target.anchoredPosition = value,
                    finalPosition,
                    k_ControlDuration)
                    .SetEase(Ease.OutBack));
        }

        /// <summary>
        /// [기능]: 상단 제목과 하단 방 정보의 이동 및 페이드 Tween을 삽입합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void InsertInfoTweens()
        {
            m_entranceSequence.Insert(
                k_InfoStartTime,
                DOTween.To(
                    () => m_titleRect.anchoredPosition,
                    value => m_titleRect.anchoredPosition = value,
                    m_titleTargetPosition,
                    k_InfoDuration)
                    .SetEase(Ease.OutBack));
            m_entranceSequence.Insert(
                k_InfoStartTime,
                DOTween.To(
                    () => m_titleCanvasGroup.alpha,
                    value => m_titleCanvasGroup.alpha = value,
                    1f,
                    k_InfoFadeDuration));
            m_entranceSequence.Insert(
                k_InfoStartTime,
                DOTween.To(
                    () => m_roomCodeRect.anchoredPosition,
                    value => m_roomCodeRect.anchoredPosition = value,
                    m_roomCodeTargetPosition,
                    k_InfoDuration)
                    .SetEase(Ease.OutBack));
            m_entranceSequence.Insert(
                k_InfoStartTime,
                DOTween.To(
                    () => m_roomCodeCanvasGroup.alpha,
                    value => m_roomCodeCanvasGroup.alpha = value,
                    1f,
                    k_InfoFadeDuration));
        }

        /// <summary>
        /// [기능]: 네 플레이어 카드를 왼쪽부터 순차적으로 등장시키는 Tween을 삽입합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void InsertCardTweens()
        {
            for (int index = 0; index < m_cardRects.Length; index++)
            {
                RectTransform cardRect = m_cardRects[index];
                if (cardRect == null)
                {
                    continue;
                }

                float startTime = k_CardStartTime + k_CardStagger * index;
                m_entranceSequence.Insert(
                    startTime,
                    DOTween.To(
                        () => cardRect.anchoredPosition,
                        value => cardRect.anchoredPosition = value,
                        m_cardTargetPositions[index],
                        k_CardDuration).SetEase(Ease.OutBack, k_CardOvershoot));
            }
        }

        /// <summary>
        /// [기능]: 진입 연출 완료 후 최종 상태와 원래 버튼 상호작용을 복구합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleEntranceCompleted()
        {
            m_entranceSequence = null;
            RestoreEntranceFinalState();
            m_isEntrancePrepared = false;
        }

        /// <summary>
        /// [기능]: 모든 진입 대상의 위치, 크기, 투명도와 입력을 최종 상태로 복구합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void RestoreEntranceFinalState()
        {
            if (!m_hasCachedEntranceState)
            {
                return;
            }

            RestoreRect(m_backButtonRect, m_backTargetPosition);
            RestoreRect(m_joinButtonRect, m_joinTargetPosition);
            RestoreRect(m_goButtonRect, m_goTargetPosition);
            RestoreRect(m_titleRect, m_titleTargetPosition);
            RestoreRect(m_roomCodeRect, m_roomCodeTargetPosition);

            if (m_titleCanvasGroup != null)
            {
                m_titleCanvasGroup.alpha = 1f;
            }

            if (m_roomCodeCanvasGroup != null)
            {
                m_roomCodeCanvasGroup.alpha = 1f;
            }

            for (int index = 0; index < m_cardRects.Length; index++)
            {
                RestoreRect(
                    m_cardRects[index],
                    m_cardTargetPositions[index],
                    m_cardTargetScales[index]);
            }

            SetEntranceInteraction(true);
        }

        /// <summary>
        /// [기능]: RectTransform을 지정한 최종 위치와 기본 크기로 복구합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void RestoreRect(RectTransform target, Vector2 finalPosition)
        {
            RestoreRect(target, finalPosition, Vector3.one);
        }

        /// <summary>
        /// [기능]: RectTransform을 지정한 최종 위치와 크기로 복구합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="target">복구할 UI RectTransform입니다.</param>
        /// <param name="finalPosition">복구할 최종 앵커 위치입니다.</param>
        /// <param name="finalScale">복구할 최종 로컬 크기입니다.</param>
        private static void RestoreRect(
            RectTransform target,
            Vector2 finalPosition,
            Vector3 finalScale)
        {
            if (target == null)
            {
                return;
            }

            target.anchoredPosition = finalPosition;
            target.localScale = finalScale;
        }

        /// <summary>
        /// [기능]: 진행 중인 룸 진입 Sequence를 종료하고 참조를 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void StopEntrance()
        {
            if (m_entranceSequence == null)
            {
                return;
            }

            m_entranceSequence.Kill(false);
            m_entranceSequence = null;
        }

        #endregion

        #region 이벤트 바인딩 (Event Binding)

        /// <summary>
        /// [기능]: ViewModel 상태 이벤트와 버튼 입력 이벤트를 구독합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비 버튼 입력과 시작 가능 상태 바인딩을 추가했습니다.
        /// </summary>
        protected override void BindEvents()
        {
            if (m_waitingPanelViewModel != null)
            {
                m_waitingPanelViewModel.OnRoomDataUpdated += UpdateRoomInfo;
                m_waitingPanelViewModel.OnPlayerItemUpdated += UpdatePlayerEntry;
                m_waitingPanelViewModel.OnPlayerListUpdated += CleanMissingPlayers;
                m_waitingPanelViewModel.OnStartRejected += ShowStartMessage;
                m_waitingPanelViewModel.StartViewModelLoop();
                m_waitingPanelViewModel.UpdateRoomState();
            }

            if (m_readyButton != null)
            {
                m_readyButton.onClick.AddListener(func_OnReadyButtonClick);
            }

            if (m_startGameButton != null)
            {
                m_startGameButton.onClick.AddListener(func_OnStartGameButtonClick);
            }

            if (m_leaveButton != null)
            {
                m_leaveButton.onClick.AddListener(func_OnLeaveButtonClick);
            }
        }

        /// <summary>
        /// [기능]: ViewModel 상태 이벤트와 버튼 입력 이벤트를 구독 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 모든 런타임 버튼 리스너를 대칭적으로 제거합니다.
        /// </summary>
        protected override void UnbindEvents()
        {
            if (m_waitingPanelViewModel != null)
            {
                m_waitingPanelViewModel.OnRoomDataUpdated -= UpdateRoomInfo;
                m_waitingPanelViewModel.OnPlayerItemUpdated -= UpdatePlayerEntry;
                m_waitingPanelViewModel.OnPlayerListUpdated -= CleanMissingPlayers;
                m_waitingPanelViewModel.OnStartRejected -= ShowStartMessage;
                m_waitingPanelViewModel.StopViewModelLoop();
            }

            if (m_readyButton != null)
            {
                m_readyButton.onClick.RemoveListener(func_OnReadyButtonClick);
            }

            if (m_startGameButton != null)
            {
                m_startGameButton.onClick.RemoveListener(func_OnStartGameButtonClick);
            }

            if (m_leaveButton != null)
            {
                m_leaveButton.onClick.RemoveListener(func_OnLeaveButtonClick);
            }
        }

        #endregion

        #region UI 이벤트 콜백 (UI Event Callbacks)

        private void ShowStartMessage(string message)
        {
            if (!isActiveAndEnabled) return;
            if (m_startMessageGroup == null)
            {
                var panel = new GameObject("StartReadyMessage", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
                panel.transform.SetParent(transform, false);
                var rect = (RectTransform)panel.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(360f, 72f);
                panel.GetComponent<Image>().color = new Color(0.08f, 0.10f, 0.16f, 0.94f);
                panel.GetComponent<Image>().raycastTarget = false;
                m_startMessageGroup = panel.GetComponent<CanvasGroup>();
                m_startMessageGroup.blocksRaycasts = false;
                m_startMessageGroup.interactable = false;
                var label = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI));
                label.transform.SetParent(panel.transform, false);
                var labelRect = (RectTransform)label.transform;
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = new Vector2(12f, 8f);
                labelRect.offsetMax = new Vector2(-12f, -8f);
                m_startMessageText = label.GetComponent<TextMeshProUGUI>();
                var fontSource = m_readyButtonText != null ? m_readyButtonText : m_roomNameText;
                if (fontSource != null) m_startMessageText.font = fontSource.font;
                m_startMessageText.fontSize = 30f;
                m_startMessageText.fontStyle = FontStyles.Bold;
                m_startMessageText.alignment = TextAlignmentOptions.Center;
                m_startMessageText.raycastTarget = false;
            }
            m_startMessageSequence?.Kill();
            m_startMessageText.text = message;
            m_startMessageGroup.gameObject.SetActive(true);
            m_startMessageGroup.transform.SetAsLastSibling();
            m_startMessageGroup.alpha = 0f;
            var messageRect = (RectTransform)m_startMessageGroup.transform;
            messageRect.anchoredPosition = new Vector2(0f, -150f);
            m_startMessageSequence = DOTween.Sequence().SetUpdate(true)
                .Append(DOTween.To(() => m_startMessageGroup.alpha, value => m_startMessageGroup.alpha = value, 1f, 0.15f))
                .Join(DOTween.To(() => messageRect.anchoredPosition.y,
                    value => messageRect.anchoredPosition = new Vector2(0f, value), -115f, 2f).SetEase(Ease.OutQuad))
                .Insert(1.55f, DOTween.To(() => m_startMessageGroup.alpha, value => m_startMessageGroup.alpha = value, 0f, 0.45f))
                .OnComplete(() => m_startMessageGroup.gameObject.SetActive(false));
        }

        private void HideStartMessage()
        {
            m_startMessageSequence?.Kill();
            m_startMessageSequence = null;
            if (m_startMessageGroup != null) m_startMessageGroup.gameObject.SetActive(false);
        }

        /// <summary>
        /// [기능]: 준비 버튼 입력을 ViewModel 명령으로 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비 토글 명령을 추가했습니다.
        /// </summary>
        public void func_OnReadyButtonClick()
        {
            if (m_waitingPanelViewModel != null)
            {
                m_waitingPanelViewModel.RequestToggleReady();
            }
        }

        /// <summary>
        /// [기능]: 게임 시작 버튼 입력을 ViewModel 명령으로 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 전원 준비 검증 명령으로 연결했습니다.
        /// </summary>
        public void func_OnStartGameButtonClick()
        {
            if (m_waitingPanelViewModel != null)
            {
                m_waitingPanelViewModel.RequestStartGame();
            }
        }

        /// <summary>
        /// [기능]: 퇴장 버튼 입력을 ViewModel의 안전한 세션 종료 명령으로 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 직접 Runner 종료 대신 로비 복귀 명령으로 연결했습니다.
        /// </summary>
        public void func_OnLeaveButtonClick()
        {
            if (m_waitingPanelViewModel != null)
            {
                m_waitingPanelViewModel.RequestLeaveRoom();
            }
        }

        #endregion

        #region 뷰 갱신 (View Updates)

        /// <summary>
        /// [기능]: 방 이름, 인원수, 호스트 여부 및 게임 시작 가능 상태를 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 시작 버튼 상호작용 가능 상태를 전원 준비 조건에 연결했습니다.
        /// </summary>
        private void UpdateRoomInfo(string roomName, string playerCount, int maxPlayers, bool isHost, bool canStart)
        {
            if (m_roomNameText != null)
            {
                m_roomNameText.text = roomName;
            }

            if (m_playerCountText != null)
            {
                m_playerCountText.text = playerCount;
            }

            if (m_playerListContent != null)
            {
                m_playerListContent.gameObject.SetActive(true);
                EnsureCardSlotCount(maxPlayers);
            }

            if (m_startGameButton != null)
            {
                m_startGameButton.gameObject.SetActive(isHost);
                m_startButtonWasInteractable = isHost;
                SetButtonInteraction(
                    m_startGameButton,
                    !m_isEntrancePrepared && m_startButtonWasInteractable);
            }
        }

        /// <summary>
        /// [기능]: 플레이어별 닉네임, 로컬 여부 및 준비 상태를 목록 항목에 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 준비 표시와 로컬 준비 버튼 문구를 추가했습니다.
        /// </summary>
        private void UpdatePlayerEntry(PlayerRef player, string displayName, bool isLocal, bool isReady)
        {
            if (!m_playerListEntries.TryGetValue(player, out PlayerWaitingCardView entry))
            {
                entry = CreatePlayerEntry(player);
            }

            if (entry != null)
            {
                int slotIndex = m_playerCardSlots.IndexOf(entry);
                Color accentColor = s_PlayerAccentColors[slotIndex % s_PlayerAccentColors.Length];
                entry.Apply(displayName, isLocal, isReady, accentColor);
            }

            if (isLocal && m_readyButtonText != null)
            {
                m_readyButtonText.text = isReady ? "CANCEL" : "JOIN";
            }
        }

        /// <summary>
        /// [기능]: 활성 플레이어 목록에 없는 UI 항목을 할당 재사용 컬렉션으로 제거합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: LINQ 및 반복 중 컬렉션 변경을 제거했습니다.
        /// </summary>
        private void CleanMissingPlayers(List<PlayerRef> activePlayers)
        {
            m_activePlayerSet.Clear();
            for (int index = 0; index < activePlayers.Count; index++)
            {
                m_activePlayerSet.Add(activePlayers[index]);
            }

            m_playersToRemove.Clear();
            foreach (KeyValuePair<PlayerRef, PlayerWaitingCardView> pair in m_playerListEntries)
            {
                if (!m_activePlayerSet.Contains(pair.Key))
                {
                    m_playersToRemove.Add(pair.Key);
                }
            }

            for (int index = 0; index < m_playersToRemove.Count; index++)
            {
                PlayerRef player = m_playersToRemove[index];
                if (m_playerListEntries.TryGetValue(player, out PlayerWaitingCardView entry) && entry != null)
                {
                    entry.SetEmpty();
                }

                m_playerListEntries.Remove(player);
            }
        }

        /// <summary>
        /// [기능]: 플레이어 목록 프리팹을 복제하고 PlayerRef 캐시에 등록합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 목록 항목 생성 책임을 별도 메서드로 분리했습니다.
        /// </summary>
        private PlayerWaitingCardView CreatePlayerEntry(PlayerRef player)
        {
            if (m_playerCardPrefab == null || m_playerListContent == null)
            {
                return null;
            }

            PlayerWaitingCardView entry = FindAvailableCardSlot();
            if (entry == null)
            {
                entry = Instantiate(m_playerCardPrefab, m_playerListContent);
                m_playerCardSlots.Add(entry);
            }

            if (entry != null)
            {
                entry.gameObject.SetActive(true);
                m_playerListEntries.Add(player, entry);
            }

            return entry;
        }

        /// <summary>
        /// [기능]: 방 최대 인원만큼 빈 플레이어 카드 슬롯을 준비합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="maxPlayers">현재 방의 최대 참가 인원입니다.</param>
        private void EnsureCardSlotCount(int maxPlayers)
        {
            if (m_playerCardPrefab == null || m_playerListContent == null)
            {
                return;
            }

            RegisterSceneCardSlots();
            int requiredSlotCount = Mathf.Clamp(maxPlayers, 0, 8);
            while (m_playerCardSlots.Count < requiredSlotCount)
            {
                PlayerWaitingCardView card = Instantiate(m_playerCardPrefab, m_playerListContent);
                card.gameObject.SetActive(true);
                card.SetEmpty();
                card.SetAccentColor(s_PlayerAccentColors[m_playerCardSlots.Count % s_PlayerAccentColors.Length]);
                m_playerCardSlots.Add(card);
            }
        }

        /// <summary>
        /// [기능]: 씬에 미리 배치된 플레이어 카드 슬롯을 런타임 재사용 목록에 등록합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void RegisterSceneCardSlots()
        {
            if (m_playerCardSlots.Count > 0 || m_playerListContent == null)
            {
                return;
            }

            for (int index = 0; index < m_playerListContent.childCount; index++)
            {
                PlayerWaitingCardView card =
                    m_playerListContent.GetChild(index).GetComponent<PlayerWaitingCardView>();
                if (card != null)
                {
                    card.gameObject.SetActive(true);
                    card.SetEmpty();
                    card.SetAccentColor(
                        s_PlayerAccentColors[m_playerCardSlots.Count % s_PlayerAccentColors.Length]);
                    m_playerCardSlots.Add(card);
                }
            }
        }

        /// <summary>
        /// [기능]: 아직 플레이어에게 할당되지 않은 첫 번째 카드 슬롯을 반환합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <returns>사용 가능한 카드 슬롯 또는 null입니다.</returns>
        private PlayerWaitingCardView FindAvailableCardSlot()
        {
            for (int slotIndex = 0; slotIndex < m_playerCardSlots.Count; slotIndex++)
            {
                PlayerWaitingCardView candidate = m_playerCardSlots[slotIndex];
                if (!m_playerListEntries.ContainsValue(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        #endregion
    }
}

using System.Collections.Generic;
using DG.Tweening;
using GW_Devpirot.Data;
using GW_Devpirot.Minimap;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: PDF 인게임 HUD의 시각화와 사용자 입력 전달만 담당합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class InGameHUDView : MonoBehaviour
    {
        private const string k_BagCapacityIndicatorResourcePath = "UI/BagCapacityIndicator";
        private const float k_EmojiMapLifetimeSeconds = 5.0f;

        #region UI 참조 (Inspector)
        [SerializeField] private TMP_Text m_clueText;
        [SerializeField] private TMP_Text m_walletText;
        [FormerlySerializedAs("m_emojiFeedText")]
        [SerializeField, HideInInspector] private TMP_Text m_legacyEmojiFeedText;
        [SerializeField] private RectTransform m_emojiFeedContent;
        [SerializeField] private EmojiFeedEntryView[] m_emojiFeedEntries;
        [SerializeField] private TMP_Text m_clockText;
        [SerializeField] private Image m_clockBackground;
        [SerializeField] private Image m_crosshairImage;
        [SerializeField] private MinimapMapDefinition m_minimapDefinition;
        [SerializeField] private Image m_minimapMapImage;
        [SerializeField] private RectTransform m_minimapViewport;
        [SerializeField] private RectTransform m_minimapContent;
        [SerializeField] private RectTransform m_localPlayerMarker;
        [SerializeField] private RectTransform[] m_playerMarkers;
        [SerializeField] private RectTransform m_emojiMapMarker;
        [SerializeField] private TMP_Text m_emojiMapMarkerText;
        [SerializeField] private GameObject m_exitMarker;
        [FormerlySerializedAs("m_bagWeightText")]
        [SerializeField] private TMP_Text m_legacyBagWeightText;
        [SerializeField] private BagCapacityIndicatorView m_bagCapacityIndicator;

        [Header("HUD 진입 연출")]
        [SerializeField] private RectTransform m_clueRect;
        [SerializeField] private CanvasGroup m_clueCanvasGroup;
        [SerializeField] private RectTransform m_clockRect;
        [SerializeField] private CanvasGroup m_clockCanvasGroup;
        [SerializeField] private RectTransform m_minimapRect;
        [SerializeField] private CanvasGroup m_minimapCanvasGroup;
        [SerializeField] private RectTransform m_inventoryRect;
        [SerializeField] private CanvasGroup m_inventoryCanvasGroup;
        [SerializeField] private RectTransform m_walletRect;
        [SerializeField] private CanvasGroup m_walletCanvasGroup;
        [SerializeField] private RectTransform m_infoRect;
        [SerializeField] private CanvasGroup m_infoCanvasGroup;
        [SerializeField] private RectTransform m_emojiRect;
        [SerializeField] private CanvasGroup m_emojiCanvasGroup;
        [SerializeField, Range(0.1f, 3f)] private float m_entranceSpeed = 1f;
        [Inject]
        public InteractionViewModel InteractionViewModelInjected { get; set; }

        #endregion

        #region 내부 필드 (Private Fields)
        private InGameHUDViewModel m_viewModel;
        private Sequence m_clockWarningSequence;
        private Sequence m_entranceSequence;
        private Tween m_emojiTween;
        private Color m_clockDefaultColor;
        private float m_clueBaseHeight;
        private float m_clueVerticalPadding;
        private Vector2 m_clueTargetPosition;
        private Vector2 m_clockTargetPosition;
        private Vector2 m_minimapTargetPosition;
        private Vector2 m_inventoryTargetPosition;
        private Vector2 m_walletTargetPosition;
        private Vector2 m_infoTargetPosition;
        private Vector2 m_emojiTargetPosition;
        private bool m_clueInteractable;
        private bool m_clueBlocksRaycasts;
        private bool m_clockInteractable;
        private bool m_clockBlocksRaycasts;
        private bool m_minimapInteractable;
        private bool m_minimapBlocksRaycasts;
        private bool m_inventoryInteractable;
        private bool m_inventoryBlocksRaycasts;
        private bool m_walletInteractable;
        private bool m_walletBlocksRaycasts;
        private bool m_infoInteractable;
        private bool m_infoBlocksRaycasts;
        private bool m_emojiInteractable;
        private bool m_emojiBlocksRaycasts;
        private bool m_areEventsBound;
        private bool m_hasCachedEntranceTargets;
        private MinimapFrameDTO m_lastMinimapFrame;
        private MinimapExitMarkerDTO m_lastExitMarker;
        private Vector2 m_emojiMapWorldPosition;
        private float m_emojiMapExpiryTime;
        private bool m_hasMinimapFrame;
        private bool m_hasEmojiMapMarker;
        private bool m_isMinimapFallbackActive;
        private readonly List<Image> m_emojiMarkerPool = new List<Image>();

        public int ActiveEmojiMarkerCount
        {
            get
            {
                int activeCount = 0;
                for (int i = 0; i < m_emojiMarkerPool.Count; i++)
                {
                    if (m_emojiMarkerPool[i] != null && m_emojiMarkerPool[i].gameObject.activeSelf)
                    {
                        activeCount++;
                    }
                }
                return activeCount;
            }
        }

        private const float k_ClueEntranceStartTime = 0.60f;
        private const float k_InfoEntranceStartTime = 0.63f;
        private const float k_WalletEntranceStartTime = 0.63f;
        private const float k_MinimapEntranceStartTime = 0.67f;
        private const float k_InventoryEntranceStartTime = 0.70f;
        private const float k_ClockEntranceStartTime = 0.77f;
        private const float k_EmojiEntranceStartTime = 1.30f;
        private const float k_ClueEntranceMoveDuration = 0.30f;
        private const float k_LeftStatusEntranceMoveDuration = 0.27f;
        private const float k_MinimapEntranceMoveDuration = 0.23f;
        private const float k_InventoryEntranceMoveDuration = 0.20f;
        private const float k_ClockEntranceMoveDuration = 0.13f;
        private const float k_EmojiEntranceMoveDuration = 0.20f;

        private static readonly Vector2 s_clueEntranceStartOffset = Vector2.left * 593f;
        private static readonly Vector2 s_clockEntranceStartOffset = Vector2.up * 180f;
        private static readonly Vector2 s_minimapEntranceStartOffset = Vector2.zero;
        private static readonly Vector2 s_inventoryEntranceStartOffset = Vector2.down * 181f;
        private static readonly Vector2 s_walletEntranceStartOffset = Vector2.left * 213f;
        private static readonly Vector2 s_infoEntranceStartOffset = Vector2.left * 134f;
        private static readonly Vector2 s_emojiEntranceStartOffset = Vector2.left * 423f;
        #endregion

        #region 초기화 (Initialization)
        /// <summary>
        /// [기능]: HUD ViewModel을 주입받고 상태 변경 이벤트를 구독합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: PDF HUD 전체 바인딩을 추가했습니다.
        /// </summary>
        [Inject]
        public void Construct(InGameHUDViewModel viewModel)
        {
            UnbindEvents();
            m_viewModel = viewModel;
            if (m_clockBackground != null)
            {
                m_clockDefaultColor = m_clockBackground.color;
            }

            if (m_legacyEmojiFeedText != null)
            {
                m_legacyEmojiFeedText.gameObject.SetActive(false);
            }

            PrepareBagCapacityIndicator();

            BindEvents();
            if (m_viewModel != null)
            {
                HandleWalletChanged(m_viewModel.CurrentWalletText);
            }
        }
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        /// <summary>
        /// [기능]: 첫 렌더 이전에 HUD 진입 연출의 최종 위치를 저장하고 숨김 상태를 적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Awake()
        {
            PrepareEntranceState();
        }

        /// <summary>
        /// [기능]: HUD가 활성화될 때 지정된 순서로 진입 연출을 재생합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnEnable()
        {
            PlayEntrance();
        }

        /// <summary>
        /// [기능]: HUD가 비활성화될 때 진입 연출을 중지하고 입력 상태를 복원합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDisable()
        {
            StopEntranceSequence();
            RestoreEntranceFinalState();
        }

        /// <summary>
        /// [기능]: View 파괴 시 이벤트와 DOTween 연출을 안전하게 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 구독 및 Tween 누수 방지를 추가했습니다.
        /// </summary>
        private void OnDestroy()
        {
            StopEntranceSequence();
            RestoreEntranceFinalState();
            UnbindEvents();
            StopClockWarning();

            if (m_emojiTween != null)
            {
                m_emojiTween.Kill();
                m_emojiTween = null;
            }
        }

        /// <summary>
        /// [기능]: 실시간 배율과 무관한 시간 기준으로 이모지 미니맵 마커를 만료시킵니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Update()
        {
            if (!m_hasEmojiMapMarker || Time.unscaledTime < m_emojiMapExpiryTime)
            {
                return;
            }

            m_hasEmojiMapMarker = false;
            if (m_emojiMapMarker != null)
            {
                m_emojiMapMarker.gameObject.SetActive(false);
            }
        }
        #endregion

        #region HUD 진입 연출 (HUD Entrance Animation)
        /// <summary>
        /// [기능]: HUD 요소를 진입 시작 상태로 되돌립니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void PrepareEntranceState()
        {
            StopEntranceSequence();
            if (!CacheEntranceTargets())
            {
                return;
            }

            PrepareEntranceElement(m_clueRect, m_clueCanvasGroup, m_clueTargetPosition, s_clueEntranceStartOffset);
            PrepareEntranceElement(m_clockRect, m_clockCanvasGroup, m_clockTargetPosition, s_clockEntranceStartOffset);
            PrepareEntranceElement(m_minimapRect, m_minimapCanvasGroup, m_minimapTargetPosition, s_minimapEntranceStartOffset);
            PrepareEntranceElement(m_inventoryRect, m_inventoryCanvasGroup, m_inventoryTargetPosition, s_inventoryEntranceStartOffset);
            PrepareEntranceElement(m_walletRect, m_walletCanvasGroup, m_walletTargetPosition, s_walletEntranceStartOffset);
            PrepareEntranceElement(m_infoRect, m_infoCanvasGroup, m_infoTargetPosition, s_infoEntranceStartOffset);
            PrepareEntranceElement(m_emojiRect, m_emojiCanvasGroup, m_emojiTargetPosition, s_emojiEntranceStartOffset);
            m_minimapRect.localScale = Vector3.zero;
        }

        /// <summary>
        /// [기능]: HUD 요소의 순차 진입 DOTween Sequence를 시작합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void PlayEntrance()
        {
            PrepareEntranceState();
            if (!m_hasCachedEntranceTargets)
            {
                return;
            }

            m_entranceSequence = DOTween.Sequence()
                .SetId(this)
                .SetUpdate(true);

            InsertEntrance(
                k_ClueEntranceStartTime,
                m_clueRect,
                m_clueCanvasGroup,
                m_clueTargetPosition,
                k_ClueEntranceMoveDuration);
            InsertEntrance(
                k_InfoEntranceStartTime,
                m_infoRect,
                m_infoCanvasGroup,
                m_infoTargetPosition,
                k_LeftStatusEntranceMoveDuration);
            InsertEntrance(
                k_WalletEntranceStartTime,
                m_walletRect,
                m_walletCanvasGroup,
                m_walletTargetPosition,
                k_LeftStatusEntranceMoveDuration);
            InsertEntrance(
                k_MinimapEntranceStartTime,
                m_minimapRect,
                m_minimapCanvasGroup,
                m_minimapTargetPosition,
                k_MinimapEntranceMoveDuration);
            InsertEntrance(
                k_InventoryEntranceStartTime,
                m_inventoryRect,
                m_inventoryCanvasGroup,
                m_inventoryTargetPosition,
                k_InventoryEntranceMoveDuration);
            InsertEntrance(
                k_ClockEntranceStartTime,
                m_clockRect,
                m_clockCanvasGroup,
                m_clockTargetPosition,
                k_ClockEntranceMoveDuration);
            m_entranceSequence.Insert(
                k_MinimapEntranceStartTime,
                m_minimapRect.DOScale(Vector3.one, k_MinimapEntranceMoveDuration)
                    .SetEase(Ease.OutBack, 1.03f));
            InsertEntrance(
                k_EmojiEntranceStartTime,
                m_emojiRect,
                m_emojiCanvasGroup,
                m_emojiTargetPosition,
                k_EmojiEntranceMoveDuration);

            m_entranceSequence.OnComplete(HandleEntranceCompleted);
            m_entranceSequence.timeScale = Mathf.Clamp(m_entranceSpeed, 0.1f, 3f);
        }

        /// <summary>
        /// [기능]: Inspector HUD 참조의 최종 위치와 입력 상태를 최초 한 번 저장합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <returns>필수 HUD 참조가 모두 연결되었으면 true입니다.</returns>
        private bool CacheEntranceTargets()
        {
            if (m_hasCachedEntranceTargets)
            {
                return true;
            }

            if (!HasRequiredEntranceReferences())
            {
                return false;
            }

            m_clueTargetPosition = m_clueRect.anchoredPosition;
            m_clockTargetPosition = m_clockRect.anchoredPosition;
            m_minimapTargetPosition = m_minimapRect.anchoredPosition;
            m_inventoryTargetPosition = m_inventoryRect.anchoredPosition;
            m_walletTargetPosition = m_walletRect.anchoredPosition;
            m_infoTargetPosition = m_infoRect.anchoredPosition;
            m_emojiTargetPosition = m_emojiRect.anchoredPosition;

            m_clueInteractable = m_clueCanvasGroup.interactable;
            m_clueBlocksRaycasts = m_clueCanvasGroup.blocksRaycasts;
            m_clockInteractable = m_clockCanvasGroup.interactable;
            m_clockBlocksRaycasts = m_clockCanvasGroup.blocksRaycasts;
            m_minimapInteractable = m_minimapCanvasGroup.interactable;
            m_minimapBlocksRaycasts = m_minimapCanvasGroup.blocksRaycasts;
            m_inventoryInteractable = m_inventoryCanvasGroup.interactable;
            m_inventoryBlocksRaycasts = m_inventoryCanvasGroup.blocksRaycasts;
            m_walletInteractable = m_walletCanvasGroup.interactable;
            m_walletBlocksRaycasts = m_walletCanvasGroup.blocksRaycasts;
            m_infoInteractable = m_infoCanvasGroup.interactable;
            m_infoBlocksRaycasts = m_infoCanvasGroup.blocksRaycasts;
            m_emojiInteractable = m_emojiCanvasGroup.interactable;
            m_emojiBlocksRaycasts = m_emojiCanvasGroup.blocksRaycasts;

            m_hasCachedEntranceTargets = true;
            return true;
        }

        /// <summary>
        /// [기능]: 화면 가장자리 밖 위치와 투명 상태를 한 HUD 요소에 적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void PrepareEntranceElement(
            RectTransform targetRect,
            CanvasGroup canvasGroup,
            Vector2 targetPosition,
            Vector2 startOffset)
        {
            targetRect.anchoredPosition = targetPosition + startOffset;
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;
        }

        /// <summary>
        /// [기능]: 지정한 시작 시점에 이동과 페이드를 진입 Sequence에 삽입합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void InsertEntrance(
            float startTime,
            RectTransform targetRect,
            CanvasGroup canvasGroup,
            Vector2 targetPosition,
            float moveDuration)
        {
            m_entranceSequence.Insert(
                startTime,
                DOTween.To(
                        () => targetRect.anchoredPosition,
                        value => targetRect.anchoredPosition = value,
                        targetPosition,
                        moveDuration)
                    .SetEase(Ease.OutCubic));
            m_entranceSequence.Insert(
                startTime,
                DOTween.To(
                    () => canvasGroup.alpha,
                    value => canvasGroup.alpha = value,
                    1f,
                    moveDuration));
        }

        /// <summary>
        /// [기능]: HUD 진입 연출을 마친 뒤 최종 표시 및 입력 수신 상태를 복원합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleEntranceCompleted()
        {
            m_entranceSequence = null;
            RestoreEntranceFinalState();
        }

        /// <summary>
        /// [기능]: HUD 진입에 필요한 Inspector 참조가 모두 설정되었는지 확인합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private bool HasRequiredEntranceReferences()
        {
            return m_clueRect != null && m_clueCanvasGroup != null
                && m_clockRect != null && m_clockCanvasGroup != null
                && m_minimapRect != null && m_minimapCanvasGroup != null
                && m_inventoryRect != null && m_inventoryCanvasGroup != null
                && m_walletRect != null && m_walletCanvasGroup != null
                && m_infoRect != null && m_infoCanvasGroup != null
                && m_emojiRect != null && m_emojiCanvasGroup != null;
        }

        /// <summary>
        /// [기능]: 진행 중인 HUD 진입 Sequence만 종료합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void StopEntranceSequence()
        {
            if (m_entranceSequence == null)
            {
                return;
            }

            m_entranceSequence.Kill(false);
            m_entranceSequence = null;
        }

        /// <summary>
        /// [기능]: HUD 요소를 저장된 최종 위치와 원래 입력 상태로 복구합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void RestoreEntranceFinalState()
        {
            if (!m_hasCachedEntranceTargets)
            {
                return;
            }

            RestoreEntranceElement(m_clueRect, m_clueCanvasGroup, m_clueTargetPosition, m_clueInteractable, m_clueBlocksRaycasts);
            RestoreEntranceElement(m_clockRect, m_clockCanvasGroup, m_clockTargetPosition, m_clockInteractable, m_clockBlocksRaycasts);
            RestoreEntranceElement(m_minimapRect, m_minimapCanvasGroup, m_minimapTargetPosition, m_minimapInteractable, m_minimapBlocksRaycasts);
            RestoreEntranceElement(m_inventoryRect, m_inventoryCanvasGroup, m_inventoryTargetPosition, m_inventoryInteractable, m_inventoryBlocksRaycasts);
            RestoreEntranceElement(m_walletRect, m_walletCanvasGroup, m_walletTargetPosition, m_walletInteractable, m_walletBlocksRaycasts);
            RestoreEntranceElement(m_infoRect, m_infoCanvasGroup, m_infoTargetPosition, m_infoInteractable, m_infoBlocksRaycasts);
            RestoreEntranceElement(m_emojiRect, m_emojiCanvasGroup, m_emojiTargetPosition, m_emojiInteractable, m_emojiBlocksRaycasts);
            m_minimapRect.localScale = Vector3.one;
        }

        /// <summary>
        /// [기능]: 한 HUD 요소의 최종 위치, 표시 및 입력 수신 상태를 복구합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private static void RestoreEntranceElement(
            RectTransform targetRect,
            CanvasGroup canvasGroup,
            Vector2 targetPosition,
            bool interactable,
            bool blocksRaycasts)
        {
            targetRect.anchoredPosition = targetPosition;
            canvasGroup.alpha = 1f;
            canvasGroup.interactable = interactable;
            canvasGroup.blocksRaycasts = blocksRaycasts;
        }
        #endregion

        #region 이벤트 구독 (Event Binding)
        /// <summary>
        /// [기능]: ViewModel 상태 변경 이벤트를 View 갱신 메서드에 연결합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 단방향 HUD 바인딩을 구성했습니다.
        /// </summary>
        private void BindEvents()
        {
            if (m_viewModel == null || m_areEventsBound)
            {
                return;
            }

            m_viewModel.OnClueChanged += HandleClueChanged;
            m_viewModel.OnWalletChanged += HandleWalletChanged;
            m_viewModel.OnBagChanged += HandleBagChanged;
            m_viewModel.OnClockChanged += HandleClockChanged;
            m_viewModel.OnToastRequested += HandleToastRequested;
            m_viewModel.OnExitMarkerChanged += HandleExitMarkerChanged;
            m_viewModel.OnEmojiFeedChanged += HandleEmojiFeedChanged;
            m_viewModel.OnEmojiMapWorldChanged += HandleEmojiMapWorldChanged;
            m_viewModel.OnMinimapFrameChanged += HandleMinimapFrameChanged;
            m_viewModel.OnAttachedEmojisChanged += HandleAttachedEmojisChanged;
            if (InteractionViewModelInjected != null)
            {
                InteractionViewModelInjected.OnCrosshairStateChanged += HandleCrosshairStateChanged;
            }
            m_areEventsBound = true;
            HandleClueChanged(m_viewModel.CurrentClueText);
        }

        /// <summary>
        /// [기능]: ViewModel 상태 변경 이벤트 구독을 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 전환 시 이벤트 누수를 방지합니다.
        /// </summary>
        private void UnbindEvents()
        {
            if (m_viewModel == null || !m_areEventsBound)
            {
                return;
            }

            m_viewModel.OnClueChanged -= HandleClueChanged;
            m_viewModel.OnWalletChanged -= HandleWalletChanged;
            m_viewModel.OnBagChanged -= HandleBagChanged;
            m_viewModel.OnClockChanged -= HandleClockChanged;
            m_viewModel.OnToastRequested -= HandleToastRequested;
            m_viewModel.OnExitMarkerChanged -= HandleExitMarkerChanged;
            m_viewModel.OnEmojiFeedChanged -= HandleEmojiFeedChanged;
            m_viewModel.OnEmojiMapWorldChanged -= HandleEmojiMapWorldChanged;
            m_viewModel.OnMinimapFrameChanged -= HandleMinimapFrameChanged;
            m_viewModel.OnAttachedEmojisChanged -= HandleAttachedEmojisChanged;
            if (InteractionViewModelInjected != null)
            {
                InteractionViewModelInjected.OnCrosshairStateChanged -= HandleCrosshairStateChanged;
            }
            m_areEventsBound = false;
        }

        private void HandleAttachedEmojisChanged(Systems.MinimapWorldEmojiState[] attachedEmojis, int count)
        {
            if (m_minimapRect == null) return;

            while (m_emojiMarkerPool.Count < count)
            {
                var markerGO = new GameObject($"AttachedEmojiMarker_{m_emojiMarkerPool.Count}", typeof(RectTransform), typeof(Image));
                markerGO.transform.SetParent(m_minimapRect, false);
                var img = markerGO.GetComponent<Image>();
                img.rectTransform.sizeDelta = new Vector2(10f, 10f);
                img.color = Color.yellow;
                m_emojiMarkerPool.Add(img);
            }

            for (int i = 0; i < m_emojiMarkerPool.Count; i++)
            {
                if (i < count && attachedEmojis != null && i < attachedEmojis.Length && attachedEmojis[i].IsAttached)
                {
                    var state = attachedEmojis[i];
                    m_emojiMarkerPool[i].gameObject.SetActive(true);

                    if (m_hasMinimapFrame)
                    {
                        var projection = MinimapProjection.Project(
                            new Vector2(state.WorldX, state.WorldZ),
                            new Vector2(m_lastMinimapFrame.LocalWorldX, m_lastMinimapFrame.LocalWorldZ),
                            m_lastMinimapFrame.LocalHeadingDegrees,
                            m_minimapDefinition != null ? m_minimapDefinition.NorthRotation : 0f,
                            m_minimapDefinition != null ? m_minimapDefinition.WorldBounds : default,
                            m_minimapDefinition != null ? m_minimapDefinition.DefaultZoom : 1f,
                            m_minimapRect.rect.size);

                        m_emojiMarkerPool[i].rectTransform.anchoredPosition = projection.AnchoredPosition;
                    }
                }
                else
                {
                    m_emojiMarkerPool[i].gameObject.SetActive(false);
                }
            }
        }

        private void HandleCrosshairStateChanged(Player.Logic.CrosshairState state)
        {
            if (m_crosshairImage == null) return;
            switch (state)
            {
                case Player.Logic.CrosshairState.Interactable:
                    m_crosshairImage.color = Color.green;
                    break;
                case Player.Logic.CrosshairState.Grabbable:
                    m_crosshairImage.color = Color.yellow;
                    break;
                case Player.Logic.CrosshairState.BagStorable:
                    m_crosshairImage.color = Color.cyan;
                    break;
                case Player.Logic.CrosshairState.Blocked:
                    m_crosshairImage.color = Color.red;
                    break;
                case Player.Logic.CrosshairState.Default:
                default:
                    m_crosshairImage.color = Color.white;
                    break;
            }
        }
        #endregion

        #region 이벤트 핸들러 (Event Handlers)
        /// <summary>
        /// [기능]: 단서 텍스트와 기존 패널 높이를 함께 갱신하여 펼친 개인 단서 전체를 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 단서 상태 바인딩을 추가했습니다.
        /// </summary>
        private void HandleClueChanged(string clue)
        {
            if (m_clueText != null)
            {
                m_clueText.text = clue;
                if (m_clueRect != null)
                {
                    if (m_clueBaseHeight <= 0f)
                    {
                        m_clueBaseHeight = m_clueRect.rect.height;
                        m_clueVerticalPadding = Mathf.Max(0f, m_clueBaseHeight - m_clueText.rectTransform.rect.height);
                    }

                    float preferredHeight = m_clueText.GetPreferredValues(
                        clue, m_clueText.rectTransform.rect.width, Mathf.Infinity).y;
                    m_clueRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                        Mathf.Max(m_clueBaseHeight, preferredHeight + m_clueVerticalPadding));
                }
            }
        }

        /// <summary>
        /// [기능]: 소지금 텍스트를 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 정수형 달러 표시를 추가했습니다.
        /// </summary>
        private void HandleWalletChanged(string wallet)
        {
            if (m_walletText != null)
            {
                m_walletText.text = wallet;
            }
        }

        /// <summary>
        /// [기능]: 가방 총 무게 텍스트를 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 가방 적재 상태 표시를 추가했습니다.
        /// </summary>
        private void HandleBagChanged(GW_Devpirot.Systems.BagHudState state)
        {
            if (m_bagCapacityIndicator != null)
            {
                m_bagCapacityIndicator.Apply(state);
            }
        }

        private void PrepareBagCapacityIndicator()
        {
            Transform indicatorParent = transform;
            if (m_legacyBagWeightText != null)
            {
                m_legacyBagWeightText.text = string.Empty;
                indicatorParent = m_legacyBagWeightText.rectTransform.parent;
                m_legacyBagWeightText.gameObject.SetActive(false);
            }

            if (m_bagCapacityIndicator != null)
            {
                m_bagCapacityIndicator.gameObject.SetActive(true);
                return;
            }

            BagCapacityIndicatorView prefab = Resources.Load<BagCapacityIndicatorView>(k_BagCapacityIndicatorResourcePath);
            if (prefab == null)
            {
                Debug.LogError($"[InGameHUDView] Bag HUD prefab not found at Resources/{k_BagCapacityIndicatorResourcePath}.");
                return;
            }

            m_bagCapacityIndicator = Instantiate(prefab, indicatorParent, false);
            m_bagCapacityIndicator.name = prefab.name;
        }

        /// <summary>
        /// [기능]: 공통 게임 시각과 시간 단서 경고 연출을 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 붉은 점멸 경고를 추가했습니다.
        /// </summary>
        private void HandleClockChanged(string clock, bool isWarning)
        {
            if (m_clockText != null)
            {
                m_clockText.text = clock;
            }

            if (isWarning)
            {
                StartClockWarning();
            }
            else
            {
                StopClockWarning();
            }
        }

        /// <summary>
        /// [기능]: 탈출 마커 상태를 저장하고 마지막 로컬 프레임 기준으로 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-26
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 표시 여부와 월드 좌표를 함께 반영하도록 변경했습니다.
        /// </summary>
        private void HandleExitMarkerChanged(MinimapExitMarkerDTO exitMarker)
        {
            m_lastExitMarker = exitMarker;
            UpdateExitMarker();
        }

        private void HandleToastRequested(string message)
        {
            ShowToast(message);
        }

        public void ShowToast(string message)
        {
            if (m_legacyEmojiFeedText != null)
            {
                m_legacyEmojiFeedText.text = message;
                m_legacyEmojiFeedText.gameObject.SetActive(!string.IsNullOrEmpty(message));
            }
        }

        /// <summary>
        /// [기능]: 최근 이모지 사용 정보를 순번대로 표시하고 플로팅 연출을 재생합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 최근 이모지 피드와 DOTween 연출을 추가했습니다.
        /// </summary>
        private void HandleEmojiFeedChanged(EmojiFeedEntryViewState[] entries, int entryCount)
        {
            if (m_emojiFeedEntries == null || m_emojiFeedContent == null)
            {
                return;
            }

            for (int index = 0; index < m_emojiFeedEntries.Length; index++)
            {
                EmojiFeedEntryView entryView = m_emojiFeedEntries[index];
                if (entryView == null)
                {
                    continue;
                }

                if (index < entryCount)
                {
                    entryView.Show(entries[index]);
                }
                else
                {
                    entryView.Hide();
                }
            }

            RectTransform rectTransform = m_emojiFeedContent;
            rectTransform.anchoredPosition = Vector2.zero;

            if (m_emojiTween != null)
            {
                m_emojiTween.Kill();
            }

            float startY = rectTransform.anchoredPosition.y;
            m_emojiTween = DOTween.To(
                () => startY,
                value =>
                {
                    if (rectTransform != null)
                    {
                        Vector2 position = rectTransform.anchoredPosition;
                        position.y = value;
                        rectTransform.anchoredPosition = position;
                    }
                },
                18.0f,
                0.35f).SetEase(Ease.OutCubic).SetUpdate(true);
        }

        /// <summary>
        /// [기능]: 이모지 사용 위치를 미니맵에 아이템 ID와 함께 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 미니맵 이모지 마커 표시를 추가했습니다.
        /// </summary>
        private void HandleEmojiMapWorldChanged(int itemId, float worldX, float worldZ)
        {
            if (m_emojiMapMarker == null)
            {
                return;
            }

            m_emojiMapWorldPosition = new Vector2(worldX, worldZ);
            m_emojiMapExpiryTime = Time.unscaledTime + k_EmojiMapLifetimeSeconds;
            m_hasEmojiMapMarker = true;
            UpdateEmojiMapMarker();
            if (m_emojiMapMarkerText != null)
            {
                m_emojiMapMarkerText.text = $"#{itemId}";
            }
        }

        /// <summary>
        /// [기능]: 미니맵 플레이어 마커 풀의 위치와 활성 상태를 갱신합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 정적 단면도 좌표 투영을 추가했습니다.
        /// </summary>
        private void HandleMinimapFrameChanged(
            MinimapMarkerDTO[] markers,
            int markerCount,
            MinimapFrameDTO frame)
        {
            if (!frame.HasLocalPlayer)
            {
                if (!m_hasMinimapFrame)
                {
                    HideMinimapMarkers();
                    if (m_localPlayerMarker != null)
                    {
                        m_localPlayerMarker.gameObject.SetActive(false);
                    }
                }

                return;
            }

            m_lastMinimapFrame = frame;
            m_hasMinimapFrame = true;
            if (!TryApplyMinimapMap(frame) || m_playerMarkers == null)
            {
                HideMinimapMarkers();
                return;
            }

            Vector2 viewportSize = m_minimapViewport.rect.size;
            Vector2 localWorldPosition = new Vector2(frame.LocalWorldX, frame.LocalWorldZ);
            if (m_localPlayerMarker != null)
            {
                m_localPlayerMarker.anchoredPosition = Vector2.zero;
                m_localPlayerMarker.gameObject.SetActive(true);
            }

            for (int i = 0; i < m_playerMarkers.Length; i++)
            {
                RectTransform marker = m_playerMarkers[i];
                if (marker == null)
                {
                    continue;
                }

                bool isActive = i < markerCount && markers[i].IsActive && !markers[i].IsLocalPlayer;
                MinimapProjectionResult projection = default;
                if (isActive)
                {
                    projection = MinimapProjection.Project(
                        new Vector2(markers[i].WorldX, markers[i].WorldZ),
                        localWorldPosition,
                        frame.LocalHeadingDegrees,
                        m_minimapDefinition.NorthRotation,
                        m_minimapDefinition.WorldBounds,
                        m_minimapDefinition.DefaultZoom,
                        viewportSize);
                    isActive = projection.IsVisible;
                }

                marker.gameObject.SetActive(isActive);
                if (!isActive)
                {
                    continue;
                }

                marker.anchoredPosition = projection.AnchoredPosition;
                Image markerImage = marker.GetComponent<Image>();
                if (markerImage != null)
                {
                    markerImage.color = markers[i].IsLocalPlayer ? Color.yellow : Color.white;
                }
            }

            UpdateEmojiMapMarker();
            UpdateExitMarker();
        }

        /// <summary>
        /// [기능]: 정의 에셋을 지도 Image와 플레이어 중심 콘텐츠 변환에 적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private bool TryApplyMinimapMap(MinimapFrameDTO frame)
        {
            if (m_minimapDefinition == null || !m_minimapDefinition.IsValid ||
                m_minimapMapImage == null || m_minimapViewport == null || m_minimapContent == null)
            {
                ApplyMinimapFallback();
                return false;
            }

            Vector2 viewportSize = m_minimapViewport.rect.size;
            if (viewportSize.x <= 0.0f || viewportSize.y <= 0.0f)
            {
                ApplyMinimapFallback();
                return false;
            }

            m_isMinimapFallbackActive = false;
            m_minimapMapImage.sprite = m_minimapDefinition.MapSprite;
            m_minimapMapImage.color = Color.white;
            Vector2 mapSize = Vector2.Scale(viewportSize, Vector2.one * m_minimapDefinition.DefaultZoom);
            m_minimapContent.sizeDelta = mapSize;
            m_minimapMapImage.rectTransform.sizeDelta = mapSize;
            m_minimapMapImage.rectTransform.anchoredPosition = Vector2.zero;

            MinimapProjectionResult mapCenter = MinimapProjection.Project(
                m_minimapDefinition.WorldCenter,
                new Vector2(frame.LocalWorldX, frame.LocalWorldZ),
                frame.LocalHeadingDegrees,
                m_minimapDefinition.NorthRotation,
                m_minimapDefinition.WorldBounds,
                m_minimapDefinition.DefaultZoom,
                viewportSize);
            m_minimapContent.anchoredPosition = mapCenter.AnchoredPosition;
            m_minimapContent.localRotation = Quaternion.Euler(
                0.0f,
                0.0f,
                frame.LocalHeadingDegrees + m_minimapDefinition.NorthRotation);
            return true;
        }

        /// <summary>
        /// [기능]: 미니맵 정의가 무효일 때 단색 배경을 유지하고 상태 전환당 한 번만 경고합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ApplyMinimapFallback()
        {
            if (!m_isMinimapFallbackActive)
            {
                Debug.LogWarning("[InGameHUDView] 미니맵 정의, Sprite, 크기 또는 UI 참조가 유효하지 않아 단색 배경을 사용합니다.");
                m_isMinimapFallbackActive = true;
            }

            if (m_minimapMapImage != null)
            {
                m_minimapMapImage.sprite = null;
                m_minimapMapImage.color = Color.white;
            }
        }

        /// <summary>
        /// [기능]: 이모지 월드 위치를 마지막 로컬 프레임의 단일 미니맵 좌표계로 투영합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateEmojiMapMarker()
        {
            if (m_emojiMapMarker == null || Time.time > m_emojiMapExpiryTime ||
                m_minimapDefinition == null || !m_minimapDefinition.IsValid || m_minimapViewport == null)
            {
                if (m_emojiMapMarker != null)
                {
                    m_emojiMapMarker.gameObject.SetActive(false);
                }

                return;
            }

            if (!m_hasMinimapFrame)
            {
                m_emojiMapMarker.gameObject.SetActive(false);
                return;
            }

            MinimapProjectionResult projection = MinimapProjection.Project(
                m_emojiMapWorldPosition,
                new Vector2(m_lastMinimapFrame.LocalWorldX, m_lastMinimapFrame.LocalWorldZ),
                m_lastMinimapFrame.LocalHeadingDegrees,
                m_minimapDefinition.NorthRotation,
                m_minimapDefinition.WorldBounds,
                m_minimapDefinition.DefaultZoom,
                m_minimapViewport.rect.size);
            m_emojiMapMarker.anchoredPosition = projection.AnchoredPosition;
            m_emojiMapMarker.gameObject.SetActive(projection.IsVisible);
        }

        /// <summary>
        /// [기능]: 탈출 월드 위치를 마지막 로컬 프레임의 단일 미니맵 좌표계로 투영합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateExitMarker()
        {
            if (m_exitMarker == null)
            {
                return;
            }

            RectTransform exitMarkerRect = m_exitMarker.transform as RectTransform;
            if (!m_lastExitMarker.IsVisible || !m_lastExitMarker.HasWorldPosition ||
                !m_hasMinimapFrame || m_minimapDefinition == null || !m_minimapDefinition.IsValid ||
                m_minimapViewport == null || exitMarkerRect == null)
            {
                m_exitMarker.SetActive(false);
                return;
            }

            MinimapProjectionResult projection = MinimapProjection.Project(
                new Vector2(m_lastExitMarker.WorldX, m_lastExitMarker.WorldZ),
                new Vector2(m_lastMinimapFrame.LocalWorldX, m_lastMinimapFrame.LocalWorldZ),
                m_lastMinimapFrame.LocalHeadingDegrees,
                m_minimapDefinition.NorthRotation,
                m_minimapDefinition.WorldBounds,
                m_minimapDefinition.DefaultZoom,
                m_minimapViewport.rect.size);
            exitMarkerRect.anchoredPosition = projection.AnchoredPosition;
            m_exitMarker.SetActive(projection.IsVisible);
        }

        /// <summary>
        /// [기능]: 미니맵 폴백 상태에서 로컬 외 표시 마커를 숨깁니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HideMinimapMarkers()
        {
            if (m_playerMarkers != null)
            {
                for (int index = 0; index < m_playerMarkers.Length; index++)
                {
                    if (m_playerMarkers[index] != null)
                    {
                        m_playerMarkers[index].gameObject.SetActive(false);
                    }
                }
            }

            if (m_emojiMapMarker != null)
            {
                m_emojiMapMarker.gameObject.SetActive(false);
            }

            if (m_exitMarker != null)
            {
                m_exitMarker.SetActive(false);
            }
        }
        #endregion

        #region 연출 (Animation)
        /// <summary>
        /// [기능]: 시간 단서 경고의 붉은 점멸 시퀀스를 시작합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 중복 시퀀스 생성을 방지했습니다.
        /// </summary>
        private void StartClockWarning()
        {
            if (m_clockBackground == null || m_clockWarningSequence != null)
            {
                return;
            }

            m_clockWarningSequence = DOTween.Sequence().SetUpdate(true);
            Color warningColor = new Color(0.8f, 0.05f, 0.05f, 0.95f);
            m_clockWarningSequence.Append(DOTween.To(
                () => m_clockBackground.color,
                value =>
                {
                    if (m_clockBackground != null)
                    {
                        m_clockBackground.color = value;
                    }
                },
                warningColor,
                0.35f));
            m_clockWarningSequence.Append(DOTween.To(
                () => m_clockBackground.color,
                value =>
                {
                    if (m_clockBackground != null)
                    {
                        m_clockBackground.color = value;
                    }
                },
                m_clockDefaultColor,
                0.35f));
            m_clockWarningSequence.SetLoops(-1);
        }

        /// <summary>
        /// [기능]: 시간 단서 경고 시퀀스를 중지하고 기본 색상으로 복구합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 경고 종료 시 색상 복구를 추가했습니다.
        /// </summary>
        private void StopClockWarning()
        {
            if (m_clockWarningSequence != null)
            {
                m_clockWarningSequence.Kill();
                m_clockWarningSequence = null;
            }

            if (m_clockBackground != null)
            {
                m_clockBackground.color = m_clockDefaultColor;
            }
        }
        #endregion
    }
}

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
        #endregion

        #region 내부 필드 (Private Fields)
        private InGameHUDViewModel m_viewModel;
        private Sequence m_clockWarningSequence;
        private Tween m_emojiTween;
        private Color m_clockDefaultColor;
        private bool m_areEventsBound;
        private MinimapFrameDTO m_lastMinimapFrame;
        private Vector2 m_emojiMapWorldPosition;
        private float m_emojiMapExpiryTime;
        private bool m_hasMinimapFrame;
        private bool m_hasEmojiMapMarker;
        private bool m_isMinimapFallbackActive;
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
        }
        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)
        /// <summary>
        /// [기능]: View 파괴 시 이벤트와 DOTween 연출을 안전하게 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-14
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 구독 및 Tween 누수 방지를 추가했습니다.
        /// </summary>
        private void OnDestroy()
        {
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
            m_viewModel.OnExitMarkerVisibilityChanged += HandleExitMarkerVisibilityChanged;
            m_viewModel.OnEmojiFeedChanged += HandleEmojiFeedChanged;
            m_viewModel.OnEmojiMapWorldChanged += HandleEmojiMapWorldChanged;
            m_viewModel.OnMinimapFrameChanged += HandleMinimapFrameChanged;
            m_areEventsBound = true;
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
            m_viewModel.OnExitMarkerVisibilityChanged -= HandleExitMarkerVisibilityChanged;
            m_viewModel.OnEmojiFeedChanged -= HandleEmojiFeedChanged;
            m_viewModel.OnEmojiMapWorldChanged -= HandleEmojiMapWorldChanged;
            m_viewModel.OnMinimapFrameChanged -= HandleMinimapFrameChanged;
            m_areEventsBound = false;
        }
        #endregion

        #region 이벤트 핸들러 (Event Handlers)
        /// <summary>
        /// [기능]: 단서 텍스트를 갱신합니다.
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
        private void HandleBagChanged(GW_Devpirot.Systems.BagCapacityHudState state)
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
        /// [기능]: 라운드 목표 단계에 따라 미니맵 탈출 마커를 표시하거나 숨깁니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-19
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 금고 개방 전 탈출 위치를 노출하지 않도록 단계 바인딩을 추가했습니다.
        /// </summary>
        private void HandleExitMarkerVisibilityChanged(bool isVisible)
        {
            if (m_exitMarker != null)
            {
                m_exitMarker.SetActive(isVisible);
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
            if (m_emojiMapMarker == null || !m_hasEmojiMapMarker ||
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

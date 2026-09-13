using System;
using DG.Tweening;
using GW_Devpirot.Data;
using GW_Devpirot.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 인게임 라운드 결과(탈출 성공/체포 실패) 연출 재생 및 결과 패널 표시를 담당하는 UI 뷰입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class RoundResultView : MonoBehaviour
    {
        /// <summary>
        /// [기능]: 결과 연출(성공/실패)별 애니메이션 타이밍 및 트윈 설정을 저장하는 구조체입니다.
        /// [작성자]: 윤승종
        /// </summary>
        [Serializable]
        private struct RoundResultAnimationSettings
        {
            /// <summary>
            /// [기능]: 딤드 배경 오버레이 페이드인 시간 (초 단위)
            /// </summary>
            [Min(0f)] public float OverlayFadeDuration;

            /// <summary>
            /// [기능]: 연출 텍스트 등장 페이드 및 스케일 애니메이션 시간 (초 단위)
            /// </summary>
            [Min(0f)] public float TextEnterDuration;

            /// <summary>
            /// [기능]: 연출 텍스트 화면 유지 시간 (초 단위)
            /// </summary>
            [Min(0f)] public float HoldDuration;

            /// <summary>
            /// [기능]: 딤드 배경의 최종 알파 불투명도 (0~1 범위)
            /// </summary>
            [Range(0f, 1f)] public float OverlayAlpha;

            /// <summary>
            /// [기능]: 텍스트 애니메이션 시작 시점의 스케일 비율
            /// </summary>
            [Min(0.01f)] public float StartScale;

            /// <summary>
            /// [기능]: 텍스트 등장 시 적용할 DOTween 이징 효과 종류
            /// </summary>
            public Ease TextEnterEase;
        }

        #region 에디터 설정 (Inspector)
        [Header("결과 애니메이션 설정")]
        [Tooltip("탈출 성공 연출 설정 (총 2.03초: Fade 0.3s + Enter 0.5s + Hold 1.23s)")]
        [SerializeField] private RoundResultAnimationSettings m_successSettings = new RoundResultAnimationSettings
        {
            OverlayFadeDuration = 0.3f,
            TextEnterDuration = 0.5f,
            HoldDuration = 1.23f,
            OverlayAlpha = 0.5f,
            StartScale = 0.8f,
            TextEnterEase = Ease.OutBack
        };

        [Tooltip("체포 실패 연출 설정 (총 4.03초: Fade 0.5s + Enter 0.7s + Hold 2.83s)")]
        [SerializeField] private RoundResultAnimationSettings m_arrestSettings = new RoundResultAnimationSettings
        {
            OverlayFadeDuration = 0.5f,
            TextEnterDuration = 0.7f,
            HoldDuration = 2.83f,
            OverlayAlpha = 0.7f,
            StartScale = 0.8f,
            TextEnterEase = Ease.OutBack
        };

        [Tooltip("인트로 종료 후 최종 결과 패널 연결 페이드 시간 (초 단위)")]
        [Min(0f)] [SerializeField] private float m_panelFadeDuration = 0.15f;

        [Header("UI 계층 및 패널")]
        [SerializeField] private CanvasGroup m_layerCanvasGroup;
        [SerializeField] private Image m_dimmedBackground;
        [SerializeField] private CanvasGroup m_introCanvasGroup;
        [SerializeField] private RectTransform m_outcomeTextRect;
        [SerializeField] private TMP_Text m_outcomeText;
        [SerializeField] private CanvasGroup m_resultCanvasGroup;
        [SerializeField] private Image m_resultBackground;
        [Tooltip("최종 결과 패널 전용 제목 텍스트 (TMPro)")]
        [SerializeField] private TMP_Text m_resultTitle;
        [SerializeField] private GameObject m_letterboxBackground;

        [Header("스프라이트 설정")]
        [Tooltip("탈출 성공 결과 배경 스프라이트 (Background_2.png 전용)")]
        [SerializeField] private Sprite m_successSprite;
        [Tooltip("체포 실패 결과 배경 스프라이트 (Background_3.png 전용)")]
        [SerializeField] private Sprite m_arrestSprite;

        [Header("버튼 설정")]
        [SerializeField] private Button m_lobbyButton;
        [SerializeField] private Button m_nextStageButton;
        [SerializeField] private Button m_detailsButton;
        [SerializeField] private Button m_backButton;
        [SerializeField] private GameObject m_playerCards;
        [SerializeField] private GameObject m_rewardAmounts;
        [SerializeField] private TMP_Text[] m_characterTexts = new TMP_Text[4];
        [SerializeField] private TMP_Text[] m_currencyTexts = new TMP_Text[4];

        [Header("텍스트 색상 및 문구 설정")]
        [SerializeField] private Color m_successTextColor = new Color(1f, 0.85f, 0.2f, 1f);
        [SerializeField] private Color m_arrestTextColor = Color.white;
        [SerializeField] private string m_successText = "탈출 성공!";
        [SerializeField] private string m_arrestText = "탈출 실패";
        #endregion

        #region 이벤트
        /// <summary>
        /// [기능]: 사용자가 로비 돌아가기 버튼을 클릭했을 때 발생하는 이벤트입니다.
        /// </summary>
        public event Action OnLobbyRequested;
        public event Action OnDetailsRequested;
        public event Action OnSummaryRequested;
        public event Action OnPresentationClosed;
        #endregion

        #region 내부 필드
        private Sequence m_sequence;
        private bool m_hasPlayed;
        private bool m_hasRequestedLobby;
        private bool m_isSuccess;
        private bool m_isDetailVisible;
        private bool m_isPanelReady;
        #endregion

        #region 유니티 생명주기
        /// <summary>
        /// [기능]: UI 참조들의 초기 비활성/투명 상태를 설정하고 버튼 콜백을 연결합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Awake()
        {
            InitializeInitialState();
            BindButtonEvents();
        }

        /// <summary>
        /// [기능]: 컴포넌트 비활성화 시 실행 중인 시퀀스를 정지하고 입력/레이캐스트 상태를 안전하게 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDisable()
        {
            m_isPanelReady = false;
            OnPresentationClosed?.Invoke();
            KillActiveSequence();
            if (m_layerCanvasGroup != null)
            {
                m_layerCanvasGroup.interactable = false;
                m_layerCanvasGroup.blocksRaycasts = false;
            }
            if (m_resultCanvasGroup != null)
            {
                m_resultCanvasGroup.interactable = false;
                m_resultCanvasGroup.blocksRaycasts = false;
            }
            if (m_letterboxBackground != null)
            {
                m_letterboxBackground.SetActive(false);
            }
        }

        /// <summary>
        /// [기능]: 컴포넌트 파괴 시 버튼 리스너 해제 및 실행 중인 DOTween 시퀀스를 안전하게 정지합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDestroy()
        {
            UnbindButtonEvents();
            KillActiveSequence();
        }
        #endregion

        #region 공개 메서드
        /// <summary>
        /// [기능]: 최근 수집된 라운드 결과 DTO 데이터입니다.
        /// </summary>
        public RoundResultDTO LatestResult { get; private set; }

        /// <summary>
        /// [기능]: 상세 라운드 결과 DTO 데이터를 수용하여 연출을 재생합니다.
        /// </summary>
        public void Play(RoundResultDTO dto)
        {
            if (m_hasPlayed || !RoundObjectiveTransition.IsTerminal(dto.ObjectivePhase))
            {
                return;
            }
            LatestResult = dto;
            Play(dto.ObjectivePhase);
        }

        /// <summary>
        /// [기능]: 라운드 결과 단계(Cleared/Arrested)에 맞춰 연출 시퀀스를 재생하고 최종 결과 패널을 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-27
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 제공 영상 기준 성공(2.03초) 및 실패(4.03초) 연출 구현
        /// </summary>
        /// <param name="phase">라운드 결과 단계 (Cleared 또는 Arrested)</param>
        public void Play(RoundObjectivePhase phase)
        {
            if (m_hasPlayed)
            {
                Debug.LogWarning("[RoundResultView] 이미 결과 연출이 재생되었습니다. 중복 요청을 무시합니다.");
                return;
            }

            if (!RoundObjectiveTransition.IsTerminal(phase))
            {
                Debug.LogWarning($"[RoundResultView] 비종료 상태({phase})에서는 결과 연출을 재생할 수 없습니다.");
                return;
            }

            if (!ValidateReferences(phase))
            {
                Debug.LogError("[RoundResultView] 필수 UI 참조 또는 스프라이트가 누락되어 결과 연출을 시작할 수 없습니다.");
                if (m_layerCanvasGroup != null)
                {
                    m_layerCanvasGroup.blocksRaycasts = false;
                }
                return;
            }

            m_hasPlayed = true;
            m_hasRequestedLobby = false;

            bool isSuccess = (phase == RoundObjectivePhase.Cleared);
            m_isSuccess = isSuccess;
            m_isDetailVisible = isSuccess;
            m_isPanelReady = false;
            ApplyParticipantResults();
            RoundResultAnimationSettings settings = isSuccess ? m_successSettings : m_arrestSettings;

            ApplyVisualPreset(isSuccess);

            // 레이어 활성화 (카메라와 HUD를 끄지 않고 오버레이만 덮음)
            m_layerCanvasGroup.alpha = 1f;
            m_layerCanvasGroup.blocksRaycasts = true;
            m_layerCanvasGroup.interactable = true;

            // 인트로 초기 상태 구성
            Color dimmedColor = m_dimmedBackground.color;
            dimmedColor.a = 0f;
            m_dimmedBackground.color = dimmedColor;
            m_dimmedBackground.gameObject.SetActive(true);

            m_introCanvasGroup.alpha = 0f;
            m_introCanvasGroup.gameObject.SetActive(true);
            m_outcomeTextRect.localScale = Vector3.one * settings.StartScale;

            m_resultCanvasGroup.alpha = 0f;
            m_resultCanvasGroup.interactable = false;
            m_resultCanvasGroup.blocksRaycasts = false;
            m_resultCanvasGroup.gameObject.SetActive(false);

            if (m_letterboxBackground != null)
            {
                m_letterboxBackground.SetActive(false);
            }

            // DOTween Sequence 작성 (unscaled time 사용)
            KillActiveSequence();

            m_sequence = DOTween.Sequence().SetUpdate(true).OnComplete(EnableResultInteraction);
            m_sequence
                .Append(DOTween.To(
                    () => m_dimmedBackground.color.a,
                    x =>
                    {
                        Color c = m_dimmedBackground.color;
                        c.a = x;
                        m_dimmedBackground.color = c;
                    },
                    settings.OverlayAlpha,
                    settings.OverlayFadeDuration))
                .Append(DOTween.To(
                    () => m_introCanvasGroup.alpha,
                    x => m_introCanvasGroup.alpha = x,
                    1f,
                    settings.TextEnterDuration))
                .Join(m_outcomeTextRect.DOScale(1f, settings.TextEnterDuration).SetEase(settings.TextEnterEase))
                .AppendInterval(settings.HoldDuration)
                .AppendCallback(ShowResultPanel);

            if (m_resultCanvasGroup != null && m_panelFadeDuration > 0f)
            {
                m_sequence.Append(DOTween.To(
                    () => m_resultCanvasGroup.alpha,
                    x => m_resultCanvasGroup.alpha = x,
                    1f,
                    m_panelFadeDuration));
            }
            else
            {
                m_sequence.AppendCallback(() =>
                {
                    if (m_resultCanvasGroup != null)
                    {
                        m_resultCanvasGroup.alpha = 1f;
                    }
                });
            }
        }
        #endregion

        #region UI 콜백 (Inspector)
        /// <summary>
        /// [기능]: 로비 돌아가기 버튼 클릭 시 호출되며, 중복 클릭을 방지하고 이벤트를 발생시킵니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-27
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 로비 돌아가기 클릭 처리 및 중복 방지 적용
        /// </summary>
        public void func_OnLobbyClicked()
        {
            if (!m_isPanelReady || m_hasRequestedLobby)
            {
                return;
            }

            m_hasRequestedLobby = true;
            SetResultButtonsInteractable(false);

            Debug.Log("[RoundResultView] 로비 돌아가기 요청 버튼이 클릭되었습니다.");
            OnLobbyRequested?.Invoke();
        }

        /// <summary>
        /// [기능]: 결과 패널의 로비 돌아가기 버튼과 상세 및 뒤로 버튼의 클릭 상호작용 가능 여부(interactable)를 설정합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="interactable">버튼 상호작용 가능 여부</param>
        private void SetResultButtonsInteractable(bool interactable)
        {
            if (m_lobbyButton != null)
            {
                m_lobbyButton.interactable = interactable;
            }

            // 데모 버전에서는 다음 스테이지 진행을 제공하지 않습니다.
            if (m_nextStageButton != null)
            {
                m_nextStageButton.interactable = false;
            }

            if (m_detailsButton != null)
            {
                m_detailsButton.interactable = interactable;
            }
            if (m_backButton != null)
            {
                m_backButton.interactable = interactable;
            }
        }
        #endregion

        /// <summary>
        /// [기능]: 실패 요약에서 상세 목적 상태를 요청합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void func_OnDetailsClicked()
        {
            if (m_isPanelReady && !m_hasRequestedLobby && !m_isSuccess && !m_isDetailVisible)
            {
                OnDetailsRequested?.Invoke();
            }
        }

        /// <summary>
        /// [기능]: 실패 상세에서 요약 목적 상태를 요청합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void func_OnBackClicked()
        {
            if (m_isPanelReady && !m_hasRequestedLobby && !m_isSuccess && m_isDetailVisible)
            {
                OnSummaryRequested?.Invoke();
            }
        }

        /// <summary>
        /// [기능]: DTO 재수집이나 연출 재생 없이 기존 두 그룹의 표시 상태만 반영합니다.
        /// [작성자]: 윤승종
        /// </summary>
        public void SetDetailVisible(bool visible)
        {
            m_isDetailVisible = m_isSuccess || visible;
            ApplyResultGroups();
        }

        /// <summary>
        /// [기능]: 연출과 패널 페이드가 끝난 뒤 결과 버튼 입력을 허용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void EnableResultInteraction()
        {
            m_isPanelReady = true;
            m_resultCanvasGroup.interactable = true;
            SetResultButtonsInteractable(!m_hasRequestedLobby);
        }

        /// <summary>
        /// [기능]: 실패 요약과 상세에 맞는 그룹과 버튼만 표시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ApplyResultGroups()
        {
            if (m_playerCards != null) m_playerCards.SetActive(m_isDetailVisible);
            if (m_rewardAmounts != null) m_rewardAmounts.SetActive(m_isDetailVisible);
            if (m_nextStageButton != null)
            {
                m_nextStageButton.gameObject.SetActive(m_isSuccess);
                m_nextStageButton.interactable = false;
            }
            if (m_detailsButton != null) m_detailsButton.gameObject.SetActive(!m_isSuccess && !m_isDetailVisible);
            if (m_backButton != null) m_backButton.gameObject.SetActive(!m_isSuccess && m_isDetailVisible);
        }

        /// <summary>
        /// [기능]: 동일 참가자 DTO의 실제 캐릭터와 개인 재화를 명시된 슬롯 쌍에 표시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ApplyParticipantResults()
        {
            for (int index = 0; index < 4; index++)
            {
                bool active = LatestResult.PlayerResults != null && index < LatestResult.TotalParticipants
                    && index < LatestResult.PlayerResults.Count;
                m_characterTexts[index].gameObject.SetActive(active);
                m_currencyTexts[index].gameObject.SetActive(active);
                m_characterTexts[index].text = string.Empty;
                m_currencyTexts[index].text = string.Empty;
                if (active)
                {
                    PlayerRoundResultDTO player = LatestResult.PlayerResults[index];
                    string character = player.CharacterId switch
                    {
                        0 => "원숭이",
                        1 => "고양이",
                        2 => "강아지",
                        _ => "알 수 없음"
                    };
                    m_characterTexts[index].text = $"{character} ({player.PlayerId})\n{((bool)player.IsEscaped ? "탈출" : "체포")}";
                    m_currencyTexts[index].text = "$" + player.StageCurrency.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
                }
            }
        }

        #region 내부 메서드
        /// <summary>
        /// [기능]: 초기화 시 UI 레이어 및 패널들의 투명도와 인터랙션을 비활성화합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void InitializeInitialState()
        {
            if (m_layerCanvasGroup != null)
            {
                m_layerCanvasGroup.alpha = 0f;
                m_layerCanvasGroup.blocksRaycasts = false;
                m_layerCanvasGroup.interactable = false;
            }

            if (m_introCanvasGroup != null)
            {
                m_introCanvasGroup.alpha = 0f;
                m_introCanvasGroup.gameObject.SetActive(false);
            }

            if (m_resultCanvasGroup != null)
            {
                m_resultCanvasGroup.alpha = 0f;
                m_resultCanvasGroup.interactable = false;
                m_resultCanvasGroup.blocksRaycasts = false;
                m_resultCanvasGroup.gameObject.SetActive(false);
            }

            if (m_letterboxBackground != null)
            {
                m_letterboxBackground.SetActive(false);
            }
        }

        /// <summary>
        /// [기능]: 로비 돌아가기 버튼 및 상세 및 뒤로 버튼의 클릭 이벤트를 등록합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void BindButtonEvents()
        {
            if (m_lobbyButton != null)
            {
                m_lobbyButton.onClick.AddListener(func_OnLobbyClicked);
            }

            if (m_detailsButton != null)
            {
                m_detailsButton.onClick.AddListener(func_OnDetailsClicked);
            }
            if (m_backButton != null)
            {
                m_backButton.onClick.AddListener(func_OnBackClicked);
            }
        }

        /// <summary>
        /// [기능]: 로비 돌아가기 버튼 및 상세 및 뒤로 버튼의 클릭 이벤트 연결을 해제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UnbindButtonEvents()
        {
            if (m_lobbyButton != null)
            {
                m_lobbyButton.onClick.RemoveListener(func_OnLobbyClicked);
            }

            if (m_detailsButton != null)
            {
                m_detailsButton.onClick.RemoveListener(func_OnDetailsClicked);
            }
            if (m_backButton != null)
            {
                m_backButton.onClick.RemoveListener(func_OnBackClicked);
            }
        }

        /// <summary>
        /// [기능]: 활성화된 DOTween 시퀀스를 안전하게 중단하고 정제합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void KillActiveSequence()
        {
            if (m_sequence != null && m_sequence.IsActive())
            {
                m_sequence.Kill();
                m_sequence = null;
            }
        }

        /// <summary>
        /// [기능]: 결과 종류(성공/실패)에 따른 UI 스프라이트, 텍스트 및 상세 표시 상태를 적용합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="isSuccess">탈출 성공(Cleared) 여부</param>
        private void ApplyVisualPreset(bool isSuccess)
        {
            string title = isSuccess ? m_successText : m_arrestText;

            if (m_outcomeText != null)
            {
                m_outcomeText.text = title;
                m_outcomeText.color = isSuccess ? m_successTextColor : m_arrestTextColor;
            }

            if (m_resultTitle != null)
            {
                m_resultTitle.text = title;
            }

            if (m_resultBackground != null)
            {
                m_resultBackground.sprite = isSuccess ? m_successSprite : m_arrestSprite;
            }

            if (m_lobbyButton != null)
            {
                m_lobbyButton.gameObject.SetActive(true);
                m_lobbyButton.interactable = false;
            }

            SetResultButtonsInteractable(false);
            ApplyResultGroups();
        }

        /// <summary>
        /// [기능]: 인트로 연출 종료 후 결과 패널을 표시합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void ShowResultPanel()
        {
            if (m_introCanvasGroup != null)
            {
                m_introCanvasGroup.gameObject.SetActive(false);
            }

            if (m_dimmedBackground != null)
            {
                m_dimmedBackground.gameObject.SetActive(false);
            }

            if (m_resultCanvasGroup != null)
            {
                m_resultCanvasGroup.gameObject.SetActive(true);
                m_resultCanvasGroup.alpha = 0f;
                m_resultCanvasGroup.interactable = false;
                m_resultCanvasGroup.blocksRaycasts = true;
            }

            if (m_letterboxBackground != null)
            {
                m_letterboxBackground.SetActive(true);
            }
        }

        /// <summary>
        /// [기능]: 필수 UI 직렬화 필드들이 에디터 Inspector에서 정상 할당되었는지 검증합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="phase">라운드 결과 단계</param>
        /// <returns>모든 필수 참조가 유효하면 true를 반환합니다.</returns>
        private bool ValidateReferences(RoundObjectivePhase phase)
        {
            bool isValid = true;

            if (m_layerCanvasGroup == null)
            {
                Debug.LogError("[RoundResultView] m_layerCanvasGroup 이(가) 할당되지 않았습니다.");
                isValid = false;
            }
            if (m_dimmedBackground == null)
            {
                Debug.LogError("[RoundResultView] m_dimmedBackground 이(가) 할당되지 않았습니다.");
                isValid = false;
            }
            if (m_introCanvasGroup == null)
            {
                Debug.LogError("[RoundResultView] m_introCanvasGroup 이(가) 할당되지 않았습니다.");
                isValid = false;
            }
            if (m_outcomeTextRect == null)
            {
                Debug.LogError("[RoundResultView] m_outcomeTextRect 이(가) 할당되지 않았습니다.");
                isValid = false;
            }
            if (m_outcomeText == null)
            {
                Debug.LogError("[RoundResultView] m_outcomeText 이(가) 할당되지 않았습니다.");
                isValid = false;
            }
            if (m_resultCanvasGroup == null)
            {
                Debug.LogError("[RoundResultView] m_resultCanvasGroup 이(가) 할당되지 않았습니다.");
                isValid = false;
            }
            if (m_resultTitle == null)
            {
                Debug.LogError("[RoundResultView] m_resultTitle 이(가) 할당되지 않았습니다.");
                isValid = false;
            }
            if (m_letterboxBackground == null)
            {
                Debug.LogError("[RoundResultView] m_letterboxBackground 이(가) 할당되지 않았습니다.");
                isValid = false;
            }
            if (m_resultBackground == null)
            {
                Debug.LogError("[RoundResultView] m_resultBackground 이(가) 할당되지 않았습니다.");
                isValid = false;
            }
            if (m_lobbyButton == null)
            {
                Debug.LogError("[RoundResultView] m_lobbyButton 이(가) 할당되지 않았습니다.");
                isValid = false;
            }
            if (phase == RoundObjectivePhase.Cleared)
            {
                if (m_successSprite == null)
                {
                    Debug.LogError("[RoundResultView] m_successSprite 이(가) 할당되지 않았습니다.");
                    isValid = false;
                }
            }
            if (phase == RoundObjectivePhase.Arrested && m_arrestSprite == null)
            {
                Debug.LogError("[RoundResultView] m_arrestSprite 이(가) 할당되지 않았습니다.");
                isValid = false;
            }

            if (m_detailsButton == null || m_backButton == null || m_playerCards == null || m_rewardAmounts == null
                || m_characterTexts == null || m_characterTexts.Length != 4 || m_currencyTexts == null || m_currencyTexts.Length != 4)
            {
                Debug.LogError("[RoundResultView] 결과 버튼, 상세 그룹 또는 참가자 4슬롯 참조가 누락되었습니다.");
                return false;
            }
            for (int index = 0; index < 4; index++)
            {
                if (m_characterTexts[index] == null || m_currencyTexts[index] == null)
                {
                    Debug.LogError($"[RoundResultView] 참가자 슬롯 {index + 1}의 이름 또는 재화 참조가 누락되었습니다.");
                    isValid = false;
                }
            }
            return isValid;
        }
        #endregion
    }
}

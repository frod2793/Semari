/// <summary>
/// [기능]: 플레이어가 배정받은 미션 정보를 화면에 표시하는 View 클래스입니다.
/// [작성자]: 윤승종
/// </summary>
using UnityEngine;
using TMPro;
using VContainer;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 플레이어가 배정받은 미션 정보를 화면에 표시하는 View 클래스입니다.
    /// [작성자]: 윤승종
    /// </summary>
    public class MissionUIView : MonoBehaviour
    {
        #region UI 참조 (Inspector)
        [Header("UI 연결")]
        [SerializeField] private TextMeshProUGUI m_titleText;
        [SerializeField] private TextMeshProUGUI m_placeText;
        [SerializeField] private TextMeshProUGUI m_targetText;
        [SerializeField] private TextMeshProUGUI m_behaviorText;
        [SerializeField] private TextMeshProUGUI m_constraintText;
        
        [Header("연출 설정")]
        [SerializeField] private UnityEngine.UI.Image m_backgroundImage;
        [SerializeField] private Color m_normalColor = Color.gray;
        [SerializeField] private Color m_clearColor = Color.green;
        #endregion

        #region 내부 필드
        private MissionViewModel m_viewModel;
        private CancellationTokenSource m_cts;
        #endregion

        #region 초기화 (DI)
        /// <summary>
        /// [기능]: VContainer를 통해 뷰모델을 주입받아 UI 바인딩을 수행합니다.
        /// [작성자]: 윤승종
        /// </summary>
        /// <param name="viewModel">미션 뷰모델</param>
        [Inject]
        public void Initialize(MissionViewModel viewModel)
        {
            m_viewModel = viewModel;
            m_cts = new CancellationTokenSource();

            Debug.Log("[MissionUIView] 주입된 뷰모델 바인딩 및 초기화 시작...");
            InitializeViewModelAsync(m_cts.Token).Forget();
        }

        /// <summary>
        /// [기능]: 뷰모델의 로컬 플레이어 모델 탐색 대기를 비동기적으로 수행하고 이벤트를 바인딩합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-06-20
        /// [마지막 수정 작성자]: 윤승종
        /// </summary>
        /// <param name="token">취소 토큰</param>
        private async UniTaskVoid InitializeViewModelAsync(CancellationToken token)
        {
            if (m_viewModel == null)
            {
                return;
            }

            // 뷰모델의 로컬 플레이어 모델 탐색 대기
            await m_viewModel.InitializeAsync(token);

            if (m_viewModel.IsInitialized)
            {
                m_viewModel.OnMissionSlotsUpdated += OnMissionSlotsUpdated;
                m_viewModel.OnMissionClearStateChanged += OnMissionClearStateChanged;
            }
        }

        private void OnDestroy()
        {
            if (m_cts != null)
            {
                m_cts.Cancel();
                m_cts.Dispose();
            }

            if (m_viewModel != null)
            {
                m_viewModel.OnMissionSlotsUpdated -= OnMissionSlotsUpdated;
                m_viewModel.OnMissionClearStateChanged -= OnMissionClearStateChanged;
                m_viewModel.Dispose();
            }
        }
        #endregion

        #region 뷰 업데이트 콜백 (단방향 수신)
        /// <summary>
        /// [기능]: 4개 슬롯의 텍스트가 갱신되었을 때 화면을 업데이트합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnMissionSlotsUpdated(string place, string target, string behavior, string constraint)
        {
            UpdateSlot(m_placeText, place);
            UpdateSlot(m_targetText, target);
            UpdateSlot(m_behaviorText, behavior);
            UpdateSlot(m_constraintText, constraint);
        }

        /// <summary>
        /// [기능]: 개별 슬롯의 텍스트를 업데이트하고 가시성을 제어합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void UpdateSlot(TextMeshProUGUI textComp, string value)
        {
            if (textComp == null)
            {
                return;
            }

            if (string.IsNullOrEmpty(value))
            {
                textComp.transform.parent.gameObject.SetActive(false);
            }
            else
            {
                textComp.transform.parent.gameObject.SetActive(true);
                textComp.text = value;
            }
        }

        /// <summary>
        /// [기능]: 미션 클리어 상태에 따라 텍스트 및 배경 연출을 처리합니다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnMissionClearStateChanged(bool isCleared)
        {
            if (m_titleText != null)
            {
                m_titleText.text = isCleared ? "Mission Clear!" : "Mission";
            }

            if (m_backgroundImage != null)
            {
                m_backgroundImage.color = isCleared ? m_clearColor : m_normalColor;
            }

            Debug.Log(isCleared ? "[MissionUIView] 미션 클리어 연출 활성화" : "[MissionUIView] 미션 진행 중 상태로 초기화");
        }
        #endregion
    }
}

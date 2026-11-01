using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;

namespace Semari.Presentation.Level
{
    /// <summary>
    /// [기능]: HUD 이벤트 표시·버튼 입력·오프라인 로비 씬 전환을 담당한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LevelHudView : MonoBehaviour
    {
        #region UI 참조 (Inspector)
        [SerializeField] private TMP_Text m_objectiveText;
        [SerializeField] private TMP_Text m_myAnimalText;
        [SerializeField] private TMP_Text m_keyStatusText;
        [SerializeField] private TMP_Text m_doorStatusText;
        [SerializeField] private TMP_Text m_exitCountText;
        [SerializeField] private TMP_Text m_retryCountText;
        [SerializeField] private TMP_Text m_statusText;
        [SerializeField] private TMP_Text m_connectionOverlayText;
        [SerializeField] private TMP_Text m_abortedReasonText;
        [SerializeField] private GameObject m_clearedPanel;
        [SerializeField] private GameObject m_abortedPanel;
        [SerializeField] private Button m_restartButton;
        [SerializeField] private Button m_returnToRoomButton;
        [SerializeField] private Button m_leaveButton;
        #endregion

        #region 내부 필드 (Private Fields)
        private LevelHudViewModel m_viewModel;
        private bool m_isBound;
        private bool m_isReturning;
        #endregion

        /// <summary>
        /// [기능]: N6 빌더가 씬 참조를 명시적으로 할당하는 초기화 경계. 직렬화 자산 생성은 빌더가 소유한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void Initialize(
            TMP_Text objectiveText,
            TMP_Text myAnimalText,
            TMP_Text keyStatusText,
            TMP_Text doorStatusText,
            TMP_Text exitCountText,
            TMP_Text retryCountText,
            TMP_Text statusText,
            TMP_Text connectionOverlayText,
            TMP_Text abortedReasonText,
            GameObject clearedPanel, GameObject abortedPanel,
            Button restartButton, Button returnToRoomButton, Button leaveButton)
        {
            Unbind();
            m_objectiveText = objectiveText;
            m_myAnimalText = myAnimalText;
            m_keyStatusText = keyStatusText;
            m_doorStatusText = doorStatusText;
            m_exitCountText = exitCountText;
            m_retryCountText = retryCountText;
            m_statusText = statusText;
            m_connectionOverlayText = connectionOverlayText;
            m_abortedReasonText = abortedReasonText;
            m_clearedPanel = clearedPanel;
            m_abortedPanel = abortedPanel;
            m_restartButton = restartButton;
            m_returnToRoomButton = returnToRoomButton;
            m_leaveButton = leaveButton;
            if (m_viewModel != null && isActiveAndEnabled)
            {
                Bind();
            }
        }

        /// <summary>
        /// [기능]: VContainer가 Scoped HUD ViewModel을 주입한다.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public void Construct(LevelHudViewModel viewModel)
        {
            Unbind();
            m_viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            if (isActiveAndEnabled)
            {
                Bind();
            }
        }

        #region 유니티 생명주기 (Unity Lifecycle)
        /// <summary>
        /// [기능]: 활성화 시 주입된 ViewModel을 구독한다.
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
        /// [기능]: 비활성화 시 버튼 및 ViewModel 이벤트를 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDisable()
        {
            Unbind();
        }
        #endregion

        #region 바인딩 (Binding)
        /// <summary>
        /// [기능]: 필수 참조를 검증하고 구독 후 현재 표시 상태를 받는다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Bind()
        {
            if (m_isBound)
            {
                return;
            }
            if (m_objectiveText == null
                || m_myAnimalText == null
                || m_keyStatusText == null
                || m_doorStatusText == null
                || m_exitCountText == null
                || m_retryCountText == null
                || m_statusText == null
                || m_connectionOverlayText == null
                || m_abortedReasonText == null
                || m_clearedPanel == null || m_abortedPanel == null
                || m_restartButton == null || m_returnToRoomButton == null || m_leaveButton == null)
            {
                Debug.LogError($"[LevelHudView] HUD 참조가 누락되었습니다. N6 빌더 또는 Inspector 연결을 확인하세요: {name}.");
                return;
            }
            m_isBound = true;
            m_restartButton.onClick.AddListener(func_OnRestartClicked);
            m_returnToRoomButton.onClick.AddListener(func_OnReturnToRoomClicked);
            m_leaveButton.onClick.AddListener(func_OnLeaveClicked);
            m_viewModel.ObjectiveTextChanged += HandleObjective;
            m_viewModel.MyAnimalChanged += HandleMyAnimal;
            m_viewModel.KeyStatusChanged += HandleKeyStatus;
            m_viewModel.DoorStatusChanged += HandleDoorStatus;
            m_viewModel.ExitCountChanged += HandleExitCount;
            m_viewModel.RetryCountChanged += HandleRetryCount;
            m_viewModel.StatusTextChanged += HandleStatus;
            m_viewModel.ConnectionOverlayTextChanged += HandleConnectionOverlay;
            m_viewModel.ClearedPanelVisibleChanged += HandleCleared;
            m_viewModel.AbortedPanelVisibleChanged += HandleAborted;
            m_viewModel.CanRestartChanged += HandleCanRestart;
            m_viewModel.CanReturnToRoomChanged += HandleCanReturnToRoom;
            m_viewModel.CanLeaveChanged += HandleCanLeave;
            m_viewModel.ReturnToLobbyRequested += HandleReturnToLobby;
            m_viewModel.PublishCurrent();
        }

        /// <summary>
        /// [기능]: 등록된 버튼 리스너와 모든 ViewModel 이벤트 구독을 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Unbind()
        {
            if (!m_isBound)
            {
                return;
            }
            m_isBound = false;
            if (m_restartButton != null) { m_restartButton.onClick.RemoveListener(func_OnRestartClicked); }
            if (m_returnToRoomButton != null) { m_returnToRoomButton.onClick.RemoveListener(func_OnReturnToRoomClicked); }
            if (m_leaveButton != null) { m_leaveButton.onClick.RemoveListener(func_OnLeaveClicked); }
            if (m_viewModel != null)
            {
                m_viewModel.ObjectiveTextChanged -= HandleObjective;
                m_viewModel.MyAnimalChanged -= HandleMyAnimal;
                m_viewModel.KeyStatusChanged -= HandleKeyStatus;
                m_viewModel.DoorStatusChanged -= HandleDoorStatus;
                m_viewModel.ExitCountChanged -= HandleExitCount;
                m_viewModel.RetryCountChanged -= HandleRetryCount;
                m_viewModel.StatusTextChanged -= HandleStatus;
                m_viewModel.ConnectionOverlayTextChanged -= HandleConnectionOverlay;
                m_viewModel.ClearedPanelVisibleChanged -= HandleCleared;
                m_viewModel.AbortedPanelVisibleChanged -= HandleAborted;
                m_viewModel.CanRestartChanged -= HandleCanRestart;
                m_viewModel.CanReturnToRoomChanged -= HandleCanReturnToRoom;
                m_viewModel.CanLeaveChanged -= HandleCanLeave;
                m_viewModel.ReturnToLobbyRequested -= HandleReturnToLobby;
            }
        }
        #endregion

        #region UI 콜백 (UI Callbacks)
        /// <summary>
        /// [기능]: Restart 버튼 입력을 ViewModel 명령으로 전달한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void func_OnRestartClicked()
        {
            if (m_isBound)
            {
                m_viewModel.Restart();
            }
        }

        /// <summary>
        /// [기능]: ReturnToRoom 버튼 입력을 ViewModel 명령으로 전달한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void func_OnReturnToRoomClicked()
        {
            if (m_isBound)
            {
                m_viewModel.ReturnToRoom();
            }
        }

        /// <summary>
        /// [기능]: Leave 버튼 입력을 ViewModel 명령으로 전달한다.
        /// [작성자]: 윤승종
        /// </summary>
        public void func_OnLeaveClicked()
        {
            if (m_isBound)
            {
                m_viewModel.LeaveAsync(destroyCancellationToken).Forget();
            }
        }

        #endregion

        #region 표시 및 전환 (Presentation)
        /// <summary>
        /// [기능]: 목표 문구를 표시한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleObjective(string value)
        {
            if (m_objectiveText != null)
            {
                m_objectiveText.text = value;
            }
        }

        /// <summary>
        /// [기능]: 내 동물 문구를 표시한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleMyAnimal(string value)
        {
            if (m_myAnimalText != null)
            {
                m_myAnimalText.text = value;
            }
        }

        /// <summary>
        /// [기능]: 열쇠 문구를 표시한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleKeyStatus(string value)
        {
            if (m_keyStatusText != null)
            {
                m_keyStatusText.text = value;
            }
        }

        /// <summary>
        /// [기능]: 문 문구를 표시한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleDoorStatus(string value)
        {
            if (m_doorStatusText != null)
            {
                m_doorStatusText.text = value;
            }
        }

        /// <summary>
        /// [기능]: 출구 문구를 표시한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleExitCount(string value)
        {
            if (m_exitCountText != null)
            {
                m_exitCountText.text = value;
            }
        }

        /// <summary>
        /// [기능]: 재시도 횟수 문구를 표시한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleRetryCount(int value)
        {
            if (m_retryCountText != null)
            {
                m_retryCountText.text = value.ToString();
            }
        }

        /// <summary>
        /// [기능]: 상태 문구를 표시한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleStatus(string value)
        {
            if (m_statusText != null)
            {
                m_statusText.text = value;
            }
        }

        /// <summary>
        /// [기능]: 연결 오버레이 문구를 표시한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleConnectionOverlay(string value)
        {
            if (m_connectionOverlayText != null)
            {
                m_connectionOverlayText.text = value;
                m_connectionOverlayText.gameObject.SetActive(value.Length > 0);
            }
        }

        /// <summary>
        /// [기능]: 클리어 패널 표시를 반영한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleCleared(bool isVisible)
        {
            if (m_clearedPanel != null) { m_clearedPanel.SetActive(isVisible); }
        }

        /// <summary>
        /// [기능]: 중단 패널과 일반 중단 사유를 표시한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleAborted(bool isVisible, string reason)
        {
            if (m_abortedReasonText != null) { m_abortedReasonText.text = reason; }
            if (m_abortedPanel != null) { m_abortedPanel.SetActive(isVisible); }
        }

        /// <summary>
        /// [기능]: ViewModel이 결정한 버튼 권한을 반영한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleCanRestart(bool canExecute)
        {
            if (m_restartButton != null) { m_restartButton.interactable = canExecute; }
        }

        /// <summary>
        /// [기능]: ViewModel이 결정한 버튼 권한을 반영한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleCanReturnToRoom(bool canExecute)
        {
            if (m_returnToRoomButton != null) { m_returnToRoomButton.interactable = canExecute; }
        }

        /// <summary>
        /// [기능]: ViewModel이 결정한 버튼 권한을 반영한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleCanLeave(bool canExecute)
        {
            if (m_leaveButton != null) { m_leaveButton.interactable = canExecute; }
        }

        /// <summary>
        /// [기능]: 세션 오프라인 요청을 받으면 로비 씬을 한 번 로드한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleReturnToLobby()
        {
            if (m_isReturning)
            {
                return;
            }
            m_isReturning = true;
            SceneManager.LoadScene("Semari_Lobby");
        }
        #endregion
    }
}

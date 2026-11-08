using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;

namespace Semari.Presentation.LevelEntry
{
    /// <summary>
    /// [기능]: 레벨 진입 핸드오프 화면 View.
    ///         나가기 및 세션 종료 시 로비 씬으로 복귀한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LevelEntryView : MonoBehaviour
    {
        #region 상수 (Constants)
        private const string LobbySceneName = "Lobby";
        #endregion

        #region UI 참조 (Inspector)
        [SerializeField] private Button m_leaveButton;
        #endregion

        #region 내부 필드 (Private Fields)
        private LevelEntryViewModel m_viewModel;
        private bool m_isBound;
        private bool m_isReturning;
        #endregion

        /// <summary>
        /// [기능]: VContainer 주입 지점.
        /// [작성자]: 윤승종
        /// </summary>
        [Inject]
        public void Construct(LevelEntryViewModel viewModel)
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
            if (m_leaveButton == null)
            {
                Debug.LogError($"[LevelEntryView] 직렬화 참조가 누락되었습니다: {name}.");
                return;
            }

            m_isBound = true;
            m_leaveButton.onClick.AddListener(func_OnLeaveClicked);

            m_viewModel.ReturnToLobbyRequested += HandleReturnToLobby;

            m_viewModel.PublishCurrent();
        }

        /// <summary>
        /// [기능]: 등록된 나가기 버튼 리스너와 ViewModel 이벤트 구독을 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Unbind()
        {
            if (!m_isBound)
            {
                return;
            }
            m_isBound = false;

            if (m_leaveButton != null)
            {
                m_leaveButton.onClick.RemoveListener(func_OnLeaveClicked);
            }

            if (m_viewModel != null)
            {
                m_viewModel.ReturnToLobbyRequested -= HandleReturnToLobby;
            }
        }
        #endregion

        #region UI 콜백 (UI Callbacks)
        /// <summary>
        /// [기능]: 나가기 버튼 클릭 시 ViewModel의 비동기 세션 퇴장을 호출한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void func_OnLeaveClicked()
        {
            m_viewModel.LeaveAsync().Forget();
        }
        #endregion

        #region 표시 및 전환 (Presentation)
        /// <summary>
        /// [기능]: 세션 종료 이벤트 수신 시 로비 씬(Semari_Lobby)으로 단일 씬 로드 복귀한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleReturnToLobby()
        {
            if (m_isReturning)
            {
                return;
            }
            m_isReturning = true;
            Debug.Log($"[LevelEntryView] 세션 종료가 감지되어 로비 씬({LobbySceneName})으로 복귀합니다.");
            SceneManager.LoadScene(LobbySceneName);
        }
        #endregion
    }
}

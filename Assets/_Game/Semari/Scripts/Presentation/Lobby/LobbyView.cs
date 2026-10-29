using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace Semari.Presentation.Lobby
{
    /// <summary>
    /// [기능]: 로비 UI. 입력·표시·수명만 담당하고 모든 판단은 LobbyViewModel에 위임한다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class LobbyView : MonoBehaviour
    {
        #region UI 참조 (Inspector)
        [SerializeField] private TMP_InputField m_roomCodeInput;
        [SerializeField] private Button m_createButton;
        [SerializeField] private Button m_joinButton;
        [SerializeField] private Button m_leaveButton;
        [SerializeField] private TMP_Text m_statusText;
        #endregion

        #region 내부 필드 (Private Fields)
        private LobbyViewModel m_viewModel;
        private bool m_isBound;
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
        /// [기능]: 주입이 끝났으면 리스너·구독을 등록한다.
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
        /// [기능]: 리스너·구독을 해제한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void OnDisable()
        {
            Unbind();
        }
        #endregion

        #region 바인딩 (Binding)
        /// <summary>
        /// [기능]: 필수 참조를 확인하고 버튼 리스너·ViewModel 이벤트를 한 번만 등록한 뒤 현재 상태를 요청한다.
        /// [작성자]: 윤승종
        /// </summary>
        private void Bind()
        {
            if (m_isBound)
            {
                return;
            }
            if (m_roomCodeInput == null || m_createButton == null || m_joinButton == null || m_leaveButton == null || m_statusText == null)
            {
                Debug.LogError($"[LobbyView] 직렬화 참조가 누락되었습니다: {name}. BuildSemariLobbyScene으로 씬을 다시 생성하거나 Inspector 연결을 확인하세요.");
                return;
            }
            m_isBound = true;
            m_createButton.onClick.AddListener(func_OnCreateClicked);
            m_joinButton.onClick.AddListener(func_OnJoinClicked);
            m_leaveButton.onClick.AddListener(func_OnLeaveClicked);
            m_viewModel.StatusTextChanged += HandleStatusText;
            m_viewModel.CanConnectChanged += HandleCanConnect;
            m_viewModel.CanLeaveChanged += HandleCanLeave;
            m_viewModel.PublishCurrent();
        }

        /// <summary>
        /// [기능]: Bind로 등록한 리스너·구독을 해제한다.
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
            m_viewModel.StatusTextChanged -= HandleStatusText;
            m_viewModel.CanConnectChanged -= HandleCanConnect;
            m_viewModel.CanLeaveChanged -= HandleCanLeave;
        }
        #endregion

        #region UI 콜백 (UI Callbacks)
        /// <summary>
        /// [기능]: 방 만들기 버튼.
        /// [작성자]: 윤승종
        /// </summary>
        private void func_OnCreateClicked()
        {
            m_viewModel.CreateRoomAsync(m_roomCodeInput.text, destroyCancellationToken).Forget();
        }

        /// <summary>
        /// [기능]: 참가 버튼.
        /// [작성자]: 윤승종
        /// </summary>
        private void func_OnJoinClicked()
        {
            m_viewModel.JoinRoomAsync(m_roomCodeInput.text, destroyCancellationToken).Forget();
        }

        /// <summary>
        /// [기능]: 나가기 버튼.
        /// [작성자]: 윤승종
        /// </summary>
        private void func_OnLeaveClicked()
        {
            m_viewModel.LeaveAsync().Forget();
        }
        #endregion

        #region 표시 (Presentation)
        /// <summary>
        /// [기능]: 상태 문자열 반영.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleStatusText(string text)
        {
            m_statusText.text = text;
        }

        /// <summary>
        /// [기능]: 만들기·참가 버튼과 코드 입력 활성.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleCanConnect(bool canConnect)
        {
            m_createButton.interactable = canConnect;
            m_joinButton.interactable = canConnect;
            m_roomCodeInput.interactable = canConnect;
        }

        /// <summary>
        /// [기능]: 나가기 버튼 활성.
        /// [작성자]: 윤승종
        /// </summary>
        private void HandleCanLeave(bool canLeave)
        {
            m_leaveButton.interactable = canLeave;
        }
        #endregion
    }
}

using System;
using Fusion;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace GW_Devpirot.UI
{
    /// <summary>
    /// [기능]: 잠금방 참가 비밀번호를 입력받아 LobbyViewModel의 참가 명령으로 전달합니다.
    /// [작성자]: 윤승종
    /// </summary>
    public sealed class RoomPasswordPanelView : MonoBehaviour
    {
        #region UI 참조 (Inspector)

        [SerializeField] private GameObject m_panelRoot;
        [SerializeField] private TextMeshProUGUI m_roomNameText;
        [SerializeField] private TMP_InputField m_passwordInput;
        [SerializeField] private Button m_submitButton;
        [SerializeField] private Button m_cancelButton;

        #endregion

        #region 내부 필드 (Private Fields)

        private LobbyViewModel m_viewModel;
        private Action<string> m_submitAction;

        #endregion

        #region 초기화 (Initialization)

        /// <summary>
        /// [기능]: LobbyViewModel을 주입받고 비밀번호 요청 이벤트와 버튼 입력을 연결합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 잠금방 비밀번호 입력 View를 추가했습니다.
        /// </summary>
        [Inject]
        public void Construct(LobbyViewModel viewModel)
        {
            m_viewModel = viewModel;
            m_viewModel.OnRequestPasswordInput += HandlePasswordRequested;

            if (m_submitButton != null)
            {
                m_submitButton.onClick.AddListener(HandleSubmitClicked);
            }

            if (m_cancelButton != null)
            {
                m_cancelButton.onClick.AddListener(HandleCancelClicked);
            }

            Hide();
        }

        #endregion

        #region 유니티 생명주기 (Unity Lifecycle)

        /// <summary>
        /// [기능]: ViewModel 이벤트와 버튼 리스너를 해제합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 씬 종료 시 이벤트 누적을 방지했습니다.
        /// </summary>
        private void OnDestroy()
        {
            if (m_viewModel != null)
            {
                m_viewModel.OnRequestPasswordInput -= HandlePasswordRequested;
            }

            if (m_submitButton != null)
            {
                m_submitButton.onClick.RemoveListener(HandleSubmitClicked);
            }

            if (m_cancelButton != null)
            {
                m_cancelButton.onClick.RemoveListener(HandleCancelClicked);
            }
        }

        #endregion

        #region 이벤트 핸들러 (Event Handlers)

        /// <summary>
        /// [기능]: 잠금방 참가 요청을 받아 방 이름과 제출 콜백을 저장하고 패널을 표시합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비밀번호 요청 Observer 처리를 추가했습니다.
        /// </summary>
        private void HandlePasswordRequested(SessionInfo session, Action<string> submitAction)
        {
            m_submitAction = submitAction;
            if (m_roomNameText != null)
            {
                m_roomNameText.text = session == null ? "잠금방" : session.Name;
            }

            if (m_passwordInput != null)
            {
                m_passwordInput.SetTextWithoutNotify(string.Empty);
            }

            if (m_panelRoot != null)
            {
                m_panelRoot.SetActive(true);
            }
        }

        /// <summary>
        /// [기능]: 입력된 비밀번호를 ViewModel이 제공한 참가 명령으로 전달합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 잠금방 참가 제출 처리를 추가했습니다.
        /// </summary>
        private void HandleSubmitClicked()
        {
            string password = m_passwordInput == null ? string.Empty : m_passwordInput.text;
            Action<string> submitAction = m_submitAction;
            Hide();
            submitAction?.Invoke(password);
        }

        /// <summary>
        /// [기능]: 잠금방 참가를 취소하고 입력 상태를 정리합니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 비밀번호 입력 취소 처리를 추가했습니다.
        /// </summary>
        private void HandleCancelClicked()
        {
            Hide();
        }

        #endregion

        #region 내부 메서드 (Private Methods)

        /// <summary>
        /// [기능]: 비밀번호 제출 콜백과 입력값을 정리하고 패널을 숨깁니다.
        /// [작성자]: 윤승종
        /// [수정 날짜]: 2026-07-15
        /// [마지막 수정 작성자]: 윤승종
        /// [수정 내용]: 패널 공통 종료 처리를 추가했습니다.
        /// </summary>
        private void Hide()
        {
            m_submitAction = null;
            if (m_passwordInput != null)
            {
                m_passwordInput.SetTextWithoutNotify(string.Empty);
            }

            if (m_panelRoot != null)
            {
                m_panelRoot.SetActive(false);
            }
        }

        #endregion
    }
}

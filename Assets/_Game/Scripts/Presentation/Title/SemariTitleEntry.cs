using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Semari.Presentation.Title
{
    /// <summary>[기능]: 첫 진입 시 현행 세마리 로비를 자동으로 연다. [작성자]: 윤승종</summary>
    [DisallowMultipleComponent]
    public sealed class SemariTitleEntry : MonoBehaviour
    {
        private const string m_lobbySceneName = "Lobby";
        private bool m_isLoading;
        private bool m_hasFailed;

        /// <summary>[기능]: 기존 가드가 있는 로비 진입 경로를 자동 호출한다. [작성자]: 윤승종</summary>
        private void Start()
        {
            func_OnPlayClicked();
        }

        /// <summary>[기능]: 자동 진입 실패 시에만 최소 재시도 수단을 표시한다. [작성자]: 윤승종</summary>
        private void OnGUI()
        {
            if (m_hasFailed && !m_isLoading && GUI.Button(new Rect(20, 20, 240, 48), "로비 진입 재시도"))
            {
                func_OnPlayClicked();
            }
        }

        /// <summary>[기능]: 재클릭을 차단하며 현행 로비 씬의 정상 진입만 시작한다. [작성자]: 윤승종</summary>
        public void func_OnPlayClicked()
        {
            if (!Application.isPlaying || m_isLoading)
            {
                return;
            }

            if (!Application.CanStreamedLevelBeLoaded(m_lobbySceneName))
            {
                m_hasFailed = true;
                Debug.LogError("[SemariTitleEntry] 등록된 세마리 로비 씬을 찾을 수 없습니다.", this);
                return;
            }

            m_isLoading = true;
            m_hasFailed = false;

            try
            {
                AsyncOperation operation = SceneManager.LoadSceneAsync(m_lobbySceneName, LoadSceneMode.Single);
                if (operation == null)
                {
                    RestoreRetry();
                    Debug.LogError("[SemariTitleEntry] 세마리 로비 로딩을 시작하지 못했습니다.", this);
                }
            }
            catch (Exception exception)
            {
                RestoreRetry();
                Debug.LogError("[SemariTitleEntry] 세마리 로비 진입에 실패했습니다: " + exception.Message, this);
            }
        }

        /// <summary>[기능]: 로딩 시작 실패 때 최소 재시도 수단을 다시 사용할 수 있게 한다. [작성자]: 윤승종</summary>
        private void RestoreRetry()
        {
            m_isLoading = false;
            m_hasFailed = true;
        }
    }
}
